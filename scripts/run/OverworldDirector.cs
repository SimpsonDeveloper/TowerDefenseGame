using System;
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
/// Keeps the overworld stocked around the player: crystals on open land, ore among the rocks, and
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
    /// <summary>Patches kept growing around the player. More than there are kinds, so every kind is somewhere.</summary>
    [Export] public int PatchCount { get; set; } = 8;
    [Export] public int SmallestPatch { get; set; } = 4;
    [Export] public int LargestPatch { get; set; } = 6;
    [Export] public float PatchRadius { get; set; } = 240f;

    /// <summary>Closest two patches of crystals, or two of ore, may be, middle to middle.</summary>
    [Export] public float PatchSpacing { get; set; } = 850f;

    /// <summary>Closest two crystals may stand to each other.</summary>
    [Export] public float CrystalSpacing { get; set; } = 140f;

    [ExportGroup("Ore")]
    [Export] public PackedScene OreScene { get; set; }
    [Export] public ResourceData Ore { get; set; }
    /// <summary>Patches kept on stony ground around the player.</summary>
    [Export] public int OrePatchCount { get; set; } = 3;
    /// <summary>Fewer lumps than this are not worth the walk, so no patch starts where they do not fit.</summary>
    [Export] public int SmallestOrePatch { get; set; } = 3;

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
    /// <summary>How far away a patch may grow. The minimap shows about this much.</summary>
    [Export] public float FarthestPatch { get; set; } = 2100f;
    [Export] public float Forget { get; set; } = 2700f;

    private const double RestockInterval = 0.4;

    private readonly List<ResourcePatch> _patches = new();
    private readonly List<Node2D> _hunters = new();
    private readonly RandomNumberGenerator _rng = new();
    private PlayerController _player;
    private double _timer;
    private double _untilHunter;
    private GroundMap _ground;
    private TerrainSurvey _survey;

    public int HunterCount => _hunters.Count;
    public PlayerController Player => _player;
    public TerrainSurvey Survey => _survey;
    public IReadOnlyList<ResourcePatch> Patches => _patches;
    public bool IsOre(ResourcePatch patch) => patch.Data == Ore;
    public IEnumerable<Node2D> Hunters => _hunters.Where(IsAlive);

    /// <summary>Crystals standing, nearest first.</summary>
    public IReadOnlyList<Node2D> CrystalsByDistance => ByDistance(_patches.Where(p => !IsOre(p)));

    /// <summary>Lumps of ore standing, nearest first.</summary>
    public IReadOnlyList<Node2D> OreByDistance => ByDistance(_patches.Where(IsOre));

    private List<Node2D> ByDistance(IEnumerable<ResourcePatch> patches) =>
        patches.SelectMany(p => p.Standing).OrderBy(c => c.GlobalPosition.DistanceSquaredTo(_player.GlobalPosition)).ToList();

    /// <summary>Called via the PlayerSpawner.PlayerSpawned signal.</summary>
    public void OnPlayerSpawned(PlayerController player)
    {
        _player = player;
        _rng.Seed = GD.Randi();
        _untilHunter = HunterRest;

        _survey = new TerrainSurvey(Chunks);

        // The first patch grows in view, so the first thing seen is something to do. The first ore is the
        // closest there can be.
        SurveyGround();
        AddCrystals(300f, 420f);
        foreach (Vector2 at in _ground.Cells.Select(TerrainSurvey.CentreOf).OrderBy(at => at.DistanceSquaredTo(_player.GlobalPosition)))
            if (at.DistanceTo(_player.GlobalPosition) >= PatchRadius && GrowOre(at)) break;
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
        PrunePatches();
        Prune(_hunters);

        int ore = _patches.Count(IsOre);
        if (_patches.Count - ore < PatchCount) AddCrystals(NearestSpawn + PatchRadius, FarthestPatch);
        if (ore < OrePatchCount) AddOre(NearestSpawn + PatchRadius, FarthestPatch);
        if (Run.IsRunning && Run.Version.Threat == OverworldThreat.Hunters && _untilHunter <= 0
            && _hunters.Count < HuntersWanted())
            AddHunter();
    }

    private int HuntersWanted() =>
        Mathf.Min(MaxHunters, Mathf.FloorToInt(HuntersAtStart + HuntersPerWave * (Run.Wave - 1)));

    /// <summary>Far from its own sort, so there is a choice of where to go. The other sort need only not overlap.</summary>
    private bool HasRoom(Vector2 at, bool ore) =>
        _patches.All(p => p.Centre.DistanceTo(at) >= (IsOre(p) == ore ? PatchSpacing : 2 * PatchRadius));

    private bool IsStony(Vector2 at) => _survey.At(TerrainSurvey.CellAt(at)).Terrain == TerrainType.Stone;

    private void AddOre(float nearest, float farthest)
    {
        if (FindGround(nearest, farthest, at => IsStony(at) && HasRoom(at, ore: true)) is { } centre) GrowOre(centre);
    }

    /// <summary>Ore around here, if the rocks leave room for enough of it.</summary>
    private bool GrowOre(Vector2 centre)
    {
        if (!IsStony(centre) || !HasRoom(centre, ore: true)) return false;
        List<Vector2> spots = Spots(centre, stony: true);
        if (spots.Count < SmallestOrePatch) return false;
        Grow(centre, Ore, OreScene, spots);
        return true;
    }

    private void AddCrystals(float nearest, float farthest)
    {
        if (FindGround(nearest, farthest, at => !IsStony(at) && HasRoom(at, ore: false)) is not { } centre) return;

        // Whichever kind there is least of, so the choice is where to go and never whether it exists.
        ResourceData data = Variants.OrderBy(v => _patches.Count(p => p.Data == v)).ThenBy(_ => _rng.Randf()).First();
        Grow(centre, data, CrystalScene, Spots(centre, stony: false));
    }

    /// <summary>A patch's worth of places to stand around a point, on one sort of ground only.</summary>
    private List<Vector2> Spots(Vector2 centre, bool stony)
    {
        int wanted = _rng.RandiRange(SmallestPatch, LargestPatch);
        List<Vector2> spots = new();
        foreach (Vector2 at in _ground.Cells.Select(TerrainSurvey.CentreOf)
                     .Where(at => at.DistanceTo(centre) <= PatchRadius && IsStony(at) == stony).OrderBy(_ => _rng.Randf()).ToList())
        {
            if (spots.Count == wanted) break;
            if (spots.All(s => s.DistanceTo(at) >= CrystalSpacing)) spots.Add(at);
        }
        return spots;
    }

    private void Grow(Vector2 centre, ResourceData data, PackedScene scene, List<Vector2> spots)
    {
        ResourcePatch patch = new() { Centre = centre, Data = data };
        foreach (Vector2 at in spots)
        {
            Node2D node = scene.Instantiate<Node2D>();
            Dress(node, data);
            node.Position = at;
            World.AddChild(node);
            patch.Nodes.Add(node);
        }
        _patches.Add(patch);
    }

    private void PrunePatches()
    {
        for (int i = _patches.Count - 1; i >= 0; i--)
        {
            ResourcePatch patch = _patches[i];
            bool left = patch.Centre.DistanceTo(_player.GlobalPosition) > Forget;
            if (left) foreach (Node2D node in patch.Standing) node.QueueFree();
            if (left || !patch.Standing.Any()) _patches.RemoveAt(i);
        }
    }

    private void AddHunter()
    {
        if (FindGround(NearestSpawn, FarthestSpawn, _ => true) is not { } position) return;

        // Who comes for you is drawn from what the current wave is made of.
        IReadOnlyList<WaveGroup> groups = WavePlan.Wave(Run.Wave, Run.Tuning);
        WaveGroup[] roles = groups.Where(g => g.Role != WaveRole.Boss).ToArray();
        EnemyType type = Run.Config.TypeFor(roles[_rng.RandiRange(0, roles.Length - 1)].Role);

        EnemyRaycastController hunter = EnemyScene.Instantiate<EnemyRaycastController>();
        hunter.ApplyType(type, HunterSpeedScale);
        hunter.Guide = NextStepToPlayer;
        hunter.Position = position;
        World.AddChild(hunter);
        _hunters.Add(hunter);
        _untilHunter = HunterRest * Run.Difficulty.Pace;
    }

    /// <summary>Ground in a ring around the player that they can walk to, and that will do.</summary>
    private Vector2? FindGround(float nearest, float farthest, Func<Vector2, bool> willDo)
    {
        const int Attempts = 60;

        // Only the ring: picking from everywhere hardly ever hit a narrow one.
        List<Vector2> ring = _ground.Cells.Select(TerrainSurvey.CentreOf)
            .Where(at => at.DistanceTo(_player.GlobalPosition) is float away && away >= nearest && away <= farthest).ToList();
        for (int i = 0; i < Attempts && ring.Count > 0; i++)
        {
            Vector2 at = ring[_rng.RandiRange(0, ring.Count - 1)];
            if (willDo(at)) return at;
        }
        return null;
    }

    // ── Ground ───────────────────────────────────────────────────────────────────

    private const int RescueCells = 8;

    /// <summary>What the player can currently walk to. Refreshed as they move.</summary>
    public GroundMap Ground => _ground;

    private void SurveyGround() =>
        _ground = GroundMap.Flood(TerrainSurvey.CellAt(_player.GlobalPosition),
            Mathf.CeilToInt((FarthestPatch + PatchRadius) / TerrainSurvey.CellSize), _survey.IsOpen);

    /// <summary>
    /// Rock only blocks once its collision is built, a moment after the ground appears. Anything that
    /// got into it by then would be shut in for good, so put it on the nearest open ground.
    /// </summary>
    private void FreeFromRock(Node2D body)
    {
        if (Chunks.GetTerrainTypeAtWorldPos(body.GlobalPosition) is not { } terrain || !terrain.HasCollision()) return;

        GroundMap around = body == _player ? _ground : GroundMap.Flood(TerrainSurvey.CellAt(body.GlobalPosition), RescueCells, _survey.IsOpen);
        if (around.NearestOpen() is { } cell) body.GlobalPosition = TerrainSurvey.CentreOf(cell);
    }

    /// <summary>
    /// Where to walk next to get to the player from here. Null when next to them, or off the
    /// surveyed ground: head straight for them. Steps are between neighbouring open cells, so
    /// walking one never cuts a corner.
    /// </summary>
    private Vector2? NextStepToPlayer(Vector2 from)
    {
        GroundCell cell = TerrainSurvey.CellAt(from);
        return _ground.StepsFrom(cell) > 1 && _ground.TowardOrigin(cell) is { } next ? TerrainSurvey.CentreOf(next) : null;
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

    private static void Dress(Node2D node, ResourceData data)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is SpriteComponent sprite) sprite.Texture = data.HarvestableTexture;
            else if (child is DropSpawner drops) drops.ResourceId = data.ResourceId;
        }
    }
}
