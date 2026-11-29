using Godot;

namespace ScopeCreep.Game.popup;



/**
 *  A label whose tooltip is a popup card. Set TooltipText too, and a MouseFilter that isn't Ignore,
 *  or Godot never shows the tooltip.
 */
public partial class CardLabel : Label
{
    public PopupContent? card { get; set; }

    public override GodotObject? _MakeCustomTooltip(string for_text) => card is null ? null : PopupCard.build(card);
}
