using towerdefensegame.scripts.towers.crystal.ui;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>Place a turret with the mouse, then destroy it. The nav mesh must follow both.</summary>
public sealed class PlaceAndDestroyTurret : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();

        Vector2 spot = play.ByCore(500, 0);
        Vector2 west = spot + new Vector2(-300, 0), east = spot + new Vector2(300, 0);
        float open = play.PathLength(west, east);

        await play.Press(Key.Key2);
        play.Check(play.Builder.Mode == TowerPlacementManager.BuildMode.Turrets, "2 selects turret mode");

        await play.ClickWorld(spot);
        play.Check(play.Turrets.Count == 1, "left-click places one turret");
        await play.ClickWorld(spot);
        play.Check(play.Turrets.Count == 1 && play.Editor.Visible, "clicking it again opens its crystals instead of stacking");
        await play.Press(Key.Escape);
        play.Check(!play.Editor.Visible && !play.GetTree().Paused, "Escape closes them");

        await play.Press(Key.Key1);
        await play.ClickWorld(spot);
        play.Check(play.Editor.Visible, "so does clicking it while looking around");
        await play.Press(Key.Escape);
        await play.Press(Key.Key2);

        await play.Until(() => play.PathLength(west, east) > open + 5, 5, "the nav mesh to route round the turret");
        play.Check(true, "paths route round the turret");
        await play.Shot("placed");
        await play.LookAt(new Vector2(300, 200));
        await play.Shot("edge");
        await play.LookAt(spot);

        await play.ClickWorld(spot, MouseButton.Right);
        play.Check(play.Turrets.Count == 0, "right-click destroys the turret");
        await play.Until(() => play.PathLength(west, east) < open + 1, 5, "the nav mesh to close the hole");
        play.Check(true, "paths run straight again after the turret is destroyed");

        await play.Press(Key.Escape);
        play.Check(play.Builder.Mode == TowerPlacementManager.BuildMode.Pan, "Escape returns to pan");
    }
}

/// <summary>Open a turret's crystals, check the game pauses, and get back out with Done.</summary>
public sealed class EditCrystals : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();

        Vector2 spot = play.ByCore(300, 0);
        await play.Press(Key.Key2);
        await play.ClickWorld(spot);
        await play.Press(Key.Key3);
        await play.ClickWorld(spot);

        play.Check(play.Editor.Visible, "clicking a turret in edit mode opens its crystals");
        play.Check(play.GetTree().Paused, "the game pauses while the editor is open");
        await play.Frames(5);
        await play.Shot("builds");

        TurretTower turret = play.Turrets[0];
        await play.Press(Key.Key1);
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 0)));
        play.Check(turret.Lattice.At(0, 0)?.Kind == CrystalKind.Ruby, "1 picks ruby, and a click puts it in");
        await play.ClickButton(play.Editor, "This turret");
        await play.HoverScreen(play.Editor.ScreenOf(new CellCoord(0, 1)));
        play.Check(play.Editor.Board.Preview?.Shot.Count == 1, "holding a second beside it previews a combo");
        play.Check(turret.Shot.Shot.Count == 0, "and changes nothing yet");
        await play.Shot("preview");

        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 1)));
        play.Check(turret.Shot.Shot.Any(op => op.Op == OpId.Burn), "putting it in makes Burn");

        CellCoord far = new(0, 4);
        await play.ClickScreen(play.Editor.ScreenOf(far));
        play.Check(turret.Lattice.At(0, 4) == null, "a crystal that touches no other is refused");
        await play.Shot("refused");
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 1)), MouseButton.Right);
        play.Check(turret.Lattice.Cells.Count == 2, "a crystal cannot be taken out");
        await play.Press(Key.Key4);
        await play.HoverScreen(play.Editor.ScreenOf(new CellCoord(0, 0)));
        await play.HoverScreen(play.Editor.ScreenOf(new CellCoord(0, 1)));
        await play.Shot("destroys");
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 1)));
        play.Check(turret.Lattice.At(0, 1).Kind == CrystalKind.Citrine, "but another can be put in its place");
        await play.ClickButton(play.Editor, "Builds");
        play.Check(play.Editor.Rows.GetChildren().OfType<BuildRow>().All(r => r.Use.Disabled), "no build may replace what is there");
        await play.Press(Key.Key1);
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 1)));

        await play.Press(Key.Key4);
        await play.ClickButton(play.Editor, "Combos");
        await play.Shot("combos");
        play.Check(play.Editor.Rows.GetChildCount() == 6 && play.Editor.Rest.GetChildCount() == 15,
            "it lists every combo, those of the picked crystal first");

        await play.ClickButton(play.Editor, "Builds");
        await play.ClickButton(play.Editor, "Use");
        play.Check(turret.Lattice.Cells.Count == 3, "a ready build adds what is missing");
        await play.ClickButton(play.Editor, "Charge up");
        await play.Shot("editor");

        await play.ClickButton(play.Editor, "Done");
        play.Check(!play.Editor.Visible, "Done closes the editor");
        play.Check(!play.GetTree().Paused, "the game resumes");
    }
}

/// <summary>A combo that needs another one shows which crystals make it.</summary>
public sealed class NeedsShowTheirCrystals : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        await play.Press(Key.Key2);
        await play.ClickWorld(play.ByCore(300, 0));
        TurretTower turret = play.Turrets[0];
        foreach (Cell cell in turret.Lattice.Cells.ToList()) turret.Lattice.Remove(cell.Row, cell.Col);
        turret.Lattice.Place(0, 0, CrystalKind.Amethyst);
        turret.Lattice.Place(0, 1, CrystalKind.Quartz);
        turret.Recompile();

        await play.Press(Key.Key3);
        await play.ClickWorld(play.ByCore(300, 0));
        await play.ClickButton(play.Editor, "This turret");
        ComboNeed need = play.Editor.Rows.FindChildren("*", nameof(HBoxContainer), true, false).OfType<ComboNeed>().Single();
        play.Check(need.Title.Text == "Needs Mark" && need.First.Texture != need.Second.Texture, "Focus says it needs Mark, and what makes it");
        await play.Shot("focus");

        await play.ClickButton(play.Editor, "Combos");
        await play.Frames(3);
        play.Editor.Scroll.ScrollVertical = 700;
        await play.Shot("every");
    }
}
