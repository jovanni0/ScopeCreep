using System;
using System.Diagnostics;
using ScopeCreep.Core.model;
using ScopeCreep.Core.status;

namespace ScopeCreep.Game.popup;



/**
 *  The popup for each hero ability: name and cost, then 2-3 short lines. Numbers come from the rules,
 *  so the popups stay right when the numbers are tuned.
 */
public static class AbilityInfo
{
    public static PopupContent content(Ability ability) => new(title(ability), ability switch
    {
        Ability.Offensive.Firewall =>
        [
            $"{Ability.Offensive.Firewall.DAMAGE} fire damage",
            $"{percent(StatusRules.BURN_CHANCE)}% chance to burn",
            "Thermal Shock on frozen targets",
        ],
        Ability.Offensive.FreezeFrame =>
        [
            $"{Ability.Offensive.FreezeFrame.DAMAGE} ice damage",
            $"{percent(StatusRules.FREEZE_CHANCE)}% chance to freeze (boss skips a turn)",
        ],
        Ability.Offensive.PixelPerfect =>
        [
            $"{Ability.Offensive.PixelPerfect.DAMAGE} damage, no element",
        ],
        Ability.Offensive.NegativeSpace =>
        [
            $"Boss takes {StatusRules.DEFENSE_DROP_PERCENT}% more damage",
            $"Boss deals {StatusRules.ATTACK_DROP_PERCENT}% less damage",
            $"Lasts {StatusRules.STAT_DROP_DURATION} rounds",
        ],
        Ability.Support.Hotfix =>
        [
            $"Heals an ally for {Ability.Support.Hotfix.HEAL} HP",
        ],
        Ability.Support.GitRevert =>
        [
            "Removes all of an ally's debuffs",
            "A frozen ally thaws and can act this round",
        ],
        Ability.Self.CoffeeBreak =>
        [
            $"Skip the turn, gain +{Ability.Self.CoffeeBreak.SP_GAIN} SP",
        ],
        _ => throw new UnreachableException()
    });


    private static string title(Ability ability) =>
        ability.cost == 0 ? $"{ability.name} · free" : $"{ability.name} · {ability.cost} SP";


    private static int percent(double chance) => (int)Math.Round(chance * 100);
}
