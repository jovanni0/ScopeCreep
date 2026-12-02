using ScopeCreep.Core.boss;
using ScopeCreep.Core.enums;
using ScopeCreep.Core.model;
using ScopeCreep.Core.seams;

namespace ScopeCreep.Core.Tests;



public class BossTests
{
    /** Chance rolls always come out the same; picking which hero gets hit stays random. */
    private class FixedRoll(double value) : Random
    {
        public override double NextDouble() => value;
    }


    private sealed class FixedBrain(BossAttack attack) : I_BossBrain
    {
        public BossAttack pickAttack(BattleState state) => attack;
    }


    private sealed class FixedDefense(DefenseResult result) : I_DefenseInput
    {
        public Task<DefenseResult> resolve(BossAttack attack, Combatant.Hero target) => Task.FromResult(result);
    }


    /** Answers each impact with the next result in line. */
    private sealed class QueuedDefense(params DefenseResult[] results) : I_DefenseInput
    {
        private readonly Queue<DefenseResult> queue = new(results);


        public Task<DefenseResult> resolve(BossAttack attack, Combatant.Hero target) => Task.FromResult(queue.Dequeue());
    }


    private static Battle newBattle(double roll, DefenseResult defense = DefenseResult.HIT, BossAttack? attack = null)
    {
        var state = new BattleState();
        state.heroes.Add(Combatant.Hero.coder());
        state.heroes.Add(Combatant.Hero.designer());

        return new Battle(state)
        {
            rng           = new FixedRoll(roll),
            boss_brain    = new FixedBrain(attack ?? BossAttacks.meateor_shower),
            defense_input = new FixedDefense(defense),
        };
    }


    private static List<Combatant.Hero> heroesWith(Battle battle, StatusEffect effect) =>
        battle.state.heroes.Where(it => it.hasStatus(effect)).ToList();


    [Fact]
    public async Task meateorShowerHitsOneHeroAndCanDropTheirDefense()
    {
        var battle = newBattle(roll: 0.0);

        await battle.runBossTurn();

        var hurt = battle.state.heroes.Where(it => it.hp < it.max_hp).ToList();
        Assert.Single(hurt);
        Assert.Equal(hurt[0].max_hp - BossAttacks.meateor_shower.damage, hurt[0].hp);
        Assert.Equal(hurt, heroesWith(battle, StatusEffect.DEFENSE_DROP));
    }


    [Fact]
    public async Task meateorShowerDoesNotDropDefenseWhenTheRollFails()
    {
        var battle = newBattle(roll: BossAttacks.meateor_shower.debuff_chance);

        await battle.runBossTurn();

        Assert.Empty(heroesWith(battle, StatusEffect.DEFENSE_DROP));
    }


    [Theory]
    [InlineData(DefenseResult.DODGE)]
    [InlineData(DefenseResult.PARRY)]
    public async Task dodgingOrParryingTheShowerAvoidsTheDebuff(DefenseResult defense)
    {
        var battle = newBattle(roll: 0.0, defense);

        await battle.runBossTurn();

        Assert.Empty(heroesWith(battle, StatusEffect.DEFENSE_DROP));
    }


    [Fact]
    public async Task scaldingBrothHitsBothHeroesAndAlwaysBurnsThem()
    {
        var battle = newBattle(roll: 0.999, attack: BossAttacks.scalding_broth);   // the worst roll NextDouble can give

        await battle.runBossTurn();

        Assert.All(battle.state.heroes, it => Assert.True(it.hp <= it.max_hp - BossAttacks.scalding_broth.damage));   // "<=": the new burn ticks once as the round ends
        Assert.Equal(battle.state.heroes, heroesWith(battle, StatusEffect.BURN));
    }


    [Fact]
    public async Task meateorHammerHitsEachHeroOncePerSweep()
    {
        var battle = newBattle(roll: 0.0, attack: BossAttacks.meateor_hammer);

        await battle.runBossTurn();

        Assert.All(battle.state.heroes, it => Assert.Equal(it.max_hp - 3 * BossAttacks.meateor_hammer.damage, it.hp));
    }


    [Fact]
    public async Task everyThirdParryInARowAddsTheChainDamage()
    {
        var battle = newBattle(roll: 0.0, DefenseResult.PARRY, BossAttacks.meateor_hammer);
        int chains = 0;
        battle.parry_chained += () => chains++;

        await battle.runBossTurn();

        Assert.Equal(2, chains);   // 6 parries = 2 chains
        Assert.Equal(battle.state.boss.max_hp - 6 * BossAttacks.meateor_hammer.damage - 2 * BossAttacks.PARRY_CHAIN_DAMAGE, battle.state.boss.hp);
    }


    [Fact]
    public async Task aMissBreaksTheParryChain()
    {
        var battle = newBattle(roll: 0.0, attack: BossAttacks.meateor_hammer);
        battle.defense_input = new QueuedDefense(DefenseResult.PARRY, DefenseResult.PARRY, DefenseResult.HIT,
                                                 DefenseResult.PARRY, DefenseResult.PARRY, DefenseResult.DODGE);

        await battle.runBossTurn();

        Assert.Equal(battle.state.boss.max_hp - 4 * BossAttacks.meateor_hammer.damage, battle.state.boss.hp);
    }


    [Fact]
    public async Task theBossAnnouncesItsAttackBeforeAnyoneDefends()
    {
        var battle = newBattle(roll: 1.0);
        BossAttack? announced = null;
        battle.boss_attacking += attack => announced = attack;

        await battle.runBossTurn();

        Assert.Equal(BossAttacks.meateor_shower, announced);
    }


    [Fact]
    public void brainUsesBothPhase1AttacksAndNothingElse()
    {
        var brain  = new BossBrain(new Random(7));
        var state  = new BattleState();
        var picked = Enumerable.Range(0, 200).Select(_ => brain.pickAttack(state)).ToHashSet();

        Assert.Equal(BossAttacks.forPhase(BossPhase.PHASE_1).ToHashSet(), picked);
    }


    [Fact]
    public void brainOnlyPicksPhase2AttacksInPhase2()
    {
        var brain = new BossBrain(new Random(7));
        var state = new BattleState();
        state.boss.advancePhase();

        var picked = Enumerable.Range(0, 50).Select(_ => brain.pickAttack(state)).ToHashSet();

        Assert.Equal(BossAttacks.forPhase(BossPhase.PHASE_2).ToHashSet(), picked);
    }
}
