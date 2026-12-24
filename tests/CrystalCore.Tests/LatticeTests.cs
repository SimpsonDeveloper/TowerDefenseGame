using System;
using System.Collections.Generic;
using System.Linq;
using towerdefensegame.scripts.towers.crystal.core;
using Xunit;

namespace towerdefensegame.tests.crystal;

/// <summary>
/// Pure topology — no compiling. Everything the compiler relies on being true of the graph
/// before it starts routing.
/// </summary>
public class LatticeTests
{
    [Fact]
    public void OrientationIsTheSlots_NotAToggle()
    {
        // bipartite by construction: parity of (row + col) fixes split/merge arity
        Assert.Equal(Orientation.Up, new CellCoord(2, 0).Orient);
        Assert.Equal(Orientation.Down, new CellCoord(2, 1).Orient);

        foreach (CellCoord slot in Lattice.OutSlots(new CellCoord(2, 0)))
            Assert.Equal(Orientation.Down, slot.Orient);
        foreach (CellCoord slot in Lattice.InSlots(new CellCoord(2, 1)))
            Assert.Equal(Orientation.Up, slot.Orient);
    }

    [Fact]
    public void RowGrowsUpward_WithTheFlow()
    {
        // ▲ pulls from the row BELOW, ▽ pushes to the row ABOVE — so a taller lattice never
        // needs negative rows.
        Assert.Equal(new CellCoord(1, 0), Lattice.InSlots(new CellCoord(2, 0)).Single());
        Assert.Equal(new CellCoord(3, 1), Lattice.OutSlots(new CellCoord(2, 1)).Single());
    }

    [Fact]
    public void Height_SeparatesTheTwoOrientationsInsideABand()
    {
        // a ▲ stands on its band's lower line, the ▽s beside it hang from the upper one
        Assert.True(new CellCoord(0, 0).Height < new CellCoord(0, 1).Height);   // ▲(0) < ▽(0)
        Assert.True(new CellCoord(0, 1).Height < new CellCoord(1, 1).Height);   // ▽(0) < ▲(1)
    }

    [Fact]
    public void FlowOrder_PutsEveryInNeighbourBeforeItsCell()
    {
        // THE precondition of the routing sweep: it reads energy[upstream] while computing
        // `cell`, so every in-neighbour must already be done. Height strictly increases along
        // every edge, which is what makes this hold.
        Lattice lat = new Lattice();
        lat.Place(0, 2, CrystalKind.Ruby);       // ▲ source
        lat.Place(0, 1, CrystalKind.Sapphire);   // ▽
        lat.Place(0, 3, CrystalKind.Sapphire);   // ▽
        lat.Place(1, 1, CrystalKind.Emerald);    // ▲
        lat.Place(1, 3, CrystalKind.Emerald);    // ▲
        lat.Place(1, 2, CrystalKind.Sapphire);   // ▽ merge

        Dictionary<int, int> position = new();   // Cell.Id → its place in the walk
        IReadOnlyList<Cell> order = lat.FlowOrder();
        for (int i = 0; i < order.Count; i++) position[order[i].Id] = i;

        foreach (Cell cell in lat.Cells)
        foreach (Cell upstream in lat.InNeighbors(cell))
            Assert.True(position[upstream.Id] < position[cell.Id],
                $"{upstream} must be routed before {cell}");
    }

    [Fact]
    public void FlowOrder_IsBottomToTop_UpBeforeDownInARow()
    {
        // a ▲ feeds the ▽s in its OWN row, so it must be processed first
        Lattice lat = new Lattice();
        Cell split = lat.Place(0, 0, CrystalKind.Ruby);        // ▲, row 0
        Cell merge = lat.Place(0, 1, CrystalKind.Sapphire);    // ▽, row 0 — fed by the ▲ beside it
        Cell above = lat.Place(1, 1, CrystalKind.Emerald);     // ▲, row 1

        int[] order = lat.FlowOrder().Select(cell => cell.Id).ToArray();

        Assert.Equal(new[] { split.Id, merge.Id, above.Id }, order);
    }

    [Fact]
    public void TerminalsArePredicates_NotState()
    {
        // source ⟺ nothing feeds it; sink ⟺ it feeds nothing. Nothing to set, nothing to toggle.
        Lattice lat = new Lattice();
        Cell a = lat.Place(0, 0, CrystalKind.Ruby);       // leaf input
        Cell b = lat.Place(0, 1, CrystalKind.Sapphire);   // interior
        Cell c = lat.Place(1, 1, CrystalKind.Emerald);    // leaf output

        Assert.True(lat.IsSource(a));
        Assert.False(lat.IsSink(a));      // a feeds b
        Assert.False(lat.IsSource(b));
        Assert.False(lat.IsSink(b));
        Assert.False(lat.IsSource(c));    // c is fed by b
        Assert.True(lat.IsSink(c));

        Assert.Equal(new[] { a }, lat.Sources());
        Assert.Equal(new[] { c }, lat.Sinks());
    }

    [Fact]
    public void LoneCrystal_IsBothSourceAndSink()
    {
        Lattice lat = new Lattice();
        Cell lone = lat.Place(0, 0, CrystalKind.Ruby);

        Assert.True(lat.IsSource(lone));
        Assert.True(lat.IsSink(lone));
    }

    [Fact]
    public void PlacingTwice_Throws()
    {
        Lattice lat = new Lattice();
        lat.Place(0, 0, CrystalKind.Ruby);

        Assert.Throws<InvalidOperationException>(() => lat.Place(0, 0, CrystalKind.Quartz));
    }

    // ---- one piece ----

    [Fact]
    public void TheFirstCrystalGoesAnywhere_TheRestMustTouchOne()
    {
        Lattice lattice = new(LatticeMask.Filled(rows: 3, cols: 5));
        Assert.True(lattice.CanJoin(1, 3));

        lattice.Place(0, 0, CrystalKind.Ruby);
        Assert.True(lattice.CanJoin(0, 1));
        Assert.False(lattice.CanJoin(0, 2));   // meets it only through an empty slot
        Assert.False(lattice.CanJoin(1, 1));   // meets it only at a corner
        Assert.False(lattice.CanJoin(0, 0));   // taken
    }

    [Fact]
    public void ACrystalThatHoldsOthersOnCannotComeOut()
    {
        Lattice lattice = new(LatticeMask.Filled(rows: 2, cols: 5));
        for (int col = 0; col < 3; col++) lattice.Place(0, col, CrystalKind.Ruby);

        Assert.False(lattice.CanTakeOut(0, 1));
        Assert.True(lattice.CanTakeOut(0, 0));
        Assert.True(lattice.CanTakeOut(0, 2));
        Assert.True(lattice.IsOnePiece);

        lattice.Remove(0, 1);
        Assert.False(lattice.IsOnePiece);
    }
}
