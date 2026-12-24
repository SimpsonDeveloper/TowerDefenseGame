using towerdefensegame.scripts.world.paths.core;
using Xunit;

namespace towerdefensegame.tests.crystal;

public class WardCostTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(12, 1)]
    [InlineData(12.1, 2)]
    [InlineData(24, 2)]
    [InlineData(100, 9)]
    public void LongerStretchesCostMore(double tiles, int price) => Assert.Equal(price, WardCost.Of(tiles, 12));

    [Fact]
    public void ShortHopsAreNeverCheaperThanOneLongStretch()
    {
        for (int total = 1; total <= 120; total++)
            for (int hops = 1; hops <= 12; hops++)
                Assert.True(hops * WardCost.Of(total / (double)hops, 12) >= WardCost.Of(total, 12));
    }
}
