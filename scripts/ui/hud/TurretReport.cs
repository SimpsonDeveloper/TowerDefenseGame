using System;
using System.Linq;
using Godot;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.towers.crystal.ui;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>One turret in the overview: its crystals, its damage, and what its best combos did.</summary>
public partial class TurretReport : Button
{
    [Export] public LatticeThumb Crystals { get; set; }
    [Export] public Label Damage { get; set; }
    [Export] public ProgressBar Share { get; set; }
    [Export] public Label Combos { get; set; }
    [Export] public int MostCombos { get; set; } = 4;

    public TurretTower Turret { get; private set; }

    /// <param name="most">What the turret that did the most did.</param>
    public void Show(TurretTower turret, ShotTally did, double most)
    {
        Turret = turret;
        Crystals.Show(turret.Lattice);
        Damage.Text = $"{did.Damage:0} damage";
        Share.Value = most > 0 ? did.Damage / most : 0;

        OpId[] ops = turret.Shot.Shot.Select(op => op.Op).Distinct().ToArray();
        Combos.Text = ops.Length == 0 ? "No combos yet"
            : did.Shots == 0 ? "Has not fired"
            : string.Join("\n", ops.Where(op => did.Describe(op) != "")
                .OrderByDescending(op => did.Of(op).Damage).ThenByDescending(op => Math.Max(did.Of(op).Mind, did.Of(op).Uses))
                .Take(MostCombos).Select(op => $"{ComboGuide.Of(op).Name}: {did.Describe(op)}")
                .Append($"Base damage: {did.Gun:0}"));
    }
}
