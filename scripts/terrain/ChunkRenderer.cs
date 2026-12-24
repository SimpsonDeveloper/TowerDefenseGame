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
        chunkData.Pixels ??= Paint(chunkData, _simplexGens, CoordConfig);
        _image = Image.CreateFromData(chunkData.Width * VariationsPerAxis, chunkData.Height * VariationsPerAxis,
                                      false, Image.Format.Rgba8, chunkData.Pixels);
        _texture = ImageTexture.CreateFromImage(_image);
        _sprite.Texture = _texture;
        _sprite.Scale = Vector2.One * SubTileSize;

        // Position the sprite in world space
        Position = CoordHelper.TileToWorld(new Vector2I(chunkData.StartX, chunkData.StartY), CoordConfig);
    }

    /// <summary>
    /// The chunk's picture as RGBA bytes, one pixel per sub-tile. Touches no nodes, so chunks are
    /// painted on the worker thread that generates them: on the main thread it cost 10-20 ms each
    /// and the game stuttered whenever the player walked into new ground.
    /// </summary>
    public static byte[] Paint(ChunkData chunk, IReadOnlyDictionary<TerrainType, SimplexGen> gens, CoordConfig coords)
    {
        int per = coords.SubTileVariationsPerAxis;
        byte[] pixels = new byte[chunk.Width * per * chunk.Height * per * 4];
        for (int x = 0; x < chunk.Width; x++)
            for (int y = 0; y < chunk.Height; y++)
                PaintTile(pixels, chunk, x, y, gens, coords);
        return pixels;
    }

    /// <summary>One tile: a square of sub-tiles, each coloured by noise.</summary>
    private static void PaintTile(byte[] pixels, ChunkData chunk, int tileX, int tileY,
                                  IReadOnlyDictionary<TerrainType, SimplexGen> gens, CoordConfig coords)
    {
        TerrainType terrain = chunk.Tiles[tileX, tileY].TerrainType;
        if (!gens.TryGetValue(terrain, out SimplexGen gen)) throw new Exception("Simplex gen not found");

        int variants = terrain.GetVariantCount();
        int per = coords.SubTileVariationsPerAxis;
        Vector2I worldTile = new(chunk.StartX + tileX, chunk.StartY + tileY);

        for (int subX = 0; subX < per; subX++)
        {
            for (int subY = 0; subY < per; subY++)
            {
                Vector2 at = CoordHelper.TileToSubTile(worldTile, new Vector2I(subX, subY), coords);
                Color color = terrain.GetColor(gen.GetVariantIndex(at.X, at.Y, variants));

                int i = ((tileY * per + subY) * chunk.Width * per + tileX * per + subX) * 4;
                pixels[i] = (byte)color.R8;
                pixels[i + 1] = (byte)color.G8;
                pixels[i + 2] = (byte)color.B8;
                pixels[i + 3] = (byte)color.A8;
            }
        }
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
        // Update chunk data
        _chunkData.Tiles[localTileX, localTileY] = new TileInfo(newTerrainType);

        // Update texture for this tile
        PaintTile(_chunkData.Pixels, _chunkData, localTileX, localTileY, _simplexGens, CoordConfig);
        _image.SetData(_image.GetWidth(), _image.GetHeight(), false, Image.Format.Rgba8, _chunkData.Pixels);
        _texture.Update(_image);
    }

    public override void _ExitTree()
    {
        _image?.Dispose();
        _texture?.Dispose();
    }
}
