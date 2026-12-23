using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.towers;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>Place a turret with the mouse, then destroy it. The nav mesh must follow both.</summary>
public sealed class PlaceAndDestroyTurret : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();

        Vector2 spot = new(1024, 1024);
        Vector2 west = spot + new Vector2(-300, 0), east = spot + new Vector2(300, 0);
        float open = play.PathLength(west, east);

        await play.Press(Key.Key2);
        play.Check(play.Builder.Mode == TowerPlacementManager.BuildMode.Turrets, "2 selects turret mode");

        await play.ClickWorld(spot);
        play.Check(play.Turrets.Count == 1, "left-click places one turret");
        await play.ClickWorld(spot);
        play.Check(play.Turrets.Count == 1, "a second turret cannot stack on the first");

        await play.Until(() => play.PathLength(west, east) > open + 5, 5, "the nav mesh to route round the turret");
        play.Check(true, "paths route round the turret");
        await play.Shot("placed");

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

        Vector2 spot = new(1024, 1024);
        await play.Press(Key.Key2);
        await play.ClickWorld(spot);
        await play.Press(Key.Key3);
        await play.ClickWorld(spot);

        play.Check(play.LatticeEditor.Visible, "clicking a turret in edit mode opens its crystals");
        play.Check(play.GetTree().Paused, "the game pauses while the editor is open");
        await play.Frames(5);
        await play.Shot("editor");

        await play.ClickButton(play.LatticeEditor, "Done");
        play.Check(!play.LatticeEditor.Visible, "Done closes the editor");
        play.Check(!play.GetTree().Paused, "the game resumes");
    }
}
