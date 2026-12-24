using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.world.enemies;
using towerdefensegame.scripts.world.resources;

namespace towerdefensegame.scripts.playtest;

/// <summary>What a bot puts in its turrets: one lattice per turret in turn, cells in the order to fill.</summary>
public sealed record BotPlan(string Name, Vector2[] Trail, params string[] Lattices)
{
    /// <summary>How far from where it started it will go for a crystal.</summary>
    public float Roams { get; init; } = float.MaxValue;

    public string Difficulty { get; init; } = "Hard";

    /// <summary>Seconds to move the mouse to something.</summary>
    public double HandSpeed { get; init; } = 0.25;

    /// <summary>Seconds it stands thinking on every trip.</summary>
    public double Dawdles { get; init; }

    /// <summary>Slots in filling order, matching the letters of a lattice. A row opens with each charge.</summary>
    public static readonly (int Row, int Col)[] Order =
        { (0, 0), (0, 1), (1, 1), (0, 2), (1, 2), (2, 2), (2, 1), (3, 1), (3, 2), (4, 2) };
}

/// <summary>
/// Plays a run the way a person does, with keys and mouse: gathers crystals, runs from hunters,
/// and goes back to the pocket to spend. Not clever, but it tries, and it is the same every time.
/// </summary>
public sealed class Bot
{
    private const float Afraid = 230f;       // px at which a hunter starts to push it away
    private const float Panic = 120f;        // px at which it dashes
    private const double Patience = 1.5;     // s without getting anywhere before trying another crystal, longer beside one

    private readonly Playtest _play;
    private readonly BotPlan _plan;
    private readonly HashSet<Vector2> _noRoom = new();
    private readonly Dictionary<TurretTower, string> _lattices = new();
    private readonly Vector2 _home;

    public Bot(Playtest play, BotPlan plan)
    {
        _play = play;
        _plan = plan;
        _home = play.Player.GlobalPosition;
    }

    public int Trips { get; private set; }

    public async Task PlayUntil(Func<bool> done)
    {
        if (_play.PocketContainer.Position == Vector2.Zero) await _play.Press(Key.Tab);   // start from the overworld
        while (!done() && _play.Run.IsRunning)
        {
            await Gather(done);
            _play.Steer(Vector2.Zero);
            double thinks = _play.GameTime + _plan.Dawdles;
            while (_play.GameTime < thinks && _play.Run.IsRunning) await _play.Frames(1);
            if (done() || !_play.Run.IsRunning) break;
            await Spend();
        }
        _play.Steer(Vector2.Zero);
    }

    // ── Overworld ────────────────────────────────────────────────────────────────

    /// <summary>Gather until there is something worth going back for.</summary>
    private async Task Gather(Func<bool> done)
    {
        double giveUp = _play.GameTime + 40;
        Node2D goal = null;
        HashSet<ulong> avoid = new();
        Vector2 last = _play.Player.GlobalPosition;
        double movedAt = _play.GameTime;

        while (!done() && _play.Run.IsRunning && _play.GameTime < giveUp && !CanAffordNext())
        {
            if (!Alive(goal) || avoid.Contains(goal.GetInstanceId())) goal = BestToGather(avoid);

            Vector2 here = _play.Player.GlobalPosition;
            if (here.DistanceTo(last) > 24f) { last = here; movedAt = _play.GameTime; }
            else if (_play.GameTime - movedAt > (Alive(goal) && goal.GlobalPosition.DistanceTo(here) < 130f ? 4 * Patience : Patience))
            {
                if (goal != null) avoid.Add(goal.GetInstanceId());
                movedAt = _play.GameTime;
            }

            Vector2 way = goal == null ? Vector2.Zero : (_play.NextStep(goal.GlobalPosition) - here).Normalized();
            float nearest = float.MaxValue;
            foreach (Node2D hunter in Hunters())
            {
                Vector2 off = here - hunter.GlobalPosition;
                nearest = Mathf.Min(nearest, off.Length());
                if (off.Length() < Afraid) way += off.Normalized() * (Afraid - off.Length()) / Afraid * 2.2f;
            }

            _play.Steer(way.Normalized() * 100f);
            bool dash = nearest < Panic;
            if (dash) await _play.Press(Key.Space);
            else await _play.Frames(2);
        }
        _play.Steer(Vector2.Zero);
    }

    private Node2D BestToGather(HashSet<ulong> avoid)
    {
        HashSet<CrystalKind> wanted = Wanted();
        bool needsOre = !HasOre();
        Vector2 here = _play.Player.GlobalPosition;
        float Worth(Node2D node) => KindOf(node) is { } kind ? wanted.Contains(kind) ? 0.5f : 1f : needsOre ? 0.4f : 2f;
        return _play.Overworld.CrystalsByDistance.Concat(_play.Overworld.OreByDistance)
            .Where(c => !avoid.Contains(c.GetInstanceId()) && c.GlobalPosition.DistanceTo(_home) <= _plan.Roams)
            .OrderBy(c => c.GlobalPosition.DistanceTo(here) * Worth(c)
                          + (Hunters().Any(h => h.GlobalPosition.DistanceTo(c.GlobalPosition) < Afraid) ? 800f : 0f))
            .FirstOrDefault();
    }

    private CrystalKind? KindOf(Node2D crystal) =>
        crystal.GetChildren().OfType<DropSpawner>().FirstOrDefault() is { } drops
            ? _play.Purse.Crystals.FirstOrDefault(d => d.ResourceId == drops.ResourceId)?.Crystal : null;

    private IEnumerable<Node2D> Hunters() =>
        _play.GetTree().GetNodesInGroup("enemies").OfType<EnemyRaycastController>().Where(Alive);

    private static bool Alive(Node2D node) => GodotObject.IsInstanceValid(node) && !node.IsQueuedForDeletion();

    // ── What to buy ──────────────────────────────────────────────────────────────

    private int TurretsWanted() => Math.Min(10, 2 + _play.Run.Wave / 2);

    private TurretTower NextToCharge() =>
        _play.Turrets.Where(t => t.ChargePrice != null).OrderBy(t => t.Charge).ThenBy(t => t.GetIndex()).FirstOrDefault();

    /// <summary>The next big thing: another turret, or a charge for the weakest one.</summary>
    private int NextPrice()
    {
        if (_play.Turrets.Count < TurretsWanted()) return TurretPrice();
        return NextToCharge()?.ChargePrice ?? 12;
    }

    private int TurretPrice() => _play.Builder.PriceOf(Def());

    private TowerDef Def() => _play.TowerDef;

    private bool HasOre() => _play.Purse.Ore >= NextPrice();

    // Ore for the next thing, and a few crystals to put in it.
    private bool CanAffordNext() => HasOre() && _play.Purse.Total >= 3;

    private List<(TurretTower Turret, CellCoord Cell, CrystalKind Kind)> Gaps()
    {
        List<(TurretTower, CellCoord, CrystalKind)> gaps = new();
        for (int i = 0; i < _play.Turrets.Count; i++)
        {
            TurretTower turret = _play.Turrets[i];
            string plan = LatticeOf(turret);
            double cost = 0;
            for (int c = 0; c < plan.Length; c++)
            {
                (int row, int col) = BotPlan.Order[c];
                CrystalKind kind = KindFor(plan[c]);
                cost += CrystalStats.Default.Cost(kind);
                if (!turret.Lattice.Mask.IsUsable(row, col) || cost > turret.CoreEnergy * 0.75) break;
                if (turret.Lattice.At(row, col) == null) gaps.Add((turret, new CellCoord(row, col), kind));
            }
        }
        return gaps;
    }

    /// <summary>
    /// The lattice a turret was given when it was built. It keeps it, since crystals never come back out:
    /// a new one gets whichever the turrets still standing have least of.
    /// </summary>
    private string LatticeOf(TurretTower turret)
    {
        if (_lattices.TryGetValue(turret, out string lattice)) return lattice;
        foreach (TurretTower gone in _lattices.Keys.Where(t => !Alive(t)).ToList()) _lattices.Remove(gone);
        lattice = _plan.Lattices.MinBy(l => _lattices.Values.Count(used => used == l));
        _lattices[turret] = lattice;
        return lattice;
    }

    private HashSet<CrystalKind> Wanted() => Gaps().Select(g => g.Kind).ToHashSet();

    private static CrystalKind KindFor(char initial) =>
        Enum.GetValues<CrystalKind>().First(k => k.ToString()[0] == initial);

    // ── Pocket ───────────────────────────────────────────────────────────────────

    private async Task Spend()
    {
        Trips++;
        await _play.EnterPocket();

        if (_play.Turrets.Count >= 2) await LayWards();

        while (_play.Run.IsRunning && _play.Turrets.Count < TurretsWanted() && _play.Purse.Ore >= TurretPrice())
            if (!await Build()) break;

        foreach (TurretTower turret in _play.Turrets)
            if (_play.Run.IsRunning && Alive(turret)) await Work(turret);

        if (!_play.Run.IsRunning) return;   // it ended while the bot was in here
        await _play.Press(Key.Tab);
        await _play.Until(() => _play.PocketContainer.Position != Vector2.Zero, 2, "the overworld to become the main view");
    }

    private async Task<bool> Build()
    {
        await _play.Press(Key.Key2);
        foreach (Vector2 spot in Spots().Where(s => !_noRoom.Contains(s) && !Taken(s)))
        {
            if (!_play.Run.IsRunning) return false;   // a click now would press a button on the end screen
            int before = _play.Turrets.Count;
            await _play.ClickWorld(spot);
            if (_play.Turrets.Count > before) return true;
            _noRoom.Add(spot);
        }
        _noRoom.Clear();   // an enemy may have been in the way; look again next time
        return false;
    }

    /// <summary>A click there would open the turret instead of building one.</summary>
    private bool Taken(Vector2 spot) => _play.Turrets.Any(t => t.GlobalPosition.DistanceTo(spot) < 100f);

    /// <summary>Two rings round the core, opposite sides first.</summary>
    private IEnumerable<Vector2> Spots()
    {
        Vector2 core = _play.Core.GlobalPosition;
        foreach ((float radius, int count) in new[] { (260f, 6), (430f, 9) })
            for (int i = 0; i < count; i++)
            {
                int turned = i % 2 == 0 ? i / 2 : (count + 1) / 2 + i / 2;
                yield return core + Vector2.FromAngle(Mathf.Tau * turned / count + 0.4f) * radius;
            }
    }

    private async Task Work(TurretTower turret)
    {
        bool charge = _play.Turrets.Count >= TurretsWanted() && turret == NextToCharge()
                      && turret.ChargePrice is { } price && _play.Purse.Ore >= price;
        bool fill = Gaps().Any(g => g.Turret == turret && _play.Purse.Count(g.Kind) > 0);
        if (!charge && !fill) return;

        await _play.Press(Key.Key3);
        if (!Alive(turret)) return;   // it fell while the bot reached for the key
        await _play.ClickWorld(turret.GlobalPosition);
        if (!_play.Editor.Visible) return;

        if (charge) await _play.ClickButton(_play.Editor, "Charge up");

        foreach ((TurretTower owner, CellCoord cell, CrystalKind kind) in Gaps())
        {
            if (owner != turret || _play.Purse.Count(kind) == 0) continue;
            // Out of the crystal that would have linked it: leave this one for the next visit.
            if (turret.Lattice.At(cell.Row, cell.Col) == null && !turret.Lattice.CanJoin(cell.Row, cell.Col)) continue;
            await _play.ClickButton(_play.Editor, kind.ToString());
            await _play.ClickScreen(_play.Editor.ScreenOf(cell));
        }
        await _play.ClickButton(_play.Editor, "Done");
    }

    /// <summary>The wards of the plan, one after another. A spot that is taken is tried a little further round.</summary>
    private async Task LayWards()
    {
        if (_play.Wards.Wards.Count >= _plan.Trail.Length) return;
        await _play.Press(Key.Key4);
        while (_play.Run.IsRunning && _play.Wards.Wards.Count < _plan.Trail.Length && _play.Purse.Ore > 3)
        {
            int before = _play.Wards.Wards.Count;
            for (int tries = 0; tries < 4 && _play.Wards.Wards.Count == before; tries++)
            {
                await _play.ClickWorld(_play.Core.GlobalPosition + _plan.Trail[before].Rotated(tries * 0.12f));
            }
            if (_play.Wards.Wards.Count == before) break;
        }
    }
}
