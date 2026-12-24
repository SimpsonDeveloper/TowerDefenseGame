using System;
using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.terrain;

/// <summary>
/// Renders a chunk using a Sprite2D with a generated texture.
/// </summary>
public partial class ChunkRenderer : Node2D
{
    /// <summary>
    /// Size of each tile in pixels (NxN tile with VxV sub-tiles).
    /// </summary>
    private int TilePixelSize => CoordConfig.TilePixelSize;
    /// <summary>
    /// The number of color variants per tile axis.
    /// </summary>
    private int VariationsPerAxis => CoordConfig.SubTileVariationsPerAxis;
    /// <summary>
    /// The calculated size of a sub-tile.
    /// </summary>
    private int SubTileSize => TilePixelSize / VariationsPerAxis;

    private Sprite2D _sprite;
    private Image _image;
    private ImageTexture _texture;
    private ChunkData _chunkData;
    private Dictionary<TerrainType, SimplexGen> _simplexGens;

    public CoordConfig CoordConfig { get; set; }

    /// <summary>
    /// Lookup from terrain type to its SimplexGen for sub-tile noise sampling.
    /// </summary>
    public Dictionary<TerrainType, SimplexGen> SimplexGens
    {
        get => _simplexGens;
        set => _simplexGens = value;
    }

    /// <summary>
    /// The chunk data this renderer is displaying.
    /// </summary>
    public ChunkData ChunkData => _chunkData;

    public override void _Ready()
    {
        _sprite = new Sprite2D();
        _sprite.Centered = false;  // Position from top-left
        _sprite.TextureFilter = TextureFilterEnum.Nearest;  // Pixel-perfect scaling
        _sprite.ZIndex = -1;
        AddChild(_sprite);
    }

    /// <summary>
    /// Initializes the renderer with chunk data and generates the initial texture.
    /// </summary>
    public void Initialize(ChunkData chunkData)
    {
        _chunkData = chunkData;

        // One image pixel per sub-tile; the sprite scales it up.
        chunkData.Pixels ??= TerrainPainter.Paint(chunkData, _simplexGens, CoordConfig);
        _image = Image.CreateFromData(chunkData.Width * VariationsPerAxis, chunkData.Height * VariationsPerAxis,
                                      false, Image.Format.Rgba8, chunkData.Pixels);
        _texture = ImageTexture.CreateFromImage(_image);
        _sprite.Texture = _texture;
        _sprite.Scale = Vector2.One * SubTileSize;

        // Position the sprite in world space
        Position = CoordHelper.TileToWorld(new Vector2I(chunkData.StartX, chunkData.StartY), CoordConfig);
    }

    /// <summary>
    /// Modifies a tile at the given local tile coordinates.
    /// Updates both the texture and collision.
    /// </summary>
    /// <param name="localTileX">Local tile X coordinate within the chunk</param>
    /// <param name="localTileY">Local tile Y coordinate within the chunk</param>
    /// <param name="newTerrainType">The new terrain type</param>
    public void ModifyTile(int localTileX, int localTileY, TerrainType newTerrainType)
    {
        _chunkData[localTileX, localTileY] = newTerrainType;

        // Its neighbours are drawn with an edge toward it, so they change too.
        for (int x = Math.Max(0, localTileX - 1); x <= Math.Min(_chunkData.Width - 1, localTileX + 1); x++)
            for (int y = Math.Max(0, localTileY - 1); y <= Math.Min(_chunkData.Height - 1, localTileY + 1); y++)
                TerrainPainter.PaintTile(_chunkData.Pixels, _chunkData, x, y, _simplexGens, CoordConfig);
        _image.SetData(_image.GetWidth(), _image.GetHeight(), false, Image.Format.Rgba8, _chunkData.Pixels);
        _texture.Update(_image);
    }

    public override void _ExitTree()
    {
        _image?.Dispose();
        _texture?.Dispose();
    }
}
