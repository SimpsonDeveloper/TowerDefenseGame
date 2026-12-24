using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.camera;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.towers;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>
/// Every turret beside the pocket, the one doing the most damage first. Pointing at one shows where it
/// stands; clicking opens its crystals. The game is paused behind it, so it hangs off <c>WhenPaused</c>
/// like the crystal screen; <see cref="TowerPlacementUI"/> opens it.
/// </summary>
public partial class TurretOverview : Control
{
    [Export] public PackedScene ReportScene { get; set; }
    [Export] public PocketCameraController Camera { get; set; }
    /// <summary>What shows the pocket on screen, to find a turret in it.</summary>
    [Export] public SubViewportContainer Pocket { get; set; }
    [Export] public SubViewport PocketView { get; set; }

    [ExportGroup("Parts")]
    [Export] public Control Panel { get; set; }
    [Export] public Label Hint { get; set; }
    [Export] public Container Reports { get; set; }
    [Export] public Button Done { get; set; }
    /// <summary>Goes round the turret being pointed at.</summary>
    [Export] public Control Marker { get; set; }

    public event Action Closed;
    public event Action<TurretTower> Picked;

    private Vector2 _lookedAt;
    private TurretTower _shown;
    private ulong _openedAt;

    public override void _Ready() => Done.Pressed += Close;

    public void Open(IEnumerable<TurretTower> turrets)
    {
        _lookedAt = Camera.Position;
        foreach (Node old in Reports.GetChildren()) { Reports.RemoveChild(old); old.QueueFree(); }

        List<(TurretTower Turret, ShotTally Did)> rows = turrets.Select(t => (t, t.Recent))
            .OrderByDescending(row => row.Item2.Damage).ToList();
        double most = rows.Count > 0 ? rows[0].Did.Damage : 0;
        foreach ((TurretTower turret, ShotTally did) in rows)
        {
            TurretReport report = ReportScene.Instantiate<TurretReport>();
            Reports.AddChild(report);
            report.Show(turret, did, most);
            report.MouseEntered += () => PointAt(turret);
            report.Pressed += () => { Hide(); Picked?.Invoke(turret); };
        }
        Hint.Text = rows.Count == 0 ? "No turrets yet." : "In this wave and the one before:";
        _shown = null;
        Marker.Visible = false;
        Visible = true;
        _openedAt = Engine.GetProcessFrames();
    }

    public void Close()
    {
        Camera.Position = _lookedAt;
        Visible = false;
        Closed?.Invoke();
    }

    private void PointAt(TurretTower turret)
    {
        _shown = turret;
        // In the middle of what the panel leaves free.
        Camera.Position = turret.GlobalPosition + new Vector2(Panel.Size.X / 2 / Camera.Zoom.X, 0);
        Camera.ForceUpdateScroll();
    }

    public override void _Process(double delta)
    {
        if (!Visible || _shown == null) return;
        Transform2D toScreen = Pocket.GetGlobalTransformWithCanvas() * PocketView.GetFinalTransform() * PocketView.CanvasTransform;
        Marker.Size = Vector2.One * 150 * toScreen.Scale.X;
        Marker.GlobalPosition = toScreen * _shown.GlobalPosition - Marker.Size / 2;
        Marker.Visible = true;
    }

    public override void _Input(InputEvent @event)
    {
        // The key press that opened it comes past here too.
        if (!Visible || Engine.GetProcessFrames() == _openedAt) return;
        if (!@event.IsActionPressed("ui_cancel") && !@event.IsActionPressed("swap_dimensions") && !@event.IsActionPressed("overview")) return;
        GetViewport().SetInputAsHandled();
        Close();
    }
}
