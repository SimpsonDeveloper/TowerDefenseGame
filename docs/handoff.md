# Handoff: crystal towers, combat and wards

Written 2026-12-23 to replace a lost working session (`3e828987`, June 6 to November 7, 2026).

**Sources:** the 441 prompts saved from that session, the git history, the design docs, the memory
notes and the code at `97bb11d`. The assistant's replies are gone, so reasoning that only ever
appeared in a reply is not here. Points marked *(inferred)* are conclusions, not recorded decisions.

---

## 1. Where things stand

Roadmap items 1–4 are built and item 5 is partly built. Everything is committed and pushed to
`origin/master`. The 139 engine-free tests pass. The game itself was not run while writing this.

| # | Item | State |
|---|---|---|
| 1 | Compiler core | Built |
| 2 | Op-flow (ordered shot) | Built |
| 3 | Lattice UI and template editor | Built |
| 4 | Primitive ops | Built: all 7 |
| – | Interactive ops | Built: all 14 |
| 5a | Wards (player-placed paths) | Placement, routing, preview and enemies walking the route built |
| 5 | Mind-driven deviation | Built |
| 6 | Delivery shapes, impact cap, investment axes | Later |

The last session (November 7) fixed a crash after a turret is destroyed, built the route follower,
fixed the kinked nav paths and the missing rebake on destroy, measured aggro to a turret's edge,
and added number-key build modes. It ended after "works. I can use this UI better. commit it", with
no next task named.

## 2. What to do next

The current direction is in [vision.md](vision.md). Nothing is left over from roadmap items 1–5.

## 3. Open decisions

- **Conditional branches at splits.** You raised these as a future idea. The agreed model is that a
  cut edge counts as not productive, so all energy goes down the branch taken.
- **How often a good player should win.** Bots on hard, 2026-12-24, trail catching even enemies already after a
  turret: a well-placed trail won 15 of 16, as many wards close in among the turrets 9 of 16, as many behind them
  2 of 16, no wards 2 of 16. Close in is fair placement, not bad: bad is a trail enemies do not cross.
  Before that rule: 13, 5 and 1, and those skipping exploring, crystals or variety 0 of 8. The dial is `WaveTuning.MostTurretDamage`.
  With ore and the new ground, crystals dropping 1–2: the same good bot 4 of 4, staying home 0 of 4, one build
  everywhere 0 of 4 (no wards 0 of 16 while they still dropped 2–3). Crystals still pile up unused late on.
- **Difficulty levels** are `RunDifficulty` resources in `run_config.tres`. A bot playing like a beginner
  (`BotNewcomer…`: slow, two colours, wards close in) falls on wave 3 to 4 on hard, 5 to 7 on medium
  and 10 to 14 on easy. The user fell on wave 4 on hard.
- **The best place for a trail** is across the way enemies come, before they reach a turret: the band where turrets shoot (512px from their middle) but do not pull
  enemies in yet (about 365px). `Plans.Well` is a ring there.
- **The core stands in the middle of the pocket** since 2026-12-24 (it was in a corner), so portals open on all
  four sides and none is much further off than another. Bots on hard: the good one 12 of 12, no wards 2 of 8, the
  beginner on medium falls on wave 6 to 11 (8 to 12 before). Tests place things with `play.ByCore`.
- **The opening is the hardest part.** The user's own observation after winning on medium (2026-12-24, 15 minutes):
  nothing stands yet, and it is a rush for ore. Their log agrees: the core lost a quarter in wave 2, with one
  turret up, and nothing after that. 133 crystals were left over. Noted, not to be changed yet.
- **What loses a good run.** Waves are the same every game, so it comes down to having the right colours in
  time. The 2 losses in 16 had 8 crystals in turrets by wave 4, the wins 12. Falling turrets take their
  crystals along, so a run that slips seldom recovers. That is the user's call and stays.
- **Ward upkeep.** Wards cost ore by distance. Whether they should also cost something per wave waits on
  playing it.

- **Crystal lessons.** Crystal practice is free play so far. Agreed next: a few short puzzles in it (a combo,
  energy running dry, setting up and paying off, the right tool for the enemy), and the tutorial pointing to it.

## 4. How it works

**Who did the damage.** `EnemyState` credits everything a shot does to the combo and turret behind it, also when it
comes off later or on another enemy, into the turret's `ShotTally`. The crystal screen shows it since the last
change; the overview (5) compares turrets over this wave and the last. Damage past a kill does not count.

**Lattice to shot.** Each tower owns a triangle lattice. Energy flows upward from the core: ▲ splits
it, ▽ merges it, and each crystal draws its cost on the way through. Two crystals adjacent in the
flow produce an op, scaled by the energy arriving at the downstream one. Sources and sinks are
automatic, at leaf crystals only, with equal shares. The result is an ordered list: lowest crystal
first, then leftmost.

**Shot to enemy.** `TurretTower.ShotLanded` carries the compiled result to `EnemyStateComponent`,
which applies the ops in order within one frame. Consumers run here, never in the compiler. An op
with no handler does nothing.

**Enemy movement.** Enemies head for the core and break off for a turret that comes near; how near is each
kind's `AggroRadius`. With wards laid, they head for the far end. Once they touch the trail, even while after a turret, they walk inward and neither chase nor hit
turrets, unless one sees through the route. Kinds, weaknesses and waves: [enemies.md](enemies.md).

| Area | Path |
|---|---|
| Compiler, lattice, geometry (engine-free) | `scripts/towers/crystal/core/` |
| Player's crystal screen (`TurretEditor`), development editor | `scripts/towers/crystal/ui/` |
| Ops and resolution (engine-free) | `scripts/combat/core/` |
| Enemy meters and bars | `scripts/combat/`, `scripts/components/` |
| Wards and route cursor | `scripts/world/paths/` |
| Enemy targeting | `scripts/world/enemies/targeting/` |
| Build modes and hint | `scripts/towers/TowerPlacementManager.cs`, `TowerPlacementUI.cs` |
| Core structure | `scripts/world/structures/Core.cs` |
| Tests | `tests/CrystalCore.Tests/` |

**Running it.** The main scene is `scenes/main_scene.tscn`. Godot 4.5.1 .NET is in `C:\Godot\`, not
on PATH. **Tab** swaps between the overworld and the pocket dimension, and **N** sends the next wave early. In the pocket:

| Key | Mode | Left click | Right click |
|---|---|---|---|
| 1 or Escape | Pan | drag to pan | – |
| 2 | Turrets (again for the next type) | place | destroy |
| 3 | Crystals | open a turret's crystals (1 and 2 do too) | – |
| 4 | Wards | lay | lift |

You asked for wards on 3. They ended up on 4 because Edit took 3.

New turrets start empty (`resources/crystal_templates/turret_empty.tres`); a lattice icon sits over
one that has no combo. To test an op, play the sandbox, where crystals are free. Tests run with `dotnet test tests/CrystalCore.Tests`.

To build, run and play the game unattended, use the harness in [playtest.md](playtest.md).

**The tutorial.** `Tutorial` runs inside a real run whose waves have not been called. Each step in
`Tutorial.Steps()` has its text, the condition that ends it, and what the arrow points at.

**A run.** `Run` in the main scene owns it: `RunDirector` (title, playing, won, lost), `Purse`
(ore and crystals), `OverworldDirector` (patches, hunters), `RunLog`. Ore pays for turrets, wards and
**charging up** a turret from its lattice screen (more energy, health and one more row). Crystals only
go inside turrets. Neither comes back.

**Ground.** `TerrainMix` picks the ground from three noises (height, ruggedness, crags); `TerrainPainter`
draws it on a worker thread. The pocket has no mix and stays plain.

**Patches.** Eight patches of crystals, one colour each, grow around the player, the scarcest colour first,
so every colour is always on the minimap. Three patches of ore lie on stony ground, where crystals never
grow, and only where three or more lumps fit. `TerrainSurvey` asks the terrain generator what is where, so
patches and the map reach further than the ground that has been built.

**Run logs.** Every run, yours or the bot's, writes one line per wave to
`%APPDATA%\Godot\app_userdata\<project>\runs\`, so two runs can be compared.

**Balance.** `tests/CrystalCore.Tests/Balance/` scores every small lattice against each kind of
enemy. Its tests fail if one lattice is good against all of them, if a combo is good against none, or if
the weakness an enemy shows is not its real one.

## 5. Decisions to keep

**Design**
- Op behaviour belongs to the op. The lattice forwards ops and never changes the gun's damage. You
  had a damage-from-energy factor removed as scope you never asked for.
- Crystal facets are gone. Effects come only from combos, and `combo-matrix.md` is the source of
  truth for which pair makes which op.
- Delivery (nova, beam, field) belongs to tower types, not crystals.
- Direction within a pair does not matter.
- A turret's crystals are one connected piece. No loose crystals.
- Stacks have no cap. Each op's own decay or spend curve limits it.
- The one enemy buff is huddle regen. Purify suppresses it for a time.
- Scramble is meant to be wasted on enemies with no shield. That tradeoff is why it survived.
- Templates are design-time assets, not save games. The mask and lattice always agree.

**Code**
- The compiler, op and route cores stay free of Godot and are covered by tests.
- Meters push change events. Nothing polls.
- `row` grows upward, with the energy flow.
- UI that must work while paused goes under `WhenPaused` in the main scene. A paused
  `SubViewportContainer` forwards no input, so a modal inside one locks itself out.
- The pocket is one nav region. If paths kink again, first check whether it has been split.

**Rejected:** zones, auras and mire; pierce; feedback loops in the lattice; weighted or toggled
sources; crystal topology producing geometry; painted road tiles.

## 6. How you like to work

- Work happens on a feature branch, now `feat/playable-loop`. `master` does not move until something is fully developed and you have
  accepted it.
- Explicit C# types, never `var`.
- UI appearance lives in the theme `.tres`, authored in the Godot editor, not set from code.
- Prefer `[Export]` references and structure visible in the scene tree.
- Build one thing, let you run it, then commit when you say so, with a short message.
- Answer a question before changing code. Do not rush from exploring to implementing.
- Be pragmatic rather than upbeat, and stay inside the scope asked for.
- Docs are short and atomic: one definition per place, say what something is, skip what it is not.

## 7. Stale docs and notes

Trust the code over these until they are fixed.

| Where | Problem |
|---|---|
| `impl-planning/combat/enemy-mind.md` | Says enemies do not follow wards yet and pathing does not exist |
| `impl-planning/combat/primitives.md` | §1 says one op is written; §6 calls the Shield bar future work; §7 lists Mark twice |
| Memory: enemy pathfinding, island index | Name files that no longer exist, such as `EnemyNavAgentController.cs` and `TowerIslandIndex.cs` |
| Memory: inventory system | Names removed files, such as `HitBoxComponent.cs` |
| Memory: pocket dimension | Names the deleted `pocket_dimension.tscn` and a 32×32-chunk size; it is now 4×4 |
| Memory: lattice UI | Its summary says partly built; item 3 is complete |

`docs/tower-design/playground/archive/` is the old browser prototype, kept for reference only.
