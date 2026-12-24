using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>One combo in words: the pair that makes it, what it does, and what sets it up.</summary>
public partial class ComboRow : PanelContainer
{
    [Export] public TextureRect First { get; set; }
    [Export] public TextureRect Second { get; set; }
    [Export] public Label Title { get; set; }
    [Export] public Label Power { get; set; }
    [Export] public Label Does { get; set; }
    /// <summary>What sets it up, one <see cref="NeedScene"/> each.</summary>
    [Export] public Container Needs { get; set; }
    [Export] public PackedScene NeedScene { get; set; }

    /// <param name="power">Energy behind it in this turret, or null in the book.</param>
    /// <param name="ready">Combos some turret already fires, to say whether this one is set up.</param>
    public void Show(ComboInfo info, IReadOnlyDictionary<CrystalKind, Texture2D> icons, double? power, bool isNew,
                     ISet<OpId> ready)
    {
        First.Texture = icons[info.Pair.A];
        Second.Texture = icons[info.Pair.B];
        Title.Text = info.Name;
        Power.Text = power is { } energy ? $"{energy:0}" : "";
        Does.Text = info.Does;
        ThemeTypeVariation = isNew ? "WellLit" : "Well";

        Needs.Visible = info.WorksWith.Length > 0;
        bool setUp = info.WorksWith.Any(ready.Contains);
        for (int i = 0; i < info.WorksWith.Length; i++)
        {
            ComboNeed need = NeedScene.Instantiate<ComboNeed>();
            Needs.AddChild(need);
            need.Show(i > 0 ? "or" : setUp ? "Works with" : "Needs", ComboGuide.Of(info.WorksWith[i]), icons, setUp);
        }
    }
}
