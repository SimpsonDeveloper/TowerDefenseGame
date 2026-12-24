using System;
using System.Collections.Generic;
using System.Linq;
using towerdefensegame.scripts.towers.crystal.core;
using Xunit;

namespace towerdefensegame.tests.crystal;

/// <summary>What the player is told has to cover every combo, and the builds on offer have to work.</summary>
public class ComboGuideTests
{
    [Fact]
    public void EveryPairOfCrystalsIsExplained()
    {
        foreach (CrystalKind a in Enum.GetValues<CrystalKind>())
            foreach (CrystalKind b in Enum.GetValues<CrystalKind>())
                Assert.NotEmpty(ComboGuide.Of(a, b).Does);
        Assert.Equal(21, ComboGuide.All.Count);
    }

    [Fact]
    public void AComboKnowsThePairThatMakesIt() =>
        Assert.All(ComboGuide.All, info => Assert.Equal(info.Op, ComboMatrix.ComboOp(info.Pair.A, info.Pair.B)));

    [Fact]
    public void OnlyCombosThatUseSomethingNameWhatTheyWorkWith() =>
        Assert.All(ComboGuide.All, info => Assert.Equal(Ops.IsInteractive(info.Op), info.WorksWith.Length > 0));

    [Fact]
    public void EveryReadyBuildSetsUpWhatItUses()
    {
        foreach (ReadyBuild build in ReadyBuild.All)
        {
            Lattice lattice = new(LatticeMask.Filled(rows: 2, cols: 5));
            foreach (PlacedCrystal crystal in build.Crystals) lattice.Place(crystal.Row, crystal.Col, crystal.Kind);
            CompileResult result = Compiler.Compile(lattice, coreEnergy: 150);
            HashSet<OpId> ops = result.Shot.Select(op => op.Op).ToHashSet();

            Assert.True(lattice.IsOnePiece, build.Name);
            Assert.False(result.Over, build.Name);
            Assert.Equal(build.Crystals.Count - 1, result.Shot.Count);
            Assert.All(ops, op => Assert.True(
                ComboGuide.Of(op).WorksWith.Length == 0 || ComboGuide.Of(op).WorksWith.Any(ops.Contains),
                $"{build.Name}: nothing sets up {op}"));
        }
    }
}
