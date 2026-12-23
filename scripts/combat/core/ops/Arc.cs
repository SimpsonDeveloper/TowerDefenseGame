using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.combat.core.ops;

public sealed record ArcTuning(double DamagePerEnergy = 0.12, int MaxJumps = 5, double Reach = 170);

/// <summary>
/// A bolt waiting to leave an enemy: it jumps between enemies carrying <paramref name="Conductor"/>.
/// The pure side cannot see neighbours, so it is queued here and the engine side walks the chain.
/// </summary>
public readonly record struct PendingArc(StateId Conductor, double Damage, int MaxJumps, double Reach);

/// <summary>
/// Lightning that only travels between enemies carrying one state. Fire, Frost and Acid Arc are
/// this with a different conductor. (<c>fire-arc.md</c>, <c>frost-arc.md</c>, <c>acid-arc.md</c>)
/// </summary>
public sealed class Arc(OpId id, StateId conductor, ArcTuning tuning = null) : IOp
{
    private readonly ArcTuning _tuning = tuning ?? new ArcTuning();
    public OpId Id => id;

    public void Apply(ShotContext context, double quantity, EnemyState target)
    {
        if (target.Conducts(conductor))
            target.QueueArc(new PendingArc(conductor, quantity * _tuning.DamagePerEnergy, _tuning.MaxJumps, _tuning.Reach));
    }
}
