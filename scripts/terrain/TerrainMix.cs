using Godot;

namespace towerdefensegame.scripts.terrain;

/// <summary>
/// Decides what the ground is from three layers of noise: how high it lies, how rugged the area is, and
/// a fine one that breaks rugged areas into crags. Each runs from about -0.6 to 0.6.
/// </summary>
[GlobalClass]
public partial class TerrainMix : Resource
{
    [ExportGroup("Rugged")]
    [Export] public SimplexGenData Rugged { get; set; }
    [Export] public SimplexGenData Crags { get; set; }
    /// <summary>More rugged than this is stony ground.</summary>
    [Export] public float StoneAbove { get; set; } = 0.18f;
    /// <summary>Crags stand on stony ground where the fine noise is above this.</summary>
    [Export] public float CragAbove { get; set; } = 0.2f;

    [ExportGroup("Height")]
    [Export] public float WaterBelow { get; set; } = -0.4f;
    /// <summary>The beach round every lake.</summary>
    [Export] public float ShoreBelow { get; set; } = -0.33f;
    /// <summary>Lush ground, near water.</summary>
    [Export] public float MeadowBelow { get; set; } = -0.12f;
    [Export] public float SandAbove { get; set; } = 0.3f;

    public TerrainType TypeFor(float height, float rugged, float crag)
    {
        if (height < WaterBelow) return TerrainType.Water;
        if (height < ShoreBelow) return TerrainType.Sand;
        if (rugged > StoneAbove) return crag > CragAbove ? TerrainType.Rock : TerrainType.Stone;
        if (height < MeadowBelow) return TerrainType.Meadow;
        return height > SandAbove ? TerrainType.Sand : TerrainType.Grass;
    }
}
