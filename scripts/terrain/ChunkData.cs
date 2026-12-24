using Godot;

namespace towerdefensegame.scripts.terrain;

/// <summary>
/// The ground of one chunk. Generated on a background thread and then applied on the main thread.
/// </summary>
public class ChunkData
{
    /// <summary>The chunk coordinate (not tile coordinate).</summary>
    public Vector2I ChunkCoord { get; }

    /// <summary>World tile of the top left corner.</summary>
    public int StartX { get; }
    public int StartY { get; }

    /// <summary>Size in tiles.</summary>
    public int Width { get; }
    public int Height { get; }

    /// <summary>The chunk's picture, RGBA. Painted by <see cref="TerrainPainter.Paint"/>.</summary>
    public byte[] Pixels { get; set; }

    /// <summary>Which map this belongs to; see <c>ChunkManager.ClearAllChunks</c>.</summary>
    public int Map { get; set; }

    // One tile more on every side, so the edge tiles can be drawn knowing what they border on.
    private readonly TerrainType[,] _types;

    public ChunkData(Vector2I chunkCoord, int startX, int startY, int width, int height)
    {
        ChunkCoord = chunkCoord;
        StartX = startX;
        StartY = startY;
        Width = width;
        Height = height;
        _types = new TerrainType[width + 2, height + 2];
    }

    /// <summary>By tile within the chunk, from -1 up to and including the width or height.</summary>
    public TerrainType this[int x, int y]
    {
        get => _types[x + 1, y + 1];
        set => _types[x + 1, y + 1] = value;
    }
}
