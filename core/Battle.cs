using System.Diagnostics;
using ScopeCreep.Core.boss;
using ScopeCreep.Core.defense;
using ScopeCreep.Core.enums;
using ScopeCreep.Core.model;
using ScopeCreep.Core.seams;
using ScopeCreep.Core.status;

namespace ScopeCreep.Core;



public class Battle
{
    public BattleState state { get; }
    
    public I_HitResolver  hit_resolver  = new AlwaysHit();
    public I_BossBrain    boss_brain    = new StubBrain();
    public I_DefenseInput defense_input = new NoDefense();
    public Random         rng           = Random.Shared;

    public event Action<Combatant, int>?                damaged;
    public event Action<Combatant>?                     missed;
    public event Action<BossPhase>?                     phase_changed;
    public event Action?                                state_changed;
    public event Action<Combatant.Hero, DefenseResult>? defended;
    public event Action<Combatant, StatusEffect>?       status_applied;
    public event Action<Combatant, StatusEffect, int>?  status_ticked;   // the damage the effect dealt at round end
    public event Action<Combatant, StatusEffect>?       status_ended;
    public event Action<Combatant, StatusEffect>?       turn_skipped;   // the effect that made the combatant lose its turn
    public event Action<BossAttack>?                    boss_attacking;   // the attack the boss picked, before anyone defends
    public event Action<Combatant, IReadOnlyList<StatusEffect>>? cleansed;   // the effects removed; empty if there were none
    public event Action<Combatant>?                     thermal_shocked;   // raised right before the boosted damage lands; the freeze and burn are already gone
    public event Action?                                parry_chained;   // raised right before the chain counter lands with the parry that completed it

    public bool is_hero_phase_over => state.heroes.All(it => it.has_acted || it.is_down);

    private readonly HashSet<Combatant.Hero> frozen_out = [];   // heroes losing this round to a freeze, not to having acted
    

    public Battle(BattleState state)
    {
        this.state = state;
    }

    
    /**
     *  Check if the hero can use the ability.
     */
    public bool canUse(Combatant.Hero hero, Ability ability)
    {
        if (hero.has_acted || hero.is_down) return false;

        if (state.status != BattleStatus.IN_PROGRESS) return false;
        
        return state.spirit_points >= ability.cost;
    }
    
    
    public void useOffensiveAbility(Combatant.Hero user, Ability.Offensive ability)
    {
        pay(user, ability);
        ability.execute(this, user, state.boss);
        finishAction(user);
    }


    public void useSupportAbility(Combatant.Hero user, Ability.Support ability, Combatant.Hero receiver)
    {
        pay(user, ability);
        ability.execute(this, receiver);
        finishAction(user);
    }


    public void useSelfAbility(Combatant.Hero user, Ability.Self ability)
    {
        pay(user, ability);
        ability.execute(this, user);
        finishAction(user);
    }


    public async Task runBossTurn()
    {
        if (state.status != BattleStatus.IN_PROGRESS) return;

        tickFreeze(state.boss);
        if (state.boss.hasStatus(StatusEffect.FREEZE))
        {
            endRound();   // frozen: no attack, but the round still ends (burns tick, SP regenerates)
            return;
        }
            
        var attack = boss_brain.pickAttack(state);
        boss_attacking?.Invoke(attack);
        var targets = attack.hits_all
            ? state.heroes.Where(it => !it.is_down).ToList()
            : new List<Combatant.Hero> { pickRandomHero() };

        if (attack.sweeps > 0)
        {
            await sweep(attack, targets);
        }
        else
        {
            // every target defends at the same time (an attack on both heroes needs both keys timed),
            // and each result lands as soon as that target's defense is decided
            await Task.WhenAll(targets.Select(async it => applyDefenseResult(it, attack, await defense_input.resolve(attack, it))));
        }

        endRound();
    }


    /**
     *  A sweeping attack hits the targets one at a time, going back and forth across them.
     *  Every PARRY_CHAIN parries in a row (across both heroes) add the chain damage to the parry that completes it.
     */
    private async Task sweep(BossAttack attack, List<Combatant.Hero> targets)
    {
        int chain = 0;

        for (int i = 0; i < attack.sweeps; i++)
        {
            foreach (var target in i % 2 == 0 ? targets : Enumerable.Reverse(targets))
            {
                if (target.is_down || state.status != BattleStatus.IN_PROGRESS) continue;

                var result = await defense_input.resolve(attack, target);

                chain = result == DefenseResult.PARRY ? chain + 1 : 0;
                int bonus = 0;
                if (chain == BossAttacks.PARRY_CHAIN)
                {
                    chain = 0;
                    bonus = BossAttacks.PARRY_CHAIN_DAMAGE;
                    parry_chained?.Invoke();
                }

                applyDefenseResult(target, attack, result, bonus);
            }
        }
    }


    /**
     *  Hit: the hero takes the attack. Dodge: nothing happens. Parry: full SP and the boss takes the attack's damage,
     *  plus the bonus (a parry chain's), as one counter.
     */
    private void applyDefenseResult(Combatant.Hero target, BossAttack attack, DefenseResult result, int bonus = 0)
    {
        defended?.Invoke(target, result);

        switch (result)
        {
            case DefenseResult.HIT:
                dealDamageToHero(target, attack.damage);

                if (attack.debuff is { } debuff)
                {
                    tryApplyStatus(target, debuff, attack.debuff_chance);
                }
                break;
            case DefenseResult.DODGE:
                break;
            case DefenseResult.PARRY:
                gainSpiritPoints(BattleState.SP_CAP);   // a parry fills the whole pool
                counterBoss(statModifiedDamage(state.boss, target, attack.damage) + bonus);
                break;
            default:
                throw new UnreachableException();
        }
    }


    /**
     *  A parry turns the attack back on the boss: it takes exactly the damage the hero would have taken
     *  (after attack and defense drops), with no weakness or other bonus on top.
     */
    private void counterBoss(int damage)
    {
        var boss = state.boss;

        boss.takeDamage(damage);
        damaged?.Invoke(boss, damage);

        if (boss.is_down)
        {
            onBossDown(boss);
        }
    }


    private void dealDamageToHero(Combatant.Hero target, int damage)
    {
        damage = statModifiedDamage(state.boss, target, damage);

        target.takeDamage(damage);
        damaged?.Invoke(target, damage);
    }


    /**
     *  Returns false when the attack missed.
     */
    public bool dealDamageToBoss(Combatant.Hero attacker, Ability.Offensive ability, int damage, Element damage_type)
    {
        var boss = state.boss;

        if (!tryHit(attacker, ability)) return false;

        damage = elementalDamage(boss, damage, damage_type);
        damage = statModifiedDamage(attacker, boss, damage);

        boss.takeDamage(damage);
        damaged?.Invoke(boss, damage);

        if (boss.is_down)
        {
            onBossDown(boss);
        }

        return true;
    }


    /**
     *  Roll whether the ability lands on the boss. Returns false, and reports the miss, when it doesn't.
     */
    public bool tryHit(Combatant.Hero attacker, Ability.Offensive ability)
    {
        if (hit_resolver.hits(ability, attacker, state.boss)) return true;

        missed?.Invoke(state.boss);
        return false;
    }


    /**
     *  Roll the chance, and apply the effect if it lands.
     */
    public void tryApplyStatus(Combatant target, StatusEffect effect, double chance)
    {
        if (rng.NextDouble() < chance)
        {
            applyStatus(target, effect);
        }
    }


    /**
     *  Remove every status effect from the target (they are all debuffs). A hero who was losing this round to
     *  a freeze gets the round back.
     */
    public void cleanse(Combatant target)
    {
        var removed = target.statuses.Keys.ToList();

        foreach (var effect in removed)
        {
            target.removeStatus(effect);
        }

        if (target is Combatant.Hero hero && frozen_out.Remove(hero))
        {
            hero.has_acted = false;
        }

        cleansed?.Invoke(target, removed);
    }


    /**
     *  Put the effect on the target, or refresh its duration if it already has it.
     */
    public void applyStatus(Combatant target, StatusEffect effect)
    {
        if (target.is_down) return;

        target.applyStatus(effect, StatusRules.duration(effect));
        status_applied?.Invoke(target, effect);
    }
    
    
    public void heal(Combatant receiver, int amount)
    {
        receiver.heal(amount);
        state_changed?.Invoke();
    }


    public void gainSpiritPoints(int amount)
    {
        state.spirit_points = Math.Min(BattleState.SP_CAP, state.spirit_points + amount);
    }


    /**
     *  Pay for the usage of the hero's ability. 
     */
    private void pay(Combatant.Hero user, Ability ability)
    {
        if (!canUse(user, ability))
        {
            throw new InvalidOperationException($"{user.name} can't use {ability.name}");
        }

        state.spirit_points -= ability.cost;
    }


    /**
     *  Mark the hero as having acted and trigger state change.
     */
    private void finishAction(Combatant.Hero user)
    {
        user.has_acted = true;
        state_changed?.Invoke();
    }


    /**
     *  Decide if the boss switches phases or remains down.
     */
    private void onBossDown(Combatant.Boss boss)
    {
        if (boss.can_advance_phase)
        {
            boss.advancePhase();
            phase_changed?.Invoke(boss.phase);
        }
        else
        {
            state.status = BattleStatus.WON;
        }
    }


    private void endRound()
    {
        // the boss attack resolves first, so a wipe loses even if a burn would have finished the boss
        checkHeroesLost();
        tickStatuses();
        checkHeroesLost();

        foreach (Combatant.Hero hero in state.heroes)
        {
            hero.has_acted = false;
        }

        startHeroTurns();

        state.round++;
        gainSpiritPoints(BattleState.SP_REGEN);
        state_changed?.Invoke();
    }


    private void checkHeroesLost()
    {
        if (state.status != BattleStatus.IN_PROGRESS) return;

        if (state.heroes.All(it => it.is_down))
        {
            state.status = BattleStatus.LOST;
        }
    }


    /**
     *  A frozen hero starts the new round having already acted, so it skips it.
     */
    private void startHeroTurns()
    {
        frozen_out.Clear();
        if (state.status != BattleStatus.IN_PROGRESS) return;

        foreach (var hero in state.heroes.Where(it => !it.is_down))
        {
            tickFreeze(hero);

            if (hero.hasStatus(StatusEffect.FREEZE))
            {
                hero.has_acted = true;
                frozen_out.Add(hero);
            }
        }
    }


    /**
     *  Called when the combatant's turn comes. If it's still frozen after this, it skips the turn;
     *  if the freeze ran out, it thawed and acts.
     */
    private void tickFreeze(Combatant who)
    {
        if (!who.hasStatus(StatusEffect.FREEZE)) return;

        if (who.tickStatus(StatusEffect.FREEZE))
        {
            status_ended?.Invoke(who, StatusEffect.FREEZE);
        }
        else
        {
            turn_skipped?.Invoke(who, StatusEffect.FREEZE);
        }
    }


    /**
     *  Every round end effect acts once, then loses a round.
     */
    private void tickStatuses()
    {
        var combatants = state.heroes.Cast<Combatant>().Append(state.boss);

        foreach (var combatant in combatants)
        {
            foreach (var effect in combatant.statuses.Keys.Where(StatusRules.isTickedAtRoundEnd).ToList())
            {
                if (state.status != BattleStatus.IN_PROGRESS) return;
                if (combatant.is_down) break;

                applyStatusTick(combatant, effect);

                if (!combatant.hasStatus(effect)) continue;   // a Thermal Shock just put the burn out

                if (combatant.tickStatus(effect))
                {
                    status_ended?.Invoke(combatant, effect);
                }
            }
        }
    }


    private void applyStatusTick(Combatant target, StatusEffect effect)
    {
        switch (effect)
        {
            case StatusEffect.BURN:
                dealBurnDamage(target);
                break;
            case StatusEffect.DEFENSE_DROP:
            case StatusEffect.ATTACK_DROP:
                break;   // they only change damage while they last
            default:
                throw new UnreachableException();
        }
    }


    /**
     *  Burn is fire damage: the boss takes double while weak to fire, and a frozen target takes Thermal Shock.
     */
    private void dealBurnDamage(Combatant target)
    {
        int damage = elementalDamage(target, StatusRules.BURN_DAMAGE, Element.FIRE);
        damage = statModifiedDamage(null, target, damage);   // a burn has no attacker, so only defense drop counts

        target.takeDamage(damage);
        status_ticked?.Invoke(target, StatusEffect.BURN, damage);

        if (target is Combatant.Boss { is_down: true } boss)
        {
            onBossDown(boss);
        }
    }


    /**
     *  Fire damage on a frozen target: the freeze makes it weak to fire.
     */
    public static bool isThermalShock(Combatant target, Element element) =>
        element == Element.FIRE && target.hasStatus(StatusEffect.FREEZE);


    /**
     *  Apply the boss's elemental weakness, then Thermal Shock on top of it.
     *  The shock spends the fire and the ice: the target is no longer frozen or burning afterwards.
     */
    private int elementalDamage(Combatant target, int damage, Element element)
    {
        if (target is Combatant.Boss boss && element == boss.weakness)
        {
            damage *= 2;
        }

        if (isThermalShock(target, element))
        {
            damage = StatusRules.scale(damage, StatusRules.THERMAL_SHOCK_BONUS_PERCENT);
            target.removeStatus(StatusEffect.FREEZE);
            target.removeStatus(StatusEffect.BURN);
            thermal_shocked?.Invoke(target);
        }

        return damage;
    }


    /**
     *  An attack drop on the attacker lowers the damage, a defense drop on the target raises it.
     */
    private static int statModifiedDamage(Combatant? attacker, Combatant target, int damage)
    {
        if (attacker is not null && attacker.hasStatus(StatusEffect.ATTACK_DROP))
        {
            damage = StatusRules.scale(damage, -StatusRules.ATTACK_DROP_PERCENT);
        }

        if (target.hasStatus(StatusEffect.DEFENSE_DROP))
        {
            damage = StatusRules.scale(damage, StatusRules.DEFENSE_DROP_PERCENT);
        }

        return damage;
    }


    private Combatant.Hero pickRandomHero()
    {
        return state.heroes
            .Where(it => !it.is_down)
            .OrderBy(_ => rng.Next())
            .First();
    }
}