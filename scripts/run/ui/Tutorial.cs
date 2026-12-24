using System;
using System.Linq;
using Godot;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.towers.crystal.ui;
using towerdefensegame.scripts.ui;
using towerdefensegame.scripts.ui.hud;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.run.ui;

/// <summary>
/// Teaches the game by having the player do it, in a real run whose waves have not started: gather,
/// build, put crystals in, watch it work. A step ends when it has been done. At the end, or on Skip,
/// the first wave is called and the run goes on from there.
///
/// Works while paused, because one step happens in the crystal screen.
/// </summary>
public partial class Tutorial : CanvasLayer
{
    [Export] public RunDirector Run { get; set; }
    [Export] public WorldManager Worlds { get; set; }
    [Export] public OverworldDirector Overworld { get; set; }
    [Export] public TowerPlacementManager Towers { get; set; }
    [Export] public BuildBar Tools { get; set; }
    [Export] public TurretEditor Editor { get; set; }

    [ExportGroup("Parts")]
    [Export] public Label KeyLabel { get; set; }
    [Export] public Label Text { get; set; }
    [Export] public Label Count { get; set; }
    [Export] public Button Next { get; set; }
    [Export] public Button Skip { get; set; }
    [Export] public Pointer Arrow { get; set; }

    /// <summary>Crystals to pick up before moving on.</summary>
    [Export] public int ToGather { get; set; } = 3;

    /// <summary>Ore to have in hand before laying two wards.</summary>
    private const int ForTwoWards = 8;

    private enum Place { Anywhere, Overworld, Pocket }

    private sealed record Step(string Key, string Text, Place Where, Func<bool> Done, Func<Vector2?> At = null, Action Begin = null)
    {
        /// <summary>If this stops being true, the step before has to be done again.</summary>
        public Func<bool> Needs { get; init; }
    }

    private Step[] _steps;
    private int _step = -1;
    private Vector2 _startedAt;
    private int _had;

    /// <summary>Which step is showing, or -1.</summary>
    public int Current => _step;

    public override void _Ready()
    {
        Layer = UiLayer.Tutorial;
        _steps = Steps();
        Next.Pressed += Finish;
        Skip.Pressed += Finish;
        Run.PhaseChanged += OnPhaseChanged;
        OnPhaseChanged();
    }

    public override void _ExitTree() => Run.PhaseChanged -= OnPhaseChanged;

    private Step[] Steps() =>
    [
        new("WASD", "Walk around.", Place.Overworld,
            () => Overworld.Player.GlobalPosition.DistanceTo(_startedAt) > 160f,
            Begin: () => _startedAt = Overworld.Player.GlobalPosition),

        new(null, "Crystals go inside your turrets.\nStand beside one to break it, then pick up the pieces.", Place.Overworld,
            () => Run.Purse.Total >= _had + ToGather,
            () => Overworld.CrystalsByDistance.FirstOrDefault() is { } crystal ? OnScreen(crystal) : null,
            () => _had = Run.Purse.Total),

        new(null, "Ore pays for turrets and wards.\nIt lies on gray, rocky ground: look for the\norange marks on the map.", Place.Overworld,
            () => Run.Purse.Ore >= _had + ToGather,
            () => Overworld.OreByDistance.FirstOrDefault() is { } ore ? OnScreen(ore) : null,
            () => _had = Run.Purse.Ore),

        new("Tab", "The small picture is the pocket dimension.\nYour core is in there. Go and see it.", Place.Anywhere,
            () => Worlds.PocketIsMain, TabHint),

        new("2", "If the core falls, you lose.\nBuild a turret near it.", Place.Pocket,
            () => Turret != null,
            () => Towers.Mode == TowerPlacementManager.BuildMode.Turrets ? null : TopOf(Tools.Turrets)),

        new(null, "It is empty, so its shots are weak.\nClick the turret to open it.", Place.Pocket,
            () => Editor.Visible, () => OnScreen(Turret)) { Needs = () => Turret != null },

        new(null, "Two crystals that touch make a combo.\nPut two rubies side by side. They are in for good:\nif the turret falls, they fall with it.", Place.Pocket,
            () => Turret.Shot.Shot.Count > 0,
            () => Editor.ScreenOf(Turret.Lattice.At(0, 0) == null ? new CellCoord(0, 0) : new CellCoord(0, 1)),
            () => AtLeast(CrystalKind.Ruby, 2)) { Needs = () => Editor.Visible },

        new(null, "Its shots do that now. The other pages show\nevery combo, and builds to start from.", Place.Pocket,
            () => !Editor.Visible, () => TopOf(Editor.Done)),

        new(null, "Here comes one enemy.\nWatch what your turret does to it.", Place.Pocket,
            () => Run.Spawner.FieldIsClear(), () => Enemy() is { } enemy ? OnScreen(enemy) : null,
            () => Run.Spawner.SendOne(Run.Config.Swarm)),

        new("4", "Enemies that touch a trail of wards follow it and\nleave turrets alone. Lay two, across their way.\nInside red, turrets draw enemies in.\nInside blue, turrets can shoot them.", Place.Pocket,
            () => Towers.Path.Wards.Count >= (Run.Purse.Ore > 0 ? 2 : 1),   // one far one may take it all
            () => Towers.Mode == TowerPlacementManager.BuildMode.Wards ? null : TopOf(Tools.Wards),
            () => Run.Purse.GiveOre(ForTwoWards - Run.Purse.Ore)),

        new("Space", "Enemies out here chase you. If one touches you,\nyou are not hurt, but it joins the next attack\non your core. Dash to get away. Try it now.", Place.Overworld,
            () => Overworld.Player.IsDashing),

        new(null, "Once waves start, the top left shows who is coming.\nThe crystal beside each enemy is its weakness:\nuse that color in your turrets.\nReady early? N skips the wave timer.", Place.Anywhere,
            () => false),
    ];

    private TurretTower Turret => Towers.PlacedTowersContainer.GetChildren().OfType<TurretTower>()
        .FirstOrDefault(t => !t.IsQueuedForDeletion());

    private Node2D Enemy() => Run.Spawner.EnemiesContainer.GetChildren().OfType<Node2D>()
        .FirstOrDefault(n => n.IsInGroup("enemies") && !n.IsQueuedForDeletion());

    /// <summary>A player who has spent what a step needs would be stuck, so top them up.</summary>
    private void AtLeast(CrystalKind kind, int count)
    {
        int missing = count - Run.Purse.Count(kind);
        if (missing > 0) Run.Purse.Give(kind, missing);
    }

    private void OnPhaseChanged()
    {
        Visible = Run.Phase == RunDirector.RunPhase.Tutorial;
        if (Visible) GoTo(0);
        else _step = -1;
    }

    private void Finish() => Run.BeginWaves();

    private void GoTo(int step)
    {
        _step = step;
        Next.Visible = step == _steps.Length - 1;
        Skip.Visible = !Next.Visible;
        Count.Text = $"{step + 1} / {_steps.Length}";
        _steps[step].Begin?.Invoke();
    }

    public override void _Process(double delta)
    {
        if (!Visible || Overworld.Player == null) return;

        Step step = _steps[_step];
        if (step.Needs is { } needs && !needs())
        {
            _step--;   // not GoTo: what it began with still stands
            Count.Text = $"{_step + 1} / {_steps.Length}";
            return;
        }
        if (step.Done())
        {
            GoTo(_step + 1);
            return;
        }

        bool elsewhere = step.Where == Place.Pocket && !Worlds.PocketIsMain
                         || step.Where == Place.Overworld && Worlds.PocketIsMain;
        string key = elsewhere ? "Tab" : step.Key;
        KeyLabel.Visible = key != null;
        KeyLabel.Text = key ?? "";
        Text.Text = elsewhere ? "Go back to the other world." : step.Text;
        Arrow.PointAt(elsewhere ? TabHint() : step.At?.Invoke());
    }

    // ── Where things are on screen ───────────────────────────────────────────────

    /// <summary>A node of the world that fills the screen.</summary>
    private static Vector2 OnScreen(Node2D node) => node.GetViewport().CanvasTransform * node.GlobalPosition;

    private static Vector2? TopOf(Control control) => control.GlobalPosition + new Vector2(control.Size.X / 2, 50);

    private Vector2? TabHint() => Worlds.InsetFrame.GlobalPosition + new Vector2(Worlds.InsetFrame.Size.X / 2, 40);
}
