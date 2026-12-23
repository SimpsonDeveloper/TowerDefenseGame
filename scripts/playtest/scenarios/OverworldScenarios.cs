using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>Walking up to a crystal harvests it into the purse, and the field refills.</summary>
public sealed class GatherCrystals : IScenario
{
    public async Task Run(Playtest play)
    {
        play.Purse.Free = false;
        await play.Until(() => play.Overworld.CrystalsByDistance.Count >= 10, 20, "the crystal field to fill");

        await play.WalkTo(() => play.Overworld.CrystalsByDistance[0].GlobalPosition, () => play.Purse.Total > 0, 30);
        play.Check(play.Purse.Total > 0, $"harvested {play.Purse.Total}");
        await play.Shot("gathering");
    }
}

/// <summary>In Two Fronts the overworld hunts you, and what catches you joins the next wave.</summary>
public sealed class HuntersComeAndJoinTheWave : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        await play.ClickButton(play.Run, "Two Fronts");
        await play.Until(() => play.Overworld.HunterCount > 0, 10, "a hunter to appear");
        int queued = play.WaveSpawner.QueueSize;
        await play.Until(() => play.WaveSpawner.QueueSize != queued, 28, "the hunter to catch someone standing still");
        play.Check(play.WaveSpawner.QueueSize == queued + 1, "being caught adds one to the wave");
        await play.Shot("hunted");
    }
}

/// <summary>A dash covers ground no walk could.</summary>
public sealed class DashOutrunsWalking : IScenario
{
    public async Task Run(Playtest play)
    {
        List<Key> ways = new() { Key.D, Key.A, Key.W, Key.S };
        float best = 0;
        foreach (Key way in ways)
        {
            Vector2 from = play.Player.GlobalPosition;
            await play.Hold(way, true);
            await play.Hold(Key.Space, true);
            await play.Seconds(0.2);
            await play.Hold(Key.Space, false);
            await play.Hold(way, false);
            best = Mathf.Max(best, from.DistanceTo(play.Player.GlobalPosition));
            await play.Seconds(1.5);
        }
        play.Check(best > play.Player.MoveSpeed * 0.3f, $"dashed {best:0}px in about 0.25s");
    }
}
