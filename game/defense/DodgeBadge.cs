using System.Collections.Generic;
using Godot;
using ScopeCreep.Core.defense;

namespace ScopeCreep.Game.defense;



/**
 *  The dodge key above a hero ("DODGE" over a key cap with F or J). Every hero's badge has the same size.
 *
 *  When the hero is targeted, the cap's red outline is the dodge timer:
 *    - while the boss winds up, the whole outline pulses: "this hero is the target";
 *    - from the throw, the outline drains clockwise, always at the same speed;
 *    - when it has run out, the dodge window is open: the cap turns green until the window closes.
 *  Red means "not yet", green means "dodge now".
 */
public partial class DodgeBadge : Control
{
    private const float CAP_SIZE     = 46f;
    private const float LABEL_HEIGHT = 18f;
    private const float CORNER       = 8f;
    private const float STROKE       = 4f;

    private static readonly Color cap_color   = new(0.1f, 0.1f, 0.12f, 0.9f);
    private static readonly Color idle_color  = new(1, 1, 1, 0.45f);
    private static readonly Color timer_color = new("#ff4d4d");   // red: the dodge isn't open yet
    private static readonly Color open_color  = new("#3ddc5a");   // green: dodge now

    public string key { get; init; } = "";

    private bool  is_targeted;
    private ulong throw_usec;    // 0 during the wind-up
    private ulong impact_usec;


    public DodgeBadge()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size        = new Vector2(CAP_SIZE + 16, CAP_SIZE + LABEL_HEIGHT);
    }


    /** Called every frame. Not targeted (or already answered) shows the idle badge. */
    public void track(bool is_targeted, ulong throw_usec, ulong impact_usec)
    {
        this.is_targeted = is_targeted;
        this.throw_usec  = throw_usec;
        this.impact_usec = impact_usec;
        QueueRedraw();
    }


    public override void _Draw()
    {
        var cap = new Rect2((Size.X - CAP_SIZE) / 2, LABEL_HEIGHT, CAP_SIZE, CAP_SIZE);

        if (!is_targeted)
        {
            drawCap(cap, cap_color, idle_color, Colors.White with { A = 0.6f });
            drawOutline(cap, idle_color, 1);
            return;
        }

        ulong now = Time.GetTicksUsec();

        if (throw_usec == 0)
        {
            float breath = 0.6f + 0.4f * Mathf.Sin(now / 1_000_000f * 9);
            drawCap(cap, cap_color, timer_color, Colors.White);
            drawOutline(cap, timer_color with { A = breath }, 1);
            return;
        }

        double offset  = ((long)now - (long)impact_usec) / 1_000_000.0;
        bool   is_open = System.Math.Abs(offset) <= DefenseRules.DODGE_WINDOW;

        if (is_open)
        {
            drawCap(cap, open_color, open_color, Colors.Black);
            drawOutline(cap, open_color.Lightened(0.3f), 1);
            return;
        }

        // draining from the throw until the window opens
        long  opens = (long)impact_usec - (long)(DefenseRules.DODGE_WINDOW * 1_000_000);
        float left  = Mathf.Clamp((float)(opens - (long)now) / (opens - (long)throw_usec), 0, 1);

        drawCap(cap, cap_color, timer_color, Colors.White);
        drawOutline(cap, idle_color with { A = 0.2f }, 1);   // the track the timer drains along
        drawOutline(cap, timer_color, left);
    }


    private void drawCap(Rect2 cap, Color fill, Color label_color, Color key_color)
    {
        var style = new StyleBoxFlat { BgColor = fill };
        style.SetCornerRadiusAll((int)CORNER);
        DrawStyleBox(style, cap);

        var font = ThemeDB.FallbackFont;
        DrawString(font, new Vector2(0, LABEL_HEIGHT - 4), "DODGE", HorizontalAlignment.Center, Size.X, 13, label_color);
        DrawString(font, new Vector2(0, cap.Position.Y + CAP_SIZE / 2 + 9), key, HorizontalAlignment.Center, Size.X, 24, key_color);
    }


    /**
     *  The rounded outline of the cap, drawn clockwise from the top center for the given fraction of its length.
     */
    private void drawOutline(Rect2 cap, Color color, float fraction)
    {
        if (fraction <= 0) return;

        var path = outline(cap.Grow(-STROKE / 2));
        var cut  = new List<Vector2> { path[0] };

        float total = 0;
        for (int i = 1; i < path.Count; i++) total += path[i].DistanceTo(path[i - 1]);

        float budget = total * fraction;
        for (int i = 1; i < path.Count && budget > 0; i++)
        {
            float step = path[i].DistanceTo(path[i - 1]);
            cut.Add(step <= budget ? path[i] : path[i - 1].Lerp(path[i], budget / step));
            budget -= step;
        }

        DrawPolyline(cut.ToArray(), color, STROKE, true);
    }


    /** Points around a rounded rectangle, clockwise, starting and ending at the top center. */
    private static List<Vector2> outline(Rect2 rect)
    {
        const int arc_steps = 8;
        float r = CORNER;
        var   points = new List<Vector2> { new(rect.Position.X + rect.Size.X / 2, rect.Position.Y) };

        (Vector2 center, float from)[] corners =
        [
            (new Vector2(rect.End.X - r,      rect.Position.Y + r), -Mathf.Pi / 2),   // top right
            (new Vector2(rect.End.X - r,      rect.End.Y - r),       0),               // bottom right
            (new Vector2(rect.Position.X + r, rect.End.Y - r),       Mathf.Pi / 2),    // bottom left
            (new Vector2(rect.Position.X + r, rect.Position.Y + r),  Mathf.Pi),        // top left
        ];

        foreach (var (center, from) in corners)
        {
            for (int i = 0; i <= arc_steps; i++)
            {
                float angle = from + Mathf.Pi / 2 * i / arc_steps;
                points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
            }
        }

        points.Add(points[0]);
        return points;
    }
}
