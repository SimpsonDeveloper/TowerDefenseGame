using System.Collections.Generic;
using System;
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
    public void KindsArriveOneAtATime()
    {
        int line = Enumerable.Range(1, 30).First(w => Count(w, WaveRole.Line) > 0);
        int brute = Enumerable.Range(1, 30).First(w => Count(w, WaveRole.Brute) > 0);
        Assert.True(1 < line && line < brute);
        Assert.Equal(0, Count(line + 1, WaveRole.Line));   // a breather after meeting them
    }

    [Fact]
    public void EveryThemeComesRoundBeforeTheEnd()
    {
        foreach (WaveTheme theme in Enum.GetValues<WaveTheme>())
            Assert.True(Enumerable.Range(6, Tuning.FinalWave - 5).Count(w => WavePlan.Theme(w, Tuning) == theme) >= 2, $"{theme}");
    }

    [Fact]
    public void FinalWaveBringsABoss() => Assert.True(Count(Tuning.FinalWave, WaveRole.Boss) > 0);

    [Fact]
    public void AThemeNeverComesBackWeaker()
    {
        foreach (WaveTheme theme in Enum.GetValues<WaveTheme>())
        {
            int[] waves = Enumerable.Range(6, 95).Where(w => WavePlan.Theme(w, Tuning) == theme).ToArray();
            foreach ((int earlier, int later) in waves.Zip(waves.Skip(1)))
                foreach (WaveRole role in new[] { WaveRole.Swarm, WaveRole.Line, WaveRole.Brute })
                    Assert.True(Count(later, role) >= Count(earlier, role), $"{role} on wave {later}");
        }
        for (int wave = 2; wave <= 100; wave++)
            Assert.True(WavePlan.HpScale(wave, Tuning) > WavePlan.HpScale(wave - 1, Tuning));
    }

    [Fact]
    public void AnEasierRunSendsFewerAndWeakerButStillEveryKind()
    {
        WaveTuning easier = Tuning with { Numbers = 0.6, Health = 0.7 };
        for (int wave = 1; wave <= Tuning.FinalWave; wave++)
        {
            IReadOnlyList<WaveGroup> hard = WavePlan.Wave(wave, Tuning), easy = WavePlan.Wave(wave, easier);
            Assert.Equal(hard.Select(g => g.Role), easy.Select(g => g.Role));
            Assert.True(easy.Sum(g => g.Count) <= hard.Sum(g => g.Count));
            Assert.True(WavePlan.HpScale(wave, easier) < WavePlan.HpScale(wave, Tuning));
        }
    }

    [Fact]
    public void TurretDamageStartsPlainAndStopsGrowing()
    {
        Assert.Equal(1, WavePlan.TurretDamageScale(1, Tuning));
        Assert.True(WavePlan.TurretDamageScale(5, Tuning) > WavePlan.TurretDamageScale(2, Tuning));
        Assert.Equal(Tuning.MostTurretDamage, WavePlan.TurretDamageScale(100, Tuning));
    }

    [Fact]
    public void WavesCountFromOne() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WavePlan.Wave(0, Tuning));
}
