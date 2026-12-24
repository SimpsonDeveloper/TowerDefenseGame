using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.run.ui;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.ui.hud;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>
/// Made to be filmed: crystal practice, then a whole run by the bot that should win, with a look at the
/// overview now and then and one at the pause menu.
/// </summary>
public sealed class Showcase : IScenario
{
    public bool StartsAtTitle => true;
    public bool IsLong => true;

    private static readonly BotPlan Plan = new("showcase", Plans.Well, Plans.Combined);
    private static readonly int[] LooksAtWave = [3, 6, 10, 15];

    public async Task Run(Playtest play)
    {
        play.HandSpeed = 0.6;
        await play.Seconds(2);
        await Practise(play);

        await play.Seconds(1);
        await play.StartRun(Plan.Difficulty);
        play.HandSpeed = Plan.HandSpeed;
        Bot bot = new(play, Plan);
        foreach (int wave in LooksAtWave)
        {
            await bot.PlayUntil(() => play.Run.Wave >= wave);
            if (!play.Run.IsRunning) break;
            await LookAtTurrets(play);
            if (wave == LooksAtWave[1]) await Pause(play);
        }
        await bot.PlayUntil(() => play.Run.Wave > play.Run.Config.FinalWave);
        await play.Seconds(4);
        play.Note($"{play.Run.Phase} at wave {play.Run.Wave} after {play.Run.Elapsed:0}s, core {play.Core.Health.Hp / play.Core.Health.MaxHp:P0}");
        play.Check(play.Run.Phase == RunDirector.RunPhase.Won, "a run worth showing is won");
    }

    private static async Task Practise(Playtest play)
    {
        await play.ClickButton(play.Run, "Crystal practice");
        await play.ClickButton(play.Editor, "This turret");
        await Put(play, CrystalKind.Ruby, 0, 0);
        await Put(play, CrystalKind.Ruby, 0, 1);
        await play.Seconds(7);
        await Put(play, CrystalKind.Quartz, 0, 2);
        await play.Seconds(7);
        await Put(play, CrystalKind.Citrine, 1, 1);
        await play.Seconds(5);

        Button[] kinds = play.Editor.Range.Kinds.GetChildren().OfType<Button>().ToArray();
        await play.ClickScreen(kinds[1].GetGlobalRect().GetCenter());
        await play.Seconds(6);
        await play.ClickButton(play.Editor, "Charge up");
        await Put(play, CrystalKind.Amethyst, 1, 2);
        await play.Seconds(6);
        await play.ClickScreen(kinds[3].GetGlobalRect().GetCenter());
        await play.Seconds(6);
        await play.ClickButton(play.Editor, "Back to the menu");
    }

    private static async Task Put(Playtest play, CrystalKind kind, int row, int col)
    {
        await play.ClickButton(play.Editor, kind.ToString());
        await play.HoverScreen(play.Editor.ScreenOf(new CellCoord(row, col)));
        await play.Seconds(0.8);
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(row, col)));
        play.Check(play.Editor.Range.Turret.Lattice.At(row, col)?.Kind == kind, $"{kind} goes in");
        await play.HoverScreen(new Vector2(900, 1060));
    }

    private static async Task LookAtTurrets(Playtest play)
    {
        TurretOverview overview = play.Game.GetNode<TurretOverview>("WhenPaused/EditorLayer/TurretOverview");
        await play.EnterPocket();
        await play.Press(Key.Key5);
        await play.Seconds(1.5);
        foreach (TurretReport report in overview.Reports.GetChildren().OfType<TurretReport>().Take(3).ToArray())
        {
            await play.HoverScreen(report.GetGlobalRect().GetCenter());
            await play.Seconds(1.6);
        }
        await play.Press(Key.Escape);
        await BackOut(play);
    }

    private static async Task Pause(Playtest play)
    {
        PauseMenu menu = play.Run.GetNode<PauseMenu>("PauseMenu");
        await play.Press(Key.Escape);
        await play.Seconds(2);
        await play.ClickButton(menu, "Resume");
    }

    private static async Task BackOut(Playtest play)
    {
        await play.Press(Key.Tab);
        await play.Until(() => play.PocketContainer.Position != Vector2.Zero, 2, "the overworld to become the main view");
    }
}
