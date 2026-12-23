using System;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.combat.core.ops;

public sealed record FrostburnTuning(
    double ChillPerStack = 0.5,
    double DecayFraction = 0.35,
    int DecayBase = 1,
    double TickInterval = 1.0);

/// <summary>
/// Turns Burn into Frostburn one for one, which ticks chill where Burn would have ticked fire.
/// (<c>frostburn.md</c>)
/// </summary>
public sealed class Frostburn(Chill chill, FrostburnTuning tuning = null) : IOp, ITickingState
{
    private readonly FrostburnTuning _tuning = tuning ?? new FrostburnTuning();
    public OpId Id => OpId.Frostburn;
    public StateId State => StateId.Frostburn;
    public double Interval => _tuning.TickInterval;

    public void Apply(ShotContext context, double quantity, EnemyState target)
    {
        // Energy sets how much Burn it can turn: a trickle does not flip a whole bonfire.
        int most = (int)Math.Ceiling(quantity / 10);
        target.AddStacks(StateId.Frostburn, target.TakeStacks(StateId.Burn, most));
    }

    public void Tick(EnemyState enemy)
    {
        int stacks = enemy.Stacks(StateId.Frostburn);
        chill.Add(enemy, (int)Math.Ceiling(stacks * _tuning.ChillPerStack));
        enemy.TakeStacks(StateId.Frostburn, _tuning.DecayBase + (int)(stacks * _tuning.DecayFraction));
    }
}
