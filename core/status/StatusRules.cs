using System.Diagnostics;
using ScopeCreep.Core.enums;

namespace ScopeCreep.Core.status;



/**
 *  The rules of status effects. All tuning numbers for them live here.
 *  Reapplying an effect refreshes its duration instead of stacking.
 *
 *  Burn counts down at the end of each round. Freeze counts down on the frozen character's own turns:
 *  it skips its next turn, stays frozen until its turn after that, then thaws and acts normally.
 *  (A boss frozen by the heroes skips this round's attack and is still frozen during the next hero phase.)
 */
public static class StatusRules
{
    /** How many round ends a burn deals damage on. */
    public const int BURN_DURATION = 3;

    /** Fire damage a burn deals at the end of each round, before weakness. Placeholder, tune by playing. */
    public const int BURN_DAMAGE = 3;

    /** Chance that Firewall sets the boss on fire when it hits. */
    public const double BURN_CHANCE = 0.2;

    /** Turns a freeze lasts: the turn it skips, then the turn it thaws on. */
    public const int FREEZE_TURNS = 2;

    /** Chance that FreezeFrame freezes the boss when it hits. */
    public const double FREEZE_CHANCE = 0.2;

    /**
     *  Thermal Shock: extra fire damage on a frozen target, in percent (rounded down). It applies on top of
     *  the fire weakness, so Firewall on a frozen phase 2 boss deals 10, x2 for the weakness = 20, +50% = 30.
     */
    public const int THERMAL_SHOCK_BONUS_PERCENT = 50;


    /**
     *  How long the effect lasts once applied: rounds for burn, turns for freeze.
     */
    public static int duration(StatusEffect effect) => effect switch
    {
        StatusEffect.BURN   => BURN_DURATION,
        StatusEffect.FREEZE => FREEZE_TURNS,
        _ => throw new UnreachableException()
    };


    /**
     *  Effects that act and count down at the end of the round. The others count down on their owner's turns.
     */
    public static bool isTickedAtRoundEnd(StatusEffect effect) => effect switch
    {
        StatusEffect.BURN   => true,
        StatusEffect.FREEZE => false,
        _ => throw new UnreachableException()
    };
}
