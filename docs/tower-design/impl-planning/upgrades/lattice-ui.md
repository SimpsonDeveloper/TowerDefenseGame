# Lattice UI + Template Editor

The player-facing (and dev-facing) surface for **building and examining** a crystal
lattice — the in-game successor to `../../playground/archive/dataflow-playground.html`. Roadmap item **3**.
Depends on the compiler core + op-flow (items 1–2 — its live preview *is* the compiler, payload included).

Two surfaces share one renderer and one compiler:

1. **In-game builder** — the player edits a tower's lattice during play.
2. **Template editor** — a design/dev tool for authoring lattice *shapes* and default
   crystal configs that tower types load as their starting layout. (Tower types are out of
   scope; the editor that produces their defaults is in scope.)

**Status: built.** Renderer, click-to-build, mask painting, the live compile overlay, template
save/load, and the in-world route to it all: **Edit Crystals** in the placement panel, then click
a tower to open its lattice full-screen with the battle paused. The standalone dev scene
(`scenes/crystal_lattice_editor.tscn`) is the same editor with its own scratch lattice.

| | where |
|---|---|
| shape (`LatticeMask`), geometry, framing + hit test, save format (`LatticeSnapshot`) | `scripts/towers/crystal/core/` — engine-free, 71 tests |
| renderer, interactions, palette, readout, `.tres` shell | `scripts/towers/crystal/ui/` — Godot |

The split is the point: everything that can be wrong about a *coordinate* is tested headless,
and the Godot classes are left holding draw calls.

---

## 1. What differs from the playground

The playground assumed a fixed, fully-uniform grid where every cell is placeable. The real
lattice is not:

- **Size is not static** — lattices grow (investment axis: buy cells).
- **Not every cell is usable** — some grid slots are permanently blocked.
- **Uneven perimeter** — the usable region is a **contour**, not a rectangle; non-uniform
  shape.

So the UI must render an **arbitrary set of triangular cells** (a mask over the grid), not a
filled block. The playground's algorithm ports; its grid assumptions do not.

`LatticeMask` is that set — coordinates plus `Allow` / `Block`, nothing else. Growth (buying a
cell) is one `Allow`; the contour is however you paint it. Blocking a slot does **not** demolish
a crystal already standing there: the mask says what *may* be built, not what is.

---

## 2. Renderer

- Triangular-grid draw: cells as up/down triangles, one crystal glyph each, edges as the
  interaction sites. Coordinates are the core's `(row, col)` — no second scheme.
  `LatticeGeometry` turns one into corners, a centre, or the reverse (point → cell), and
  `LatticeCamera` fits the whole thing into a rectangle. Both are engine-free, so the click path
  is unit-tested rather than eyeballed.
- **Lattice space has y growing upward** with the flow, matching `row`; view space grows
  downward. The flip happens once, in `LatticeCamera`. The tests assert a cell higher in the
  flow draws nearer the top.
- **Live compile overlay**, mirroring the playground trace: per-edge energy, combo op +
  multiplier, weapon energy, sinks, debt, and **illegal-build flags**.
- Same `CompileResult` the runtime fires — the preview is truthful by construction.

---

## 3. In-game builder — interactions

- Place / remove a crystal in a **usable, empty** cell; blocked cells reject placement.
- Set a cell's role by geometry (▲ up = split, ▽ down = merge) — orientation is the slot's,
  not a toggle.
- **Terminals are automatic** — the builder does **not** set them. Sources (leaf-input
  crystals) and sinks (leaf-output crystals) are derived from geometry on every edit and always
  on; the UI only *displays* them (green/orange, S#/T#). No weights — the core splits equally
  across sources (`compiler-core.md` §2–§3).
- Show what the current build fires before committing; block or warn on illegal / over-budget
  builds (impact-count cap is a later axis).

---

## 4. Template editor — extra powers

Everything the builder does, plus **authoring the mask itself**:

- ✅ Paint which grid slots are **usable / blocked**; sculpt the perimeter contour. One toggle on
  `LatticeView` — left click allows a slot, right click blocks it, and a band of off-mask grid is
  drawn around the contour so it can be grown outward.

  Blocking a slot **also removes whatever stood there**, via `Lattice.Block` — shape edits go
  through the lattice, never the mask, so the two can never disagree. That makes a crystal on a
  blocked slot as unexpressible as an off-mask `Place`, and nothing downstream needs to check for
  one. `LatticeMask.Allow`/`Block` remain for *building* a mask, before a lattice owns it.
- ✅ Save a `{ mask, default crystals }` bundle as a **template** (`CrystalTemplate`, a
  `[GlobalClass]` Resource). Name it, Save…/Load… to `res://resources/crystal_templates/`.

  ~~`default sites`~~ was in this list and is **gone**. It dates from the model where terminals
  were user-set and edges were interaction points; under auto-terminals there is nothing per-site
  to store. Same category as `lostEnergy` — a field that could only ever be empty.

  A template is **authored, ships in `res://`, and is read-only at runtime**. It is deliberately
  *not* a save-game: a player's evolving lattice is separate state, because writing it back over
  the template would destroy the thing "reset to default" resets to. The two share this
  serialization and nothing else — runtime saving is out of scope until a tower owns a lattice.

  All of it is `LatticeSnapshot` (engine-free, tested): two `(row, col)`-sorted lists, so the
  same lattice always writes the same file and a diff shows a real edit. `CrystalTemplate` is the
  `.tres` shell and holds no rules.
- Tower types (later, out of scope) reference a template as their default configuration.
- ✅ Round-trips for validation, so a shipped template is always legal. Thinner than it sounds:
  auto-terminals already made most illegal states unbuildable, so what a hand-edited `.tres` can
  still get wrong is **a crystal outside the mask**, **two crystals in one slot**, or an unknown
  crystal kind. Loading refuses rather than half-applying. Over-budget is deliberately *not* a
  template problem — that is a fact about a lattice paired with a core energy, and a template
  does not know which tower will load it.

---

## 5. Reuse

- Compiler: `../upgrades/compiler-core.md` (unchanged — UI feeds it a `Lattice`).
- Placement/footprint patterns from `TowerPlacementManager` for the in-world side.
- ✅ Template as a `[GlobalClass]` Resource, edited in the tool. A tower loads the one
  its `TowerDef` names.
- ✅ **Two screens, one compiler.** `CrystalLatticeEditor` is the development tool: standalone, paints
  masks, saves templates, prints the trace. `TurretEditor` is what the player opens: `LatticeBoard`
  draws the crystals, `ComboGuide` explains the combos in plain words, `ReadyBuild` offers builds.
