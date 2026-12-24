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

    /// <summary>Easiest first.</summary>
    [Export] public Array<RunDifficulty> Difficulties { get; set; } = new();
    /// <summary>The one picked when the game opens.</summary>
    [Export] public int UsualDifficulty { get; set; } = 1;

    /// <summary>How many of each crystal the player starts with.</summary>
    [Export] public int StartingCrystals { get; set; } = 3;
    [Export] public int StartingOre { get; set; } = 9;

    /// <summary>Which enemy fills each role.</summary>
    [ExportGroup("Enemies")]
    [Export] public EnemyType Swarm { get; set; }
    [Export] public EnemyType Line { get; set; }
    [Export] public EnemyType Brute { get; set; }
    [Export] public EnemyType Boss { get; set; }

    [ExportGroup("Waves")]
    /// <summary>Clear this wave to win.</summary>
    [Export] public int FinalWave { get; set; } = 20;
    /// <summary>Seconds between waves on hard.</summary>
    [Export] public float WaveInterval { get; set; } = 30f;

    public WaveTuning TuningFor(RunDifficulty difficulty) => new(FinalWave: FinalWave,
        MostTurretDamage: difficulty.MostTurretDamage, Numbers: difficulty.Numbers, Health: difficulty.Health);

    public EnemyType TypeFor(WaveRole role) => role switch
    {
        WaveRole.Swarm => Swarm,
        WaveRole.Line => Line,
        WaveRole.Brute => Brute,
        _ => Boss,
    };
}
