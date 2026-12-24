using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>Do what the tutorial says, step by step, and end up in a run.</summary>
public sealed class TutorialTeaches : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        await play.Shot("title");
        await play.ClickButton(play.Run, "Tutorial");
        await Step(play, 0, "walk");
        await play.Hold(Key.D, true);
        await play.Until(() => play.Tutorial.Current != 0, 4, "walking to count");
        await play.Hold(Key.D, false);

        await Step(play, 1, "gather");
        play.Check(!play.WaveSpawner.IsTimerActive, "no wave is coming yet");
        for (int tries = 0; tries < 8 && play.Tutorial.Current == 1; tries++)
        {
            Node2D crystal = play.Overworld.CrystalsByDistance.First();
            await play.WalkTo(() => GodotObject.IsInstanceValid(crystal) ? crystal.GlobalPosition : play.Player.GlobalPosition,
                () => !GodotObject.IsInstanceValid(crystal) || play.Tutorial.Current != 1, 12);
            await play.Seconds(1);
        }

        await Step(play, 2, "ore");
        for (int tries = 0; tries < 8 && play.Tutorial.Current == 2; tries++)
        {
            Node2D ore = play.Overworld.OreByDistance.First();
            await play.WalkTo(() => GodotObject.IsInstanceValid(ore) ? ore.GlobalPosition : play.Player.GlobalPosition,
                () => !GodotObject.IsInstanceValid(ore) || play.Tutorial.Current != 2, 40);
            await play.Seconds(1);
        }

        await Step(play, 3, "tab");
        await play.EnterPocket();

        await Step(play, 4, "build");
        await play.Press(Key.Key2);
        Vector2 spot = play.Core.GlobalPosition + new Vector2(280, 0);
        await play.ClickWorld(spot);

        await Step(play, 5, "open");
        await play.Press(Key.Tab);
        await play.Frames(3);
        await play.Shot("wrong_world");
        await play.Press(Key.Tab);
        await play.ClickWorld(spot);

        await Step(play, 6, "combo");
        await play.Press(Key.Escape);
        await play.Frames(3);
        play.Check(play.Tutorial.Current == 5, "closing it early goes back a step");
        await play.ClickWorld(spot);
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 0)));
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 1)));

        await Step(play, 7, "close");
        await play.ClickButton(play.Editor, "Done");

        await Step(play, 8, "enemy");
        await play.Until(() => play.Enemies.Count == 1, 5, "one enemy to come");
        await play.Seconds(1);
        await play.Shot("enemy_here");
        await play.Until(() => play.Tutorial.Current == 9, 60, "the turret to deal with it");
        play.Check(play.Turrets.Count == 1, "the turret survives its lesson");

        await Step(play, 9, "wards");
        await play.Press(Key.Key4);
        await play.ClickWorld(spot + new Vector2(0, 260));
        await play.ClickWorld(spot + new Vector2(260, 260));

        await play.Press(Key.Tab);
        await Step(play, 10, "dash");
        await play.Hold(Key.D, true);
        await play.Press(Key.Space);
        await play.Hold(Key.D, false);
        await play.Until(() => play.Tutorial.Current == 11, 3, "a dash to count");

        await Step(play, 11, "last");
        await play.ClickButton(play.Tutorial, "Start the first wave");
        play.Check(play.Run.Phase == RunDirector.RunPhase.Playing && play.WaveSpawner.IsTimerActive, "the run begins");
        play.Check(!play.Tutorial.Visible, "and the tutorial is gone");
    }

    private static async Task Step(Playtest play, int step, string name)
    {
        await play.Frames(4);
        play.Check(play.Tutorial.Current == step, $"step {step + 1}: {name}");
        await play.Shot(name);
    }
}

/// <summary>Skip it at the first step.</summary>
public sealed class TutorialCanBeSkipped : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        await play.ClickButton(play.Run, "Tutorial");
        await play.Frames(3);
        await play.ClickButton(play.Tutorial, "Skip the tutorial");
        play.Check(play.Run.Phase == RunDirector.RunPhase.Playing && play.Run.Wave == 1, "skipping starts wave 1");
    }
}
