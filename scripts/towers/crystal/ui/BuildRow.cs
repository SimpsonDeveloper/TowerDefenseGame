using System;
using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>A ready-made lattice on offer, with a button that puts it in the turret.</summary>
public partial class BuildRow : PanelContainer
{
    [Export] public Label Title { get; set; }
    [Export] public Label GoodFor { get; set; }
    [Export] public Container Crystals { get; set; }
    [Export] public Button Use { get; set; }
    [Export] public Vector2 IconSize { get; set; } = new(26, 48);

    public event Action Picked;

    public override void _Ready() => Use.Pressed += () => Picked?.Invoke();

    public void Show(string title, string goodFor, IEnumerable<CrystalKind> crystals,
                     IReadOnlyDictionary<CrystalKind, Texture2D> icons)
    {
        Title.Text = title;
        GoodFor.Text = goodFor;
        foreach (Node old in Crystals.GetChildren()) old.QueueFree();
        foreach (CrystalKind kind in crystals)
            Crystals.AddChild(new TextureRect
            {
                Texture = icons[kind], CustomMinimumSize = IconSize, MouseFilter = MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            });
    }
}
