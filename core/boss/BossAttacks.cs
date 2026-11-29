using System.Diagnostics;
using ScopeCreep.Core.enums;
using ScopeCreep.Core.seams;

namespace ScopeCreep.Core.boss;



/**
 *  Every attack the Ramen Bowl knows, and which ones it can use in each phase. All tuning numbers for them live here.
 */
public static class BossAttacks
{
    /** Damage to one hero. */
    public static readonly BossAttack flying_fists = new("Flying Fists", 12, hits_all: false);

    /**
     *  Meatballs on forks rain down on one hero. A hit has a chance to drop the hero's defense (GDD: ~40%).
     *  A little weaker than Flying Fists, to pay for the debuff.
     */
    public static readonly BossAttack meateor_shower = new(
        "MEATeor Shower", 9, hits_all: false, debuff: StatusEffect.DEFENSE_DROP, debuff_chance: 0.4);


    /**
     *  The attacks the boss picks from in each phase.
     *  Phase 2's Scalding Broth and MEATeor Hammer aren't in yet, so Flying Fists stands in for them.
     */
    public static IReadOnlyList<BossAttack> forPhase(BossPhase phase) => phase switch
    {
        BossPhase.PHASE_1 => [flying_fists, meateor_shower],
        BossPhase.PHASE_2 => [flying_fists],
        _ => throw new UnreachableException()
    };
}
