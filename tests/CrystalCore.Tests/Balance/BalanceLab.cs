using System;
using System.Collections.Generic;
using System.Linq;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.combat.core.ops;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.tests.crystal.balance;

/// <summary>A group of enemies walking past one turret. Numbers follow <c>assets/enemies/</c>.</summary>
public sealed record Parade(string Name, int Count, double Hp, double Shield, double Mind, double Speed);

/// <summary>
/// One turret with one lattice against one parade, without the engine. It answers a single
/// question: how many times tougher could they be and still lose most of their health before they
/// are out of range? That number, the strength, compares any two lattices.
/// </summary>
public static class BalanceLab
{
    private const double FireInterval = 0.5;
    private const double BaseDamage = 2;
    private const double Range = 900;       // px walked under fire, about the turret's reach across
    private const double Spacing = 60;      // px between one enemy and the next
    private const double Step = 1.0 / 30;
    private const double Enough = 0.7;      // share of all their health that has to go
    private const double ShieldRearm = 1.0; // as EnemyStateComponent

    public static readonly Parade[] Parades =
    {
        new("pack", 6, 60, 0, 60, 300),
        new("line", 3, 200, 100, 100, 160),
        new("titan", 1, 2200, 600, 400, 110),
    };

    private sealed class Walker : IEnemyVitals
    {
        public EnemyState State;
        public double Hp { get; set; }
        public double MaxHp { get; init; }
        public double Mind { get; set; }
        public double MaxMind { get; init; }
        public double MoveSpeed { get; init; }
        public double Shield;
        public double ShieldOff;
        public double ShieldRearmIn;
        public double Lost => Math.Clamp(1 - Hp / MaxHp, 0, 1);
        public double At;
        public bool Alive => Hp > 0;
        public bool InRange => At >= 0 && At <= Range;

        public void Take(double damage)
        {
            if (ShieldOff <= 0 && Shield > 0)
            {
                double absorbed = Math.Min(Shield, damage);
                Shield -= absorbed;
                damage -= absorbed;
            }
            Hp -= damage;
        }
    }

    public static double Strength(IReadOnlyList<ShotOp> shot, Parade parade)
    {
        double low = 0, high = 0.05;
        while (high < 60 && Clears(shot, parade, high)) { low = high; high *= 2; }
        for (int i = 0; i < 6; i++)
        {
            double mid = (low + high) / 2;
            if (Clears(shot, parade, mid)) low = mid; else high = mid;
        }
        return low;
    }

    /// <summary>Strength over all parades: the geometric mean, so being hopeless at one costs a lot.</summary>
    public static double Overall(IReadOnlyList<ShotOp> shot) =>
        Math.Pow(Parades.Select(p => Math.Max(0.02, Strength(shot, p))).Aggregate(1.0, (a, b) => a * b), 1.0 / Parades.Length);

    private static bool Clears(IReadOnlyList<ShotOp> shot, Parade parade, double toughness)
    {
        CombatRules rules = CombatRules.Default;
        bool focus = shot.Any(op => op.Op == OpId.Focus);
        List<Walker> walkers = Enumerable.Range(0, parade.Count).Select(i =>
        {
            Walker w = new()
            {
                Hp = parade.Hp * toughness, MaxHp = parade.Hp * toughness, Mind = parade.Mind, MaxMind = parade.Mind,
                MoveSpeed = parade.Speed, Shield = parade.Shield, At = -i * Spacing,
            };
            w.State = new EnemyState(w);
            return w;
        }).ToList();

        double cooldown = 0;
        for (double t = 0; t < 60; t += Step)
        {
            cooldown -= Step;
            if (cooldown <= 0)
            {
                // Nearest the turret is nearest the middle of the range, as in the game.
                Walker target = walkers.Where(w => w.Alive && w.InRange)
                    .OrderByDescending(w => focus && w.State.IsActive(StateId.Mark))
                    .ThenBy(w => Math.Abs(w.At - Range / 2)).FirstOrDefault();
                if (target != null)
                {
                    cooldown = FireInterval;
                    target.Take(BaseDamage);
                    ShotResolver.Resolve(shot, target.State, rules);
                }
            }

            foreach (Walker w in walkers)
            {
                if (!w.Alive) continue;
                w.State.Tick(Step, rules);
                w.At += w.MoveSpeed * w.State.SpeedScale(rules) * Step;
                w.Mind = Math.Max(0, w.Mind - w.State.TakeMindDamage());
                w.ShieldOff = Math.Max(w.ShieldOff - Step, w.State.TakeShieldDisable());
                bool down = parade.Shield > 0 && (w.Shield <= 0 || w.ShieldOff > 0);
                w.ShieldRearmIn = w.State.IsActive(StateId.ShieldDown) || !down ? ShieldRearm : w.ShieldRearmIn - Step;
                if (!down) w.State.Clear(StateId.ShieldDown);
                else if (w.ShieldRearmIn <= 0 || w.ShieldRearmIn == ShieldRearm) w.State.SetFlag(StateId.ShieldDown, 0);
                foreach (PendingArc arc in w.State.TakeArcs()) Discharge(arc, w, walkers);
            }

            foreach (Walker w in walkers)
            {
                double owed = w.State.TakeHpDamage();
                if (!w.Alive || owed <= 0) continue;
                w.Take(owed);
                if (!w.Alive && w.State.IsActive(StateId.Hexed))
                    foreach (Walker other in walkers)
                        if (other.Alive && Math.Abs(other.At - w.At) <= 160) w.State.SpreadTo(other.State);
            }

            if (walkers.All(w => !w.Alive || w.At > Range)) break;
        }
        return walkers.Average(w => w.Lost) >= Enough;
    }

    private static void Discharge(PendingArc arc, Walker from, List<Walker> walkers)
    {
        HashSet<Walker> struck = new() { from };
        for (int jump = 0; jump < arc.MaxJumps; jump++)
        {
            Walker next = walkers.Where(w => w.Alive && !struck.Contains(w) && Math.Abs(w.At - from.At) <= arc.Reach)
                                 .OrderByDescending(w => w.State.Conducts(arc.Conductor))
                                 .ThenBy(w => Math.Abs(w.At - from.At)).FirstOrDefault();
            if (next == null || !next.State.ReceiveArc(arc)) return;
            struck.Add(next);
            from = next;
        }
    }

    // ── Lattices ─────────────────────────────────────────────────────────────────

    /// <summary>The slots a turret fills first: along the bottom, then up. A prefix is always connected.</summary>
    public static readonly (int Row, int Col)[] Order = { (0, 0), (0, 1), (1, 1), (0, 2), (1, 2), (2, 2) };

    public static CompileResult Compile(string kinds, double energy)
    {
        Lattice lattice = new(LatticeMask.Filled(6, 5));
        for (int i = 0; i < kinds.Length; i++) lattice.Place(Order[i].Row, Order[i].Col, Kind(kinds[i]));
        return Compiler.Compile(lattice, energy);
    }

    public static CrystalKind Kind(char initial) =>
        Enum.GetValues<CrystalKind>().First(k => k.ToString()[0] == initial);

    /// <summary>Every way to fill the first <paramref name="size"/> slots that the energy can pay for.</summary>
    public static IEnumerable<string> Lattices(int size, double energy)
    {
        const string Kinds = "RSECAQ";
        IEnumerable<string> built = new[] { "" };
        for (int i = 0; i < size; i++) built = built.SelectMany(b => Kinds.Select(k => b + k));
        return built.Where(k => Compile(k, energy) is { Over: false } r && r.Ops.All(op => !op.Debt));
    }
}
