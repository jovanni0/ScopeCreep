using ScopeCreep.Core.enums;
using ScopeCreep.Core.model;
using ScopeCreep.Core.seams;
using ScopeCreep.Core.status;

namespace ScopeCreep.Core.Tests;



public class StatusTests
{
    /** A roll that always comes out the same, so chance-based effects are predictable. */
    private class FixedRoll(double value) : Random
    {
        public override double NextDouble() => value;
    }


    /** The boss attacks for 0, so only status effects change HP during a boss turn. */
    private class HarmlessBrain : I_BossBrain
    {
        public BossAttack pickAttack(BattleState state) => new BossAttack("Nap", 0, false);
    }


    /** Hits a hero for 0 and counts how many times the boss actually attacked. */
    private class CountingBrain : I_BossBrain
    {
        public int attacks;

        public BossAttack pickAttack(BattleState state)
        {
            attacks++;
            return new BossAttack("Nap", 0, false);
        }
    }


    private class NeverHit : I_HitResolver
    {
        public bool hits(Ability ability, Combatant user, Combatant target) => false;
    }


    private static Battle newBattle(double roll = 0.0)
    {
        var state = new BattleState();
        state.heroes.Add(Combatant.Hero.coder());
        state.heroes.Add(Combatant.Hero.designer());

        return new Battle(state)
        {
            boss_brain = new HarmlessBrain(),
            rng        = new FixedRoll(roll),
        };
    }


    private static void enterPhase2(Battle battle)
    {
        battle.dealDamageToBoss(battle.state.heroes[0], new Ability.Offensive.Firewall(), battle.state.boss.max_hp, Element.NONE);
    }


    [Fact]
    public void firewallBurnsTheBossWhenTheRollLands()
    {
        var battle = newBattle(roll: 0.0);

        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        Assert.True(battle.state.boss.hasStatus(StatusEffect.BURN));
        Assert.Equal(StatusRules.BURN_DURATION, battle.state.boss.statuses[StatusEffect.BURN]);
    }


    [Fact]
    public void firewallDoesNotBurnWhenTheRollFails()
    {
        var battle = newBattle(roll: StatusRules.BURN_CHANCE);

        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        Assert.False(battle.state.boss.hasStatus(StatusEffect.BURN));
    }


    [Fact]
    public void firewallDoesNotBurnWhenItMisses()
    {
        var battle = newBattle(roll: 0.0);
        battle.hit_resolver = new NeverHit();

        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        Assert.False(battle.state.boss.hasStatus(StatusEffect.BURN));
    }


    [Fact]
    public async Task burnDamagesAtRoundEndForItsDurationThenEnds()
    {
        var battle = newBattle();
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.BURN);

        for (int round = 1; round <= StatusRules.BURN_DURATION; round++)
        {
            await battle.runBossTurn();
            Assert.Equal(boss.max_hp - round * StatusRules.BURN_DAMAGE, boss.hp);
        }

        Assert.False(boss.hasStatus(StatusEffect.BURN));

        await battle.runBossTurn();
        Assert.Equal(boss.max_hp - StatusRules.BURN_DURATION * StatusRules.BURN_DAMAGE, boss.hp);
    }


    [Fact]
    public async Task reapplyingBurnRefreshesItInsteadOfStacking()
    {
        var battle = newBattle();
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.BURN);
        await battle.runBossTurn();

        battle.applyStatus(boss, StatusEffect.BURN);
        await battle.runBossTurn();

        Assert.Equal(StatusRules.BURN_DURATION - 1, boss.statuses[StatusEffect.BURN]);
        Assert.Equal(boss.max_hp - 2 * StatusRules.BURN_DAMAGE, boss.hp);
    }


    [Fact]
    public async Task burnDealsDoubleDamageWhenTheBossIsWeakToFire()
    {
        var battle = newBattle();
        var boss   = battle.state.boss;
        enterPhase2(battle);
        battle.applyStatus(boss, StatusEffect.BURN);

        await battle.runBossTurn();

        Assert.Equal(boss.max_hp - 2 * StatusRules.BURN_DAMAGE, boss.hp);
    }


    [Fact]
    public async Task burnCanFinishTheBoss()
    {
        var battle = newBattle();
        var boss   = battle.state.boss;
        enterPhase2(battle);
        battle.dealDamageToBoss(battle.state.heroes[0], new Ability.Offensive.Firewall(), boss.hp - 1, Element.NONE);
        battle.applyStatus(boss, StatusEffect.BURN);

        await battle.runBossTurn();

        Assert.Equal(BattleStatus.WON, battle.state.status);
    }


    [Fact]
    public async Task burnTicksOnHeroesToo()
    {
        var battle = newBattle();
        var coder  = battle.state.heroes[0];
        int? ticked_damage = null;
        battle.status_ticked += (who, effect, damage) =>
        {
            if (who == coder && effect == StatusEffect.BURN) ticked_damage = damage;
        };
        battle.applyStatus(coder, StatusEffect.BURN);

        await battle.runBossTurn();

        Assert.Equal(StatusRules.BURN_DAMAGE, ticked_damage);
        Assert.Equal(coder.max_hp - StatusRules.BURN_DAMAGE, coder.hp);
    }


    [Fact]
    public async Task endingBurnRaisesAnEvent()
    {
        var battle = newBattle();
        var boss   = battle.state.boss;
        int ended  = 0;
        battle.status_ended += (who, effect) =>
        {
            if (who == boss && effect == StatusEffect.BURN) ended++;
        };
        battle.applyStatus(boss, StatusEffect.BURN);

        for (int i = 0; i < StatusRules.BURN_DURATION + 1; i++)
        {
            await battle.runBossTurn();
        }

        Assert.Equal(1, ended);
    }


    [Fact]
    public void freezeFrameFreezesTheBossWhenTheRollLands()
    {
        var battle = newBattle(roll: 0.0);

        battle.useOffensiveAbility(battle.state.heroes[1], new Ability.Offensive.FreezeFrame());

        Assert.True(battle.state.boss.hasStatus(StatusEffect.FREEZE));
    }


    [Fact]
    public void freezeFrameDoesNotFreezeWhenTheRollFailsOrItMisses()
    {
        var failed_roll = newBattle(roll: StatusRules.FREEZE_CHANCE);
        failed_roll.useOffensiveAbility(failed_roll.state.heroes[1], new Ability.Offensive.FreezeFrame());

        var missed = newBattle(roll: 0.0);
        missed.hit_resolver = new NeverHit();
        missed.useOffensiveAbility(missed.state.heroes[1], new Ability.Offensive.FreezeFrame());

        Assert.False(failed_roll.state.boss.hasStatus(StatusEffect.FREEZE));
        Assert.False(missed.state.boss.hasStatus(StatusEffect.FREEZE));
    }


    /** The GDD example: frozen in round 1, skips that attack, still frozen during round 2's hero phase, attacks in round 2. */
    [Fact]
    public async Task frozenBossSkipsOneAttackAndStaysFrozenThroughTheNextHeroPhase()
    {
        var battle = newBattle();
        var brain  = new CountingBrain();
        battle.boss_brain = brain;
        var boss = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.FREEZE);

        await battle.runBossTurn();

        Assert.Equal(0, brain.attacks);
        Assert.Equal(2, battle.state.round);
        Assert.True(boss.hasStatus(StatusEffect.FREEZE));

        await battle.runBossTurn();

        Assert.Equal(1, brain.attacks);
        Assert.False(boss.hasStatus(StatusEffect.FREEZE));
    }


    [Fact]
    public async Task skippingAndThawingRaiseEvents()
    {
        var battle  = newBattle();
        var boss    = battle.state.boss;
        var events  = new List<string>();
        battle.turn_skipped += (who, effect) => events.Add($"skipped {effect}");
        battle.status_ended += (who, effect) => events.Add($"ended {effect}");
        battle.applyStatus(boss, StatusEffect.FREEZE);

        await battle.runBossTurn();
        await battle.runBossTurn();

        Assert.Equal(["skipped FREEZE", "ended FREEZE"], events);
    }


    [Fact]
    public async Task frozenHeroSkipsTheNextRoundThenActs()
    {
        var battle = newBattle();
        var coder  = battle.state.heroes[0];
        var coffee = new Ability.Self.CoffeeBreak();
        battle.applyStatus(coder, StatusEffect.FREEZE);

        await battle.runBossTurn();

        Assert.False(battle.canUse(coder, coffee));
        Assert.False(battle.is_hero_phase_over);   // the Designer still has to act

        await battle.runBossTurn();

        Assert.True(battle.canUse(coder, coffee));
        Assert.False(coder.hasStatus(StatusEffect.FREEZE));
    }


    [Fact]
    public async Task refreezingRefreshesTheFreeze()
    {
        var battle = newBattle();
        var brain  = new CountingBrain();
        battle.boss_brain = brain;
        var boss = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.FREEZE);
        await battle.runBossTurn();

        battle.applyStatus(boss, StatusEffect.FREEZE);
        await battle.runBossTurn();

        Assert.Equal(0, brain.attacks);
        Assert.Equal(StatusRules.FREEZE_TURNS - 1, boss.statuses[StatusEffect.FREEZE]);
    }


    private static int withThermalShock(int damage) => StatusRules.scale(damage, StatusRules.THERMAL_SHOCK_BONUS_PERCENT);


    [Fact]
    public void firewallOnAFrozenBossDealsThermalShockDamage()
    {
        var battle  = newBattle(roll: 1.0);   // no new burns or freezes from the abilities
        var boss    = battle.state.boss;
        int shocked = 0;
        battle.thermal_shocked += who => shocked++;
        battle.applyStatus(boss, StatusEffect.FREEZE);

        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        Assert.Equal(boss.max_hp - withThermalShock(10), boss.hp);
        Assert.Equal(1, shocked);
    }


    [Fact]
    public void thermalShockStacksWithTheFireWeakness()
    {
        var battle = newBattle(roll: 1.0);
        var boss   = battle.state.boss;
        enterPhase2(battle);
        battle.applyStatus(boss, StatusEffect.FREEZE);

        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        Assert.Equal(boss.max_hp - withThermalShock(10 * 2), boss.hp);
    }


    [Fact]
    public void iceDamageOnAFrozenBossIsNotAThermalShock()
    {
        var battle = newBattle(roll: 1.0);
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.FREEZE);

        battle.useOffensiveAbility(battle.state.heroes[1], new Ability.Offensive.FreezeFrame());

        Assert.Equal(boss.max_hp - 10 * 2, boss.hp);   // only the phase 1 ice weakness
    }


    [Fact]
    public void thermalShockFromFirewallThawsTheBossAndLeavesNoBurn()
    {
        var battle = newBattle(roll: 0.0);   // the burn roll would land
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.FREEZE);

        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        Assert.False(boss.hasStatus(StatusEffect.FREEZE));
        Assert.False(boss.hasStatus(StatusEffect.BURN));
    }


    [Fact]
    public async Task thawedByThermalShockTheBossAttacksThisRound()
    {
        var battle = newBattle(roll: 1.0);
        var brain  = new CountingBrain();
        battle.boss_brain = brain;
        battle.applyStatus(battle.state.boss, StatusEffect.FREEZE);
        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        await battle.runBossTurn();

        Assert.Equal(1, brain.attacks);
    }


    [Fact]
    public void thermalShockAlsoPutsOutAnExistingBurn()
    {
        var battle = newBattle(roll: 1.0);
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.BURN);
        battle.applyStatus(boss, StatusEffect.FREEZE);   // burning, then frozen

        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        Assert.Empty(boss.statuses);
    }


    /** Burning, then frozen: the burn's round end damage is the shock, and neither effect is left after it. */
    [Fact]
    public async Task burnOnAFrozenBossShocksOnceThenBothAreGone()
    {
        var battle  = newBattle(roll: 1.0);
        var boss    = battle.state.boss;
        int shocked = 0;
        battle.thermal_shocked += who => shocked++;
        battle.applyStatus(boss, StatusEffect.BURN);
        battle.applyStatus(boss, StatusEffect.FREEZE);

        await battle.runBossTurn();   // skips the attack, then the burn shocks at round end
        int after_shock = boss.hp;
        await battle.runBossTurn();

        Assert.Equal(1, shocked);
        Assert.Equal(boss.max_hp - withThermalShock(StatusRules.BURN_DAMAGE), after_shock);
        Assert.Equal(after_shock, boss.hp);
        Assert.Empty(boss.statuses);
    }


    [Fact]
    public void thermalShockKeepsTheStatDrops()
    {
        var battle = newBattle(roll: 1.0);
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.FREEZE);
        battle.applyStatus(boss, StatusEffect.DEFENSE_DROP);
        battle.applyStatus(boss, StatusEffect.ATTACK_DROP);

        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        Assert.True(boss.hasStatus(StatusEffect.DEFENSE_DROP));
        Assert.True(boss.hasStatus(StatusEffect.ATTACK_DROP));
    }


    /** Attacks a random hero for a fixed amount. */
    private class HittingBrain(int damage) : I_BossBrain
    {
        public BossAttack pickAttack(BattleState state) => new BossAttack("Flying Fists", damage, false);
    }


    private static int missingHp(Battle battle) => battle.state.heroes.Sum(it => it.max_hp - it.hp);


    [Fact]
    public void negativeSpaceDropsTheBossDefenseAndAttack()
    {
        var battle = newBattle();
        var boss   = battle.state.boss;

        battle.useOffensiveAbility(battle.state.heroes[1], new Ability.Offensive.NegativeSpace());

        Assert.Equal(StatusRules.STAT_DROP_DURATION, boss.statuses[StatusEffect.DEFENSE_DROP]);
        Assert.Equal(StatusRules.STAT_DROP_DURATION, boss.statuses[StatusEffect.ATTACK_DROP]);
        Assert.Equal(boss.max_hp, boss.hp);
    }


    [Fact]
    public void negativeSpaceDoesNothingWhenItMisses()
    {
        var battle = newBattle();
        battle.hit_resolver = new NeverHit();

        battle.useOffensiveAbility(battle.state.heroes[1], new Ability.Offensive.NegativeSpace());

        Assert.Empty(battle.state.boss.statuses);
    }


    [Fact]
    public void defenseDropMakesTheBossTakeMoreDamage()
    {
        var battle = newBattle(roll: 1.0);
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.DEFENSE_DROP);

        battle.useOffensiveAbility(battle.state.heroes[0], new Ability.Offensive.Firewall());

        Assert.Equal(boss.max_hp - StatusRules.scale(10, StatusRules.DEFENSE_DROP_PERCENT), boss.hp);
    }


    [Fact]
    public async Task attackDropMakesTheBossDealLessDamage()
    {
        var battle = newBattle();
        battle.boss_brain = new HittingBrain(12);
        battle.applyStatus(battle.state.boss, StatusEffect.ATTACK_DROP);

        await battle.runBossTurn();

        Assert.Equal(StatusRules.scale(12, -StatusRules.ATTACK_DROP_PERCENT), missingHp(battle));
    }


    [Fact]
    public async Task defenseDropOnAHeroMakesBossHitsHurtMore()
    {
        var battle = newBattle();
        battle.boss_brain = new HittingBrain(12);
        foreach (var hero in battle.state.heroes)
        {
            battle.applyStatus(hero, StatusEffect.DEFENSE_DROP);
        }

        await battle.runBossTurn();

        Assert.Equal(StatusRules.scale(12, StatusRules.DEFENSE_DROP_PERCENT), missingHp(battle));
    }


    [Fact]
    public async Task defenseDropAlsoRaisesBurnDamage()
    {
        var battle = newBattle();
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.BURN);
        battle.applyStatus(boss, StatusEffect.DEFENSE_DROP);

        await battle.runBossTurn();

        Assert.Equal(boss.max_hp - StatusRules.scale(StatusRules.BURN_DAMAGE, StatusRules.DEFENSE_DROP_PERCENT), boss.hp);
    }


    [Fact]
    public async Task statDropsLastFourRoundsThenEnd()
    {
        var battle = newBattle();
        var boss   = battle.state.boss;
        battle.applyStatus(boss, StatusEffect.DEFENSE_DROP);

        for (int i = 0; i < StatusRules.STAT_DROP_DURATION - 1; i++)
        {
            await battle.runBossTurn();
        }
        Assert.Equal(1, boss.statuses[StatusEffect.DEFENSE_DROP]);

        await battle.runBossTurn();
        Assert.False(boss.hasStatus(StatusEffect.DEFENSE_DROP));
    }


    [Fact]
    public async Task recastingNegativeSpaceRefreshesTheDrops()
    {
        var battle   = newBattle();
        var boss     = battle.state.boss;
        var designer = battle.state.heroes[1];
        battle.useOffensiveAbility(designer, new Ability.Offensive.NegativeSpace());
        await battle.runBossTurn();

        battle.useOffensiveAbility(designer, new Ability.Offensive.NegativeSpace());

        Assert.Equal(StatusRules.STAT_DROP_DURATION, boss.statuses[StatusEffect.DEFENSE_DROP]);
        Assert.Equal(StatusRules.STAT_DROP_DURATION, boss.statuses[StatusEffect.ATTACK_DROP]);
    }


    [Fact]
    public void gitRevertRemovesEveryDebuffFromTheChosenAllyOnly()
    {
        var battle   = newBattle();
        var coder    = battle.state.heroes[0];
        var designer = battle.state.heroes[1];
        battle.applyStatus(designer, StatusEffect.BURN);
        battle.applyStatus(designer, StatusEffect.DEFENSE_DROP);
        battle.applyStatus(designer, StatusEffect.ATTACK_DROP);
        battle.applyStatus(coder, StatusEffect.BURN);
        IReadOnlyList<StatusEffect>? removed = null;
        battle.cleansed += (who, effects) => removed = effects;

        battle.useSupportAbility(coder, new Ability.Support.GitRevert(), designer);

        Assert.Empty(designer.statuses);
        Assert.True(coder.hasStatus(StatusEffect.BURN));
        Assert.Equal(3, removed!.Count);
    }


    [Fact]
    public void gitRevertOnAnAllyWithoutDebuffsReportsNothingRemoved()
    {
        var battle = newBattle();
        IReadOnlyList<StatusEffect>? removed = null;
        battle.cleansed += (who, effects) => removed = effects;

        battle.useSupportAbility(battle.state.heroes[0], new Ability.Support.GitRevert(), battle.state.heroes[1]);

        Assert.Empty(removed!);
    }


    [Fact]
    public async Task gitRevertThawsAFrozenAllyInTimeToActThisRound()
    {
        var battle   = newBattle();
        var coder    = battle.state.heroes[0];
        var designer = battle.state.heroes[1];
        var coffee   = new Ability.Self.CoffeeBreak();
        battle.applyStatus(designer, StatusEffect.FREEZE);
        await battle.runBossTurn();   // round 2: the designer is frozen out
        Assert.False(battle.canUse(designer, coffee));

        battle.useSupportAbility(coder, new Ability.Support.GitRevert(), designer);

        Assert.True(battle.canUse(designer, coffee));
        Assert.False(battle.is_hero_phase_over);
    }


    [Fact]
    public void gitRevertDoesNotGiveBackATurnTheAllyAlreadyUsed()
    {
        var battle   = newBattle();
        var coder    = battle.state.heroes[0];
        var designer = battle.state.heroes[1];
        battle.useSelfAbility(designer, new Ability.Self.CoffeeBreak());
        battle.applyStatus(designer, StatusEffect.BURN);

        battle.useSupportAbility(coder, new Ability.Support.GitRevert(), designer);

        Assert.True(battle.is_hero_phase_over);
    }
}

