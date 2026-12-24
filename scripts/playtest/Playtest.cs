using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.camera;
using towerdefensegame.scripts.player;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.run.ui;
using towerdefensegame.scripts.run.core;
using towerdefensegame.scripts.terrain;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.towers.crystal.ui;
using towerdefensegame.scripts.world;
using towerdefensegame.scripts.world.enemies;
using towerdefensegame.scripts.world.paths;
using towerdefensegame.scripts.world.structures;

namespace towerdefensegame.scripts.playtest;

/// <summary>
/// Plays the real game without a person. Loads the main scene, runs one <see cref="IScenario"/>
/// against it, and quits with exit code 0 (passed) or 1 (failed).
///
/// The game runs inside a viewport of its own rather than the window. Mouse positions there come
/// only from the events sent in, so the real cursor is never read or moved, and a run behaves the
/// same headless, on a hidden desktop or being watched.
///
/// Input goes in as key and mouse events, so a scenario exercises the same path a player does.
/// Game state is read straight off the nodes. Launched by <c>tools/playtest.ps1</c>; see
/// <c>docs/playtest.md</c>. Not compiled into release exports.
/// </summary>
public partial class Playtest : Node
{
    private const string MainScene = "res://scenes/main_scene.tscn";
    private const string PocketPath = "Pausable/PocketDimensionContainer/PocketDimensionViewport/PocketDimension";

    /// <summary>Keep clicks this far from the screen edge, clear of edge-scroll.</summary>
    private const float ScreenMargin = 120f;

    private string _outDir = "";
    private int _failures;
    private int _checks;
    private double _gameTime;

    // ── The game ─────────────────────────────────────────────────────────────────

    /// <summary>What the player would see and click: the game's whole screen.</summary>
    public SubViewport Screen { get; private set; }

    public Node Game { get; private set; }
    public Node2D Pocket { get; private set; }
    public SubViewport PocketViewport { get; private set; }
    public SubViewportContainer PocketContainer { get; private set; }
    public PocketCameraController PocketCamera { get; private set; }
    public TowerPlacementManager Builder { get; private set; }
    public MiragePath Wards { get; private set; }
    public Core Core { get; private set; }
    public PocketDimensionEnemySpawner WaveSpawner { get; private set; }
    public TurretEditor Editor { get; private set; }
    public RunDirector Run { get; private set; }
    public Tutorial Tutorial => Run.GetNode<Tutorial>("Tutorial");
    public Purse Purse => Run.Purse;
    public double GameTime => _gameTime;

    /// <summary>The turret on offer.</summary>
    public TowerDef TowerDef { get; private set; }
    public OverworldDirector Overworld => Run.GetNode<OverworldDirector>("OverworldDirector");
    public PlayerController Player => (PlayerController)GetTree().GetFirstNodeInGroup("Player");

    /// <summary>Living enemies in the pocket dimension.</summary>
    public List<EnemyNavController> Enemies => InPocket<EnemyNavController>("enemies");

    /// <summary>Standing turrets.</summary>
    public List<TurretTower> Turrets => InPocket<TurretTower>("Towers");

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;   // a scenario outlives a paused game
        Dictionary<string, string> args = ParseArgs();

        if (args.ContainsKey("list"))
        {
            foreach (Type type in Scenarios()) GD.Print($"[playtest] scenario {type.Name}{(((IScenario)Activator.CreateInstance(type)).IsLong ? " long" : "")}");
            GetTree().Quit();
            return;
        }

        // The project starts fullscreen whatever the command line says.
        if (args.ContainsKey("watch")) GetWindow().Mode = Window.ModeEnum.Windowed;

        _outDir = args.GetValueOrDefault("out", "");

        // Terrain is random. A fixed seed keeps a scenario the same from run to run.
        GD.Seed(ulong.Parse(args.GetValueOrDefault("seed", "1")));
        string name = args.GetValueOrDefault("scenario", "");

        try
        {
            Type type = Scenarios().FirstOrDefault(t => t.Name == name)
                        ?? throw new PlaytestFailure($"no scenario called '{name}'");
            IScenario scenario = (IScenario)Activator.CreateInstance(type);
            await LoadGame();
            if (!scenario.StartsAtTitle) await ClickButton(Run, "Sandbox");
            await scenario.Run(this);
            if (_checks == 0) Fail("the scenario checked nothing");
        }
        catch (PlaytestFailure failure)
        {
            Fail(failure.Message);
            await Shot("failure");
        }
        catch (Exception exception)
        {
            Fail(exception.ToString());
            await Shot("failure");
        }

        // The runner looks for this line: a crash or hang never prints it.
        GD.Print($"[playtest] RESULT {(_failures == 0 ? "PASS" : "FAIL")} {name} " +
                 $"checks={_checks} failures={_failures} game={_gameTime:0.0}s");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>
    /// Nav bakes and terrain run on other threads and take real time. A test plays many times faster
    /// than that, so while they are busy it holds each frame back, or a bake of a third of a second
    /// would look like ten idle seconds to the enemies waiting for it.
    /// </summary>
    private const int BusyFrameMs = 5;

    public override void _Process(double delta)
    {
        _gameTime += delta;
        if (IsInstanceValid(Game) && Game.IsInsideTree() && PocketViewport != null && IsBusy())
            System.Threading.Thread.Sleep(BusyFrameMs);
    }

    private bool IsBusy() =>
        PathfindingResourceCoordinator.ForViewport(PocketViewport) is { IsReady: false } or { IsBaking: true }
        || Overworld.Chunks.GetPendingChunkCount() > 0;

    private async Task LoadGame()
    {
        // Added at the start of a physics step, as it is when the game boots: the nav server then
        // syncs its maps before the first _Process asks them anything.
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        Game = GD.Load<PackedScene>(MainScene).Instantiate();
        Screen = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest,   // as project.godot
            GuiEmbedSubwindows = true,
            ProcessMode = ProcessModeEnum.Pausable,   // this node ignores pause; the game must not
        };
        AddChild(Screen);
        Screen.AddChild(Game);
        Screen.NotifyMouseEntered();

        // Only for whoever is watching. It shows the picture and takes no input.
        TextureRect view = new()
        {
            Texture = Screen.GetTexture(),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        view.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(view);

        if (ParseArgs().ContainsKey("record")) Screen.AddChild(BuildPointer());
        FindParts();

        await WaitUntilPlayable();
    }

    /// <summary>Follow the game to the fresh copy a restart put in its place.</summary>
    public async Task FollowRestart()
    {
        Node old = Game;
        await Until(() => !IsInstanceValid(old) || !old.IsInsideTree(), 5, "the old game to go");
        await Frames(2);
        Game = Screen.GetChildren().Last(n => !n.IsQueuedForDeletion());
        FindParts();
        await WaitUntilPlayable();
    }

    private void FindParts()
    {
        Run = Game.GetNode<RunDirector>("Run");
        Pocket = Game.GetNode<Node2D>(PocketPath);
        PocketViewport = (SubViewport)Pocket.GetViewport();
        PocketContainer = PocketViewport.GetParent<SubViewportContainer>();
        PocketCamera = Pocket.GetNode<PocketCameraController>("PocketCamera");
        Builder = Pocket.GetNode<TowerPlacementManager>("TowerPlacementManager");
        Wards = Pocket.GetNode<MiragePath>("MiragePath");
        Core = Pocket.GetNode<Core>("Core");
        WaveSpawner = Pocket.GetNode<PocketDimensionEnemySpawner>("PocketDimensionEnemySpawner");
        Editor = Game.GetNode<TurretEditor>("WhenPaused/EditorLayer/TurretEditor");
        TowerDef = Pocket.GetNode<TowerPlacementUI>("TowerPlacementUI").AvailableTowers[0];

        // A playtest's run log belongs with its other output, not among the player's own runs.
        Run.GetNode<RunLog>("RunLog").Folder = _outDir;
    }

    /// <summary>A place in the pocket, from the core at its middle. The edges are 1024 away.</summary>
    public Vector2 ByCore(float x, float y) => Core.GlobalPosition + new Vector2(x, y);

    private async Task WaitUntilPlayable()
    {
        await Until(() => PathLength(ByCore(300, 300), ByCore(900, 900)) > 0,
                    20, "the pocket nav mesh to bake");

        // The fade covers the screen and swallows the mouse until it is done.
        CanvasLayer fade = Game.GetNode<CanvasLayer>("Pausable/SpawnFadeOverlay");
        await Until(() => !IsInstanceValid(fade) || !fade.GetChildren().OfType<Control>().Any(c => c.IsVisibleInTree()),
                    10, "the spawn fade to finish");
    }

    // ── Reporting ────────────────────────────────────────────────────────────────

    /// <summary>Record a check. A failed one fails the run but lets the scenario carry on.</summary>
    public void Check(bool ok, string what)
    {
        _checks++;
        if (ok) GD.Print($"[playtest] {_gameTime,6:0.0}s ok    {what}");
        else Fail(what);
    }

    /// <summary>Put a measurement in the log.</summary>
    public void Note(string text) => GD.Print($"[playtest] {_gameTime,6:0.0}s note  {text}");

    private void Fail(string what)
    {
        _failures++;
        GD.Print($"[playtest] {_gameTime,6:0.0}s FAIL  {what}");
    }

    /// <summary>Save what the player would see. Headless runs draw nothing, so this does nothing there.</summary>
    public async Task Shot(string name)
    {
        if (DisplayServer.GetName() == "headless" || _outDir == "" || Screen == null) return;

        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string path = $"{_outDir}/{name}.png";
        Screen.GetTexture().GetImage().SavePng(path);
        GD.Print($"[playtest] {_gameTime,6:0.0}s shot  {path}");
    }

    // ── Time ─────────────────────────────────────────────────────────────────────

    public async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Let the game run for this much game time.</summary>
    public async Task Seconds(double seconds)
    {
        double end = _gameTime + seconds;
        while (_gameTime < end) await Frames(1);
    }

    /// <summary>
    /// Wait for something to become true, and stop the scenario if it never does. Prefer this to
    /// <see cref="Seconds"/>: nav bakes run on other threads, so how many frames they take varies.
    /// </summary>
    public async Task Until(Func<bool> condition, double timeout, string what)
    {
        double end = _gameTime + timeout;
        while (!condition())
        {
            if (_gameTime >= end) throw new PlaytestFailure($"gave up after {timeout:0.#}s waiting for {what}");
            await Frames(1);
        }
    }

    // ── Hands ────────────────────────────────────────────────────────────────────

    public async Task Press(Key key)
    {
        await Hold(key, true);
        await Hold(key, false);
    }

    /// <summary>Push a key down or let it up. For keys held over time, like walking.</summary>
    public async Task Hold(Key key, bool down)
    {
        InputEventKey press = new() { Keycode = key, PhysicalKeycode = key, Pressed = down };
        Input.ParseInputEvent(press);                    // for code polling Input.IsKeyPressed
        Screen.PushInput((InputEvent)press.Duplicate()); // for _Input and _UnhandledInput
        await Frames(2);
    }

    /// <summary>
    /// Seconds the mouse takes to travel to what it clicks. 0 is instant. A bot sets it, so that its
    /// runs cost it about the time they would cost a person.
    /// </summary>
    public double HandSpeed { get; set; }

    private Vector2 _mouse;
    private Node2D _pointer;

    /// <summary>A visible mouse pointer, for recordings.</summary>
    private CanvasLayer BuildPointer()
    {
        CanvasLayer layer = new() { Layer = 200 };
        _pointer = new Node2D { Scale = Vector2.One * 2 };
        Vector2[] arrow = { new(0, 0), new(0, 16), new(4, 12), new(7, 18), new(10, 17), new(7, 11), new(12, 11) };
        _pointer.AddChild(new Polygon2D { Polygon = arrow, Color = Colors.White });
        _pointer.AddChild(new Line2D { Points = arrow, Closed = true, Width = 1.5f, DefaultColor = Colors.Black });
        layer.AddChild(_pointer);
        return layer;
    }

    /// <summary>Move the mouse to a point on screen.</summary>
    public async Task HoverScreen(Vector2 screen)
    {
        Vector2 from = _mouse;
        double start = _gameTime;
        while (_gameTime < start + HandSpeed)
        {
            MovePointer(from.Lerp(screen, Mathf.SmoothStep(0f, 1f, (float)((_gameTime - start) / HandSpeed))));
            await Frames(1);
        }
        MovePointer(screen);
        _mouse = screen;

        Screen.PushInput(new InputEventMouseMotion { Position = screen, GlobalPosition = screen });
        await Frames(3);
    }

    private void MovePointer(Vector2 screen)
    {
        if (_pointer != null) _pointer.Position = screen;
    }

    public async Task ClickScreen(Vector2 screen, MouseButton button = MouseButton.Left)
    {
        await HoverScreen(screen);
        foreach (bool pressed in new[] { true, false })
        {
            Screen.PushInput(new InputEventMouseButton
            {
                ButtonIndex = button, Pressed = pressed, Position = screen, GlobalPosition = screen,
            });
            await Frames(2);
        }
    }

    /// <summary>Click a visible button by its text, the first words of it, or a label on it, anywhere under <paramref name="under"/>.</summary>
    public async Task ClickButton(Node under, string text)
    {
        Button button = under.FindChildren("*", nameof(Button), true, false).OfType<Button>()
                             .FirstOrDefault(b => b.IsVisibleInTree() && (b.Text == text || b.Text.StartsWith(text + " ")
                                 || b.FindChildren("*", nameof(Label), true, false).OfType<Label>().Any(l => l.Text == text)))
                        ?? throw new PlaytestFailure($"no visible button '{text}'");
        await ClickScreen(button.GetGlobalRect().GetCenter());
    }

    /// <summary>From the title screen into a run.</summary>
    public async Task StartRun(string difficulty = "Hard")
    {
        await ClickButton(Run, difficulty);
        await ClickButton(Run, "Two Fronts");
    }

    /// <summary>Click a point in the pocket world, scrolling there if it is off screen.</summary>
    public async Task ClickWorld(Vector2 world, MouseButton button = MouseButton.Left)
    {
        await BringIntoView(world);
        await ClickScreen(ToScreen(world), button);
    }

    /// <summary>Centre the pocket camera on a point.</summary>
    public async Task LookAt(Vector2 world)
    {
        PocketCamera.Position = world;
        await Frames(2);
    }

    /// <summary>Make the pocket dimension the main view, as Tab does.</summary>
    public async Task EnterPocket()
    {
        await Press(Key.Tab);
        await Until(() => PocketContainer.Position == Vector2.Zero, 2, "the pocket to become the main view");
    }

    /// <summary>
    /// Walk the player with the movement keys, round obstacles, toward a point that may move.
    /// Stops when <paramref name="done"/> is true or time runs out, and says which.
    /// </summary>
    public async Task<bool> WalkTo(Func<Vector2> goal, Func<bool> done, double timeout)
    {
        double end = _gameTime + timeout;
        while (!done() && _gameTime < end)
        {
            Steer(NextStep(goal()) - Player.GlobalPosition);
            await Frames(1);
        }
        Steer(Vector2.Zero);
        return done();
    }

    /// <summary>Where to walk next to get round obstacles to a point in the overworld.</summary>
    public Vector2 NextStep(Vector2 goal)
    {
        IReadOnlyList<GroundCell> path = Overworld.Ground.PathTo(TerrainSurvey.CellAt(goal));
        // The survey is a moment old, so join its path at the point closest to the player.
        int at = 0;
        for (int i = 1; i < path.Count; i++)
            if (Distance(path[i]) < Distance(path[at])) at = i;
        return at + 1 < path.Count ? TerrainSurvey.CentreOf(path[at + 1]) : goal;

        float Distance(GroundCell cell) => TerrainSurvey.CentreOf(cell).DistanceTo(Player.GlobalPosition);
    }

    private readonly HashSet<Key> _steering = new();

    /// <summary>Hold whichever movement keys point this way.</summary>
    public void Steer(Vector2 way)
    {
        const float Dead = 6f;
        Set(Key.D, way.X > Dead);
        Set(Key.A, way.X < -Dead);
        Set(Key.S, way.Y > Dead);
        Set(Key.W, way.Y < -Dead);

        void Set(Key key, bool down)
        {
            if (down == _steering.Contains(key)) return;
            if (down) _steering.Add(key); else _steering.Remove(key);
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        }
    }

    private Vector2 ToScreen(Vector2 world) =>
        PocketContainer.GetGlobalTransformWithCanvas()
        * (PocketViewport.GetFinalTransform() * (PocketViewport.CanvasTransform * world));

    private async Task BringIntoView(Vector2 world)
    {
        Vector2 size = Screen.GetVisibleRect().Size;
        Rect2 usable = new Rect2(Vector2.Zero, size).Grow(-ScreenMargin);
        Rect2 mini = new(0, size.Y * 0.64f, size.X * 0.22f, size.Y * 0.36f);   // the other world's inset
        Rect2 tools = new(0, size.Y - 200, size.X, 200), status = new(0, 0, 420, 260);   // the HUD
        Vector2 screen = ToScreen(world);
        if (!usable.HasPoint(screen) || mini.HasPoint(screen) || tools.HasPoint(screen) || status.HasPoint(screen))
            await LookAt(world);
    }

    // ── Setup shortcuts ──────────────────────────────────────────────────────────

    /// <summary>Fill a turret with a ready-made build, free, without opening it.</summary>
    public void Arm(TurretTower turret, string build)
    {
        foreach (PlacedCrystal c in ReadyBuild.All.First(b => b.Name == build).Crystals)
            turret.Lattice.Place(c.Row, c.Col, c.Kind);
        turret.Recompile();
    }

    /// <summary>Spawn one enemy in the pocket through the same factory the waves use.</summary>
    public EnemyNavController SpawnEnemy(Vector2 world, EnemyType type = null) =>
        (EnemyNavController)EnemyFactory.Spawn(
            WaveSpawner.EnemyScene,
            type ?? GD.Load<EnemyType>("res://assets/enemies/chonky_enemy.tres"),
            world, WaveSpawner.EnemiesContainer);

    /// <summary>Put an enemy in the overworld, a little way off the player.</summary>
    public EnemyRaycastController SpawnOverworldEnemy(Vector2 offset)
    {
        Node2D player = (Node2D)GetTree().GetFirstNodeInGroup("Player");
        EnemyRaycastController enemy =
            GD.Load<PackedScene>("res://scenes/enemy_raycast.tscn").Instantiate<EnemyRaycastController>();
        enemy.Position = player.GlobalPosition + offset;
        player.GetParent().AddChild(enemy);
        return enemy;
    }

    /// <summary>Length of the walkable path between two pocket points, or 0 if there is none.</summary>
    public float PathLength(Vector2 from, Vector2 to)
    {
        Rid map = PocketViewport.FindWorld2D().NavigationMap;
        if (NavigationServer2D.MapGetIterationId(map) == 0) return 0;

        Vector2[] path = NavigationServer2D.MapGetPath(map, from, to, true);
        float length = 0;
        for (int i = 1; i < path.Length; i++) length += path[i - 1].DistanceTo(path[i]);
        return length;
    }

    /// <summary>First child of a node with this type: <c>play.Part&lt;HealthComponent&gt;(enemy)</c>.</summary>
    public T Part<T>(Node owner) where T : Node =>
        owner.GetChildren().OfType<T>().FirstOrDefault()
        ?? throw new PlaytestFailure($"{owner.Name} has no {typeof(T).Name}");

    // ── Plumbing ─────────────────────────────────────────────────────────────────

    private List<T> InPocket<T>(string group) where T : Node =>
        GetTree().GetNodesInGroup(group).OfType<T>()
                 .Where(n => !n.IsQueuedForDeletion() && n.GetViewport() == PocketViewport).ToList();

    private static IEnumerable<Type> Scenarios() =>
        Assembly.GetExecutingAssembly().GetTypes()
                .Where(t => typeof(IScenario).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
                .OrderBy(t => t.Name);

    /// <summary><c>--key=value</c> and <c>--flag</c> after the <c>--</c> on the command line.</summary>
    private static Dictionary<string, string> ParseArgs()
    {
        Dictionary<string, string> args = new();
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            string[] parts = arg.TrimStart('-').Split('=', 2);
            args[parts[0]] = parts.Length > 1 ? parts[1] : "";
        }
        return args;
    }
}

/// <summary>One thing to try in the running game. Any class implementing this is found by name.</summary>
public interface IScenario
{
    /// <summary>
    /// Scenarios start in the sandbox: no waves, nothing costs anything. True starts at the title
    /// screen instead, to play a real run.
    /// </summary>
    bool StartsAtTitle => false;

    /// <summary>True for whole runs. They are played only when asked for by name.</summary>
    bool IsLong => false;

    Task Run(Playtest play);
}

/// <summary>The scenario cannot go on.</summary>
public sealed class PlaytestFailure : Exception
{
    public PlaytestFailure(string message) : base(message) { }
}
