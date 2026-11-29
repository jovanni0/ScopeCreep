using Godot;

namespace ScopeCreep.Game.popup;



/**
 *  A button whose tooltip is a popup card. Godot only shows a tooltip when TooltipText isn't empty,
 *  so set it too (the name is a good choice; it is what screen readers get).
 */
public partial class CardButton : Button
{
    public PopupContent? card { get; set; }

    public override GodotObject? _MakeCustomTooltip(string for_text) => card is null ? null : PopupCard.build(card);
}
