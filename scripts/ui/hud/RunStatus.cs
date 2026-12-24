using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.world;
using towerdefensegame.scripts.world.enemies;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>The core's health, the wave being counted down to, and who is in it.</summary>
public partial class RunStatus : Control
{
    [Export] public RunDirector Run { get; set; }
    [Export] public PocketDimensionEnemySpawner Spawner { get; set; }

    [ExportGroup("Parts")]
    [Export] public ProgressBar CoreBar { get; set; }
    [Export] public Label CoreText { get; set; }
    [Export] public Label WaveText { get; set; }
    [Export] public ProgressBar Countdown { get; set; }
    [Export] public Label CountdownText { get; set; }
    [Export] public Button Send { get; set; }
    [Export] public Container Incoming { get; set; }
    [Export] public PackedScene IncomingScene { get; set; }

    /// <summary>Core health, from 0 to 1, at which its bar turns to warn.</summary>
    [Export] public float LowCore { get; set; } = 0.4f;

    private readonly Dictionary<EnemyType, IncomingEnemy> _incoming = new();
    private HealthComponent _core;

    public override void _Ready()
    {
        _core = Run.Core.Health;
        _core.Changed += OnCoreChanged;
        Spawner.QueueChanged += OnQueueChanged;
        Run.PhaseChanged += OnPhaseChanged;
        Send.Pressed += Run.SendWave;
        OnCoreChanged(_core.Hp);
        OnQueueChanged(0);
    }

    public override void _ExitTree()
    {
        _core.Changed -= OnCoreChanged;
        Spawner.QueueChanged -= OnQueueChanged;
        Run.PhaseChanged -= OnPhaseChanged;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("send_wave")) return;
        Run.SendWave();
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        bool counting = Spawner.IsTimerActive;
        Countdown.Value = counting ? 1 - Spawner.SecondsRemaining / Spawner.WaveIntervalSeconds : 0;
        CountdownText.Text = counting ? $"{Mathf.CeilToInt(Spawner.SecondsRemaining)}s" : "";
        Send.Visible = Run.CanSendWave;
        WaveText.Text = Run.Phase switch
        {
            RunDirector.RunPhase.Tutorial => "No wave yet",
            RunDirector.RunPhase.Sandbox => "Sandbox",
            RunDirector.RunPhase.Endless => $"Wave {Run.Wave}  endless",
            _ => $"Wave {Run.Wave} / {Run.Config.FinalWave}",
        };
    }

    private void OnPhaseChanged() => OnCoreChanged(_core.Hp);

    private void OnCoreChanged(double hp)
    {
        double left = hp / _core.MaxHp;
        CoreBar.Value = left;
        CoreBar.ThemeTypeVariation = left <= LowCore ? "CoreBarLow" : "CoreBar";
        CoreText.Text = $"{left:P0}".Replace(" ", "");
    }

    private void OnQueueChanged(int size)
    {
        Dictionary<EnemyType, int> counts = Spawner.Queued.GroupBy(type => type).ToDictionary(g => g.Key, g => g.Count());

        foreach (EnemyType gone in _incoming.Keys.Where(type => !counts.ContainsKey(type)).ToList())
        {
            _incoming[gone].QueueFree();
            _incoming.Remove(gone);
        }
        foreach ((EnemyType type, int count) in counts)
        {
            if (!_incoming.TryGetValue(type, out IncomingEnemy row))
            {
                row = IncomingScene.Instantiate<IncomingEnemy>();
                Incoming.AddChild(row);
                _incoming[type] = row;
            }
            row.Show(type, count);
        }
    }
}
