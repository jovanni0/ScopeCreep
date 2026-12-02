using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ScopeCreep.Core;
using ScopeCreep.Core.boss;
using ScopeCreep.Core.defense;
using ScopeCreep.Core.enums;
using ScopeCreep.Core.model;
using ScopeCreep.Game.defense;
using ScopeCreep.Game.status;

namespace ScopeCreep.Game;



public partial class BattleScene : Control
{
	[Export] private Control screen = null!;   // everything that shakes when a hero is hit

	[ExportGroup("Top bar")]
	[Export] private Label round_label = null!;
	[Export] private Label phase_label = null!;

	[ExportGroup("Battlefield")]
	[Export] private ColorRect   boss_sprite     = null!;
	[Export] private ProgressBar boss_hp_bar     = null!;
	[Export] private Label       boss_hp_label   = null!;
	[Export] private ColorRect   coder_sprite    = null!;
	[Export] private ColorRect   designer_sprite = null!;

	[ExportGroup("Bottom panel")]
	[Export] private HeroPanel     coder_panel    = null!;
	[Export] private HeroPanel     designer_panel = null!;
	[Export] private Label         sp_label       = null!;
	[Export] private ProgressBar   sp_bar         = null!;
	[Export] private RichTextLabel log            = null!;

	[ExportGroup("Overlays")]
	[Export] private Label   target_hint    = null!;
	[Export] private Control end_screen     = null!;
	[Export] private Label   result_label   = null!;
	[Export] private Button  restart_button = null!;

	private Battle       battle        = null!;
	private HeroPanel[]  hero_panels   = [];
	private DefenseLayer defense_layer = null!;
	private StatusLayer  status_layer  = null!;
	private StatusBadges boss_badges   = new() { Alignment = BoxContainer.AlignmentMode.Center };

	private (Combatant.Hero user, Ability.Support ability)? pending_support;
	private bool is_boss_acting;

	private bool is_targeting => pending_support is not null;


	public override void _Ready()
	{
		var state = new BattleState();
		state.heroes.Add(Combatant.Hero.coder());
		state.heroes.Add(Combatant.Hero.designer());
		battle = new Battle(state);
		battle.boss_brain = new BossBrain(battle.rng);

		hero_panels = [coder_panel, designer_panel];
		for (int i = 0; i < hero_panels.Length; i++)
		{
			hero_panels[i].setup(state.heroes[i]);
			hero_panels[i].ability_pressed += onAbilityPressed;
			hero_panels[i].target_pressed  += onTargetPressed;
		}

		boss_hp_bar.MaxValue = state.boss.max_hp;
		sp_bar.MaxValue      = BattleState.SP_CAP;

		battle.state_changed  += onStateChanged;
		battle.damaged        += onDamaged;
		battle.missed         += who => writeLog($"Missed {who.name}!");
		battle.phase_changed  += phase => writeLog($"The Ramen Bowl enters {phase}!");
		battle.defended       += onDefended;
		battle.status_applied += (who, effect) => writeLog(StatusLook.appliedLog(who.name, effect), StatusLook.textColor(effect));
		battle.status_ticked  += (who, effect, damage) => writeLog($"{who.name} burns for {damage}", StatusLook.textColor(effect));
		battle.status_ended   += (who, effect) => writeLog(StatusLook.endedLog(who.name, effect), StatusLook.faded_color);
		battle.turn_skipped   += (who, effect) => writeLog($"{who.name} is frozen and skips the turn!", StatusLook.textColor(effect));
		battle.thermal_shocked += who => writeLog($"Thermal Shock on {who.name}!", StatusLook.thermal_color);
		battle.boss_attacking  += attack => writeLog($"The Ramen Bowl uses {attack.name}!");
		battle.parry_chained   += () => writeLog($"Parry chain! The Ramen Bowl takes {BossAttacks.PARRY_CHAIN_DAMAGE} extra damage", Colors.Gold);
		battle.cleansed        += (who, removed) => writeLog(removed.Count == 0
			? $"{who.name} had nothing to revert"
			: $"{who.name}'s debuffs are reverted ({removed.Count})", StatusLook.cleanse_color);

		log.BbcodeEnabled = true;
		boss_hp_label.AddSibling(boss_badges);

		setupDefense(state);
		setupStatus(state);

		restart_button.Pressed += () => GetTree().ReloadCurrentScene();

		refresh();
	}


	public override void _UnhandledInput(InputEvent input_event)
	{
		if (is_targeting && input_event.IsActionPressed("ui_cancel"))
		{
			pending_support = null;
			refresh();
		}
	}


	private void refresh()
	{
		var state = battle.state;
		var boss  = state.boss;

		round_label.Text   = $"Round {state.round}";
		phase_label.Text   = $"{boss.phase} · weak to {boss.weakness}";
		boss_hp_bar.Value  = boss.hp;
		boss_hp_label.Text = $"{boss.hp}/{boss.max_hp}";
		boss_sprite.Color  = boss.phase == BossPhase.PHASE_1 ? new Color("#d9a441") : new Color("#c0392b");
		boss_badges.refresh(boss);
		status_layer.refresh();

		sp_bar.Value  = state.spirit_points;
		sp_label.Text = $"Spirit Points {state.spirit_points}/{BattleState.SP_CAP}";

		foreach (var panel in hero_panels)
		{
			panel.refresh(battle, is_targeting, is_boss_acting);
		}

		target_hint.Visible = is_targeting;
		if (pending_support is { } pending)
		{
			target_hint.Text = $"{pending.ability.name}: choose an ally (Esc to cancel)";
		}

		end_screen.Visible = state.status != BattleStatus.IN_PROGRESS;
		result_label.Text  = state.status == BattleStatus.WON
			? "SHIPPED IT!"
			: "THE SCOPE WON";
	}


	private async void onAbilityPressed(Combatant.Hero hero, Ability ability)
	{
		switch (ability)
		{
			case Ability.Offensive offensive:
				writeLog($"{hero.name} uses {ability.name}");
				battle.useOffensiveAbility(hero, offensive);
				break;
			case Ability.Support support:
				pending_support = (hero, support);   // wait for a Target click
				refresh();
				return;
			case Ability.Self self:
				writeLog($"{hero.name} uses {ability.name}");
				battle.useSelfAbility(hero, self);
				break;
			default:
				throw new UnreachableException();
		}

		await runBossTurnIfReady();
	}


	private async void onTargetPressed(Combatant.Hero target)
	{
		if (pending_support is not { } pending) return;

		pending_support = null;
		writeLog($"{pending.user.name} uses {pending.ability.name} on {target.name}");
		battle.useSupportAbility(pending.user, pending.ability, target);

		await runBossTurnIfReady();
	}


	private async Task runBossTurnIfReady()
	{
		if (!battle.is_hero_phase_over || battle.state.status != BattleStatus.IN_PROGRESS) return;

		is_boss_acting = true;
		refresh();
		writeLog("— The Ramen Bowl's turn —");

		// short pause so the boss turn reads as a turn; replaced by animations later
		await ToSignal(GetTree().CreateTimer(0.3), SceneTreeTimer.SignalName.Timeout);
		await battle.runBossTurn();

		// let the hit / dodge / parry animation finish before the heroes can act
		await ToSignal(GetTree().CreateTimer(DefenseLayer.OUTCOME_TIME), SceneTreeTimer.SignalName.Timeout);

		// then the round end: burns deal their damage as a beat of their own
		if (status_layer.has_round_end_beat)
		{
			status_layer.playRoundEndBeat();
			refresh();   // the HP lost to the burn drops together with its flare
			await ToSignal(GetTree().CreateTimer(StatusLayer.ROUND_END_TIME), SceneTreeTimer.SignalName.Timeout);
		}

		is_boss_acting = false;
		refresh();

		// if every hero still standing is frozen, nobody can act this round: the boss goes again
		await runBossTurnIfReady();
	}


	/**
	 *  Replace the "no defense" stub with the dodge & parry quick time event.
	 */
	private void setupDefense(BattleState state)
	{
		defense_layer = new DefenseLayer();
		AddChild(defense_layer);
		MoveChild(defense_layer, end_screen.GetIndex());   // above the battlefield, below the end screen

		defense_layer.setup(boss_sprite, screen, [
			(state.heroes[0], coder_sprite,    "defend_coder",    Key.F),
			(state.heroes[1], designer_sprite, "defend_designer", Key.J),
		]);
		battle.defense_input = defense_layer;
		defense_layer.counter_landed += onCounterLanded;
	}


	/**
	 *  The status effect visuals sit above the battlefield and below the dodge & parry overlay.
	 */
	private void setupStatus(BattleState state)
	{
		status_layer = new StatusLayer();
		AddChild(status_layer);
		MoveChild(status_layer, defense_layer.GetIndex());

		status_layer.setup(battle, [
			(state.boss,      boss_sprite),
			(state.heroes[0], coder_sprite),
			(state.heroes[1], designer_sprite),
		]);
		status_layer.tick_shown += (who, effect) => flashHp(who, StatusLook.color(effect));
	}


	/**
	 *  During the boss turn the scene refreshes on its own beats (each impact, then the round end), so damage
	 *  dealt at the end of the round doesn't show while the attack is still animating.
	 */
	private void onStateChanged()
	{
		if (!is_boss_acting) refresh();
	}


	private void flashHp(Combatant who, Color color)
	{
		if (who is Combatant.Hero hero)
		{
			hero_panels.First(it => it.hero == hero).flashHp(color);
			return;
		}

		boss_hp_bar.Modulate = color;
		boss_hp_bar.CreateTween().TweenProperty(boss_hp_bar, "modulate", Colors.White, 0.5);
	}


	/**
	 *  Boss damage lands on the impact, so the HP bar drops right away.
	 */
	private void onDamaged(Combatant who, int amount)
	{
		writeLog($"{who.name} takes {amount} damage");

		if (who is Combatant.Hero hero)
		{
			defense_layer.showDamage(hero, amount);
			refresh();
		}
		else if (is_boss_acting)
		{
			defense_layer.showCounter(amount);   // a parry: shown when the projectile flies back into the boss
		}
	}


	private void onDefended(Combatant.Hero hero, DefenseResult result)
	{
		writeLog(describeDefense(hero, result));

		if (result == DefenseResult.PARRY)
		{
			// a parry always fills the pool; show it now rather than when the boss turn ends
			sp_bar.Value  = BattleState.SP_CAP;
			sp_label.Text = $"Spirit Points {BattleState.SP_CAP}/{BattleState.SP_CAP}";
		}
	}


	/**
	 *  The parried projectile reached the boss. Only the counter comes off the bar here: the battle state may
	 *  already include round end damage that hasn't been shown yet.
	 */
	private void onCounterLanded(int amount)
	{
		boss_hp_bar.Value  = Mathf.Max(0, boss_hp_bar.Value - amount);
		boss_hp_label.Text = $"{(int)boss_hp_bar.Value}/{battle.state.boss.max_hp}";
	}


	private static string describeDefense(Combatant.Hero hero, DefenseResult result) => result switch
	{
		DefenseResult.HIT   => $"{hero.name} gets hit",
		DefenseResult.DODGE => $"{hero.name} dodges!",
		DefenseResult.PARRY => $"{hero.name} parries and counters! SP full",
		_ => throw new UnreachableException()
	};


	private void writeLog(string line, Color? color = null)
	{
		log.AppendText(color is { } tint ? $"[color=#{tint.ToHtml(false)}]{line}[/color]\n" : line + "\n");
	}
}
