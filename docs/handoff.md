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
| – | Interactive ops | None of the 14 built |
| 5a | Wards (player-placed paths) | Placement, routing, preview and enemies walking the route built |
| 5 | Mind-driven deviation | Not built. The Mind meter exists and drains |
| 6 | Delivery shapes, impact cap, investment axes | Later |

The last session (November 7) fixed a crash after a turret is destroyed, built the route follower,
fixed the kinked nav paths and the missing rebake on destroy, measured aggro to a turret's edge,
and added number-key build modes. It ended after "works. I can use this UI better. commit it", with
no next task named.

## 2. What to do next

*(Inferred from the roadmap and the gaps in the code.)*

1. **Mind deviation.** The wards exist to serve it and everything it needs is now in place. The math
   is decided: `p = Pmax · (Mind / MindMax)`, rolled at intervals, skipped while frozen. It needs a
   fourth `RouteCursor` stage for an enemy that has left the route and must not rejoin.
   See [illusion.md](tower-design/effect-vocab/vocab-overview/illusion.md) and
   [paths.md](tower-design/impl-planning/combat/paths.md) §7–§9.
2. **First interactive ops.** Frostburn, Flareup, Dissolve, Detonate and Short-circuit look possible
   on the current pipeline. Shatter needs the conflict in §3 settled first. The rest need new
   machinery:

   | Op | Missing piece |
   |---|---|
   | Fire / Frost / Acid Arc, Hex | Reaching several enemies |
   | Focus | A targeting hook |
   | Accelerant | A tick-rate role |
   | Weather | A state-removal event |
   | Numb | The Mind-to-freeze-threshold curve |

3. **A lose condition.** `Core` raises `Fallen` and nothing listens.

## 3. Open decisions

- **Is a Mind-0 enemy always railroaded?** If so, draining Mind at the entrance makes a huge ward
  maze a free, endless gauntlet, and only a cost can limit it. You leaned towards ward cost plus
  upkeep (options A and E in `paths.md` §6) and chose to note it and move on.
- **What does Shatter spend?** Its doc bursts on the chill stacks held while frozen. `Chill` spends
  the threshold stacks when it freezes, leaving only the overstack, so a freeze with no excess would
  give a burst of about zero. Found while writing this; it needs a ruling before Shatter is built.
- **Economy.** `TowerDef.Cost` exists but nothing charges it, so turrets are free as well as wards.
  `paths.md` §6 assumes otherwise.
- **Conditional branches at splits.** You raised these as a future idea. The agreed model is that a
  cut edge counts as not productive, so all energy goes down the branch taken.
- **Tuning.** Every `*Tuning` value in `scripts/combat/core/ops/` is a placeholder.

## 4. How it works

**Lattice to shot.** Each tower owns a triangle lattice. Energy flows upward from the core: ▲ splits
it, ▽ merges it, and each crystal draws its cost on the way through. Two crystals adjacent in the
flow produce an op, scaled by the energy arriving at the downstream one. Sources and sinks are
automatic, at leaf crystals only, with equal shares. The result is an ordered list: lowest crystal
first, then leftmost.

**Shot to enemy.** `TurretTower.ShotLanded` carries the compiled result to `EnemyStateComponent`,
which applies the ops in order within one frame. Consumers run here, never in the compiler. An op
with no handler does nothing.

**Enemy movement.** Enemies head for the core and break off for a turret whose edge is within 240px.
With wards laid, they join at the far end, walk inward and ignore turrets.

| Area | Path |
|---|---|
| Compiler, lattice, geometry (engine-free) | `scripts/towers/crystal/core/` |
| Lattice editor and drawing | `scripts/towers/crystal/ui/` |
| Ops and resolution (engine-free) | `scripts/combat/core/` |
| Enemy meters and bars | `scripts/combat/`, `scripts/components/` |
| Wards and route cursor | `scripts/world/paths/` |
| Enemy targeting | `scripts/world/enemies/targeting/` |
| Build modes and hint | `scripts/towers/TowerPlacementManager.cs`, `TowerPlacementUI.cs` |
| Core structure | `scripts/world/structures/Core.cs` |
| Tests | `tests/CrystalCore.Tests/` |

**Running it.** The main scene is `scenes/main_scene.tscn`. Godot 4.5.1 .NET is in `C:\Godot\`, not
on PATH. **Tab** swaps between the overworld and the pocket dimension. In the pocket:

| Key | Mode | Left click | Right click |
|---|---|---|---|
| 1 or Escape | Pan | drag to pan | – |
| 2 | Turrets (again for the next type) | place | destroy |
| 3 | Edit crystals | open a tower's lattice | – |
| 4 | Wards | lay | lift |

You asked for wards on 3. They ended up on 4 because Edit took 3.

New turrets load `resources/crystal_templates/turret_starter.tres` (Ruby, Ruby, Sapphire). To test
an op, change that template. Tests run with `dotnet test tests/CrystalCore.Tests`.

To build, run and play the game unattended, use the harness in [playtest.md](playtest.md).

## 5. Decisions to keep

**Design**
- Op behaviour belongs to the op. The lattice forwards ops and never changes the gun's damage. You
  had a damage-from-energy factor removed as scope you never asked for.
- Crystal facets are gone. Effects come only from combos, and `combo-matrix.md` is the source of
  truth for which pair makes which op.
- Delivery (nova, beam, field) belongs to tower types, not crystals.
- Direction within a pair does not matter.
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
| `impl-planning/combat/paths.md` | §6 says wards are the only free thing |
| Memory: enemy pathfinding, island index | Name files that no longer exist, such as `EnemyNavAgentController.cs` and `TowerIslandIndex.cs` |
| Memory: inventory system | Names removed files, such as `HitBoxComponent.cs` |
| Memory: pocket dimension | Names the deleted `pocket_dimension.tscn` and a 32×32-chunk size; it is now 4×4 |
| Memory: lattice UI | Its summary says partly built; item 3 is complete |

`docs/tower-design/playground/archive/` is the old browser prototype, kept for reference only.
