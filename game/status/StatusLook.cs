using System.Diagnostics;
using Godot;
using ScopeCreep.Core.enums;
using ScopeCreep.Core.status;

namespace ScopeCreep.Game.status;



/**
 *  How each status effect is named and colored on screen. One place to restyle them when the art lands.
 */
public static class StatusLook
{
    public static readonly Color burn_color      = new("#ff7a1a");
    public static readonly Color burn_text_color = new("#ffb36b");
    public static readonly Color ice_color       = new("#7fd8ff");
    public static readonly Color ice_text_color  = new("#d2f4ff");
    public static readonly Color defense_color      = new("#c39bff");
    public static readonly Color defense_text_color = new("#e6d6ff");
    public static readonly Color attack_color       = new("#ff7a9e");
    public static readonly Color attack_text_color  = new("#ffd2de");
    public static readonly Color faded_color     = new("#9a9aa6");
    public static readonly Color thermal_color   = new("#ffe2c4");   // white-hot, where fire meets ice


    public static Color color(StatusEffect effect) => effect switch
    {
        StatusEffect.BURN         => burn_color,
        StatusEffect.FREEZE       => ice_color,
        StatusEffect.DEFENSE_DROP => defense_color,
        StatusEffect.ATTACK_DROP  => attack_color,
        _ => throw new UnreachableException()
    };


    public static Color textColor(StatusEffect effect) => effect switch
    {
        StatusEffect.BURN         => burn_text_color,
        StatusEffect.FREEZE       => ice_text_color,
        StatusEffect.DEFENSE_DROP => defense_text_color,
        StatusEffect.ATTACK_DROP  => attack_text_color,
        _ => throw new UnreachableException()
    };


    /** The pill under the HP bar. Burn shows the rounds it has left; freeze is about turns, so it shows none. */
    public static string badgeText(StatusEffect effect, int left) => effect switch
    {
        StatusEffect.BURN         => $"BURN {left}",
        StatusEffect.FREEZE       => "FROZEN",
        StatusEffect.DEFENSE_DROP => $"DEF DOWN {left}",
        StatusEffect.ATTACK_DROP  => $"ATK DOWN {left}",
        _ => throw new UnreachableException()
    };


    /** Pops over the sprite when the effect lands. */
    public static string appliedText(StatusEffect effect) => effect switch
    {
        StatusEffect.BURN         => "BURN!",
        StatusEffect.FREEZE       => "FROZEN!",
        StatusEffect.DEFENSE_DROP => "DEF DOWN",
        StatusEffect.ATTACK_DROP  => "ATK DOWN",
        _ => throw new UnreachableException()
    };


    /** Pops over the sprite when the effect wears off. */
    public static string endedText(StatusEffect effect) => effect switch
    {
        StatusEffect.BURN         => "burn faded",
        StatusEffect.FREEZE       => "thawed",
        StatusEffect.DEFENSE_DROP => "defense restored",
        StatusEffect.ATTACK_DROP  => "attack restored",
        _ => throw new UnreachableException()
    };


    public static string appliedLog(string name, StatusEffect effect) => effect switch
    {
        StatusEffect.BURN         => $"{name} is burning!",
        StatusEffect.FREEZE       => $"{name} is frozen solid!",
        StatusEffect.DEFENSE_DROP => $"{name}'s defense drops!",
        StatusEffect.ATTACK_DROP  => $"{name}'s attack drops!",
        _ => throw new UnreachableException()
    };


    public static string endedLog(string name, StatusEffect effect) => effect switch
    {
        StatusEffect.BURN         => $"{name} is no longer burning",
        StatusEffect.FREEZE       => $"{name} thaws out",
        StatusEffect.DEFENSE_DROP => $"{name}'s defense is back to normal",
        StatusEffect.ATTACK_DROP  => $"{name}'s attack is back to normal",
        _ => throw new UnreachableException()
    };


    private static string roundsLeft(int left) => $"{left} round{(left == 1 ? "" : "s")} left.";


    /** Tooltip text: what the effect does, then how long it has left. */
    public static string describe(StatusEffect effect, int left) => effect switch
    {
        StatusEffect.BURN =>
            $"Takes {StatusRules.BURN_DAMAGE} fire damage at the end of each round (double if weak to fire).\n" +
            roundsLeft(left),
        StatusEffect.FREEZE =>
            (left >= StatusRules.FREEZE_TURNS
                ? "Frozen solid: skips its next turn."
                : "Already skipped a turn. Thaws when its next turn comes.") +
            $"\nFire deals +{StatusRules.THERMAL_SHOCK_BONUS_PERCENT}% damage (Thermal Shock), which thaws it and puts out any burn.",
        StatusEffect.DEFENSE_DROP =>
            $"Takes {StatusRules.DEFENSE_DROP_PERCENT}% more damage.\n{roundsLeft(left)}",
        StatusEffect.ATTACK_DROP =>
            $"Deals {StatusRules.ATTACK_DROP_PERCENT}% less damage.\n{roundsLeft(left)}",
        _ => throw new UnreachableException()
    };
}
