using System.Collections.Generic;
using System.Linq;

namespace towerdefensegame.scripts.towers.crystal.core;

/// <summary>
/// What a player is told about one combo. <paramref name="WorksWith"/> are combos that set up what
/// this one uses: any one of them will do, from this turret or another. Empty if it stands alone.
/// </summary>
public sealed record ComboInfo(OpId Op, string Name, string Does, params OpId[] WorksWith)
{
    /// <summary>The two crystals that make it.</summary>
    public (CrystalKind A, CrystalKind B) Pair { get; } = ComboGuide.PairFor(Op);
}

/// <summary>
/// Every combo in plain words, one short sentence each. The full rules are in
/// <c>docs/tower-design/effect-vocab/ops/</c>; when one changes, change its line here.
/// </summary>
public static class ComboGuide
{
    public static IReadOnlyList<ComboInfo> All { get; } = new ComboInfo[]
    {
        new(OpId.Burn,         "Burn",          "Sets it alight. Strong at first, then fades."),
        new(OpId.ChillFreeze,  "Chill",         "Slows it. Enough chill freezes it solid."),
        new(OpId.Corrode,      "Acid",          "Builds up, then eats a share of its full health."),
        new(OpId.Mark,         "Mark",          "Marks it for Focus and Detonate."),
        new(OpId.Scramble,     "Scramble",      "Switches its shield off."),
        new(OpId.MindDamage,   "Mind drain",    "Drains its mind, so it stays on your wards."),
        new(OpId.Purify,       "Purify",        "Stops a pack from healing itself."),
        new(OpId.Frostburn,    "Frostburn",     "Turns Burn into cold that keeps chilling.", OpId.Burn),
        new(OpId.Shatter,      "Shatter",       "Breaks a frozen or brittle enemy.", OpId.ChillFreeze, OpId.Dissolve),
        new(OpId.Flareup,      "Flareup",       "Uses up all Burn in one burst.", OpId.Burn),
        new(OpId.Dissolve,     "Dissolve",      "Uses up all Acid in one burst. Leaves it brittle.", OpId.Corrode),
        new(OpId.Detonate,     "Detonate",      "Uses up a Mark in one big hit.", OpId.Mark),
        new(OpId.Focus,        "Focus",         "This turret aims at marked enemies first.", OpId.Mark),
        new(OpId.Hex,          "Hex",           "When it dies, its effects jump to its neighbours.", OpId.Burn, OpId.Corrode, OpId.ChillFreeze),
        new(OpId.FireArc,      "Fire Arc",      "Lightning jumps between burning enemies, and lights one more.", OpId.Burn),
        new(OpId.FrostArc,     "Frost Arc",     "Lightning jumps between chilled enemies, and chills one more.", OpId.ChillFreeze),
        new(OpId.AcidArc,      "Acid Arc",      "Lightning jumps between acid-covered enemies, and splashes one more.", OpId.Corrode),
        new(OpId.Numb,         "Numb",          "The less mind it has left, the easier it freezes.", OpId.MindDamage),
        new(OpId.Accelerant,   "Accelerant",    "Burn and Acid work much faster.", OpId.Burn, OpId.Corrode),
        new(OpId.Weather,      "Weather",       "Hits harder for every time it has thawed.", OpId.ChillFreeze),
        new(OpId.ShortCircuit, "Short-circuit", "A big hit on an enemy whose shield is down.", OpId.Scramble),
    };

    private static readonly Dictionary<OpId, ComboInfo> ByOp = All.ToDictionary(info => info.Op);

    public static ComboInfo Of(OpId op) => ByOp[op];

    /// <summary>What two touching crystals make.</summary>
    public static ComboInfo Of(CrystalKind a, CrystalKind b) => ByOp[ComboMatrix.ComboOp(a, b)];

    internal static (CrystalKind A, CrystalKind B) PairFor(OpId op)
    {
        foreach (CrystalKind a in System.Enum.GetValues<CrystalKind>())
            foreach (CrystalKind b in System.Enum.GetValues<CrystalKind>())
                if (ComboMatrix.ComboOp(a, b) == op) return (a, b);
        throw new KeyNotFoundException($"no pair of crystals makes {op}");
    }
}
