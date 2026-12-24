using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.world.enemies;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>
/// A real turret firing at real enemies that only walk up and down, in a small world of its own beside
/// the crystals. The player picks what it shoots at; whatever falls is replaced.
/// </summary>
public partial class PracticeRange : VBoxContainer
{
    [Export] public TowerDef TurretDef { get; set; }
    [Export] public PackedScene EnemyScene { get; set; }
    [Export] public RunConfig Config { get; set; }

    [ExportGroup("Parts")]
    [Export] public Node2D World { get; set; }
    [Export] public Container Kinds { get; set; }
    [Export] public Label Rate { get; set; }
    /// <summary>What the turret managed before its crystals last changed.</summary>
    [Export] public Label Before { get; set; }
    [Export] public Button StartOver { get; set; }

    [ExportGroup("Enemies")]
    /// <summary>How far they stay from the turret, and how far they walk to either side.</summary>
    [Export] public float Distance { get; set; } = 210;
    [Export] public float HalfWalk { get; set; } = 170;
    [Export] public float Spacing { get; set; } = 46;
    [Export] public double Respawn { get; set; } = 0.8;

    /// <summary>Seconds of firing before the rate says something.</summary>
    [Export] public double Settling { get; set; } = 3;

    public TurretTower Turret { get; private set; }

    private readonly Dictionary<EnemyNavController, float> _walkers = new();
    private EnemyType _type;
    private double _untilRespawn;
    private double _firing;
    private double? _rate;

    public override void _Ready()
    {
        ButtonGroup group = new();
        foreach (EnemyType type in new[] { Config.Swarm, Config.Line, Config.Brute, Config.Boss })
        {
            Button button = new()
            {
                Icon = type.Sprite, ExpandIcon = true, ToggleMode = true, ButtonGroup = group, FocusMode = FocusModeEnum.None,
                ThemeTypeVariation = "SmallButton", TooltipText = $"{type.DisplayName}. {type.Hint}",
                CustomMinimumSize = new Vector2(0, 52), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ButtonPressed = type == Config.Swarm,
            };
            button.Pressed += () => Face(type);
            Kinds.AddChild(button);
        }
        _type = Config.Swarm;
    }

    /// <summary>A fresh turret, and enemies to go with it.</summary>
    public void Begin()
    {
        End();
        Turret = TurretDef.TowerScene.Instantiate<TurretTower>();
        Turret.Configure(TurretDef);
        World.AddChild(Turret);
        _rate = null;
        Before.Text = "";
        Restart();
        Spawn();
    }

    public void End()
    {
        ClearEnemies();
        Turret?.QueueFree();
        Turret = null;
    }

    private void Face(EnemyType type)
    {
        _type = type;
        ClearEnemies();
        Turret.Recompile();   // counts afresh: numbers against another enemy say nothing about this one
        _rate = null;
        Before.Text = "";
        Spawn();
    }

    private void ClearEnemies()
    {
        foreach (EnemyNavController enemy in _walkers.Keys.Where(IsInstanceValid)) enemy.QueueFree();
        _walkers.Clear();
    }

    private void Spawn()
    {
        int count = _type == Config.Swarm ? 5 : _type == Config.Line ? 3 : _type == Config.Brute ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            EnemyNavController enemy = EnemyScene.Instantiate<EnemyNavController>();
            enemy.ApplyType(_type);
            enemy.Position = new Vector2((i - (count - 1) / 2f) * Spacing * _type.Size, -Distance + (i % 2) * 24);
            World.AddChild(enemy);
            enemy.SetPhysicsProcess(false);   // it finds no way anywhere: this walks it
            _walkers[enemy] = 1;
        }
        _untilRespawn = Respawn;
    }

    private void Restart()
    {
        _firing = 0;
        Rate.Text = "...";
    }

    public override void _Process(double delta)
    {
        if (Turret == null) return;

        foreach (EnemyNavController gone in _walkers.Keys.Where(e => !IsInstanceValid(e) || e.IsQueuedForDeletion()).ToList())
            _walkers.Remove(gone);
        if (_walkers.Count == 0)
        {
            if ((_untilRespawn -= delta) <= 0) Spawn();
            return;
        }
        foreach (EnemyNavController enemy in _walkers.Keys.ToList()) Walk(enemy, (float)delta);

        ShowRate(delta);
    }

    private void Walk(EnemyNavController enemy, float delta)
    {
        float way = _walkers[enemy];
        enemy.Position += new Vector2(way * enemy.MoveSpeed * delta, 0);
        if (enemy.Position.X * way < HalfWalk) return;
        _walkers[enemy] = -way;
        enemy.GetNode<Sprite2D>("EnemySprite").FlipH = -way > 0;
    }

    private void ShowRate(double delta)
    {
        if (Turret.TallyIsOld)   // changed, and not fired since
        {
            if (_firing > 0 && _rate is { } last) Before.Text = $"{last:0} before";
            Restart();
            return;
        }
        _firing += delta;
        if (_firing < Settling) return;
        _rate = Turret.SinceEdit.Damage / _firing;
        Rate.Text = $"{_rate:0}";
    }
}
