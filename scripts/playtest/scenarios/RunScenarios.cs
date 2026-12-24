using towerdefensegame.scripts.towers.crystal.core;
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.run.ui;
using towerdefensegame.scripts.world;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.world.enemies;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>Waves keep coming by themselves, and an undefended core falls and offers a new run.</summary>
public sealed class RunIsLostAndRestarted : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        play.Check(play.Run.Phase == RunDirector.RunPhase.Title, "the game opens on the title");
        await play.Shot("title");

        await play.StartRun();
        play.Check(play.Run.Phase == RunDirector.RunPhase.Playing, "picking a version starts a run");
        await play.Until(() => play.Run.Wave >= 3, 90, "the third wave to be on its way");
        play.Check(play.Enemies.Count > 0, "the first waves are in the pocket");

        play.Core.Health.TakeDamage(play.Core.Health.Hp);
        await play.Frames(3);
        play.Check(play.Run.Phase == RunDirector.RunPhase.Lost, "the run is lost when the core falls");
        play.Check(play.GetTree().Paused, "the game stops behind the screen");
        await play.Shot("lost");

        await play.ClickButton(play.Run, "New run");
        await play.FollowRestart();
        play.Check(play.Run.Phase == RunDirector.RunPhase.Title, $"a new run opens at the title ({play.Run.Phase})");
        play.Check(play.Enemies.Count == 0, $"no enemies carried over ({play.Enemies.Count})");
        play.Check(!play.GetTree().Paused, "the new game is not paused");
    }
}

/// <summary>Escape puts a tool away first, then pauses; from there the way leads back to the title.</summary>
public sealed class EscapePausesAndLeaves : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        PauseMenu menu = play.Run.GetNode<PauseMenu>("PauseMenu");
        await play.Press(Key.Escape);
        play.Check(!menu.Visible, "Escape does nothing on the title");

        await play.StartRun();
        await play.Press(Key.Escape);
        play.Check(menu.Visible && play.GetTree().Paused, "Escape pauses the run while exploring");
        await play.Shot("paused");
        double at = play.Run.Elapsed;
        await play.Seconds(1);
        play.Check(play.Run.Elapsed == at, "and time stands still");
        await play.Press(Key.Tab);
        await play.Press(Key.N);
        play.Check(!play.Game.GetNode<WorldManager>("Pausable/WorldManager").PocketIsMain && play.Run.Wave == 1, "other keys do nothing behind it");
        await play.Press(Key.Escape);
        play.Check(!menu.Visible && !play.GetTree().Paused, "Escape again carries on");

        await play.EnterPocket();
        await play.Press(Key.Key2);
        await play.Press(Key.Escape);
        play.Check(!menu.Visible && play.Builder.Mode == TowerPlacementManager.BuildMode.Pan, "with a turret in hand, Escape puts it away");
        await play.Press(Key.Key5);
        await play.Press(Key.Escape);
        play.Check(!menu.Visible && !play.GetTree().Paused, "with the overview open, Escape closes that");
        await play.Press(Key.Escape);
        play.Check(menu.Visible, "after that it pauses");

        await play.ClickButton(menu, "Main menu");
        play.Check(menu.Asking.Visible, "leaving asks first");
        await play.Shot("asking");
        await play.ClickButton(menu, "Stay");
        await play.ClickButton(menu, "Resume");
        play.Check(!menu.Visible && !play.GetTree().Paused, "and you can stay");

        await play.Press(Key.Escape);
        await play.ClickButton(menu, "Main menu");
        await play.ClickButton(menu, "Leave");
        await play.FollowRestart();
        play.Check(play.Run.Phase == RunDirector.RunPhase.Title && !play.GetTree().Paused, "or go back to the title");
    }
}

/// <summary>Clearing the final wave wins, and the run can carry on past it.</summary>
public sealed class RunIsWonThenEndless : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        play.Run.Config.FinalWave = 2;
        play.Run.Config.WaveInterval = 3;
        await play.StartRun();

        await play.Until(() => play.Run.Wave == 2 && play.WaveSpawner.QueueSize == 0, 30, "the final wave to fire");
        play.Check(play.Run.Phase == RunDirector.RunPhase.Playing, "the run is not won while the wave lives");

        await play.Until(() =>
        {
            foreach (EnemyNavController enemy in play.Enemies)
                play.Part<HealthComponent>(enemy).TakeDamage(1e9);
            return play.Run.Phase == RunDirector.RunPhase.Won;
        }, 30, "the run to be won once the field is clear");
        await play.Shot("won");

        await play.ClickButton(play.Run, "Continue into endless");
        play.Check(play.Run.Phase == RunDirector.RunPhase.Endless, "the run carries on");
        await play.Until(() => play.Run.Wave >= 5, 40, "waves past the final one");
    }
}

/// <summary>In a run, ore pays for turrets and charging, crystals fill them, and neither is given back.</summary>
public sealed class TurretsCostOre : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        await play.StartRun();
        int start = play.Purse.Ore, crystals = play.Purse.Total;
        play.Check(start > 0 && crystals > 0, $"a run starts with {start} ore and {crystals} crystals");

        await play.EnterPocket();
        await play.Press(Key.Key2);
        int price = play.Builder.PriceOf(play.Builder.PendingTower);
        await play.ClickWorld(new Vector2(1024, 1024));
        play.Check(play.Turrets.Count == 1, "the turret is built");
        play.Check(play.Purse.Ore == start - price && play.Purse.Total == crystals, $"it cost {price} ore and no crystals");
        play.Check(play.Builder.PriceOf(play.Builder.PendingTower) > price, "the next one costs more");

        TurretTower turret = play.Turrets[0];
        int before = play.Purse.Total;
        await play.Press(Key.Key3);
        await play.ClickWorld(new Vector2(1024, 1024));
        await play.Shot("editor");
        await play.ClickButton(play.Editor, "Use");
        int inside = turret.Lattice.Cells.Count;
        play.Check(inside > 0 && play.Purse.Total == before - inside, "filling it uses crystals");
        CrystalKind other = Enum.GetValues<CrystalKind>().First(k => play.Purse.Count(k) > 0 && k != turret.Lattice.At(0, 0).Kind);
        await play.ClickButton(play.Editor, other.ToString());
        await play.ClickScreen(play.Editor.ScreenOf(new CellCoord(0, 0)));
        play.Check(turret.Lattice.At(0, 0).Kind == other && play.Purse.Total == before - inside - 1, "one put over another destroys it");
        int ore = play.Purse.Ore, charge = turret.ChargePrice!.Value, held = play.Purse.Total;
        play.Purse.GiveOre(charge);
        await play.ClickButton(play.Editor, "Charge up");
        play.Check(turret.Charge == 1 && play.Purse.Ore == ore && play.Purse.Total == held, $"charging it cost {charge} ore and no crystals");
        await play.ClickButton(play.Editor, "Done");

        int left = play.Purse.Total + play.Purse.Ore;
        await play.Press(Key.Key2);
        await play.ClickWorld(new Vector2(1024, 1024), MouseButton.Right);
        play.Check(play.Turrets.Count == 0 && play.Purse.Total + play.Purse.Ore == left, "taking the turret down gives nothing back");

        play.Purse.TryPay(play.Purse.Ore);
        await play.Press(Key.Key2);
        await play.ClickWorld(new Vector2(1300, 1024));
        play.Check(play.Turrets.Count == 0, "with no ore left, no turret is built, whatever crystals there are");
        await play.Shot("broke");
    }
}

/// <summary>A ward costs more the further enemies walk to it, and the price shows before it is laid.</summary>
public sealed class LongWardsCostMore : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        await play.StartRun();
        await play.EnterPocket();
        await play.Seconds(0.5);
        Vector2 core = play.Core.GlobalPosition;
        await play.Press(Key.Key4);

        int near = await Lay(play, core + new Vector2(200, 0), "near");
        int far = await Lay(play, core + new Vector2(200, 560), "far");
        play.Check(near == 1, $"one beside the core costs 1 ({near})");
        play.Check(far == 3, $"one 35 tiles on costs 3 ({far})");
    }

    private static async Task<int> Lay(Playtest play, Vector2 spot, string name)
    {
        await play.LookAt(spot);
        await play.HoverScreen(play.Core.GetViewport().CanvasTransform * spot);
        await play.Frames(4);
        await play.Shot(name);
        int shown = play.Builder.WardPrice, before = play.Purse.Ore, wards = play.Wards.Wards.Count;
        await play.ClickWorld(spot);
        await play.Frames(2);
        play.Check(play.Wards.Wards.Count == wards + 1, $"the {name} ward is laid");
        play.Check(before - play.Purse.Ore == shown, $"it took the {shown} it said it would");
        return shown;
    }
}

/// <summary>An easier run gives more time, and the choice is still there for the next one.</summary>
public sealed class DifficultyGivesMoreTime : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        await play.StartRun("Easy");
        play.Check(play.WaveSpawner.SecondsRemaining > 115, $"easy gives two minutes before the first wave ({play.WaveSpawner.SecondsRemaining:0}s)");
        await play.Until(() => play.Run.Wave == 2, 130, "the first wave");
        play.Check(play.WaveSpawner.SecondsRemaining is > 55 and < 61, $"and a minute after that ({play.WaveSpawner.SecondsRemaining:0}s)");

        play.Core.Health.TakeDamage(play.Core.Health.Hp);
        await play.Frames(3);
        await play.ClickButton(play.Run, "New run");
        await play.FollowRestart();
        play.Check(play.Run.Difficulty.DisplayName == "Easy", "a new run starts from the last choice");
        await play.Shot("title");
    }
}

/// <summary>A player who is ready does not have to wait: by key or by click, the wave comes now.</summary>
public sealed class WaveIsSentEarly : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        play.Run.Config.FinalWave = 3;
        await play.Press(Key.N);
        play.Check(play.Run.Phase == RunDirector.RunPhase.Title, "the key does nothing on the title");
        await play.StartRun("Easy");
        await play.Seconds(1);
        await play.Shot("waiting");

        await play.Press(Key.N);
        play.Check(play.Run.Wave == 2, $"the first wave is sent and the second is next ({play.Run.Wave})");
        play.Check(play.WaveSpawner.SecondsRemaining > 55, $"which gets its full countdown ({play.WaveSpawner.SecondsRemaining:0}s)");
        await play.Until(() => play.Enemies.Count > 0, 10, "the enemies to come out");

        await play.ClickScreen(play.Run.GetTree().Root.FindChild("Send", true, false) is Button send
            ? send.GetGlobalRect().GetCenter() : throw new PlaytestFailure("no send button"));
        play.Check(play.Run.Wave == 3, $"a click sends one too ({play.Run.Wave})");

        await play.Press(Key.N);
        await play.Press(Key.N);
        play.Check(play.Run.Wave == 3 && play.Run.Phase == RunDirector.RunPhase.Playing, "nothing is left to send after the last");
        await play.Shot("last_wave");
    }
}
