using Godot;
using ScopeCreep.Core.defense;

namespace ScopeCreep.Game.defense;



/**
 *  The parry quick time event, drawn on the spot where the attack will land:
 *
 *    - while the boss winds up, the key cap waits inside a big ring that pulses: "get ready, this is your key";
 *    - the moment the boss throws, the ring starts closing, always at the same speed (the flight time never
 *      changes), so the player can learn the rhythm;
 *    - the ring meets the white target circle on the impact, and the cap lights up gold for exactly the parry window.
 *
 *  Gold only ever means "press now".
 */
public partial class ParryPrompt : Control
{
    private const float RADIUS     = 26f;   // the key cap; the target circle is drawn on its edge
    private const float RING_REACH = 3.2f;  // where the ring starts, in key cap radii

    private static readonly Color cap_color    = new(0.08f, 0.08f, 0.1f, 0.9f);
    private static readonly Color target_color = Colors.White;
    private static readonly Color ring_far     = new(1, 1, 1, 0.35f);
    private static readonly Color ring_near    = new("#ffe27a");
    private static readonly Color now_color    = Colors.Gold;
    private static readonly Color fail_color   = new(1, 0.3f, 0.3f);

    public char key { get; init; }

    private ulong throw_usec;    // 0 until the boss throws
    private ulong impact_usec;
    private bool  is_settled;    // the defense was decided: the ring stops moving


    public ParryPrompt()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex      = 1;   // above the projectile, which lands right on it
        Size        = Vector2.One * RADIUS * 2 * RING_REACH;
        PivotOffset = Size / 2;
    }


    /** Called every frame while the attack is pending. throw_usec is 0 during the wind-up. */
    public void track(ulong throw_usec, ulong impact_usec)
    {
        this.throw_usec  = throw_usec;
        this.impact_usec = impact_usec;
        QueueRedraw();
    }


    /** The parry landed: the cap pops gold and fades. */
    public void succeed()
    {
        settle();
        Modulate = new Color(2, 1.8f, 0.6f);

        var pop = CreateTween().SetParallel();
        pop.TweenProperty(this, "scale", Vector2.One * 1.5f, 0.25).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        pop.TweenProperty(this, "modulate:a", 0.0, 0.3).SetDelay(0.1);
        pop.Chain().TweenCallback(Callable.From(QueueFree));
    }


    /** Wrong key, or the right key off the beat: the cap turns red and shakes. */
    public void fail()
    {
        settle();
        Modulate = fail_color;

        float x     = Position.X;
        var   shake = CreateTween();
        shake.TweenProperty(this, "position:x", x + 7, 0.04);
        shake.TweenProperty(this, "position:x", x - 7, 0.04);
        shake.TweenProperty(this, "position:x", x + 4, 0.04);
        shake.TweenProperty(this, "position:x", x,     0.04);
        shake.TweenProperty(this, "modulate:a", 0.0, 0.25);
        shake.TweenCallback(Callable.From(QueueFree));
    }


    /** Dodged, or no answer: the prompt just goes away. */
    public void dismiss()
    {
        settle();

        var fade = CreateTween();
        fade.TweenProperty(this, "modulate:a", 0.0, 0.15);
        fade.TweenCallback(Callable.From(QueueFree));
    }


    public override void _Draw()
    {
        var    center  = Size / 2;
        ulong  now     = Time.GetTicksUsec();
        double offset  = ((long)now - (long)impact_usec) / 1_000_000.0;
        bool   is_now  = !is_settled && throw_usec != 0 && System.Math.Abs(offset) <= DefenseRules.PARRY_WINDOW;

        // the key cap and the target circle the ring has to meet
        DrawCircle(center, RADIUS, is_now ? now_color : cap_color);
        DrawArc(center, RADIUS, 0, Mathf.Tau, 48, target_color, 3, true);
        drawText(key.ToString(), center.Y + 10, 28, is_now ? Colors.Black : Colors.White);
        drawText("PARRY", center.Y + RADIUS + 18, 13, Colors.White with { A = 0.8f });

        if (is_settled) return;

        if (throw_usec == 0)
        {
            // waiting for the throw: the ring holds at full size and breathes
            float breath = 0.5f + 0.5f * Mathf.Sin(now / 1_000_000f * 9);
            DrawArc(center, RADIUS * RING_REACH - 2, 0, Mathf.Tau, 64, ring_far with { A = 0.2f + 0.3f * breath }, 2, true);
            return;
        }

        double total    = impact_usec > throw_usec ? impact_usec - throw_usec : 1;
        float  progress = (float)((long)now - (long)throw_usec) / (float)total;   // 0 at the throw, 1 on the impact
        float  ring     = RADIUS * (1 + (RING_REACH - 1) * (1 - progress));

        if (ring < RADIUS * 0.6f) return;   // well past the impact: the chance is gone

        float closeness = Mathf.Clamp(progress, 0, 1);
        var   color     = ring_far.Lerp(ring_near, closeness * closeness);
        DrawArc(center, ring, 0, Mathf.Tau, 64, is_now ? now_color : color, Mathf.Lerp(2, 6, closeness), true);
    }


    private void drawText(string text, float baseline, int font_size, Color color) =>
        DrawString(ThemeDB.FallbackFont, new Vector2(0, baseline), text, HorizontalAlignment.Center, Size.X, font_size, color);


    private void settle()
    {
        is_settled = true;
        QueueRedraw();
    }
}
