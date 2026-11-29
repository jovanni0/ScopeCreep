using System.Collections.Generic;
using System.Linq;
using Godot;
using ScopeCreep.Core.enums;
using ScopeCreep.Core.model;
using ScopeCreep.Game.popup;

namespace ScopeCreep.Game.status;



/**
 *  A row of small pills, one per active status effect ("BURN 3", "FROZEN"), with a tooltip explaining it.
 *  A pill pops when it appears or when its duration is refreshed, so the player sees the effect land.
 */
public partial class StatusBadges : HBoxContainer
{
    private readonly Dictionary<StatusEffect, CardLabel> badges       = new();
    private readonly Dictionary<StatusEffect, int>   shown_rounds = new();


    public StatusBadges()
    {
        CustomMinimumSize = new Vector2(0, 24);   // keeps the layout from jumping when the first badge appears
        MouseFilter       = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);
    }


    public void refresh(Combatant combatant)
    {
        var active = combatant.is_down
            ? new Dictionary<StatusEffect, int>()
            : combatant.statuses.ToDictionary(it => it.Key, it => it.Value);

        foreach (var effect in badges.Keys.Where(it => !active.ContainsKey(it)).ToList())
        {
            badges[effect].QueueFree();
            badges.Remove(effect);
            shown_rounds.Remove(effect);
        }

        foreach (var (effect, rounds) in active)
        {
            if (!badges.TryGetValue(effect, out var badge))
            {
                badge = makeBadge(effect);
                AddChild(badge);
                badges[effect] = badge;
                pop(badge);
            }
            else if (rounds > shown_rounds[effect])
            {
                pop(badge);   // reapplied: the duration was refreshed
            }

            badge.Text           = StatusLook.badgeText(effect, rounds);
            badge.TooltipText    = badge.Text;
            badge.card           = StatusInfo.content(effect, rounds);
            shown_rounds[effect] = rounds;
        }
    }


    private static void pop(Label badge)
    {
        badge.Scale = Vector2.One * 1.5f;
        badge.CreateTween()
             .TweenProperty(badge, "scale", Vector2.One, 0.25)
             .SetTrans(Tween.TransitionType.Back)
             .SetEase(Tween.EaseType.Out);
    }


    private static CardLabel makeBadge(StatusEffect effect)
    {
        var color = StatusLook.color(effect);

        var style = new StyleBoxFlat
        {
            BgColor     = color.Darkened(0.75f),
            BorderColor = color,
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(4);
        style.ContentMarginLeft   = 7;
        style.ContentMarginRight  = 7;
        style.ContentMarginTop    = 1;
        style.ContentMarginBottom = 1;

        var badge = new CardLabel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment   = VerticalAlignment.Center,
            MouseFilter         = MouseFilterEnum.Pass,   // for the tooltip
        };
        badge.AddThemeStyleboxOverride("normal", style);
        badge.AddThemeFontSizeOverride("font_size", 14);
        badge.AddThemeColorOverride("font_color", StatusLook.textColor(effect));
        badge.Resized += () => badge.PivotOffset = badge.Size / 2;

        return badge;
    }
}
