# ScopeCreep GDD (Team 5)

## Core Concept

A small team of devs try to build a game. What started as a simple idea quickly became overwhelming and started to actively battle the devs who try to get it back under control by cutting it down layer by layer, otherwise the game will never ship.

The characters (heroes) are the devs, each with their unique skill set. The boss they battle is the bloated game personified as the Ramen Bowl, the perfect game that has become a monster. It started as a simple broth and is now buried in features nobody asked for / wants, including meatballs, which don't even belong in ramen.

The player controls 2 heroes: the Coder and the Designer. Each hero has their own dodge key (F for the Coder, J for the Designer); parrying uses a random key shown during the attack.

## Theme

2D pixel art, turn based.

## Turn Structure

A round is both heroes acting (in any order), then the boss acting, then the round ends (burns deal their damage, durations tick down). Debuff durations count in rounds, except freeze, which counts the frozen character's own turns. Abilities have no cooldowns, they are balanced only by their SP cost.

A frozen hero skips its turn; if every hero still standing is frozen, the boss acts again right away.

During each boss attack, the heroes can dodge or parry (see Dodge & Parry).

A hero at 0 HP is down and can't act (no revive for now). The heroes lose when both are down, and win when the boss reaches 0 HP in phase 2.

## Debuffs

The same debuffs apply to heroes and to the boss. Reapplying a debuff refreshes its duration, it does not stack.

| Debuff       | Duration                          | Effect                                                                                      |
| ------------ | --------------------------------- | ------------------------------------------------------------------------------------------- |
| Defense drop | 4 rounds                          | the character takes 25% more damage (burns included)                                        |
| Attack drop  | 4 rounds                          | the character deals 25% less damage                                                         |
| Burn         | 3 rounds, damage at round end     | 3 fire damage at the end of each round (x2 while weak to fire)                              |
| Freeze       | its next turn, thaws on the one after | the frozen character skips its next turn, stays frozen until its following turn, then thaws |

Freeze on the boss: frozen during the heroes' turn in round 1, it skips its round 1 attack, is still frozen during the heroes' turn in round 2, and thaws and attacks normally in round 2.

**Thermal Shock**: fire damage (Firewall or a burn) on a frozen character deals +50% damage, on top of the fire weakness. Fire and ice cancel out: the shock removes both the freeze and the burn from the character (defense and attack drops stay). A Firewall that causes a Thermal Shock doesn't apply a new burn.

Example: the Designer freezes the boss, the Coder uses Firewall in the same round: Thermal Shock for +50%, but the boss is thawed and attacks this round. The heroes trade the skipped turn for a big hit. A burning boss that gets frozen takes the shock from its burn at the end of the round, then neither effect is left.

## Heroes

Both heroes have 40 HP.

**The Coder** (support + fire damage):
  - *Git Revert*: removes every debuff from one ally (burn, freeze, defense and attack drops). A frozen ally thaws in time to act this round.
  - *Hotfix*:     heals an ally for 15 HP.
  - *Firewall*:   10 fire damage + burn (20%).

**The Designer** (ice damage + burst + debuffs):
  - *FreezeFrame*:    10 ice damage + freeze (20%).
  - *Pixel Perfect*:  20 damage, but higher chance of the boss dodging it (35%).
  - *Negative Space*: defense drop and attack drop on the boss (4 rounds).

Both heroes have *Coffee Break*: skip their turn and gain +2SP.

Hovering an ability button or a status badge shows a short popup with what it does, using the current numbers.

## Boss

**The Ramen Bowl** has 2 phases of 150 HP each. When phase 1 reaches 0 HP, the boss heals to full and switches to phase 2.

**Phase 1** (weak to ice, x2 damage):
  - *MEATeor Shower* (Cloudy with a Chance of Meatballs): meatballs on forks rain down on one hero: 9 damage, and a hero that is hit has a 40% chance of defense drop. Two small meatballs land at the hero's feet first, counting the player in to the big one.
  - *Flying Fists*: 12 damage to one hero.

**Phase 2** (weak to fire, x2 damage):
  - *Scalding Broth*: splash damage on both heroes + burn (100%).
  - *MEATeor Hammer*: a sweeping attack that goes back and forth across both heroes 3 times (6 impacts, 5 damage each, answered one at a time). Every 3 parries in a row (counted across both heroes) the boss takes 25 extra damage on top of the parry's counter; any non-parry resets the count.

Weaknesses stack with Thermal Shock (ex: in phase 2, Thermal Shock on a frozen boss = fire weakness + Thermal Shock bonus).

The boss picks one of its current phase's attacks at random each turn.

## Dodge & Parry

The boss winds up for a random time (0.3–0.8s) so the timing can't be memorized, then the attack flies for 0.7s. Each targeted hero can answer it one of two ways:
  - **dodge**: the hero's own key (F / J), pressed within 0.25s of the impact (about 7 times more forgiving than the parry). No damage and no debuff, no reward. The key is shown above the hero under "DODGE"; when the hero is targeted, its red outline drains from the throw, and when it runs out the dodge window is open and the key turns green.
  - **parry**: a random key from the bottom row (Z X C V B N M), shown on the spot where the attack will land. During the wind-up a big ring waits around the key; when the boss throws, the ring starts closing, always at the same speed, and meets the key's circle on the impact. The key lights up gold for the parry window: pressed within 0.035s of the impact, no damage, no debuff, the SP pool fills up completely, and the attack flies back into the boss for the exact damage it would have dealt (after attack and defense drops).
  - not pressed, too early / late, the other hero's key, a wrong letter, or the parry key off the beat = the hero takes the hit. Going for the parry is a gamble.

The first press decides, so mashing doesn't work. Heroes targeted by the same attack never get the same parry key. Scalding Broth hits both heroes at once and needs both answered; MEATeor Hammer's impacts come one at a time.

Boss damage should be tuned assuming the player misses about half the time.

## Economy

The heroes have a shared pool of **Spirit Points**. each ability costs a certain amount of points, and the player needs to be careful not to empty the pool (reach Burnout). if there are no points in the pool the only ability available is Coffee Break.

The pool starts at 3SP and caps at 6SP. at the start of each round the pool regains +3SP. Coffee Break's +2SP is extra, on top of the regen, and a parry fills the pool completely.

| Ability        | Cost       |
| -------------- | ---------- |
| Git Revert     | 1          |
| Hotfix         | 3          |
| Firewall       | 2          |
| FreezeFrame    | 2          |
| Pixel Perfect  | 3          |
| Negative Space | 3          |
| Coffee Break   | 0, gain +2 |

Hotfix costs a full round of regen so healing every round isn't free; the heal amount should stay below the boss's average damage per round. Negative Space doesn't need a cooldown because recasting it only refreshes the 4 round duration.

## Starting Numbers (placeholders, tune by playing)

The current values; each lives in one constant in the code, so tuning is a one-line change.

- Boss: 150 HP per phase (a phase lasts about 5 rounds at ~30 hero damage a round)
- Heroes: 40 HP each
- Hero damage: Firewall 10, FreezeFrame 10, Pixel Perfect 20; Hotfix heals 15 (`Ability.cs`)
- Boss damage: Flying Fists 12, MEATeor Shower 9, Scalding Broth 7, MEATeor Hammer 5 per impact (`BossAttacks.cs`)
- Burn: 3 damage a round for 3 rounds, 20% from Firewall (`StatusRules.cs`)
- Freeze: 20% from FreezeFrame
- Defense / attack drop: 25% for 4 rounds (GDD range 15–30%)
- Thermal Shock bonus: +50%
- MEATeor Shower defense drop chance: 40%
- Dodge & parry: wind-up 0.3–0.8s, flight 0.7s, dodge window ±0.25s, parry window ±0.035s, a parry fills the SP pool (`DefenseRules.cs`)
- MEATeor Hammer: 3 sweeps; parry chain of 3 deals +25 (~17% of phase 2 HP)
- Percent changes round to the nearest point, so small hits like a burn still feel them

## Mechanics

| #  | Mechanic                | What it covers                                                              | Used by                                 | Status                                          |
| -- | ----------------------- | --------------------------------------------------------------------------- | --------------------------------------- | ----------------------------------------------- |
| 1  | Round & turn loop       | heroes act in any order, then the boss; downed heroes; win/lose             | everything                              | done                                            |
| 2  | Spirit Points pool      | start 3SP, +3SP per round, cap 6SP, Burnout, Coffee Break +2SP               | all abilities                           | done                                            |
| 3  | Damage & healing        | one damage and one heal function every ability goes through                 | every attack, Hotfix                    | done                                            |
| 4  | Boss phases             | phase 1 -> heal to full -> phase 2, swaps attacks, weakness and sprite       | the boss                                | done (no sprite swap yet)                       |
| 5  | Status effects          | burn and freeze, with durations, applied by chance                          | Firewall, FreezeFrame, Scalding Broth   | done                                            |
| 6  | Stat modifiers          | defense drop and attack drop (25%, 4 rounds, refresh on reapply)             | Negative Space, MEATeor Shower          | done                                            |
| 7  | Cleanse                 | remove debuffs from a hero                                                  | Git Revert, Thermal Shock               | done                                            |
| 8  | Boss AI                 | picks one of the current phase's attacks at random each turn                | the boss turn                           | done                                            |
| 9  | Dodge & parry           | dodge key per hero, parry quick time event with a random key and a ring     | every boss attack                       | done                                            |
| 10 | Hit/miss & chance rolls | miss chance, debuff chances, seedable RNG                                   | Pixel Perfect, all chance-based debuffs | chance rolls done; Pixel Perfect miss not yet   |
| 11 | Elemental weakness      | fire / ice damage types, x2 against the phase's weakness                    | Firewall, FreezeFrame, Burn             | done                                            |
| 12 | Thermal Shock           | +50% fire damage on a frozen character, stacks with weakness, clears both   | Firewall, Burn + FreezeFrame            | done                                            |
| 13 | Parry chain             | 3 parries in a row across both heroes -> massive damage to the boss         | MEATeor Hammer                          | done                                            |

## Task Split

The project starts with shared interfaces that each have a default (stub) implementation, so the game runs from day one and each system replaces its stub when ready. Each person works in their own folder to avoid merge conflicts.

**Dev 1 (critical path, starts now)**: mechanics 1, 2, 3, 4
- project setup, shared interfaces and stubs
- placeholder UI (rectangles, HP bars, SP counter, ability buttons)
- goal: a playable fight on stubs (boss always uses Flying Fists, everything always hits, no dodging)

**Dev 2 (in parallel, mostly pure C# logic)**: mechanics 5, 6, 7, 8, 9
- order: status effects, stat modifiers, cleanse, boss AI (replaces the stub), then dodge & parry
- the logic parts are testable on their own against the interfaces and never wait on the UI
- dodge & parry is the only real-time part (input + animation timing), so it comes last

**Designer (later, after the art)**: mechanics 10, 11, 12, 13
- order: hit/miss (replaces the "always hit" stub), elemental weakness, Thermal Shock (needs 5), parry chain (needs 9)
- these are small rules inside the damage pipeline; none of them block the game

Dependencies:

```
Dev 1:    [1 turn loop] -> [2 SP] -> [3 damage] -> [4 phases]
Dev 2:          [5 status] -> [6 stat mods] -> [7 cleanse] -> [8 boss AI] -> [9 dodge & parry]
Designer:                     [10 hit/miss] -> [11 elements] -> [12 Thermal Shock] -> [13 parry chain]
                                                                 (needs 5)            (needs 9)
```

If we fall behind, cut in this order: parry chain, then Thermal Shock. Everyone still keeps at least 3 mechanics.

NOTE: careful at the number of features of the game or we'll end up over engineering it.
