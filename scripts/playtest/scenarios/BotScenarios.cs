using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.run;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>A whole run played by <see cref="Bot"/>. Reports how it went rather than judging it.</summary>
public abstract class BotRun : IScenario
{
    public bool StartsAtTitle => true;
    public bool IsLong => true;

    private const double PhotoInterval = 25;
    private const int FarEnough = 60;

    protected abstract BotPlan Plan { get; }
    protected virtual bool Endless => false;

    public async Task Run(Playtest play)
    {
        play.HandSpeed = Plan.HandSpeed;
        await play.StartRun(Plan.Difficulty);
        Bot bot = new(play, Plan);
        _ = Photograph(play);
        await bot.PlayUntil(() => play.Run.Wave > play.Run.Config.FinalWave);

        if (Endless && play.Run.Phase == RunDirector.RunPhase.Won)
        {
            await play.ClickButton(play.Run, "Continue into endless");
            await bot.PlayUntil(() => play.Run.Wave >= FarEnough);
            play.Check(play.Run.Phase == RunDirector.RunPhase.Lost, $"endless ends before wave {FarEnough}");
        }

        int charge = play.Turrets.Sum(t => t.Charge);
        play.Note($"{Plan.Name}: {play.Run.Phase} at wave {play.Run.Wave} after {play.Run.Elapsed:0}s, " +
                  $"core {play.Core.Health.Hp / play.Core.Health.MaxHp:P0}, {play.Turrets.Count} turrets, " +
                  $"{charge} charges, {bot.Trips} trips");
        play.Check(play.Run.Wave >= 3, "the bot got past the opening");
        play.Check(play.Run.Phase is RunDirector.RunPhase.Won or RunDirector.RunPhase.Lost, "the run came to an end");
        await play.Shot("end");
    }

    /// <summary>A picture now and then, whatever the bot is doing, to look through afterwards.</summary>
    private static async Task Photograph(Playtest play)
    {
        while (true)
        {
            await play.Seconds(PhotoInterval);
            if (play.Run.Phase != RunDirector.RunPhase.Playing) return;
            await play.Shot($"at-{play.GameTime:000}s-wave-{play.Run.Wave:00}");
        }
    }
}

/// <summary>
/// The ways to play that set the difficulty. The first explores, combines and lays wards, and
/// should win. Each of the others neglects one of the three, and should lose.
/// </summary>
internal static class Plans
{
    public static readonly string[] Combined = { "SSCCSS", "EEQEAE", "RRQRCR", "CCQCRR" };

    private const float Start = 0.75f;   // radians: where a loop of wards begins; enemies come from every side

    /// <summary>A loop between the two rings of turrets.</summary>
    private static readonly Vector2[] Loop = Enumerable.Range(0, 5)
        .Select(i => Vector2.FromAngle(Start - Mathf.Tau * (4 - i) / 5) * (345f + 6f * i)).ToArray();

    /// <summary>
    /// A ring round the core, in the band where the first turrets can shoot (512px)
    /// but do not pull enemies in yet (about 365px).
    /// </summary>
    public static readonly Vector2[] Well = Enumerable.Range(0, 6)
        .Select(i => Vector2.FromAngle(-0.35f + Mathf.Tau * i / 6) * 690f).ToArray();

    /// <summary>As many wards, all in among the turrets. Enemies cross them, but late.</summary>
    public static readonly Vector2[] Close = [.. Loop, Vector2.FromAngle(Start + 0.6f) * 345f];

    /// <summary>As many wards, in a line straight out on one side, where few enemies cross them on the way in.</summary>
    public static readonly Vector2[] Behind = Enumerable.Range(0, 6)
        .Select(i => Vector2.FromAngle(4.07f) * (320f + 50f * i)).ToArray();

    public static readonly Vector2[] None = [];
}

public sealed class BotAllThree : BotRun { protected override BotPlan Plan { get; } = new("all three", Plans.Well, Plans.Combined); }

public sealed class BotNoWards : BotRun { protected override BotPlan Plan { get; } = new("no wards", Plans.None, Plans.Combined); }

/// <summary>Lays as many wards as the one that should win, close in. Good enough to win about half the time.</summary>
public sealed class BotCloseWards : BotRun { protected override BotPlan Plan { get; } = new("close wards", Plans.Close, Plans.Combined); }

/// <summary>Lays as many wards, but where enemies do not cross them. Should do no better than none.</summary>
public sealed class BotBadWards : BotRun { protected override BotPlan Plan { get; } = new("bad wards", Plans.Behind, Plans.Combined); }

/// <summary>
/// Plays like someone new: slow hands, long thinks, two colours, and wards close in. Easy is
/// for them; hard is not.
/// </summary>
public abstract class BotNewcomer(string difficulty) : BotRun
{
    protected override BotPlan Plan { get; } = new($"newcomer, {difficulty}", Plans.Close, "SSCCSS", "RRRRRR")
        { Difficulty = difficulty, HandSpeed = 0.7, Dawdles = 8 };
}

public sealed class BotNewcomerEasy() : BotNewcomer("Easy");
public sealed class BotNewcomerMedium() : BotNewcomer("Medium");
public sealed class BotNewcomerHard() : BotNewcomer("Hard");

/// <summary>One ward beside the core.</summary>
public sealed class BotOneWard : BotRun { protected override BotPlan Plan { get; } = new("one ward", [new Vector2(345, 0)], Plans.Combined); }

public sealed class BotStaysHome : BotRun { protected override BotPlan Plan { get; } = new("stays home", Plans.Well, Plans.Combined) { Roams = 700 }; }

public sealed class BotOneNote : BotRun { protected override BotPlan Plan { get; } = new("one note", Plans.Well, "RRQRCR", "RRCCRC"); }

/// <summary>Builds turrets and never touches a lattice.</summary>
public sealed class BotNoCrystals : BotRun { protected override BotPlan Plan { get; } = new("no crystals", Plans.Well, ""); }

/// <summary>The one that should win, carried on past the win until it falls.</summary>
public sealed class BotEndless : BotRun
{
    protected override BotPlan Plan { get; } = new("endless", Plans.Well, Plans.Combined);
    protected override bool Endless => true;
}
