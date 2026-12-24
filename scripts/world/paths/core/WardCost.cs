using System;

namespace towerdefensegame.scripts.world.paths.core;

/// <summary>
/// What a ward costs: one ore for every stretch of trail it adds, rounded up. Priced by the length
/// walked, so many short hops are never cheaper than one long one.
/// </summary>
public static class WardCost
{
    public static int Of(double tilesWalked, double tilesPerOre) =>
        Math.Max(1, (int)Math.Ceiling(tilesWalked / tilesPerOre));
}
