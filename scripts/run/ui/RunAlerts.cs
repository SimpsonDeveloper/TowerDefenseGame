using Godot;
using towerdefensegame.scripts.towers;

namespace towerdefensegame.scripts.run.ui;

/// <summary>Says when the pocket needs you, since you are usually in the other world.</summary>
public partial class RunAlerts : CanvasLayer
{
    [Export] public RunDirector Run { get; set; }
    [Export] public TowerPlacementManager Towers { get; set; }
    [Export] public Label Message { get; set; }

    [Export] public double ShowFor { get; set; } = 2.5;

    /// <summary>Seconds before the core being hit is worth saying again.</summary>
    [Export] public double CoreAgainAfter { get; set; } = 8.0;

    private double _left;
    private double _coreQuiet;

    public override void _Ready()
    {
        Message.Visible = false;
        Run.Core.Health.Damaged += OnCoreDamaged;
        Towers.TowerLost += OnTowerLost;
    }

    public override void _ExitTree()
    {
        Run.Core.Health.Damaged -= OnCoreDamaged;
        Towers.TowerLost -= OnTowerLost;
    }

    public override void _Process(double delta)
    {
        _coreQuiet -= delta;
        if (_left <= 0) return;

        _left -= delta;
        Message.Visible = _left > 0;
    }

    private void OnCoreDamaged(double amount, double hp)
    {
        if (_coreQuiet <= 0) Say("The core is under attack");
        _coreQuiet = CoreAgainAfter;
    }

    private void OnTowerLost() => Say("A turret has fallen");

    private void Say(string text)
    {
        if (!Run.IsRunning) return;
        Message.Text = text;
        Message.Visible = true;
        _left = ShowFor;
    }
}
