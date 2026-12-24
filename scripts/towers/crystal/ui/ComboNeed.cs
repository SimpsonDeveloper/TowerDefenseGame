using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>A combo that sets another one up, with the two crystals that make it.</summary>
public partial class ComboNeed : HBoxContainer
{
    [Export] public Label Title { get; set; }
    [Export] public TextureRect First { get; set; }
    [Export] public TextureRect Second { get; set; }

    public void Show(string lead, ComboInfo info, IReadOnlyDictionary<CrystalKind, Texture2D> icons, bool setUp)
    {
        Title.Text = $"{lead} {info.Name}";
        Title.ThemeTypeVariation = setUp ? "Good" : "PriceShort";
        First.Texture = icons[info.Pair.A];
        Second.Texture = icons[info.Pair.B];
    }
}
