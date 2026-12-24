using System.Linq;
using towerdefensegame.scripts.run.core;
using Xunit;

namespace CrystalCore.Tests;

public class GroundMapTests
{
    // S is the start, # is rock
    private static readonly string[] Walled =
    {
        "..#..",
        "S.#..",
        "..#.#",
        "....#",
    };

    private static GroundMap Flood(string[] rows, int radius = 10)
    {
        int y = System.Array.FindIndex(rows, r => r.Contains('S'));
        return GroundMap.Flood(new GroundCell(rows[y].IndexOf('S'), y), radius,
            c => c.Y >= 0 && c.Y < rows.Length && c.X >= 0 && c.X < rows[0].Length && rows[c.Y][c.X] != '#');
    }

    [Fact]
    public void GoesAroundWalls()
    {
        GroundMap map = Flood(Walled);
        Assert.Equal(7, map.StepsFrom(new GroundCell(3, 1)));      // 3 across, but down and round
        Assert.False(map.Reaches(new GroundCell(2, 1)));
    }

    [Fact]
    public void SealedGroundIsNotReached()
    {
        GroundMap map = Flood(new[] { "S.#.", "..#.", "..#." });
        Assert.All(map.Cells, c => Assert.True(c.X < 2));
    }

    [Fact]
    public void EveryStepHomeIsOneCloser()
    {
        GroundMap map = Flood(Walled);
        foreach (GroundCell cell in map.Cells.Where(c => c != map.Origin))
            Assert.Equal(map.StepsFrom(cell) - 1, map.StepsFrom(map.TowardOrigin(cell)!.Value));
    }

    [Fact]
    public void PathRunsFromOriginToTheCell()
    {
        GroundMap map = Flood(Walled);
        GroundCell goal = new(4, 0);
        var path = map.PathTo(goal);
        Assert.Equal(map.Origin, path[0]);
        Assert.Equal(goal, path[^1]);
        Assert.Equal(map.StepsFrom(goal) + 1, path.Count);
    }

    [Fact]
    public void StaysInsideTheRadius() =>
        Assert.Equal(25, GroundMap.Flood(new GroundCell(0, 0), 2, _ => true).Cells.Count);

    /// <summary>Hugging a wall used to leave a map of one cell: nothing spawned and hunters gave up.</summary>
    [Fact]
    public void StartingAgainstRockStillFindsTheOpen()
    {
        bool Open(GroundCell c) => c.X >= 2 && c.X < 6 && c.Y is >= 0 and < 4;
        GroundMap map = GroundMap.Flood(new GroundCell(0, 1), 10, Open);

        Assert.True(map.Reaches(new GroundCell(5, 3)));
        Assert.Equal(new GroundCell(0, 1), map.PathTo(new GroundCell(5, 3))[0]);
        Assert.Equal(2, map.NearestOpen()?.X);
    }
}
