using System.Collections.Generic;
using System.Linq;
using towerdefensegame.scripts.towers.crystal.core;
using Xunit;

namespace towerdefensegame.tests.crystal.balance;

/// <summary>
/// Keeps the crystals fair while their numbers are tuned: nothing runs away, and every combo that
/// deals damage earns its place in some lattice. <see cref="BalanceReport"/> prints the figures.
/// </summary>
public class BalanceTests
{
    private const int Size = 4;
    private const double Energy = 210;

    /// <summary>These help in ways one turret and one parade cannot show.</summary>
    private static readonly OpId[] Support = { OpId.MindDamage, OpId.Purify, OpId.Focus, OpId.Numb, OpId.Hex, OpId.Mark };

    private static readonly List<(string Kinds, double[] Each, HashSet<OpId> Ops)> All =
        BalanceLab.Lattices(Size, Energy).AsParallel().Select(kinds =>
        {
            IReadOnlyList<ShotOp> shot = BalanceLab.Compile(kinds, Energy).Shot;
            double[] each = BalanceLab.Parades.Select(p => BalanceLab.Strength(shot, p)).ToArray();
            return (kinds, each, shot.Select(op => op.Op).ToHashSet());
        }).ToList();

    [Fact]
    public void NothingKillsAnEnemyOfAnySize() => Assert.True(All.Max(l => l.Each.Max()) < 20);

    /// <summary>Each kind of enemy has its own answer, so no lattice comes near the best against all of them.</summary>
    [Fact]
    public void ThereIsNoSingleBestAnswer()
    {
        double[] best = BalanceLab.Parades.Select((_, i) => All.Max(l => l.Each[i])).ToArray();
        Assert.DoesNotContain(All, l => l.Each.Select((strength, i) => strength / best[i]).Min() > 0.5);
    }

    /// <summary>The crystal the coming-wave panel names (<c>EnemyType.Weakness</c>) is in the best lattice against it.</summary>
    [Theory]
    [InlineData("pack", 'S')]
    [InlineData("line", 'C')]
    [InlineData("brute", 'E')]
    public void TheNamedWeaknessIsReal(string parade, char crystal)
    {
        int i = System.Array.FindIndex(BalanceLab.Parades, p => p.Name == parade);
        Assert.Contains(crystal, All.MaxBy(l => l.Each[i]).Kinds);
    }

    /// <summary>Against some kind of enemy, a lattice holding the combo is worth building.</summary>
    [Fact]
    public void EveryDamagingComboEarnsItsPlace()
    {
        double[] best = BalanceLab.Parades.Select((_, i) => All.Max(l => l.Each[i])).ToArray();
        foreach (OpId op in System.Enum.GetValues<OpId>().Except(Support).Where(o => o != OpId.None))
        {
            double reached = All.Where(l => l.Ops.Contains(op)).Max(l => l.Each.Select((strength, i) => strength / best[i]).Max());
            Assert.True(reached >= 0.35, $"{op} only ever reaches {reached:P0} of the best");
        }
    }
}
