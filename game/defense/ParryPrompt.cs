using Godot;
using ScopeCreep.Core.defense;

namespace ScopeCreep.Game.defense;



/**
 *  The parry quick time event over one hero: a key cap with the parry key, and a ring that closes onto it.
 *  The ring touches the key cap exactly on the impact and turns gold while the parry window is open,
 *  so the player presses when the circles meet.
 */
public partial class ParryPrompt : Control
{
    private const float RADIUS     = 24f;   // the key cap
    private const float RING_REACH = 2.4f;  // how far out the ring starts, in key cap radii

    private static readonly Color cap_color    = new(0.1f, 0.1f, 0.12f, 0.92f);
    private static readonly Color ring_color   = Colors.White;
    private static readonly Color window_color = Colors.Gold;
    private static readonly Color fail_color   = new(1, 0.3f, 0.3f);

    public char key { get; init; }

    private ulong start_usec;
    private ulong impact_usec;
    private bool  is_settled;   // the defense was decided: the ring stops moving


    public ParryPrompt()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size        = Vector2.One * RADIUS * 2 * RING_REACH;
        PivotOffset = Size / 2;
    }


    /** Called every frame while the attack is in the air; impact_usec moves when the boss actually throws. */
    public void track(ulong start_usec, ulong impact_usec)
    {
        this.start_usec  = start_usec;
        this.impact_usec = impact_usec;
        QueueRedraw();
    }


    /** The parry landed: the cap pops gold and fades. */
    public void succeed()
    {
        settle();
        Modulate = new Color(2, 1.8f, 0.6f);

        var pop = CreateTween().SetParallel();
        pop.TweenProperty(this, "scale", Vector2.One * 1.6f, 0.25).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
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
        var center = Size / 2;

        DrawCircle(center, RADIUS, cap_color);
        DrawArc(center, RADIUS, 0, Mathf.Tau, 48, window_color, 2, true);

        int font_size = 26;
        DrawString(ThemeDB.FallbackFont, new Vector2(0, center.Y + font_size * 0.36f), key.ToString(),
                   HorizontalAlignment.Center, Size.X, font_size, Colors.White);

        if (is_settled) return;

        ulong  now      = Time.GetTicksUsec();
        double total    = impact_usec > start_usec ? impact_usec - start_usec : 1;
        double left     = impact_usec > now ? impact_usec - now : 0;
        float  progress = (float)Mathf.Clamp(1 - left / total, 0, 1);
        double offset   = ((long)now - (long)impact_usec) / 1_000_000.0;
        bool   is_open  = System.Math.Abs(offset) <= DefenseRules.PARRY_WINDOW;

        float ring = RADIUS * (1 + (RING_REACH - 1) * (1 - progress));
        DrawArc(center, ring, 0, Mathf.Tau, 64, is_open ? window_color : ring_color with { A = 0.4f + 0.6f * progress },
                is_open ? 5 : 3, true);
    }


    private void settle()
    {
        is_settled = true;
        QueueRedraw();
    }
}
