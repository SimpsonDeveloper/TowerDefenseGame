using Godot;
using towerdefensegame.scripts.run.core;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.world;
using towerdefensegame.scripts.world.enemies;
using towerdefensegame.scripts.world.structures;

namespace towerdefensegame.scripts.run;

/// <summary>
/// Runs a run: which version is being played, which wave is coming, and whether it is won or lost.
///
/// Each wave is queued on the pocket spawner the moment the last one fires, so the countdown never
/// stops and anything met in the overworld joins the wave already on its way.
///
/// Processes always: the win and lose screens pause the tree, and this is what unpauses it.
/// </summary>
public partial class RunDirector : Node
{
    /// <summary>
    /// <c>Sandbox</c> is the game with no waves and no costs, for trying things.
    /// <c>Practice</c> is one turret and a firing range, without a game round it.
    /// <c>Tutorial</c> is a run whose waves have not been called yet.
    /// </summary>
    public enum RunPhase { Title, Tutorial, Sandbox, Practice, Playing, Won, Endless, Lost }

    [Signal] public delegate void PhaseChangedEventHandler();

    [Export] public RunConfig Config { get; set; }
    [Export] public PocketDimensionEnemySpawner Spawner { get; set; }
    [Export] public Core Core { get; set; }
    [Export] public Purse Purse { get; set; }

    /// <summary>The run in this game, or null in a scene without one.</summary>
    public static RunDirector Instance { get; private set; }

    public RunPhase Phase { get; private set; } = RunPhase.Title;
    public RunVersion Version { get; private set; }

    /// <summary>Picked on the title screen. Kept for the next run, which is a fresh scene.</summary>
    public RunDifficulty Difficulty
    {
        get => Config.Difficulties[_difficulty ?? Config.UsualDifficulty];
        set => _difficulty = Config.Difficulties.IndexOf(value);
    }
    private static int? _difficulty;

    public WaveTuning Tuning => Config.TuningFor(Difficulty);

    /// <summary>The wave being counted down to, or the last one while clearing the final wave.</summary>
    public int Wave { get; private set; }

    /// <summary>Seconds of play, not counting pauses.</summary>
    public double Elapsed { get; private set; }

    public bool IsRunning => Phase is RunPhase.Playing or RunPhase.Endless;

    private bool _finalWaveFired;
    private bool _restarting;

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        Core.Fallen += OnCoreFallen;
        Spawner.WaveFired += OnWaveFired;
        Spawner.TimerReset += OnTimerReset;
    }

    public override void _ExitTree()
    {
        Core.Fallen -= OnCoreFallen;
        Spawner.WaveFired -= OnWaveFired;
        Spawner.TimerReset -= OnTimerReset;
        if (Instance == this) Instance = null;
    }

    public override void _Process(double delta)
    {
        if (!IsRunning || GetTree().Paused) return;

        Elapsed += delta;
        if (Phase == RunPhase.Playing && _finalWaveFired && Spawner.FieldIsClear())
            End(RunPhase.Won);
    }

    public void Start(RunVersion version)
    {
        Prepare(version);
        BeginWaves();
    }

    /// <summary>The same run, but no wave comes until <see cref="BeginWaves"/>.</summary>
    public void StartTutorial(RunVersion version)
    {
        Prepare(version);
        SetPhase(RunPhase.Tutorial);
    }

    public void BeginWaves()
    {
        SetPhase(RunPhase.Playing);
        Spawner.HeadStart = Difficulty.HeadStart;
        QueueWave(1);
    }

    private void Prepare(RunVersion version)
    {
        Version = version;
        Spawner.WaveInterval = Config.WaveInterval * Difficulty.Pace;
        Purse.Free = false;
        foreach (CrystalKind kind in System.Enum.GetValues<CrystalKind>()) Purse.Give(kind, Config.StartingCrystals);
        Purse.GiveOre(Config.StartingOre);
    }

    /// <summary>Whether there is a countdown to cut short.</summary>
    public bool CanSendWave => IsRunning && Spawner.IsTimerActive;

    /// <summary>Do not wait for the next wave. The one after it gets its full countdown.</summary>
    public void SendWave()
    {
        if (CanSendWave) Spawner.SendNow();
    }

    public void StartSandbox() => SetPhase(RunPhase.Sandbox);

    public void StartPractice() => SetPhase(RunPhase.Practice);

    /// <summary>Back to the title. Nothing has been played yet, so there is nothing to throw away.</summary>
    public void EndPractice() => SetPhase(RunPhase.Title);

    /// <summary>Carry on after winning, with waves that never stop growing.</summary>
    public void ContinueEndless()
    {
        GetTree().Paused = false;
        SetPhase(RunPhase.Endless);
        QueueWave(Wave + 1);
    }

    /// <summary>Throw this game away and load a fresh one in its place.</summary>
    public async void Restart()
    {
        if (_restarting) return;
        _restarting = true;

        // Swapped at the start of a physics step, as at boot, so the nav server syncs the new
        // maps before anything asks them for a path.
        SceneTree tree = GetTree();
        await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        tree.Paused = false;

        Node game = Owner;
        Node parent = game.GetParent();
        bool isCurrent = tree.CurrentScene == game;
        PackedScene scene = GD.Load<PackedScene>(game.SceneFilePath);

        parent.RemoveChild(game);
        game.QueueFree();

        Node fresh = scene.Instantiate();
        parent.AddChild(fresh);
        if (isCurrent) tree.CurrentScene = fresh;
    }

    private void QueueWave(int wave)
    {
        Wave = wave;
        Spawner.HpScale = (float)WavePlan.HpScale(wave, Tuning);
        Spawner.TurretDamageScale = (float)WavePlan.TurretDamageScale(wave, Tuning);

        foreach (WaveGroup group in WavePlan.Wave(wave, Tuning))
        {
            EnemyType type = Config.TypeFor(group.Role);
            for (int i = 0; i < group.Count; i++) Spawner.Enqueue(type);
        }
    }

    private void OnWaveFired(int enemyCount, int checkpointCount)
    {
        foreach (Node tower in GetTree().GetNodesInGroup("Towers")) (tower as TurretTower)?.MarkWave();
        if (Phase == RunPhase.Playing && Wave >= Config.FinalWave) _finalWaveFired = true;
    }

    // The spawner has just gone idle, so this is where the next countdown can start.
    private void OnTimerReset()
    {
        if (Phase == RunPhase.Endless || (Phase == RunPhase.Playing && !_finalWaveFired)) QueueWave(Wave + 1);
    }

    private void OnCoreFallen()
    {
        if (IsRunning) End(RunPhase.Lost);
    }

    private void End(RunPhase phase)
    {
        GetTree().Paused = true;
        SetPhase(phase);
    }

    private void SetPhase(RunPhase phase)
    {
        Phase = phase;
        EmitSignal(SignalName.PhaseChanged);
    }
}
