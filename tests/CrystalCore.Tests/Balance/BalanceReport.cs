using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using towerdefensegame.scripts.towers.crystal.core;
using Xunit;
using Xunit.Abstractions;

namespace towerdefensegame.tests.crystal.balance;

/// <summary>
/// Prints how strong lattices are. Read it with
/// <c>dotnet test tests/CrystalCore.Tests --filter BalanceReport --logger "console;verbosity=detailed"</c>.
/// </summary>
public class BalanceReport(ITestOutputHelper output)
{
    private sealed record Row(string Kinds, double Overall, double[] Each, string Ops);

    [Theory]
    [InlineData(3, 150)]
    [InlineData(4, 210)]
    [InlineData(5, 270)]
    public void Strongest(int size, double energy)
    {
        List<Row> rows = BalanceLab.Lattices(size, energy)
            .Where((_, i) => size < 5 || i % 5 == 0).AsParallel().Select(kinds =>
        {
            IReadOnlyList<ShotOp> shot = BalanceLab.Compile(kinds, energy).Shot;
            double[] each = BalanceLab.Parades.Select(p => BalanceLab.Strength(shot, p)).ToArray();
            double overall = Math.Pow(each.Aggregate(1.0, (a, b) => a * Math.Max(0.02, b)), 1.0 / each.Length);
            return new Row(kinds, overall, each, string.Join(" ", shot.Select(op => $"{Ops.Display(op.Op)}:{op.Quantity:0}")));
        }).OrderByDescending(r => r.Overall).ToList();

        StringBuilder text = new($"{size} crystals, {energy} energy, {rows.Count} lattices. median {rows[rows.Count / 2].Overall:0.00}\n");
        text.AppendLine("lattice  all   " + string.Join("  ", BalanceLab.Parades.Select(p => p.Name)));
        foreach (Row r in rows.Take(10)) text.AppendLine(Line(r));

        for (int i = 0; i < BalanceLab.Parades.Length; i++)
        {
            int parade = i;
            text.AppendLine($"best against {BalanceLab.Parades[i].Name}:");
            foreach (Row r in rows.OrderByDescending(r => r.Each[parade]).Take(2)) text.AppendLine(Line(r));
        }

        text.AppendLine("best lattice holding each combo:");
        foreach (OpId op in Enum.GetValues<OpId>().Where(o => o != OpId.None))
        {
            Row best = rows.FirstOrDefault(r => r.Ops.Contains(Ops.Display(op) + ":"));
            text.AppendLine($"  {Ops.Display(op),-14}" + (best == null ? "none" : Line(best)));
        }
        output.WriteLine(text.ToString());
        Assert.NotEmpty(rows);
    }

    private static string Line(Row r) =>
        $"{r.Kinds,-7} {r.Overall,5:0.00}  " + string.Join(" ", r.Each.Select(e => $"{e,5:0.00}")) + "   " + r.Ops;
}
