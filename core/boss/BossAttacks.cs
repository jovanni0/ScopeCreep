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

    /** Broth splashes over both heroes and always burns the ones it hits. Low damage, since it hits twice. */
    public static readonly BossAttack scalding_broth = new(
        "Scalding Broth", 7, hits_all: true, debuff: StatusEffect.BURN, debuff_chance: 1.0);


    /**
     *  The attacks the boss picks from in each phase.
     *  MEATeor Hammer isn't in yet, so Flying Fists stands in for it in phase 2.
     */
    public static IReadOnlyList<BossAttack> forPhase(BossPhase phase) => phase switch
    {
        BossPhase.PHASE_1 => [flying_fists, meateor_shower],
        BossPhase.PHASE_2 => [flying_fists, scalding_broth],
        _ => throw new UnreachableException()
    };
}
