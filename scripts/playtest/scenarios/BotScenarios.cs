using System.Linq;
using System.Threading.Tasks;
using towerdefensegame.scripts.run;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>A whole run played by <see cref="Bot"/>. Reports how it went rather than judging it.</summary>
public abstract class BotRun : IScenario
{
    public bool StartsAtTitle => true;
    public bool IsLong => true;

    protected abstract BotPlan Plan { get; }

    public async Task Run(Playtest play)
    {
        await play.ClickButton(play.Run, "Two Fronts");
        Bot bot = new(play, Plan);
        await bot.PlayUntil(() => play.Run.Wave > play.Run.Config.FinalWave);

        int charge = play.Turrets.Sum(t => t.Charge);
        play.Note($"{Plan.Name}: {play.Run.Phase} at wave {play.Run.Wave} after {play.Run.Elapsed:0}s, " +
                  $"core {play.Core.Health.Hp / play.Core.Health.MaxHp:P0}, {play.Turrets.Count} turrets, " +
                  $"{charge} charges, {bot.Trips} trips");
        play.Check(play.Run.Wave >= 3, "the bot got past the opening");
        play.Check(play.Run.Phase is RunDirector.RunPhase.Won or RunDirector.RunPhase.Lost, "the run came to an end");
        await play.Shot("end");
    }
}

public sealed class BotFire : BotRun { protected override BotPlan Plan { get; } = new("fire", 0, "RRQRCR", "RRCCRC"); }

public sealed class BotFrost : BotRun { protected override BotPlan Plan { get; } = new("frost", 0, "SSQSSQ", "SSCCSS"); }

public sealed class BotMixed : BotRun { protected override BotPlan Plan { get; } = new("mixed", 6, "SSCCSS", "EEQEAE", "RACQCC", "AARRAR"); }

/// <summary>Builds turrets and never touches a lattice. It should not get far.</summary>
public sealed class BotLazy : BotRun { protected override BotPlan Plan { get; } = new("lazy", 0, ""); }
