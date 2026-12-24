using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.player;
using towerdefensegame.scripts.run.core;
using towerdefensegame.scripts.terrain;
using towerdefensegame.scripts.world;
using towerdefensegame.scripts.world.enemies;
using towerdefensegame.scripts.world.resources;

namespace towerdefensegame.scripts.run;

/// <summary>
/// Keeps the overworld stocked around the player: crystals to gather wherever they go, and
/// whatever this version of the game sends after them. Things appear out of sight and are taken
/// away again once left far behind, so the world stays full without growing.
/// </summary>
public partial class OverworldDirector : Node
{
    [Export] public RunDirector Run { get; set; }
    [Export] public ChunkManager Chunks { get; set; }
    /// <summary>What crystals and hunters are added to: the overworld viewport.</summary>
    [Export] public Node World { get; set; }

    [ExportGroup("Crystals")]
    [Export] public PackedScene CrystalScene { get; set; }
    [Export] public ResourceData[] Variants { get; set; } = [];
    [Export] public int CrystalCount { get; set; } = 26;

    /// <summary>Closest two crystals may stand to each other.</summary>
    [Export] public float CrystalSpacing { get; set; } = 170f;

    [ExportGroup("Hunters")]
    [Export] public PackedScene EnemyScene { get; set; }
    [Export] public float HuntersAtStart { get; set; } = 1f;
    [Export] public float HuntersPerWave { get; set; } = 0.35f;
    [Export] public int MaxHunters { get; set; } = 10;

    /// <summary>
    /// Seconds before the first hunter, and between one appearing and the next. Without it each catch
    /// was replaced at once, and standing still for a minute lost the run.
    /// </summary>
    [Export] public double HunterRest { get; set; } = 8.0;

    /// <summary>Overworld speed against the enemy's own, which is set for the pocket.</summary>
    [Export] public float HunterSpeedScale { get; set; } = 0.85f;

    [ExportGroup("Distances")]
    /// <summary>Just past the corner of the screen at the usual zoom.</summary>
    [Export] public float NearestSpawn { get; set; } = 560f;
    [Export] public float FarthestSpawn { get; set; } = 1300f;
    [Export] public float Forget { get; set; } = 1900f;

    private const double RestockInterval = 0.4;

    private readonly List<Node2D> _crystals = new();
    private readonly List<Node2D> _hunters = new();
    private readonly RandomNumberGenerator _rng = new();
    private PlayerController _player;
    private double _timer;
    private double _untilHunter;
    private GroundMap _ground;

    public int HunterCount => _hunters.Count;
    public PlayerController Player => _player;

    /// <summary>Crystals standing, nearest first.</summary>
    public IReadOnlyList<Node2D> CrystalsByDistance =>
        _crystals.Where(IsAlive).OrderBy(c => c.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition)).ToList();

    /// <summary>Called via the PlayerSpawner.PlayerSpawned signal.</summary>
    public void OnPlayerSpawned(PlayerController player)
    {
        _player = player;
        _rng.Seed = GD.Randi();
        _untilHunter = HunterRest;

        // The first few stand in view, so the first thing seen is something to do.
        SurveyGround();
        for (int i = 0; i < 4; i++) AddCrystal(200f, 460f);
    }

    public override void _Process(double delta)
    {
        if (_player == null || GetTree().Paused) return;

        _timer -= delta;
        if (_timer > 0) return;
        _timer = RestockInterval;

        if (_untilHunter > 0 && Run.IsRunning) _untilHunter -= RestockInterval;

        SurveyGround();
        FreeFromRock(_player);
        foreach (Node2D hunter in _hunters)
            if (IsAlive(hunter)) FreeFromRock(hunter);
        Prune(_crystals);
        Prune(_hunters);

        if (_crystals.Count < CrystalCount) AddCrystal(NearestSpawn, FarthestSpawn);
        if (Run.IsRunning && Run.Version.Threat == OverworldThreat.Hunters && _untilHunter <= 0
            && _hunters.Count < HuntersWanted())
            AddHunter();
    }

    private int HuntersWanted() =>
        Mathf.Min(MaxHunters, Mathf.FloorToInt(HuntersAtStart + HuntersPerWave * (Run.Wave - 1)));

    private void AddCrystal(float nearest, float farthest)
    {
        if (FindGround(nearest, farthest, CrystalSpacing) is not { } position) return;

        Node2D crystal = CrystalScene.Instantiate<Node2D>();
        Dress(crystal, Variants[_rng.RandiRange(0, Variants.Length - 1)]);
        crystal.Position = position;
        World.AddChild(crystal);
        _crystals.Add(crystal);
    }

    private void AddHunter()
    {
        if (FindGround(NearestSpawn, FarthestSpawn, 0f) is not { } position) return;

        // Who comes for you is drawn from what the current wave is made of.
        IReadOnlyList<WaveGroup> groups = WavePlan.Wave(Run.Wave, Run.Config.Tuning);
        WaveGroup[] roles = groups.Where(g => g.Role != WaveRole.Boss).ToArray();
        EnemyType type = Run.Config.TypeFor(roles[_rng.RandiRange(0, roles.Length - 1)].Role);

        EnemyRaycastController hunter = EnemyScene.Instantiate<EnemyRaycastController>();
        hunter.ApplyType(type, HunterSpeedScale);
        hunter.Guide = NextStepToPlayer;
        hunter.Position = position;
        World.AddChild(hunter);
        _hunters.Add(hunter);
        _untilHunter = HunterRest;
    }

    /// <summary>
    /// Ground in a ring around the player that they can walk to, clear of crystals by
    /// <paramref name="spacing"/>.
    /// </summary>
    private Vector2? FindGround(float nearest, float farthest, float spacing)
    {
        const int Attempts = 24;

        for (int i = 0; i < Attempts; i++)
        {
            Vector2 at = CentreOf(_ground.Cells[_rng.RandiRange(0, _ground.Cells.Count - 1)]);
            float distance = at.DistanceTo(_player.GlobalPosition);
            if (distance < nearest || distance > farthest) continue;
            if (_crystals.All(c => !IsAlive(c) || c.GlobalPosition.DistanceTo(at) >= spacing)) return at;
        }
        return null;
    }

    // ── Ground ───────────────────────────────────────────────────────────────────

    /// <summary>Ground cell side: wide enough that anything can walk through an open one.</summary>
    private const float CellSize = 64f;
    private const int RescueCells = 8;

    /// <summary>What the player can currently walk to. Refreshed as they move.</summary>
    public GroundMap Ground => _ground;

    public static GroundCell CellAt(Vector2 at) =>
        new(Mathf.FloorToInt(at.X / CellSize), Mathf.FloorToInt(at.Y / CellSize));

    public static Vector2 CentreOf(GroundCell cell) => new((cell.X + 0.5f) * CellSize, (cell.Y + 0.5f) * CellSize);

    private void SurveyGround() =>
        _ground = GroundMap.Flood(CellAt(_player.GlobalPosition), Mathf.CeilToInt(FarthestSpawn / CellSize), IsOpen);

    /// <summary>
    /// Where to walk next to get to the player from here. Null when next to them, or off the
    /// surveyed ground: head straight for them. Steps are between neighbouring open cells, so
    /// walking one never cuts a corner.
    /// </summary>
    /// <summary>
    /// Rock only blocks once its collision is built, a moment after the ground appears. Anything that
    /// got into it by then would be shut in for good, so put it on the nearest open ground.
    /// </summary>
    private void FreeFromRock(Node2D body)
    {
        if (Chunks.GetTerrainTypeAtWorldPos(body.GlobalPosition) is not { } terrain || !terrain.HasCollision()) return;

        GroundMap around = body == _player ? _ground : GroundMap.Flood(CellAt(body.GlobalPosition), RescueCells, IsOpen);
        if (around.NearestOpen() is { } cell) body.GlobalPosition = CentreOf(cell);
    }

    private Vector2? NextStepToPlayer(Vector2 from)
    {
        GroundCell cell = CellAt(from);
        return _ground.StepsFrom(cell) > 1 && _ground.TowardOrigin(cell) is { } next ? CentreOf(next) : null;
    }

    private bool IsOpen(GroundCell cell)
    {
        // Every tile in it: 64px is four tiles a side, and one rock is enough to snag on.
        Vector2 corner = new(cell.X * CellSize, cell.Y * CellSize);
        int tile = Chunks.CoordConfig.TilePixelSize;
        for (float y = tile * 0.5f; y < CellSize; y += tile)
            for (float x = tile * 0.5f; x < CellSize; x += tile)
                if (Chunks.GetTerrainTypeAtWorldPos(corner + new Vector2(x, y)) is not { } terrain || terrain.HasCollision())
                    return false;
        return true;
    }

    private void Prune(List<Node2D> nodes)
    {
        for (int i = nodes.Count - 1; i >= 0; i--)
        {
            Node2D node = nodes[i];
            if (IsAlive(node))
            {
                if (node.GlobalPosition.DistanceTo(_player.GlobalPosition) < Forget) continue;
                node.QueueFree();
            }
            nodes.RemoveAt(i);
        }
    }

    private static bool IsAlive(Node2D node) => IsInstanceValid(node) && !node.IsQueuedForDeletion();

    private static void Dress(Node2D crystal, ResourceData data)
    {
        foreach (Node child in crystal.GetChildren())
        {
            if (child is SpriteComponent sprite) sprite.Texture = data.HarvestableTexture;
            else if (child is DropSpawner drops) drops.ResourceId = data.ResourceId;
        }
    }
}
