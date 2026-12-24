using Godot;

namespace towerdefensegame.scripts.run;

/// <summary>
/// How hard a run is. Hard is the game as designed, everything at 1; the others give more time and
/// send less. Time comes first: most lost runs run out of it, not of crystals.
/// </summary>
[GlobalClass]
public partial class RunDifficulty : Resource
{
    [Export] public string DisplayName { get; set; } = "Hard";

    [ExportGroup("Time")]
    /// <summary>Multiplies the time between waves, and between hunters so a longer wait does not bring more.</summary>
    [Export] public float Pace { get; set; } = 1f;
    /// <summary>Extra seconds before the first wave.</summary>
    [Export] public float HeadStart { get; set; }

    [ExportGroup("Enemies")]
    /// <summary>Share of the enemies each wave would have.</summary>
    [Export] public float Numbers { get; set; } = 1f;
    /// <summary>Share of their health and shield.</summary>
    [Export] public float Health { get; set; } = 1f;
    /// <summary>The most their damage against turrets grows to.</summary>
    [Export] public float MostTurretDamage { get; set; } = 4f;
}
