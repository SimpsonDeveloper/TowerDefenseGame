using System;
using System.Collections.Generic;

namespace towerdefensegame.scripts.run.core;

/// <summary>Enemy roles a wave is built from. Which enemy fills each role is the run config's business.</summary>
public enum WaveRole { Swarm, Line, Brute, Boss }

/// <summary>What a wave is mostly made of, so that no one kind of turret answers every wave.</summary>
public enum WaveTheme { Rush, Shields, Siege, Mixed }

/// <summary>So many of one role.</summary>
public readonly record struct WaveGroup(WaveRole Role, int Count);

/// <summary>
/// The numbers behind <see cref="WavePlan"/>. A wave has a budget that grows every wave, and each
/// enemy costs some of it: a few heavy ones or a crowd of light ones.
/// </summary>
public sealed record WaveTuning(
    int FinalWave = 20,
    double BudgetStart = 3, double BudgetPerWave = 0.95,
    double SwarmCost = 1, double LineCost = 2.5, double BruteCost = 5,
    int BossEvery = 10,
    double HpGrowth = 1.055,
    double TurretDamagePerWave = 0.2, double MostTurretDamage = 4,
    double Numbers = 1, double Health = 1);

/// <summary>What arrives on each wave. Waves count from 1. Pure, so it can be tested and simulated.</summary>
public static class WavePlan
{
    // The first five bring the kinds in one at a time, with a breather between.
    private static readonly WaveTheme[] Opening =
        { WaveTheme.Rush, WaveTheme.Rush, WaveTheme.Shields, WaveTheme.Rush, WaveTheme.Siege };

    private static readonly WaveTheme[] Cycle =
        { WaveTheme.Shields, WaveTheme.Rush, WaveTheme.Siege, WaveTheme.Mixed };

    public static WaveTheme Theme(int wave, WaveTuning tuning) =>
        wave < 1 ? throw new ArgumentOutOfRangeException(nameof(wave))
        : IsBossWave(wave, tuning) ? WaveTheme.Mixed
        : wave <= Opening.Length ? Opening[wave - 1]
        : Cycle[(wave - Opening.Length - 1) % Cycle.Length];

    public static IReadOnlyList<WaveGroup> Wave(int wave, WaveTuning tuning)
    {
        WaveTheme theme = Theme(wave, tuning);
        double budget = tuning.Numbers * (tuning.BudgetStart + tuning.BudgetPerWave * (wave - 1));
        bool opening = wave <= Opening.Length;

        (double swarm, double line, double brute) = theme switch
        {
            WaveTheme.Rush => opening ? (1, 0, 0) : (0.75, 0.25, 0),
            WaveTheme.Shields => (0.25, 0.75, 0),
            WaveTheme.Siege => (0.3, 0, 0.7),
            _ => (0.35, 0.3, 0.35),
        };

        List<WaveGroup> groups = new();
        Add(groups, WaveRole.Swarm, swarm * budget / tuning.SwarmCost);
        Add(groups, WaveRole.Line, line * budget / tuning.LineCost);
        Add(groups, WaveRole.Brute, brute * budget / tuning.BruteCost);
        if (IsBossWave(wave, tuning)) groups.Add(new WaveGroup(WaveRole.Boss, Math.Max(1, wave / tuning.FinalWave)));
        return groups;
    }

    public static bool IsBossWave(int wave, WaveTuning tuning) =>
        wave == tuning.FinalWave || wave % tuning.BossEvery == 0;

    /// <summary>Enemy HP and shield multiplier on a wave.</summary>
    public static double HpScale(int wave, WaveTuning tuning) => tuning.Health * Math.Pow(tuning.HpGrowth, wave - 1);

    /// <summary>
    /// Damage multiplier against turrets. Only enemies the trail did not catch ever hit one, so this is
    /// how much a badly laid trail costs: little at first, a lot later.
    /// </summary>
    public static double TurretDamageScale(int wave, WaveTuning tuning) =>
        Math.Min(1 + tuning.TurretDamagePerWave * (wave - 1), tuning.MostTurretDamage);

    /// <summary>A role the theme calls for always sends at least one.</summary>
    private static void Add(List<WaveGroup> groups, WaveRole role, double count)
    {
        if (count > 0) groups.Add(new WaveGroup(role, Math.Max(1, (int)Math.Round(count))));
    }
}
