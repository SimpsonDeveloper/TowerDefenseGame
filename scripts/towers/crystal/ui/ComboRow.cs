using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>One combo in words: the pair that makes it, what it does, and what sets it up.</summary>
public partial class ComboRow : PanelContainer
{
    [Export] public TextureRect First { get; set; }
    [Export] public TextureRect Second { get; set; }
    /// <summary>In place of the two crystals, for what the turret does without any.</summary>
    [Export] public TextureRect Gun { get; set; }
    [Export] public Label Title { get; set; }
    /// <summary>What it has done, in a few words.</summary>
    [Export] public Label Result { get; set; }
    /// <summary>Its share of the turret's damage.</summary>
    [Export] public ProgressBar Share { get; set; }
    [Export] public Label Does { get; set; }
    /// <summary>What sets it up, one <see cref="NeedScene"/> each.</summary>
    [Export] public Container Needs { get; set; }
    [Export] public PackedScene NeedScene { get; set; }

    /// <param name="ready">Combos some turret already fires, to say whether this one is set up.</param>
    public void Show(ComboInfo info, IReadOnlyDictionary<CrystalKind, Texture2D> icons, bool isNew,
                     ISet<OpId> ready)
    {
        First.Texture = icons[info.Pair.A];
        Second.Texture = icons[info.Pair.B];
        Title.Text = info.Name;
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

    /// <summary>The turret's own damage, which no crystal changes.</summary>
    public void ShowBase(int damage)
    {
        First.Visible = Second.Visible = Needs.Visible = false;
        Gun.Visible = true;
        Title.Text = "Base damage";
        Does.Text = $"Every hit does {damage}, with or without crystals.";
    }

    public void ShowResult(ShotTally tally, OpId op) => ShowResult(tally.Describe(op), tally.Of(op).Damage, tally);

    public void ShowBaseResult(ShotTally tally) =>
        ShowResult(tally.Shots > 0 ? $"{tally.Gun:0} damage" : "", tally.Gun, tally);

    private void ShowResult(string text, double damage, ShotTally tally)
    {
        Result.Text = text;
        Share.Visible = damage > 0;
        Share.Value = tally.Damage > 0 ? damage / tally.Damage : 0;
    }
}
