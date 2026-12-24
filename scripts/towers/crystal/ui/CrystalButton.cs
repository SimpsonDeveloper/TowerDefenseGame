using Godot;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>One crystal to pick up in the crystal screen, and how many are left.</summary>
public partial class CrystalButton : Button
{
    [Export] public TextureRect Picture { get; set; }
    [Export] public Label KeyLabel { get; set; }
    [Export] public Label NameLabel { get; set; }
    [Export] public Label Count { get; set; }
    [Export] public Label Energy { get; set; }
}
