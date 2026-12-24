using Godot;
using towerdefensegame.scripts.terrain;

namespace towerdefensegame.scripts.world;

/// <summary>
/// What is past the edge of the pocket dimension. A placeholder until the terrain gets its own round:
/// one rectangle with a shader, cut to the size of the ground.
/// </summary>
public partial class PocketEdge : ColorRect
{
    [Export] public ChunkManager Chunks { get; set; }

    /// <summary>Pixels of void drawn past each side: as far as the camera can see.</summary>
    [Export] public float Margin { get; set; } = 2400f;

    public override void _Ready()
    {
        float chunk = Chunks.CoordConfig.ChunkSizeTiles * Chunks.CoordConfig.TilePixelSize;
        Vector2 from = (Vector2)Chunks.BoundsMin * chunk;
        Vector2 to = (Vector2)(Chunks.BoundsMax + Vector2I.One) * chunk;

        Position = from - Vector2.One * Margin;
        Size = to - from + Vector2.One * (2 * Margin);
        ShaderMaterial shader = (ShaderMaterial)Material;
        shader.SetShaderParameter("rect_size", Size);
        shader.SetShaderParameter("margin", Margin);
    }
}
