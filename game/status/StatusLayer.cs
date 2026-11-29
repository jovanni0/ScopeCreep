using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using ScopeCreep.Core;
using ScopeCreep.Core.enums;
using ScopeCreep.Core.model;
using ScopeCreep.Core.status;

namespace ScopeCreep.Game.status;



/**
 *  The on-screen side of status effects.
 *
 *  Burn: while a combatant burns, a heat glow licks up its sprite and embers rise off it. Applying a burn ignites
 *  it with a flare and a burst of sparks. Burn damage happens at the end of the round, so its visuals are held
 *  back and played as their own beat once the boss attack has finished animating: the glow flares, sparks burst,
 *  the damage number pops and the HP bar flashes, all together.
 *
 *  Freeze: the combatant is sealed in a block of ice with a glint sweeping across it and frost drifting off it.
 *  A skipped turn shows as the combatant straining against the ice; thawing shatters the block. Both happen at
 *  the start of a turn, so they play right away instead of waiting for the round end.
 *
 *  Thermal Shock (fire on a frozen target): fire and ice cancel out. A cloud of steam bursts off the target, the ice
 *  shatters and the fire goes out. It plays with the damage that caused it: right away for Firewall, in the round
 *  end beat for a burn.
 *
 *  Stat drops: a defense drop is a violet outline pulsing around the sprite (its guard is down), flashing every time
 *  the target takes damage; an attack drop is rose motes draining off it. Their popups sink instead of rising, and
 *  a drop lands with a burst of particles falling down.
 *
 *  Git Revert: a cyan ring sweeps out from the ally and sparkles drift up, like an undo; the debuff visuals clear
 *  at the same moment.
 *
 *  Everything is drawn in child nodes on top of the sprites, never on the sprites themselves, so it doesn't fight
 *  the dodge & parry animations (which move, scale and tint the sprites) and follows the sprite through jumps
 *  and knockbacks.
 */
public partial class StatusLayer : Control
{
    /** How long the round end beat (burn damage) plays before the heroes can act. */
    public const double ROUND_END_TIME = 0.75;

    private readonly Dictionary<Combatant, Control> sprites = new();
    private readonly Dictionary<Combatant, Flames>  flames  = new();
    private readonly Dictionary<Combatant, Ice>     ice     = new();
    private readonly Dictionary<Combatant, Drops>   drops   = new();
    private readonly Dictionary<Combatant, (ulong usec, int count)> recent_popups = new();   // to stagger popups that land together
    private readonly List<Action>                   round_end_beat = [];
    private readonly HashSet<Combatant>             shocked        = [];   // Thermal Shock raised, its damage not landed yet

    /** Damage from an effect was just shown on this combatant. The scene uses it to flash the HP bar. */
    public event Action<Combatant, StatusEffect>? tick_shown;

    public bool has_round_end_beat => round_end_beat.Count > 0;


    /**
     *  Build the layer. Call after adding it to the tree.
     */
    public void setup(Battle battle, IEnumerable<(Combatant combatant, Control sprite)> combatants)
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        foreach (var (combatant, sprite) in combatants)
        {
            sprites[combatant] = sprite;
            flames[combatant]  = new Flames(sprite);
            ice[combatant]     = new Ice(sprite);
            drops[combatant]   = new Drops(sprite);
        }

        battle.status_applied += onApplied;
        battle.status_ticked  += onTicked;
        battle.damaged        += onDamaged;
        battle.thermal_shocked += who => shocked.Add(who);
        battle.cleansed        += onCleansed;
        battle.status_ended   += onEnded;
        battle.turn_skipped   += onTurnSkipped;
    }


    /**
     *  Light or put out each combatant's effects to match the battle state.
     */
    public void refresh()
    {
        foreach (var combatant in sprites.Keys)
        {
            flames[combatant].setBurning(combatant.hasStatus(StatusEffect.BURN) && !combatant.is_down);
            ice[combatant].setFrozen(combatant.hasStatus(StatusEffect.FREEZE) && !combatant.is_down);
            drops[combatant].setDefenseDown(combatant.hasStatus(StatusEffect.DEFENSE_DROP) && !combatant.is_down);
            drops[combatant].setAttackDown(combatant.hasStatus(StatusEffect.ATTACK_DROP) && !combatant.is_down);
        }
    }


    /**
     *  Start the held-back round end visuals. The caller refreshes right after, so the HP bars drop with them,
     *  then waits ROUND_END_TIME.
     */
    public void playRoundEndBeat()
    {
        foreach (var show in round_end_beat)
        {
            show();
        }

        round_end_beat.Clear();
    }


    private void onApplied(Combatant who, StatusEffect effect)
    {
        int  slot      = nextPopupSlot(who);
        bool is_a_drop = effect is StatusEffect.DEFENSE_DROP or StatusEffect.ATTACK_DROP;

        if (is_a_drop)
        {
            drops[who].land(StatusLook.color(effect));
        }

        floatText(who, StatusLook.appliedText(effect), StatusLook.textColor(effect), 30, pop: 1.9f,
                  delay: slot * 0.15, height: 0.2f - slot * 0.17f, drift: is_a_drop ? -26 : 56);
    }


    /**
     *  Popups on the same combatant within a moment of each other (Negative Space lands two drops at once)
     *  stack upward and come in one after the other instead of overlapping.
     */
    private int nextPopupSlot(Combatant who)
    {
        ulong now  = Time.GetTicksUsec();
        int   slot = recent_popups.TryGetValue(who, out var last) && now - last.usec < 250_000 ? last.count + 1 : 0;

        recent_popups[who] = (now, slot);
        return slot;
    }


    private void onEnded(Combatant who, StatusEffect effect)
    {
        if (StatusRules.isTickedAtRoundEnd(effect))
        {
            round_end_beat.Add(() => showEnded(who, effect));
            return;
        }

        // the turn has come: the ice shatters now, not at the next refresh
        ice[who].setFrozen(false);
        showEnded(who, effect);
    }


    private void onCleansed(Combatant who, IReadOnlyList<StatusEffect> removed)
    {
        if (removed.Count == 0)
        {
            floatText(who, "nothing to revert", StatusLook.faded_color, 18, pop: 1f);
            return;
        }

        refresh();   // put out the fire, shatter the ice, drop the outlines now, with the wave
        revertWave(sprites[who]);
        floatText(who, "REVERTED", StatusLook.cleanse_color, 30, pop: 1.9f);
    }


    /**
     *  A ring sweeping outward from the sprite plus sparkles drifting up: the debuffs being undone.
     */
    private void revertWave(Control sprite)
    {
        float size  = Mathf.Max(sprite.Size.X, sprite.Size.Y) * 1.2f;
        var   style = new StyleBoxFlat { DrawCenter = false, BorderColor = StatusLook.cleanse_color };
        style.SetBorderWidthAll(4);
        style.SetCornerRadiusAll((int)(size / 2));

        var ring = new Panel { MouseFilter = MouseFilterEnum.Ignore, Size = Vector2.One * size };
        ring.AddThemeStyleboxOverride("panel", style);
        AddChild(ring);
        ring.GlobalPosition = sprite.GlobalPosition + sprite.Size / 2 - ring.Size / 2;
        ring.PivotOffset    = ring.Size / 2;
        ring.Scale          = Vector2.One * 0.3f;

        var sweep = ring.CreateTween().SetParallel();
        sweep.TweenProperty(ring, "scale", Vector2.One * 1.3f, 0.45).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        sweep.TweenProperty(ring, "modulate:a", 0.0, 0.45).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        sweep.Chain().TweenCallback(Callable.From(ring.QueueFree));

        var ramp = new Gradient();
        ramp.SetColor(0, Colors.White);
        ramp.SetColor(1, StatusLook.cleanse_color with { A = 0 });
        burst(sprite, 26, ramp, spread: 35, speed: (40, 120), gravity: -160, is_additive: true);
    }


    private void onTurnSkipped(Combatant who, StatusEffect effect)
    {
        switch (effect)
        {
            case StatusEffect.FREEZE:
                ice[who].strain();
                break;
            default:
                throw new UnreachableException();
        }

        floatText(who, "SKIPS TURN", StatusLook.textColor(effect), 26, pop: 1.4f);
    }


    /**
     *  The battle raises thermal_shocked right before the boosted damage, so the damage event that follows
     *  tells which hit it belongs to: a burn tick waits for the round end beat, anything else plays now.
     */
    private void onTicked(Combatant who, StatusEffect effect, int damage)
    {
        bool is_thermal_shock = shocked.Remove(who);
        round_end_beat.Add(() => showTick(who, effect, damage, is_thermal_shock));
    }


    private void onDamaged(Combatant who, int _)
    {
        drops[who].flashDefense();

        if (shocked.Remove(who))
        {
            showThermalShock(who);
        }
    }


    /**
     *  The freeze and the burn are already gone in the battle state: shatter and douse them now, with the steam,
     *  rather than at the next refresh.
     */
    private void showThermalShock(Combatant who)
    {
        ice[who].setFrozen(false);
        flames[who].setBurning(false);
        steam(sprites[who]);
        floatText(who, "THERMAL SHOCK!", StatusLook.thermal_color, 30, pop: 2.1f, height: -0.08f);
    }


    private void showTick(Combatant who, StatusEffect effect, int damage, bool is_thermal_shock)
    {
        if (is_thermal_shock)
        {
            showThermalShock(who);
        }

        drops[who].flashDefense();

        switch (effect)
        {
            case StatusEffect.BURN:
                flames[who].flare();
                break;
            default:
                throw new UnreachableException();
        }

        floatText(who, $"-{damage}", StatusLook.color(effect), 38, pop: 1.5f);
        tick_shown?.Invoke(who, effect);
    }


    private void showEnded(Combatant who, StatusEffect effect)
    {
        floatText(who, StatusLook.endedText(effect), StatusLook.faded_color, 18, pop: 1f, delay: 0.35);
    }


    /**
     *  A number or word that pops over the top of the sprite and drifts up. It sits above the sprite's center,
     *  where the dodge & parry numbers appear, so a burn and a hit in the same round don't overlap.
     */
    private void floatText(
        Combatant who, string text, Color color, int font_size, float pop, double delay = 0, float height = 0.2f, float drift = 56)
    {
        var sprite = sprites[who];

        var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore, Modulate = Colors.Transparent };
        label.AddThemeFontSizeOverride("font_size", font_size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", color.Darkened(0.88f));
        label.AddThemeConstantOverride("outline_size", 7);
        AddChild(label);

        var   size   = label.GetCombinedMinimumSize();
        float jitter = (float)GD.RandRange(-14.0, 14.0);
        var   anchor = sprite.GlobalPosition + new Vector2(sprite.Size.X / 2 + jitter, sprite.Size.Y * height);
        label.GlobalPosition = anchor - size / 2;
        label.PivotOffset    = size / 2;
        label.Scale          = Vector2.One * pop;

        var rise = label.CreateTween().SetParallel();
        rise.TweenProperty(label, "modulate", Colors.White, 0.05).SetDelay(delay);
        rise.TweenProperty(label, "scale", Vector2.One, 0.2).SetDelay(delay).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        rise.TweenProperty(label, "position:y", label.Position.Y - drift, 1.0).SetDelay(delay).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        rise.TweenProperty(label, "modulate:a", 0.0, 0.45).SetDelay(delay + 0.55);
        rise.Chain().TweenCallback(Callable.From(label.QueueFree));
    }



    /**
     *  The fire on one sprite: a heat gradient rising from the bottom, flickering, plus a steady stream of embers.
     *  Both use additive blending so they read as light rather than paint.
     */
    private sealed class Flames
    {
        private static readonly Color glow_dim    = new(1, 1, 1, 0.45f);
        private static readonly Color glow_mid    = new(1, 1, 1, 0.7f);
        private static readonly Color glow_bright = new(1, 1, 1, 0.95f);
        private static readonly Color glow_flare  = new(2.4f, 1.9f, 1.4f, 1);

        private readonly Control        sprite;
        private readonly TextureRect    glow;
        private readonly CpuParticles2D embers;

        private Tween? glow_motion;
        private bool   is_burning;


        public Flames(Control sprite)
        {
            this.sprite = sprite;

            glow = new TextureRect
            {
                Texture     = heatTexture(),
                ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = MouseFilterEnum.Ignore,
                Material    = additive(),
                Modulate    = Colors.Transparent,
            };
            sprite.AddChild(glow);
            glow.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

            float width = Mathf.Max(sprite.CustomMinimumSize.X, sprite.Size.X);
            embers = new CpuParticles2D
            {
                Emitting           = false,
                Amount             = Mathf.Max(10, (int)(width / 6)),
                Lifetime           = 1.1,
                LocalCoords        = false,   // embers trail behind when the sprite jumps or is knocked back
                EmissionShape      = CpuParticles2D.EmissionShapeEnum.Rectangle,
                Direction          = Vector2.Up,
                Spread             = 18,
                Gravity            = new Vector2(0, -45),   // heat: embers speed up as they rise
                InitialVelocityMin = 15,
                InitialVelocityMax = 45,
                ScaleAmountMin     = 3,
                ScaleAmountMax     = 6,
                ColorRamp          = emberRamp(),
                Material           = additive(),
            };
            sprite.AddChild(embers);

            sprite.Resized += placeEmbers;
            placeEmbers();
        }


        public void setBurning(bool should_burn)
        {
            if (should_burn == is_burning) return;

            is_burning = should_burn;

            if (should_burn)
            {
                ignite();
            }
            else
            {
                extinguish();
            }
        }


        /**
         *  The burn deals its damage: the fire flares up white-hot and throws sparks, then settles back.
         */
        public void flare()
        {
            sparks(28);

            var motion = restartGlow();
            glow.Modulate = glow_flare;
            motion.TweenProperty(glow, "modulate", glow_mid, 0.35).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            motion.TweenCallback(Callable.From(() =>
            {
                if (is_burning) flicker();
            }));
        }


        private void ignite()
        {
            embers.Emitting = true;
            sparks(36);

            var motion = restartGlow();
            glow.Modulate = glow_flare;
            motion.TweenProperty(glow, "modulate", glow_mid, 0.3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            motion.TweenCallback(Callable.From(flicker));
        }


        /**
         *  The fire holds for a beat (so a last flare can finish), then dies down. The embers already in the air
         *  finish their flight.
         */
        private void extinguish()
        {
            embers.Emitting = false;

            var motion = restartGlow();
            motion.TweenInterval(0.3);
            motion.TweenProperty(glow, "modulate", Colors.Transparent, 0.6).SetTrans(Tween.TransitionType.Sine);
        }


        /** An uneven loop, so the fire never pulses like a metronome. */
        private void flicker()
        {
            var motion = restartGlow().SetLoops();
            motion.TweenProperty(glow, "modulate", glow_bright, 0.16).SetTrans(Tween.TransitionType.Sine);
            motion.TweenProperty(glow, "modulate", glow_dim,    0.27).SetTrans(Tween.TransitionType.Sine);
            motion.TweenProperty(glow, "modulate", glow_mid,    0.11).SetTrans(Tween.TransitionType.Sine);
            motion.TweenProperty(glow, "modulate", glow_dim,    0.21).SetTrans(Tween.TransitionType.Sine);
        }


        private Tween restartGlow()
        {
            glow_motion?.Kill();
            glow_motion = glow.CreateTween();
            return glow_motion;
        }


        /** Sparks that fly up out of the fire and arc back down. */
        private void sparks(int amount) => burst(sprite, amount, emberRamp(), spread: 55, speed: (120, 260), gravity: 380, is_additive: true);


        /** Embers rise from the lower part of the sprite. */
        private void placeEmbers()
        {
            embers.Position            = new Vector2(sprite.Size.X / 2, sprite.Size.Y * 0.75f);
            embers.EmissionRectExtents = new Vector2(sprite.Size.X * 0.45f, sprite.Size.Y * 0.25f);
        }


        /** Orange at the bottom of the sprite, fading out toward the top. */
        private static GradientTexture2D heatTexture()
        {
            var gradient = new Gradient();
            gradient.SetColor(0, StatusLook.burn_color with { A = 0 });
            gradient.SetColor(1, new Color("#ff5a0a") with { A = 0.85f });
            gradient.AddPoint(0.55f, StatusLook.burn_color with { A = 0.25f });

            return new GradientTexture2D
            {
                Gradient = gradient,
                FillFrom = new Vector2(0, 0),
                FillTo   = new Vector2(0, 1),
                Width    = 4,
                Height   = 64,
            };
        }


        /** White-yellow when born, orange, then dark red as it fades out. */
        private static Gradient emberRamp()
        {
            var ramp = new Gradient();
            ramp.SetColor(0, new Color("#fff2b0"));
            ramp.SetColor(1, new Color("#8a1a05") with { A = 0 });
            ramp.AddPoint(0.3f, new Color("#ff9a2e"));

            return ramp;
        }


        private static CanvasItemMaterial additive() => new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
    }



    /**
     *  The ice on one sprite: a translucent block a little bigger than the sprite, a glint that sweeps across
     *  it every so often, and frost drifting off it.
     */
    private sealed class Ice
    {
        private const float MARGIN = 7f;   // how far the block sticks out past the sprite

        private static readonly Color flash = new(2.2f, 2.4f, 2.6f, 1);

        private readonly Control        sprite;
        private readonly Panel          block;
        private readonly ColorRect      glint;
        private readonly CpuParticles2D frost;

        private Tween? block_motion;
        private Tween? glint_motion;
        private bool   is_frozen;


        public Ice(Control sprite)
        {
            this.sprite = sprite;

            var style = new StyleBoxFlat
            {
                BgColor     = StatusLook.ice_color with { A = 0.4f },
                BorderColor = new Color("#eafaff") with { A = 0.9f },
            };
            style.SetBorderWidthAll(3);
            style.SetCornerRadiusAll(3);
            style.BorderWidthTop = 5;   // a thicker, brighter top edge reads as light catching the ice

            block = new Panel
            {
                MouseFilter  = MouseFilterEnum.Ignore,
                ClipContents = true,   // the glint stays inside the block
                Visible      = false,
            };
            block.AddThemeStyleboxOverride("panel", style);
            sprite.AddChild(block);
            block.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            block.OffsetLeft   = -MARGIN;
            block.OffsetTop    = -MARGIN;
            block.OffsetRight  = MARGIN;
            block.OffsetBottom = MARGIN;

            glint = new ColorRect
            {
                Color       = Colors.White with { A = 0.55f },
                MouseFilter = MouseFilterEnum.Ignore,
                Rotation    = 0.4f,
            };
            block.AddChild(glint);

            float width = Mathf.Max(sprite.CustomMinimumSize.X, sprite.Size.X);
            frost = new CpuParticles2D
            {
                Emitting           = false,
                Amount             = Mathf.Max(6, (int)(width / 14)),
                Lifetime           = 1.8,
                LocalCoords        = false,
                EmissionShape      = CpuParticles2D.EmissionShapeEnum.Rectangle,
                Direction          = Vector2.Down,
                Spread             = 30,
                Gravity            = new Vector2(0, 18),   // frost sinks slowly, the opposite of embers
                InitialVelocityMin = 4,
                InitialVelocityMax = 14,
                ScaleAmountMin     = 2,
                ScaleAmountMax     = 4,
                ColorRamp          = frostRamp(),
            };
            sprite.AddChild(frost);

            block.Resized += fitToSprite;
            fitToSprite();
        }


        public void setFrozen(bool should_freeze)
        {
            if (should_freeze == is_frozen) return;

            is_frozen = should_freeze;

            if (should_freeze)
            {
                freeze();
            }
            else
            {
                shatter();
            }
        }


        /**
         *  A skipped turn: the combatant strains against the ice, which shudders, flashes and sheds chips.
         */
        public void strain()
        {
            if (!is_frozen) return;

            shards(10, speed: (60, 150));

            float rest_x = -MARGIN;   // where the anchors put the block

            var motion = restartBlock();
            block.Modulate = flash;
            block.Position = block.Position with { X = rest_x + 6 };
            motion.TweenProperty(block, "position:x", rest_x - 5, 0.05);
            motion.TweenProperty(block, "position:x", rest_x + 4, 0.05);
            motion.TweenProperty(block, "position:x", rest_x - 2, 0.05);
            motion.TweenProperty(block, "position:x", rest_x, 0.05);
            motion.Parallel().TweenProperty(block, "modulate", Colors.White, 0.3);
        }


        /**
         *  The block snaps shut around the sprite: it starts big and white-hot and slams down to size,
         *  throwing off a spray of ice.
         */
        private void freeze()
        {
            fitToSprite();
            block.Visible  = true;
            block.Scale    = Vector2.One * 1.35f;
            block.Modulate = flash with { A = 0 };
            frost.Emitting = true;
            shards(26, speed: (90, 220));

            var motion = restartBlock().SetParallel();
            motion.TweenProperty(block, "scale", Vector2.One, 0.18).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            motion.TweenProperty(block, "modulate", flash, 0.08);
            motion.Chain().TweenProperty(block, "modulate", Colors.White, 0.3);

            startGlint();
        }


        /**
         *  The block bursts into shards and the pieces that are left puff outward and vanish.
         */
        private void shatter()
        {
            frost.Emitting = false;
            glint_motion?.Kill();
            shards(44, speed: (140, 320));

            var motion = restartBlock().SetParallel();
            block.Modulate = flash;
            motion.TweenProperty(block, "scale", Vector2.One * 1.18f, 0.22).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            motion.TweenProperty(block, "modulate:a", 0.0, 0.22);
            motion.Chain().TweenCallback(Callable.From(() =>
            {
                block.Visible = false;
                block.Scale   = Vector2.One;
            }));
        }


        /** A thin streak of light crosses the ice, then rests a while: ice is still, so no constant flicker. */
        private void startGlint()
        {
            glint_motion?.Kill();
            glint_motion = glint.CreateTween().SetLoops();
            glint_motion.TweenInterval(0.5);
            glint_motion.TweenCallback(Callable.From(() => glint.Position = new Vector2(-40, -block.Size.Y * 0.3f)));
            glint_motion.TweenProperty(glint, "position:x", block.Size.X + 40, 0.4).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            glint_motion.TweenInterval(1.3);
        }


        private Tween restartBlock()
        {
            block_motion?.Kill();
            block_motion = block.CreateTween();
            return block_motion;
        }


        private void shards(int amount, (float min, float max) speed) =>
            burst(sprite, amount, shardRamp(), spread: 180, speed: speed, gravity: 520, is_additive: false);


        private void fitToSprite()
        {
            block.PivotOffset = block.Size / 2;
            glint.Size        = new Vector2(10, block.Size.Y * 1.6f);
            glint.Position    = new Vector2(-40, -block.Size.Y * 0.3f);

            frost.Position            = new Vector2(sprite.Size.X / 2, sprite.Size.Y / 2);
            frost.EmissionRectExtents = new Vector2(sprite.Size.X / 2 + MARGIN, sprite.Size.Y / 2);
        }


        private static Gradient frostRamp()
        {
            var ramp = new Gradient();
            ramp.SetColor(0, new Color("#ffffff") with { A = 0 });
            ramp.SetColor(1, StatusLook.ice_color with { A = 0 });
            ramp.AddPoint(0.25f, new Color("#e8fbff") with { A = 0.9f });

            return ramp;
        }


        /** White, through pale blue, to a deeper blue as the shard fades. */
        private static Gradient shardRamp()
        {
            var ramp = new Gradient();
            ramp.SetColor(0, Colors.White);
            ramp.SetColor(1, new Color("#3fa9e0") with { A = 0 });
            ramp.AddPoint(0.4f, new Color("#bfefff"));

            return ramp;
        }
    }


    /**
     *  Defense and attack drops on one sprite. A defense drop is an outline pulsing just outside the sprite:
     *  its guard is down. An attack drop is motes sinking off it: its strength draining away.
     */
    private sealed class Drops
    {
        private const float MARGIN = 3f;

        private static readonly Color frame_dim    = new(1, 1, 1, 0.3f);
        private static readonly Color frame_bright = new(1, 1, 1, 0.9f);
        private static readonly Color frame_flash  = new(2.2f, 2.2f, 2.2f, 1);

        private readonly Control        sprite;
        private readonly Panel          frame;
        private readonly CpuParticles2D drain;

        private Tween? frame_motion;
        private bool   is_defense_down;


        public Drops(Control sprite)
        {
            this.sprite = sprite;

            var style = new StyleBoxFlat
            {
                DrawCenter  = false,
                BorderColor = StatusLook.defense_color,
            };
            style.SetBorderWidthAll(2);
            style.SetCornerRadiusAll(2);

            frame = new Panel { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            frame.AddThemeStyleboxOverride("panel", style);
            sprite.AddChild(frame);
            frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            frame.OffsetLeft   = -MARGIN;
            frame.OffsetTop    = -MARGIN;
            frame.OffsetRight  = MARGIN;
            frame.OffsetBottom = MARGIN;

            var ramp = new Gradient();
            ramp.SetColor(0, StatusLook.attack_color with { A = 0.9f });
            ramp.SetColor(1, StatusLook.attack_color.Darkened(0.5f) with { A = 0 });

            float width = Mathf.Max(sprite.CustomMinimumSize.X, sprite.Size.X);
            drain = new CpuParticles2D
            {
                Emitting           = false,
                Amount             = Mathf.Max(6, (int)(width / 16)),
                Lifetime           = 1.2,
                LocalCoords        = false,
                EmissionShape      = CpuParticles2D.EmissionShapeEnum.Rectangle,
                Direction          = Vector2.Down,
                Spread             = 8,
                Gravity            = new Vector2(0, 50),   // heavier than frost: it drips rather than drifts
                InitialVelocityMin = 8,
                InitialVelocityMax = 24,
                ScaleAmountMin     = 2,
                ScaleAmountMax     = 4,
                ColorRamp          = ramp,
            };
            sprite.AddChild(drain);

            sprite.Resized += fitToSprite;
            fitToSprite();
        }


        public void setDefenseDown(bool should_drop)
        {
            if (should_drop == is_defense_down) return;

            is_defense_down = should_drop;

            if (should_drop)
            {
                frame.Visible  = true;
                frame.Modulate = frame_flash;
                pulse();
            }
            else
            {
                var motion = restartFrame();
                motion.TweenProperty(frame, "modulate:a", 0.0, 0.5);
                motion.TweenCallback(Callable.From(() => frame.Visible = false));
            }
        }


        public void setAttackDown(bool should_drop) => drain.Emitting = should_drop;


        /** The target took damage while its guard is down: the outline flares, showing why it hurt more. */
        public void flashDefense()
        {
            if (!is_defense_down) return;

            frame.Modulate = frame_flash;
            pulse();
        }


        /** A drop lands: a shower of particles falls off the sprite in the drop's color. */
        public void land(Color color)
        {
            var ramp = new Gradient();
            ramp.SetColor(0, Colors.White);
            ramp.SetColor(1, color with { A = 0 });
            ramp.AddPoint(0.3f, color);

            burst(sprite, 22, ramp, spread: 30, speed: (60, 170), gravity: 300, is_additive: true, is_falling: true);
        }


        /** Settle from wherever the outline is now into a slow, even pulse. */
        private void pulse()
        {
            var motion = restartFrame();
            motion.TweenProperty(frame, "modulate", frame_bright, 0.3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            motion.TweenCallback(Callable.From(() =>
            {
                var loop = restartFrame().SetLoops();
                loop.TweenProperty(frame, "modulate", frame_dim,    0.7).SetTrans(Tween.TransitionType.Sine);
                loop.TweenProperty(frame, "modulate", frame_bright, 0.7).SetTrans(Tween.TransitionType.Sine);
            }));
        }


        private Tween restartFrame()
        {
            frame_motion?.Kill();
            frame_motion = frame.CreateTween();
            return frame_motion;
        }


        private void fitToSprite()
        {
            drain.Position            = new Vector2(sprite.Size.X / 2, sprite.Size.Y * 0.35f);
            drain.EmissionRectExtents = new Vector2(sprite.Size.X * 0.4f, sprite.Size.Y * 0.25f);
        }
    }


    /**
     *  A cloud of steam: soft puffs that billow up and swell as they fade. Frees itself when done.
     */
    private static void steam(Control sprite)
    {
        var swell = new Curve();
        swell.AddPoint(new Vector2(0, 0.35f));
        swell.AddPoint(new Vector2(1, 1));

        var fade = new Gradient();
        fade.SetColor(0, Colors.White with { A = 0.85f });
        fade.SetColor(1, new Color("#c8d2dc") with { A = 0 });

        var puffs = new CpuParticles2D
        {
            Emitting            = false,
            OneShot             = true,
            Explosiveness       = 0.8f,
            Amount              = 34,
            Lifetime            = 1.3,
            LocalCoords         = false,
            EmissionShape       = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(sprite.Size.X * 0.4f, sprite.Size.Y * 0.3f),
            Position            = sprite.Size / 2,
            Direction           = Vector2.Up,
            Spread              = 40,
            Gravity             = new Vector2(0, -70),   // steam rises
            InitialVelocityMin  = 40,
            InitialVelocityMax  = 120,
            DampingMin          = 30,
            DampingMax          = 60,
            AngleMin            = 0,
            AngleMax            = 360,
            ScaleAmountMin      = 9,
            ScaleAmountMax      = 16,
            ScaleAmountCurve    = swell,
            ColorRamp           = fade,
        };
        puffs.Finished += puffs.QueueFree;
        sprite.AddChild(puffs);
        puffs.Emitting = true;
    }


    /**
     *  A one-shot burst of particles from the middle of the sprite. Frees itself when done.
     *  Squares spun at random angles read as sparks or shards without any art.
     */
    private static void burst(
        Control                    sprite,
        int                        amount,
        Gradient                   ramp,
        float                      spread,
        (float min, float max)     speed,
        float                      gravity,
        bool                       is_additive,
        bool                       is_falling = false)
    {
        var particles = new CpuParticles2D
        {
            Emitting            = false,
            OneShot             = true,
            Explosiveness       = 0.95f,
            Amount              = amount,
            Lifetime            = 0.7,
            LocalCoords         = false,
            EmissionShape       = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(sprite.Size.X * 0.4f, sprite.Size.Y * 0.15f),
            Position            = new Vector2(sprite.Size.X / 2, sprite.Size.Y * 0.6f),
            Direction           = is_falling ? Vector2.Down : Vector2.Up,
            Spread              = spread,
            Gravity             = new Vector2(0, gravity),
            InitialVelocityMin  = speed.min,
            InitialVelocityMax  = speed.max,
            DampingMin          = 40,
            DampingMax          = 80,
            AngleMin            = 0,
            AngleMax            = 360,
            ScaleAmountMin      = 3,
            ScaleAmountMax      = 6,
            ColorRamp           = ramp,
        };

        if (is_additive)
        {
            particles.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        }

        particles.Finished += particles.QueueFree;
        sprite.AddChild(particles);
        particles.Emitting = true;
    }
}
