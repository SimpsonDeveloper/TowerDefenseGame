using System;
using System.Collections.Generic;
using System.Linq;
using towerdefensegame.scripts.run.core;
using Xunit;

namespace CrystalCore.Tests;

public class WavePlanTests
{
    private static readonly WaveTuning Tuning = new();

    private static int Count(int wave, WaveRole role) =>
        WavePlan.Wave(wave, Tuning).Where(g => g.Role == role).Sum(g => g.Count);

    [Fact]
    public void FirstWaveIsOnlySwarm() =>
        Assert.Equal(new[] { WaveRole.Swarm }, WavePlan.Wave(1, Tuning).Select(g => g.Role));

    [Fact]
    public void RolesArriveOnTheirWave()
    {
        Assert.Equal(0, Count(Tuning.LineFrom - 1, WaveRole.Line));
        Assert.True(Count(Tuning.LineFrom, WaveRole.Line) > 0);
        Assert.Equal(0, Count(Tuning.BruteFrom - 1, WaveRole.Brute));
        Assert.True(Count(Tuning.BruteFrom, WaveRole.Brute) > 0);
    }

    [Fact]
    public void FinalWaveBringsABoss() => Assert.True(Count(Tuning.FinalWave, WaveRole.Boss) > 0);

    [Fact]
    public void WavesNeverShrinkAndKeepGrowingInEndless()
    {
        for (int wave = 2; wave <= 100; wave++)
        {
            foreach (WaveRole role in new[] { WaveRole.Swarm, WaveRole.Line, WaveRole.Brute })
                Assert.True(Count(wave, role) >= Count(wave - 1, role));
            Assert.True(WavePlan.HpScale(wave, Tuning) > WavePlan.HpScale(wave - 1, Tuning));
        }
    }

    [Fact]
    public void WavesCountFromOne() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WavePlan.Wave(0, Tuning));
}
