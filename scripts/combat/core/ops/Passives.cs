using System;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.combat.core.ops;

/// <summary>Numbers for the ops that change how others work. Durations scale with energy.</summary>
public sealed record PassiveTuning(
    double SecondsPerEnergy = 1.0 / 30.0,
    double MaxSeconds = 6.0,
    double AccelerantRate = 2.25,
    double WeatherDamagePerFreeze = 9,
    int WeatherCap = 6)
{
    public double Seconds(double quantity) => Math.Min(quantity * SecondsPerEnergy, MaxSeconds);
}

/// <summary>While it lasts, damage over time on the enemy ticks faster. (<c>accelerant.md</c>)</summary>
public sealed class Accelerant(PassiveTuning tuning = null) : IOp, ITickRateModifier
{
    private readonly PassiveTuning _tuning = tuning ?? new PassiveTuning();
    public OpId Id => OpId.Accelerant;
    public StateId State => StateId.Accelerated;

    public void Apply(ShotContext context, double quantity, EnemyState target) =>
        target.SetFlag(StateId.Accelerated, _tuning.Seconds(quantity));

    // Chill is a slow, not damage: speeding its tick would only make it wear off sooner.
    public double Rate(StateId ticking) =>
        ticking is StateId.Burn or StateId.Corroding or StateId.Frostburn ? _tuning.AccelerantRate : 1;
}

/// <summary>
/// While it lasts, the less Mind an enemy has left, the less chill it takes to freeze it.
/// <see cref="Chill"/> reads the state. (<c>numb.md</c>)
/// </summary>
public sealed class Numb(PassiveTuning tuning = null) : IOp
{
    private readonly PassiveTuning _tuning = tuning ?? new PassiveTuning();
    public OpId Id => OpId.Numb;

    public void Apply(ShotContext context, double quantity, EnemyState target) =>
        target.SetFlag(StateId.Numbed, _tuning.Seconds(quantity));
}

/// <summary>Hits harder for every time the enemy has thawed, up to a cap. (<c>weather.md</c>)</summary>
public sealed class Weather(PassiveTuning tuning = null, SpendTuning spend = null) : IOp
{
    private readonly PassiveTuning _tuning = tuning ?? new PassiveTuning();
    private readonly SpendTuning _spend = spend ?? new SpendTuning();
    public OpId Id => OpId.Weather;

    public void Apply(ShotContext context, double quantity, EnemyState target) =>
        target.DealHpDamage(Math.Min(target.Thaws, _tuning.WeatherCap)
                            * _tuning.WeatherDamagePerFreeze * _spend.Scale(quantity));
}

/// <summary>
/// Marks the enemy to pass everything it carries to its neighbours when it dies.
/// (<c>hex.md</c>)
/// </summary>
public sealed class Hex(PassiveTuning tuning = null) : IOp
{
    private readonly PassiveTuning _tuning = tuning ?? new PassiveTuning();
    public OpId Id => OpId.Hex;

    public void Apply(ShotContext context, double quantity, EnemyState target) =>
        target.SetFlag(StateId.Hexed, _tuning.Seconds(quantity));
}
