using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.towers.crystal.ui;
using towerdefensegame.scripts.ui.hud;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>Crystal practice: free crystals, a turret that fires at them, results that move, and the way back.</summary>
public sealed class PracticeCrystals : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        await play.ClickButton(play.Run, "Crystal practice");
        play.Check(play.Run.Phase == RunDirector.RunPhase.Practice && play.Editor.Visible, "the title opens practice");
        TurretTower turret = play.Editor.Range.Turret;

        await play.ClickButton(play.Editor, "This turret");
        await play.Press(Key.Key1);
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 0)));
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 1)));
        await play.HoverScreen(new Vector2(900, 1060));
        await play.Until(() => turret.SinceEdit.Of(OpId.Burn).Damage > 20, 10, "Burn to do damage");
        play.Check(true, "two rubies burn what walks past");
        await play.Seconds(4);
        await play.Shot("burn");
        play.Check(play.Editor.Range.Rate.Text != "...", $"it says how much: {play.Editor.Range.Rate.Text} a second");

        await play.Press(Key.Key6);
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 2)));
        await play.HoverScreen(new Vector2(900, 1060));
        await play.Seconds(5);
        play.Check(play.Editor.Range.Before.Text.Contains("before"), $"and what it was: {play.Editor.Range.Before.Text}");
        play.Check(turret.SinceEdit.Of(OpId.Flareup).Damage > 0, "Flareup gets its own number");
        play.Check(play.Editor.Rows.GetChildren().OfType<ComboRow>().Last() is { Title.Text: "Base damage", Result.Text: not "" },
            "and so does the hit itself");
        await play.Shot("flareup");

        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 2)), MouseButton.Right);
        play.Check(turret.Lattice.At(0, 2) == null, "a right click takes a crystal out");

        await play.ClickButton(play.Editor, "Builds");
        await play.ClickButton(play.Editor, "Use");
        play.Check(turret.Lattice.Cells.Count > 2, "a build takes the place of what is there");

        foreach (Button kind in play.Editor.Range.Kinds.GetChildren().OfType<Button>().Skip(1).ToList())
        {
            await play.ClickScreen(kind.GetGlobalRect().GetCenter());
            await play.Seconds(4);
            await play.Shot($"kind{kind.GetIndex()}");
        }

        await play.ClickButton(play.Editor, "Start over");
        play.Check(play.Editor.Range.Turret.Lattice.Cells.Count == 0, "starting over empties the turret");

        await play.ClickButton(play.Editor, "Back to the menu");
        play.Check(play.Run.Phase == RunDirector.RunPhase.Title && !play.Editor.Visible, "and back to the title");
        await play.Frames(3);
        await play.Shot("title");

        await play.StartRun();
        await play.EnterPocket();
        await play.Press(Key.Key2);
        await play.ClickWorld(play.ByCore(300, 0));
        await play.ClickWorld(play.ByCore(300, 0));
        play.Check(play.Editor.Visible && !play.Editor.Range.Visible && !play.Editor.Board.CanTakeOut,
            "a run after it has no range, and crystals stay in");
        await play.Press(Key.Escape);
        play.Check(!play.GetTree().Paused, "and goes on");
    }
}

/// <summary>The overview: which turrets do the work, with what, and where they are.</summary>
public sealed class OverviewShowsWhoHelps : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        await play.Press(Key.Key2);
        Vector2[] spots = [play.ByCore(0, 280), play.ByCore(280, 280), play.ByCore(0, -220)];
        foreach (Vector2 spot in spots) await play.ClickWorld(spot);
        play.Arm(play.Turrets[0], ReadyBuild.All[0].Name);
        play.Arm(play.Turrets[1], ReadyBuild.All[1].Name);
        await play.Press(Key.Key1);
        await play.LookAt(play.ByCore(130, 280));
        foreach (TurretTower turret in play.Turrets) turret.Health.MaxHp = 1e6;
        for (int i = 0; i < 5; i++) play.SpawnEnemy(play.ByCore(-120 + i * 80, 530), play.Run.Config.Line);
        await play.Seconds(6);
        play.Check(play.Turrets.Any(t => t.Recent.Damage > 0), "the turrets are firing");
        Vector2 lookedAt = play.PocketCamera.Position;

        await play.Press(Key.Key5);
        TurretOverview overview = play.Game.GetNode<TurretOverview>("WhenPaused/EditorLayer/TurretOverview");
        play.Check(overview.Visible && play.GetTree().Paused, "5 opens the overview and stops the game");
        TurretReport[] reports = overview.Reports.GetChildren().OfType<TurretReport>().ToArray();
        play.Check(reports.Length == 3, "every turret is in it");
        play.Check(reports.Select(r => r.Turret.Recent.Damage).SequenceEqual(reports.Select(r => r.Turret.Recent.Damage).OrderDescending()),
            "the one doing the most comes first");

        await play.HoverScreen(reports[2].GetGlobalRect().GetCenter());
        await play.Frames(3);
        await play.Shot("idle");
        await play.HoverScreen(reports[0].GetGlobalRect().GetCenter());
        await play.Frames(3);
        play.Check(overview.Marker.Visible && overview.GetGlobalRect().Encloses(overview.Marker.GetGlobalRect()), "pointing at one shows where it is");
        await play.Shot("best");

        await play.Press(Key.Escape);
        play.Check(!overview.Visible && !play.GetTree().Paused && play.PocketCamera.Position == lookedAt, "Escape goes back to where you were");

        await play.ClickScreen(play.Game.GetNode<BuildBar>("Pausable/Hud/BuildBar").Overview.GetGlobalRect().GetCenter());
        play.Check(overview.Visible, "the button opens it too");
        reports = overview.Reports.GetChildren().OfType<TurretReport>().ToArray();
        TurretTower best = reports[0].Turret;
        await play.ClickScreen(reports[0].GetGlobalRect().GetCenter());
        play.Check(play.Editor.Visible && play.Editor.Board.Lattice == best.Lattice && !overview.Visible, "clicking one opens its crystals");
        await play.ClickButton(play.Editor, "This turret");
        await play.Shot("editor");
        await play.Press(Key.Escape);
        play.Check(!play.GetTree().Paused, "and closing that resumes the game");

        // Every name in a wide row can be read.
        CrystalKind[][] rows =
        [
            [CrystalKind.Ruby, CrystalKind.Emerald, CrystalKind.Ruby, CrystalKind.Ruby],
            [CrystalKind.Amethyst, CrystalKind.Emerald, CrystalKind.Sapphire, CrystalKind.Sapphire],
            [CrystalKind.Amethyst, CrystalKind.Amethyst, CrystalKind.Sapphire, CrystalKind.Citrine],
        ];
        TurretTower empty = play.Turrets[2];
        empty.ChargeUp();
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++) empty.Lattice.Place(row, col, rows[row][col]);
        empty.Recompile();
        await play.LookAt(empty.GlobalPosition);
        await play.ClickWorld(empty.GlobalPosition);
        await play.HoverScreen(new Vector2(900, 1060));
        await play.Frames(3);
        await play.Shot("names");
        Rect2[] names = play.Editor.Board.NamePlates.ToArray();
        play.Check(names.Length == 13 && !names.Where((name, i) => names.Skip(i + 1).Any(other => name.Intersects(other))).Any(),
            $"no combo name covers another ({names.Length})");
        await play.Press(Key.Escape);
    }
}
