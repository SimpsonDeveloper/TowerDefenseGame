using System;
using System.Collections.Generic;

namespace towerdefensegame.scripts.run.core;

/// <summary>A square of ground, in cells.</summary>
public readonly record struct GroundCell(int X, int Y);

/// <summary>
/// Which ground can be walked to from one spot, and the way back to it. A flood fill over a coarse
/// grid: everything reached knows its distance and its next step home, so any number of enemies can
/// find their way from one fill.
/// </summary>
public sealed class GroundMap
{
    private static readonly (int X, int Y)[] Sides = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    private readonly Dictionary<GroundCell, (GroundCell Next, int Steps)> _reached = new();
    private readonly List<GroundCell> _cells = new();
    private bool _startShut;

    public GroundCell Origin { get; }

    /// <summary>Everything reachable, nearest first.</summary>
    public IReadOnlyList<GroundCell> Cells => _cells;

    private GroundMap(GroundCell origin) => Origin = origin;

    /// <summary>
    /// The start is tucked against something, so its own cell is not open and neither may be the
    /// ones beside it. Begin from the closest that are.
    /// </summary>
    private void StepOut(Func<GroundCell, bool> isOpen)
    {
        const int Farthest = 8;
        for (int ring = 1; ring <= Farthest && _cells.Count == 1; ring++)
            for (int dy = -ring; dy <= ring; dy++)
                for (int dx = -ring; dx <= ring; dx++)
                {
                    GroundCell cell = new(Origin.X + dx, Origin.Y + dy);
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring || !isOpen(cell)) continue;
                    _reached[cell] = (Origin, ring);
                    _cells.Add(cell);
                }
        _startShut = true;
    }

    /// <summary>Where to put something standing in the start cell when that is not open ground.</summary>
    public GroundCell? NearestOpen() => _startShut && _cells.Count > 1 ? _cells[1] : null;

    /// <summary>Fill outward from <paramref name="origin"/>, no further than <paramref name="radius"/> cells either way.</summary>
    public static GroundMap Flood(GroundCell origin, int radius, Func<GroundCell, bool> isOpen)
    {
        GroundMap map = new(origin);
        map._reached[origin] = (origin, 0);   // stood on, so reachable whatever it is
        map._cells.Add(origin);
        if (!isOpen(origin)) map.StepOut(isOpen);

        for (int i = 0; i < map._cells.Count; i++)
        {
            GroundCell cell = map._cells[i];
            foreach ((int dx, int dy) in Sides)
            {
                GroundCell side = new(cell.X + dx, cell.Y + dy);
                if (Math.Abs(side.X - origin.X) > radius || Math.Abs(side.Y - origin.Y) > radius) continue;
                if (map._reached.ContainsKey(side) || !isOpen(side)) continue;

                map._reached[side] = (cell, map._reached[cell].Steps + 1);
                map._cells.Add(side);
            }
        }
        return map;
    }

    public bool Reaches(GroundCell cell) => _reached.ContainsKey(cell);

    /// <summary>Steps home, or -1 if it cannot be reached.</summary>
    public int StepsFrom(GroundCell cell) => _reached.TryGetValue(cell, out (GroundCell Next, int Steps) at) ? at.Steps : -1;

    /// <summary>The next cell on the way to the origin, or null off the map.</summary>
    public GroundCell? TowardOrigin(GroundCell cell) => _reached.TryGetValue(cell, out (GroundCell Next, int Steps) at) ? at.Next : null;

    /// <summary>The way from the origin out to a cell, both ends included. Empty if there is none.</summary>
    public IReadOnlyList<GroundCell> PathTo(GroundCell cell)
    {
        List<GroundCell> path = new();
        if (!Reaches(cell)) return path;

        while (cell != Origin)
        {
            path.Add(cell);
            cell = _reached[cell].Next;
        }
        path.Add(Origin);
        path.Reverse();
        return path;
    }
}
