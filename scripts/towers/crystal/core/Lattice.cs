using System;
using System.Collections.Generic;
using System.Linq;

namespace towerdefensegame.scripts.towers.crystal.core;

/// <summary>
/// The compiler's whole input: which slots hold crystals. Everything else about the graph —
/// orientation, adjacency, which crystals are terminals, what order to walk them in — is a
/// question you ask the lattice, never a value the caller supplies.
///
/// Adjacency (flow runs upward = toward larger rows):
///   ▲(r,c)  IN  = (r-1, c)                 OUT = (r, c-1), (r, c+1)
///   ▽(r,c)  IN  = (r, c-1), (r, c+1)       OUT = (r+1, c)
/// One cell's OUT slot is always its neighbour's IN slot, and every neighbour is the opposite
/// orientation, so the bipartite rule and the ▲ 1→2 / ▽ 2→1 arities hold by construction.
/// </summary>
public sealed class Lattice
{
    private readonly Dictionary<CellCoord, Cell> _byCoord = new();
    private readonly List<Cell> _cells = new();

    /// <summary>Ids are handed out once and never reused, so a removal cannot alias a live
    /// <c>Cell.Id</c> still keyed in a cached <see cref="CompileResult"/>.</summary>
    private int _nextId;

    /// <param name="mask">
    /// The shape this lattice is allowed to fill (`lattice-ui.md` §1). <c>null</c> means
    /// unrestricted — the whole infinite grid — which is what the compiler's own tests want.
    /// </param>
    public Lattice(LatticeMask mask = null) => Mask = mask;

    /// <summary>Which slots exist at all, or <c>null</c> for an unmasked lattice.</summary>
    public LatticeMask Mask { get; }

    public IReadOnlyList<Cell> Cells => _cells;

    /// <summary>
    /// Whether a crystal may go here: the slot is on the mask and nothing is in it yet. The
    /// predicate a UI asks before accepting a click — <see cref="Place"/> throws on the same
    /// conditions, so an off-mask or double-placed crystal is not expressible.
    /// </summary>
    public bool CanPlace(int row, int col)
    {
        CellCoord coord = new CellCoord(row, col);
        return IsUsable(coord) && !_byCoord.ContainsKey(coord);
    }

    /// <summary>Place a crystal. Throws if the slot is blocked or already taken.</summary>
    public Cell Place(int row, int col, CrystalKind kind)
    {
        CellCoord coord = new CellCoord(row, col);
        if (!IsUsable(coord))
            throw new InvalidOperationException($"Cell ({row},{col}) is not part of this lattice.");
        if (_byCoord.ContainsKey(coord))
            throw new InvalidOperationException($"Cell ({row},{col}) already holds a crystal.");

        Cell cell = new Cell(_nextId++, coord, kind);
        _byCoord[coord] = cell;
        _cells.Add(cell);
        return cell;
    }

    /// <summary>
    /// Take a crystal back out. Returns whether one was there. Its neighbours need no fixing up —
    /// adjacency is read from the coordinates each time, so the graph simply loses those edges.
    /// </summary>
    public bool Remove(int row, int col)
    {
        if (!_byCoord.TryGetValue(new CellCoord(row, col), out Cell cell)) return false;

        _byCoord.Remove(cell.Coord);
        _cells.Remove(cell);
        return true;
    }

    public Cell At(int row, int col) =>
        _byCoord.TryGetValue(new CellCoord(row, col), out Cell cell) ? cell : null;

    private bool IsUsable(CellCoord coord) => Mask == null || Mask.IsUsable(coord);

    // ---- shape ------------------------------------------------------------------------------

    /// <summary>
    /// Open a slot — sculpting a template's contour, or buying a cell in play. Returns whether
    /// the shape changed.
    /// </summary>
    public bool Allow(int row, int col)
    {
        RequireMask();
        if (Mask.IsUsable(row, col)) return false;
        Mask.Allow(row, col);
        return true;
    }

    /// <summary>
    /// Close a slot, taking out whatever stood there. Returns whether the shape changed.
    ///
    /// The demolition is the point: <see cref="Mask"/> and the crystals in it are kept in step
    /// here so a crystal on a blocked slot is never expressible, exactly as an off-mask
    /// <see cref="Place"/> is not. Everything downstream — compiling, saving, drawing — can then
    /// take the two as agreeing instead of each re-checking.
    /// </summary>
    public bool Block(int row, int col)
    {
        RequireMask();
        if (!Mask.IsUsable(row, col)) return false;
        Mask.Block(row, col);
        Remove(row, col);
        return true;
    }

    private void RequireMask()
    {
        if (Mask == null)
            throw new InvalidOperationException("This lattice has no mask, so it has no shape to edit.");
    }

    // ---- topology -------------------------------------------------------------------------

    /// <summary>Slots that feed this one, whether or not a crystal sits there.</summary>
    public static IEnumerable<CellCoord> InSlots(CellCoord c) => c.IsUp
        ? new[] { new CellCoord(c.Row - 1, c.Col) }
        : new[] { new CellCoord(c.Row, c.Col - 1), new CellCoord(c.Row, c.Col + 1) };

    /// <summary>Slots this one feeds, whether or not a crystal sits there.</summary>
    public static IEnumerable<CellCoord> OutSlots(CellCoord c) => c.IsUp
        ? new[] { new CellCoord(c.Row, c.Col - 1), new CellCoord(c.Row, c.Col + 1) }
        : new[] { new CellCoord(c.Row + 1, c.Col) };

    /// <summary>Crystals handing energy up to this one.</summary>
    public IReadOnlyList<Cell> InNeighbors(Cell cell) => Placed(InSlots(cell.Coord));

    /// <summary>Crystals this one hands energy up to.</summary>
    public IReadOnlyList<Cell> OutNeighbors(Cell cell) => Placed(OutSlots(cell.Coord));

    private List<Cell> Placed(IEnumerable<CellCoord> slots)
    {
        List<Cell> found = new(2);
        foreach (CellCoord slot in slots)
            if (_byCoord.TryGetValue(slot, out Cell cell))
                found.Add(cell);
        return found;
    }

    // ---- one piece ------------------------------------------------------------------------
    //
    // A turret's crystals must all hang together. Place and Remove do not insist, because a saved
    // lattice is rebuilt in whatever order it was written; whoever edits one asks these first.

    /// <summary>Whether a crystal may be added here: the first anywhere, the rest touching another.</summary>
    public bool CanJoin(int row, int col)
    {
        CellCoord coord = new CellCoord(row, col);
        return CanPlace(row, col) && (_cells.Count == 0 || Placed(Touching(coord)).Count > 0);
    }

    /// <summary>Whether the rest would still be in one piece without this crystal.</summary>
    public bool CanTakeOut(int row, int col) => At(row, col) is { } cell && Pieces(without: cell) <= 1;

    public bool IsOnePiece => Pieces(without: null) <= 1;

    private int Pieces(Cell without)
    {
        HashSet<Cell> left = new(_cells);
        if (without != null) left.Remove(without);

        int pieces = 0;
        while (left.Count > 0)
        {
            pieces++;
            Stack<Cell> next = new();
            next.Push(left.First());
            while (next.TryPop(out Cell cell))
                if (left.Remove(cell))
                    foreach (Cell neighbor in Placed(Touching(cell.Coord))) next.Push(neighbor);
        }
        return pieces;
    }

    private static IEnumerable<CellCoord> Touching(CellCoord coord) => InSlots(coord).Concat(OutSlots(coord));

    // ---- terminals (derived, never set) ---------------------------------------------------

    /// <summary>
    /// A crystal is a SOURCE exactly when nothing feeds it — it is a leaf on its input side, so
    /// the core seeds it directly. Not a flag and not a user choice: it is this predicate.
    /// </summary>
    public bool IsSource(Cell cell) => InNeighbors(cell).Count == 0;

    /// <summary>
    /// A crystal is a SINK exactly when it feeds nothing — a leaf on its output side, so its
    /// post-toll energy drains to the weapon. A lone crystal is both source and sink.
    /// </summary>
    public bool IsSink(Cell cell) => OutNeighbors(cell).Count == 0;

    public IReadOnlyList<Cell> Sources() => FlowOrder().Where(IsSource).ToList();

    public IReadOnlyList<Cell> Sinks() => FlowOrder().Where(IsSink).ToList();

    // ---- walk order -----------------------------------------------------------------------

    /// <summary>
    /// Bottom→top, and the only order the routing sweep is valid in: it guarantees every
    /// crystal's in-neighbours come before it. True because a ▲ feeds only the ▽s in its own
    /// row (one half-level up) and a ▽ feeds only the ▲ in the row above (also one half-level
    /// up) — so <see cref="CellCoord.Height"/> strictly increases along every edge.
    /// Ties (same height) are broken leftmost-first for determinism.
    /// </summary>
    public IReadOnlyList<Cell> FlowOrder() => _cells
        .OrderBy(cell => cell.Height)
        .ThenBy(cell => cell.Col)
        .ToList();
}
