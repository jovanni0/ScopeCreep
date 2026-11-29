using ScopeCreep.Core.defense;
using ScopeCreep.Core.enums;
using ScopeCreep.Core.model;
using ScopeCreep.Core.seams;
using ScopeCreep.Core.status;

namespace ScopeCreep.Core.Tests;



public class DefenseTests
{
    private static Battle newBattle(I_DefenseInput defense_input, I_BossBrain? boss_brain = null)
    {
        var state = new BattleState();
        state.heroes.Add(Combatant.Hero.coder());
        state.heroes.Add(Combatant.Hero.designer());

        var battle = new Battle(state) { defense_input = defense_input };
        if (boss_brain is not null)
        {
            battle.boss_brain = boss_brain;
        }

        return battle;
    }


    private static int missingHp(Battle battle) => battle.state.heroes.Sum(it => it.max_hp - it.hp);


    [Theory]
    [InlineData(0.0,                               DefenseResult.DODGE)]
    [InlineData(DefenseRules.DODGE_WINDOW,         DefenseResult.DODGE)]
    [InlineData(-DefenseRules.DODGE_WINDOW,        DefenseResult.DODGE)]
    [InlineData(DefenseRules.DODGE_WINDOW + 0.01,  DefenseResult.HIT)]
    [InlineData(-1.0,                              DefenseResult.HIT)]
    public void dodgeKeyIsJudgedByDistanceFromImpact(double press_offset, DefenseResult expected)
    {
        Assert.Equal(expected, DefenseRules.judgeDodge(press_offset));
    }


    [Theory]
    [InlineData(0.0,                               DefenseResult.PARRY)]
    [InlineData(DefenseRules.PARRY_WINDOW,         DefenseResult.PARRY)]
    [InlineData(-DefenseRules.PARRY_WINDOW,        DefenseResult.PARRY)]
    [InlineData(DefenseRules.PARRY_WINDOW + 0.01,  DefenseResult.HIT)]    // close is not enough: a missed parry is a hit
    [InlineData(-DefenseRules.DODGE_WINDOW,        DefenseResult.HIT)]
    public void parryKeyIsJudgedByDistanceFromImpact(double press_offset, DefenseResult expected)
    {
        Assert.Equal(expected, DefenseRules.judgeParry(press_offset));
    }


    [Fact]
    public void parryKeysComeFromTheBottomRowAndAreNeverShared()
    {
        var rng = new Random(3);

        for (int i = 0; i < 100; i++)
        {
            char first  = DefenseRules.rollParryKey(rng, []);
            char second = DefenseRules.rollParryKey(rng, [first]);

            Assert.Contains(first,  DefenseRules.PARRY_KEYS);
            Assert.Contains(second, DefenseRules.PARRY_KEYS);
            Assert.NotEqual(first, second);
        }
    }


    [Fact]
    public void parryWindowIsMuchShorterThanDodgeWindow()
    {
        Assert.True(DefenseRules.PARRY_WINDOW * 3 <= DefenseRules.DODGE_WINDOW);
    }


    [Fact]
    public void tellStaysInRange()
    {
        var rng = new Random(1);

        for (int i = 0; i < 100; i++)
        {
            double tell = DefenseRules.rollTell(rng);
            Assert.InRange(tell, DefenseRules.MIN_TELL, DefenseRules.MAX_TELL);
        }
    }


    [Fact]
    public async Task hitDealsTheAttackDamage()
    {
        var battle = newBattle(new FixedDefense(DefenseResult.HIT), new FixedBrain(new BossAttack("Flying Fists", 8, false)));

        await battle.runBossTurn();

        Assert.Equal(8, missingHp(battle));
    }


    [Fact]
    public async Task eachTargetIsDamagedAsSoonAsItsDefenseIsDecided()
    {
        var defense = new PendingDefense();
        var battle  = newBattle(defense, new FixedBrain(new BossAttack("Scalding Broth", 5, true)));
        var coder   = battle.state.heroes[0];

        var turn = battle.runBossTurn();
        defense.pending[coder].SetResult(DefenseResult.HIT);

        Assert.Equal(coder.max_hp - 5, coder.hp);   // the designer hasn't answered yet

        defense.pending[battle.state.heroes[1]].SetResult(DefenseResult.DODGE);
        await turn;
    }


    [Fact]
    public async Task dodgeTakesNoDamage()
    {
        var battle = newBattle(new FixedDefense(DefenseResult.DODGE));

        await battle.runBossTurn();

        Assert.Equal(0, missingHp(battle));
    }


    [Fact]
    public async Task parryTakesNoDamageAndFillsTheSpiritPoints()
    {
        var battle   = newBattle(new FixedDefense(DefenseResult.PARRY));
        var coder    = battle.state.heroes[0];
        var designer = battle.state.heroes[1];
        battle.useSupportAbility(coder, new Ability.Support.Hotfix(), designer);   // 3 - 3 = 0
        battle.useSelfAbility(designer, new Ability.Self.CoffeeBreak());          // 0 + 2 = 2
        int sp_before_parry = 0;
        battle.defended += (_, __) => sp_before_parry = battle.state.spirit_points;
        battle.damaged  += (who, _) =>
        {
            if (who == battle.state.boss) Assert.Equal(BattleState.SP_CAP, battle.state.spirit_points);   // full right after the parry, before the regen
        };

        await battle.runBossTurn();

        Assert.Equal(2, sp_before_parry);
        Assert.Equal(0, missingHp(battle));
        Assert.Equal(BattleState.SP_CAP, battle.state.spirit_points);
    }


    [Fact]
    public async Task parryHitsTheBossForTheDamageItWouldHaveDealt()
    {
        var battle = newBattle(new FixedDefense(DefenseResult.PARRY), new FixedBrain(new BossAttack("Flying Fists", 8, false)));
        var boss   = battle.state.boss;

        await battle.runBossTurn();

        Assert.Equal(boss.max_hp - 8, boss.hp);
    }


    [Fact]
    public async Task parryCounterIncludesTheStatDropsOnTheAttack()
    {
        var battle = newBattle(new FixedDefense(DefenseResult.PARRY), new FixedBrain(new BossAttack("Flying Fists", 12, false)));
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.ATTACK_DROP);   // the boss would have hit for less

        await battle.runBossTurn();

        Assert.Equal(boss.max_hp - StatusRules.scale(12, -StatusRules.ATTACK_DROP_PERCENT), boss.hp);
    }


    [Fact]
    public async Task parryCounterCanFinishTheBoss()
    {
        var battle = newBattle(new FixedDefense(DefenseResult.PARRY), new FixedBrain(new BossAttack("Flying Fists", 12, false)));
        var boss   = battle.state.boss;
        var coder  = battle.state.heroes[0];
        battle.dealDamageToBoss(coder, new Ability.Offensive.Firewall(), boss.max_hp, Element.NONE);   // phase 2
        battle.dealDamageToBoss(coder, new Ability.Offensive.Firewall(), boss.hp - 5,  Element.NONE);

        await battle.runBossTurn();

        Assert.Equal(BattleStatus.WON, battle.state.status);
    }


    [Fact]
    public async Task dodgeDoesNotHurtTheBoss()
    {
        var battle = newBattle(new FixedDefense(DefenseResult.DODGE));

        await battle.runBossTurn();

        Assert.Equal(battle.state.boss.max_hp, battle.state.boss.hp);
    }


    [Fact]
    public async Task defendedIsRaisedForTheTarget()
    {
        var battle = newBattle(new FixedDefense(DefenseResult.DODGE));
        var events = new List<(Combatant.Hero hero, DefenseResult result)>();
        battle.defended += (hero, result) => events.Add((hero, result));

        await battle.runBossTurn();

        var single = Assert.Single(events);
        Assert.Equal(DefenseResult.DODGE, single.result);
        Assert.Contains(single.hero, battle.state.heroes);
    }


    [Fact]
    public async Task attackOnBothHeroesAsksBothAtTheSameTime()
    {
        var defense = new PendingDefense();
        var battle  = newBattle(defense, new FixedBrain(new BossAttack("Scalding Broth", 5, true)));

        var turn = battle.runBossTurn();

        Assert.Equal(2, defense.pending.Count);   // both prompts are open before either is answered

        defense.pending[battle.state.heroes[0]].SetResult(DefenseResult.PARRY);
        defense.pending[battle.state.heroes[1]].SetResult(DefenseResult.HIT);
        await turn;

        Assert.Equal(battle.state.heroes[0].max_hp,     battle.state.heroes[0].hp);
        Assert.Equal(battle.state.heroes[1].max_hp - 5, battle.state.heroes[1].hp);
    }


    private sealed class FixedDefense(DefenseResult result) : I_DefenseInput
    {
        public Task<DefenseResult> resolve(BossAttack attack, Combatant.Hero target) => Task.FromResult(result);
    }


    private sealed class PendingDefense : I_DefenseInput
    {
        public readonly Dictionary<Combatant.Hero, TaskCompletionSource<DefenseResult>> pending = new();


        public Task<DefenseResult> resolve(BossAttack attack, Combatant.Hero target)
        {
            var source = new TaskCompletionSource<DefenseResult>();
            pending[target] = source;
            return source.Task;
        }
    }


    private sealed class FixedBrain(BossAttack attack) : I_BossBrain
    {
        public BossAttack pickAttack(BattleState state) => attack;
    }
}
