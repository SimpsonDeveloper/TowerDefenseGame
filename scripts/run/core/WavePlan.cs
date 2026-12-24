using System;
using System.Collections.Generic;

namespace towerdefensegame.scripts.run.core;

/// <summary>Enemy roles a wave is built from. Which enemy fills each role is the run config's business.</summary>
public enum WaveRole { Swarm, Line, Brute, Boss }

/// <summary>So many of one role.</summary>
public readonly record struct WaveGroup(WaveRole Role, int Count);

/// <summary>The numbers behind <see cref="WavePlan"/>.</summary>
public sealed record WaveTuning(
    int FinalWave = 20,
    double SwarmStart = 2, double SwarmPerWave = 0.8,
    int LineFrom = 3, double LinePerWave = 0.55,
    int BruteFrom = 7, double BrutePerWave = 0.3,
    int BossEvery = 10,
    double HpGrowth = 1.055);

/// <summary>What arrives on each wave. Waves count from 1. Pure, so it can be tested and simulated.</summary>
public static class WavePlan
{
    public static IReadOnlyList<WaveGroup> Wave(int wave, WaveTuning tuning)
    {
        if (wave < 1) throw new ArgumentOutOfRangeException(nameof(wave));

        List<WaveGroup> groups = new();
        Add(groups, WaveRole.Swarm, tuning.SwarmStart + tuning.SwarmPerWave * (wave - 1));
        if (wave >= tuning.LineFrom) Add(groups, WaveRole.Line, 1 + tuning.LinePerWave * (wave - tuning.LineFrom));
        if (wave >= tuning.BruteFrom) Add(groups, WaveRole.Brute, 1 + tuning.BrutePerWave * (wave - tuning.BruteFrom));
        if (IsBossWave(wave, tuning)) Add(groups, WaveRole.Boss, Math.Max(1, wave / tuning.FinalWave));
        return groups;
    }

    public static bool IsBossWave(int wave, WaveTuning tuning) =>
        wave == tuning.FinalWave || wave % tuning.BossEvery == 0;

    /// <summary>Enemy HP and shield multiplier on a wave.</summary>
    public static double HpScale(int wave, WaveTuning tuning) => Math.Pow(tuning.HpGrowth, wave - 1);

    private static void Add(List<WaveGroup> groups, WaveRole role, double count) =>
        groups.Add(new WaveGroup(role, (int)Math.Floor(count)));
}
