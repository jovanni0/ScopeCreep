using System.Diagnostics;
using ScopeCreep.Core.enums;
using ScopeCreep.Core.status;

namespace ScopeCreep.Game.popup;



/**
 *  The popup for each status effect, shown when hovering its badge under an HP bar.
 */
public static class StatusInfo
{
    public static PopupContent content(StatusEffect effect, int left) => effect switch
    {
        StatusEffect.BURN =>
            new($"Burn · {roundsLeft(left)}", [$"{StatusRules.BURN_DAMAGE} fire damage at the end of each round"]),
        StatusEffect.FREEZE =>
            new($"Freeze · {(left >= StatusRules.FREEZE_TURNS ? "skips next turn" : "thaws next turn")}",
                [$"Fire deals +{StatusRules.THERMAL_SHOCK_BONUS_PERCENT}% and thaws it (Thermal Shock)"]),
        StatusEffect.DEFENSE_DROP =>
            new($"Defense Drop · {roundsLeft(left)}", [$"Takes {StatusRules.DEFENSE_DROP_PERCENT}% more damage"]),
        StatusEffect.ATTACK_DROP =>
            new($"Attack Drop · {roundsLeft(left)}", [$"Deals {StatusRules.ATTACK_DROP_PERCENT}% less damage"]),
        _ => throw new UnreachableException()
    };


    private static string roundsLeft(int left) => $"{left} round{(left == 1 ? "" : "s")}";
}
