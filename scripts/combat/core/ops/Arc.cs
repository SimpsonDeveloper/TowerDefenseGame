using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.combat.core.ops;

public sealed record ArcTuning(
    double DamagePerEnergy = 0.14, double SeedPerEnergy = 1.0 / 25, int MaxJumps = 5, double Reach = 170);

/// <summary>
/// A bolt waiting to leave an enemy: it jumps between enemies carrying <paramref name="Conductor"/>.
/// The pure side cannot see neighbours, so it is queued here and the engine side walks the chain.
/// <paramref name="Seed"/> is how much of the conductor it leaves on the enemy it grounds in.
/// </summary>
public readonly record struct PendingArc(StateId Conductor, double Damage, int Seed, int MaxJumps, double Reach)
{
    /// <summary>Hits an enemy on behalf of whoever fired the arc. Set when it is queued.</summary>
    internal System.Action<EnemyState, System.Action> Strike { get; init; }
}

/// <summary>
/// Lightning that only travels between enemies carrying one state. Fire, Frost and Acid Arc are
/// this with a different conductor. Where the chain runs out it grounds in one enemy that does not
/// carry the state and leaves some on it, which is how a wave gets painted. (<c>fire-arc.md</c>, <c>frost-arc.md</c>, <c>acid-arc.md</c>)
/// </summary>
public sealed class Arc(OpId id, StateId conductor, ArcTuning tuning = null) : IOp
{
    private readonly ArcTuning _tuning = tuning ?? new ArcTuning();
    public OpId Id => id;

    public void Apply(ShotContext context, double quantity, EnemyState target)
    {
        if (target.Conducts(conductor))
            target.QueueArc(new PendingArc(conductor, quantity * _tuning.DamagePerEnergy,
                (int)System.Math.Ceiling(quantity * _tuning.SeedPerEnergy), _tuning.MaxJumps, _tuning.Reach));
    }
}
