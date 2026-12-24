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

    private static readonly List<(double Overall, HashSet<OpId> Ops, double Peak)> All =
        BalanceLab.Lattices(Size, Energy).AsParallel().Select(kinds =>
        {
            IReadOnlyList<ShotOp> shot = BalanceLab.Compile(kinds, Energy).Shot;
            return (BalanceLab.Overall(shot), shot.Select(op => op.Op).ToHashSet(),
                    BalanceLab.Parades.Max(p => BalanceLab.Strength(shot, p)));
        }).ToList();

    [Fact]
    public void NothingKillsAnEnemyOfAnySize() => Assert.True(All.Max(l => l.Peak) < 20);

    [Fact]
    public void ThereIsNoSingleBestAnswer()
    {
        List<(double Overall, HashSet<OpId> Ops, double Peak)> strong = All.Where(l => l.Overall > All.Max(b => b.Overall) * 0.5).ToList();

        Assert.True(strong.Count >= 8, $"only {strong.Count} lattices come within half of the best");
        foreach (OpId family in new[] { OpId.Burn, OpId.ChillFreeze, OpId.Corrode, OpId.Mark })
            Assert.Contains(strong, l => l.Ops.Contains(family));
    }

    [Fact]
    public void EveryDamagingComboEarnsItsPlace()
    {
        double best = All.Max(l => l.Overall);
        foreach (OpId op in System.Enum.GetValues<OpId>().Except(Support).Where(o => o != OpId.None))
        {
            double reached = All.Where(l => l.Ops.Contains(op)).Max(l => l.Overall);
            Assert.True(reached >= best * 0.2, $"{op} tops out at {reached:0.00} against a best of {best:0.00}");
        }
    }
}
