using Godot;

namespace towerdefensegame.scripts.run;

/// <summary>When waves arrive.</summary>
public enum WaveClock
{
    /// <summary>On a countdown that never stops.</summary>
    Constant,
    /// <summary>When the player comes back to the pocket, bringing everything they woke.</summary>
    OnReturn,
}

/// <summary>What the player's crystals power.</summary>
public enum CrystalHome { Turrets, Core, Player }

/// <summary>What the overworld throws at the player.</summary>
public enum OverworldThreat
{
    /// <summary>A few enemies that seek the player out. Being caught sends them to the pocket.</summary>
    Hunters,
    /// <summary>Enemies asleep around rich crystals. Waking one sends it to the pocket.</summary>
    Sleepers,
    /// <summary>Crowds to fight. The ones that get past the player go to the pocket.</summary>
    Swarms,
}

/// <summary>
/// One version of the game to try. The three choices below are what make versions play differently,
/// and they are independent, so a part that works in one can be moved to another.
/// </summary>
[GlobalClass]
public partial class RunVersion : Resource
{
    [Export] public string DisplayName { get; set; } = "Version";
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";

    [Export] public WaveClock Clock { get; set; }
    [Export] public CrystalHome Crystals { get; set; }
    [Export] public OverworldThreat Threat { get; set; }
}
