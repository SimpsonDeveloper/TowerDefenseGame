using System.Collections.Generic;
using System.Linq;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.combat.core;

/// <summary>What one combo of one turret has done.</summary>
public sealed class ComboScore
{
    /// <summary>Health and shield it took off. Damage past a kill does not count.</summary>
    public double Damage { get; set; }
    public double Mind { get; set; }
    /// <summary>Enemies frozen. Parts of one where several combos piled up the chill.</summary>
    public double Freezes { get; set; }
    /// <summary>Shots in which it changed something about the enemy.</summary>
    public int Uses { get; set; }
}

/// <summary>
/// What a turret's shots have done, combo by combo. <see cref="EnemyState"/> writes it, crediting
/// damage over time to whoever put the state there. It only ever adds up: to know what happened since some
/// moment, keep a <see cref="Copy"/> from then and ask <see cref="Since"/>.
/// </summary>
public sealed class ShotTally
{
    private readonly Dictionary<OpId, ComboScore> _scores = new();

    /// <summary>Damage of the gun itself, without any combo.</summary>
    public double Gun { get; set; }
    public int Shots { get; set; }

    public double Damage => Gun + _scores.Values.Sum(score => score.Damage);

    public ComboScore Of(OpId op)
    {
        if (!_scores.TryGetValue(op, out ComboScore score)) _scores[op] = score = new ComboScore();
        return score;
    }

    public ShotTally Copy() => Since(new ShotTally());

    /// <summary>What was added after <paramref name="earlier"/>, a copy of this one.</summary>
    public ShotTally Since(ShotTally earlier)
    {
        ShotTally since = new() { Gun = Gun - earlier.Gun, Shots = Shots - earlier.Shots };
        foreach ((OpId op, ComboScore now) in _scores)
        {
            ComboScore then = earlier._scores.GetValueOrDefault(op) ?? new ComboScore();
            since._scores[op] = new ComboScore
            {
                Damage = now.Damage - then.Damage, Mind = now.Mind - then.Mind,
                Freezes = now.Freezes - then.Freezes, Uses = now.Uses - then.Uses,
            };
        }
        return since;
    }

    /// <summary>In a few words, in whatever this combo is for. Empty when there is nothing to tell.</summary>
    public string Describe(OpId op)
    {
        if (Shots == 0 || op == OpId.Focus) return "";
        ComboScore score = Of(op);
        return op switch
        {
            OpId.MindDamage => $"{score.Mind:0} mind",
            OpId.ChillFreeze or OpId.Frostburn when score.Freezes >= 0.5 => Count(score.Freezes, "freeze"),
            OpId.ChillFreeze or OpId.Frostburn or OpId.Mark or OpId.Scramble or OpId.Purify or OpId.Numb
                or OpId.Accelerant => Count(score.Uses, "time"),
            _ => $"{score.Damage:0} damage",
        };
    }

    private static string Count(double number, string what) => $"{number:0} {what}{(number is >= 0.5 and < 1.5 ? "" : "s")}";
}
