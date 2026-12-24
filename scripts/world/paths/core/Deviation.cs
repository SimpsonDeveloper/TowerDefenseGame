namespace towerdefensegame.scripts.world.paths.core;

/// <summary>
/// The chance an enemy sees through the route each time it is asked: linear in the Mind it has
/// left, so every point of mind-damage buys some safety and an empty Mind never breaks away.
/// Decided in <c>effect-vocab/vocab-overview/illusion.md</c>.
/// </summary>
public sealed record Deviation(double MostPerRoll = 0.025, double RollInterval = 1.0)
{
    public double Chance(double mind, double maxMind) =>
        maxMind <= 0 || mind <= 0 ? 0 : MostPerRoll * (mind < maxMind ? mind / maxMind : 1);
}
