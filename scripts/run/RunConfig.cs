using Godot;
using Godot.Collections;
using towerdefensegame.scripts.run.core;
using towerdefensegame.scripts.world.enemies;

namespace towerdefensegame.scripts.run;

/// <summary>Everything about a run that is a number or a list: its versions, its waves, its enemies.</summary>
[GlobalClass]
public partial class RunConfig : Resource
{
    [Export] public Array<RunVersion> Versions { get; set; } = new();

    /// <summary>How many of each crystal the player starts with.</summary>
    [Export] public int StartingCrystals { get; set; } = 3;

    /// <summary>Which enemy fills each role.</summary>
    [ExportGroup("Enemies")]
    [Export] public EnemyType Swarm { get; set; }
    [Export] public EnemyType Line { get; set; }
    [Export] public EnemyType Brute { get; set; }
    [Export] public EnemyType Boss { get; set; }

    [ExportGroup("Waves")]
    /// <summary>Clear this wave to win.</summary>
    [Export] public int FinalWave { get; set; } = 20;
    /// <summary>Seconds between waves.</summary>
    [Export] public float WaveInterval { get; set; } = 30f;

    public WaveTuning Tuning => new(FinalWave: FinalWave);

    public EnemyType TypeFor(WaveRole role) => role switch
    {
        WaveRole.Swarm => Swarm,
        WaveRole.Line => Line,
        WaveRole.Brute => Brute,
        _ => Boss,
    };
}
