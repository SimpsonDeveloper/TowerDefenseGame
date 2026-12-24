using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.run.core;

namespace towerdefensegame.scripts.terrain;

/// <summary>
/// The overworld in squares of 64px, wide enough that anything can walk through an open one. Asks the
/// generator rather than the ground, so it can look far past what has been built, and remembers the
/// answers because the terrain never changes.
/// </summary>
public sealed class TerrainSurvey
{
    public const float CellSize = 64f;

    public readonly record struct Square(TerrainType Terrain, bool Open);

    private readonly ChunkManager _chunks;
    private readonly Dictionary<GroundCell, Square> _known = new();

    public TerrainSurvey(ChunkManager chunks)
    {
        _chunks = chunks;
        _chunks.ChunksCleared += _known.Clear;   // the debug view can roll a new map
    }

    public static GroundCell CellAt(Vector2 at) =>
        new(Mathf.FloorToInt(at.X / CellSize), Mathf.FloorToInt(at.Y / CellSize));

    public static Vector2 CentreOf(GroundCell cell) => new((cell.X + 0.5f) * CellSize, (cell.Y + 0.5f) * CellSize);

    public Square At(GroundCell cell)
    {
        if (_known.TryGetValue(cell, out Square known)) return known;

        // Every tile in it: it is four tiles a side, and one rock is enough to snag on.
        int tiles = Mathf.RoundToInt(CellSize / _chunks.CoordConfig.TilePixelSize);
        bool open = true;
        for (int y = 0; y < tiles && open; y++)
            for (int x = 0; x < tiles && open; x++)
                open = !_chunks.TerrainGen.TypeAt(cell.X * tiles + x, cell.Y * tiles + y).HasCollision();

        TerrainType middle = _chunks.TerrainGen.TypeAt(cell.X * tiles + tiles / 2, cell.Y * tiles + tiles / 2);
        return _known[cell] = new Square(middle, open);
    }

    public bool IsOpen(GroundCell cell) => At(cell).Open;
}
