using Godot;

namespace ScopeCreep.Game.popup;



/**
 *  Builds the panel for a PopupContent: dark, rounded, thin grey border, bold title, one label per line.
 */
public static class PopupCard
{
    private const float WIDTH = 260f;   // fixed, so long lines wrap instead of stretching the popup


    public static Control build(PopupContent content)
    {
        var style = new StyleBoxFlat { BgColor = new Color("#15151d"), BorderColor = new Color("#5a5a66") };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(6);
        style.SetContentMarginAll(10);

        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", style);

        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 4);
        panel.AddChild(column);

        var title = text(content.title, 17);
        title.AddThemeFontOverride("font", new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.8f });
        column.AddChild(title);

        foreach (string line in content.lines)
        {
            column.AddChild(text(line, 14));
        }

        return panel;
    }


    private static Label text(string value, int font_size)
    {
        var label = new Label
        {
            Text              = value,
            AutowrapMode      = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(WIDTH, 0),
        };
        label.AddThemeFontSizeOverride("font_size", font_size);

        return label;
    }
}
