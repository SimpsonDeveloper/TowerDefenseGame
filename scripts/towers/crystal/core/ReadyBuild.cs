using System.Collections.Generic;
using System.Linq;

namespace towerdefensegame.scripts.towers.crystal.core;

/// <summary>A lattice worth building, for a player who does not know the combos yet.</summary>
public sealed record ReadyBuild(string Name, string GoodFor, IReadOnlyList<PlacedCrystal> Crystals)
{
    /// <summary>All of them fit a turret that has never been charged.</summary>
    public static IReadOnlyList<ReadyBuild> All { get; } = new[]
    {
        Chain("Wildfire", "Crowds", CrystalKind.Ruby, CrystalKind.Ruby, CrystalKind.Citrine),
        Chain("Deep freeze", "Fast enemies", CrystalKind.Sapphire, CrystalKind.Sapphire, CrystalKind.Quartz),
        Chain("Acid bath", "Armour and huge health", CrystalKind.Emerald, CrystalKind.Emerald, CrystalKind.Emerald),
        Chain("Shield breaker", "Shields", CrystalKind.Citrine, CrystalKind.Citrine, CrystalKind.Quartz),
        Chain("Headhunter", "One strong enemy", CrystalKind.Ruby, CrystalKind.Amethyst, CrystalKind.Citrine),
    };

    private static ReadyBuild Chain(string name, string goodFor, params CrystalKind[] kinds) =>
        new(name, goodFor, kinds.Select((kind, i) => new PlacedCrystal(ChainSlot(i).Row, ChainSlot(i).Col, kind)).ToList());

    /// <summary>Slots that each touch the next, from the bottom up.</summary>
    private static (int Row, int Col) ChainSlot(int i) => i switch { 0 => (0, 0), 1 => (0, 1), _ => (1, 1) };
}
