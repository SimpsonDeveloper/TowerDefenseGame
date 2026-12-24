using towerdefensegame.scripts.run;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.terrain;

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

/// <summary>Ore lies on stony ground only, crystals never do, and mining it fills the ore count.</summary>
public sealed class OreLiesAmongRocks : IScenario
{
    public async Task Run(Playtest play)
    {
        play.Purse.Free = false;
        await play.Until(() => play.Overworld.Patches.Count(play.Overworld.IsOre) == play.Overworld.OrePatchCount, 20, "ore to appear");
        bool Stony(Node2D node) => play.Overworld.Survey.At(TerrainSurvey.CellAt(node.GlobalPosition)).Terrain == TerrainType.Stone;
        play.Check(play.Overworld.OreByDistance.All(Stony), "every lump of ore is on stony ground");
        play.Check(!play.Overworld.CrystalsByDistance.Any(Stony), "no crystal is");

        play.Check(play.Overworld.Patches.Where(play.Overworld.IsOre).All(p => p.Nodes.Count >= 3), "every patch is worth the walk");

        Node2D nearest = play.Overworld.OreByDistance[0];
        play.Note($"nearest ore is {nearest.GlobalPosition.DistanceTo(play.Player.GlobalPosition):0}px away");
        await play.WalkTo(() => GodotObject.IsInstanceValid(nearest) ? nearest.GlobalPosition : play.Player.GlobalPosition,
            () => play.Purse.Ore > 0, 40);
        play.Check(play.Purse.Ore > 0, $"mined {play.Purse.Ore} ore");
        await play.Shot("ore");
    }
}

/// <summary>In Two Fronts the overworld hunts you, and what catches you joins the next wave.</summary>
public sealed class HuntersComeAndJoinTheWave : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        await play.StartRun();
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
        // Dashing once rerolled the whole map: Space was also a debugging shortcut.
        Vector2 start = play.Player.GlobalPosition;
        string Ground() => string.Concat(Enumerable.Range(0, 400).Select(i =>
            play.Overworld.Chunks.GetTerrainTypeAtWorldPos(start + new Vector2(i % 20 - 10, i / 20 - 10) * 48) is { } t ? ((int)t).ToString() : "?"));
        string before = Ground();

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
        play.Check(Ground() == before, "the ground is the same after dashing");
    }
}

/// <summary>Whatever ends up inside rock is put back on open ground instead of being shut in.</summary>
public sealed class RockLetsGo : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.Seconds(1);
        Vector2 start = play.Player.GlobalPosition;
        bool InRock(Vector2 at) => play.Overworld.Chunks.GetTerrainTypeAtWorldPos(at) is { } terrain && terrain.HasCollision();

        // Well inside: rock 64px to every side as well.
        Vector2? deep = null;
        for (int ring = 1; ring < 60 && deep == null; ring++)
            for (int turn = 0; turn < 48 && deep == null; turn++)
            {
                Vector2 at = start + Vector2.FromAngle(Mathf.Tau * turn / 48) * ring * 32;
                Vector2[] around = { at, at + Vector2.Left * 64, at + Vector2.Right * 64, at + Vector2.Up * 64, at + Vector2.Down * 64 };
                if (System.Array.TrueForAll(around, InRock)) deep = at;
            }
        if (deep is not { } rock) throw new PlaytestFailure("no rock near the start to test in");

        play.Player.GlobalPosition = rock;
        await play.Until(() => !InRock(play.Player.GlobalPosition), 2, "the player to be let out of the rock");
        play.Check(play.Player.GlobalPosition.DistanceTo(rock) < 700, "it comes out nearby");
    }
}

/// <summary>From the overworld, the inset shows the whole pocket and an alert says when it needs you.</summary>
public sealed class PocketCallsForHelp : IScenario
{
    public bool StartsAtTitle => true;

    public async Task Run(Playtest play)
    {
        await play.StartRun();
        for (int i = 0; i < 5; i++) play.SpawnEnemy(new Vector2(900 + i * 220, 700 + i * 200));
        await play.Seconds(0.5);

        foreach (Vector2 corner in new[] { new Vector2(40, 40), new Vector2(2008, 2008) })
        {
            Vector2 at = play.PocketViewport.CanvasTransform * corner;
            play.Check(new Rect2(Vector2.Zero, play.PocketViewport.Size).HasPoint(at), $"the inset reaches {corner}");
        }

        Label message = play.Run.GetNode<Label>("RunAlerts/Message");
        play.Check(!message.Visible, "nothing is said while the core is safe");
        play.Core.Health.TakeDamage(700);
        await play.Frames(2);
        play.Check(message.Visible, "an alert says the core is under attack");
        await play.Shot("alert");

        await play.EnterPocket();
        await play.Frames(5);
        await play.Shot("first-look");
        play.Check(play.PocketCamera.Zoom.X >= 1f, "the pocket opens at full size");
    }
}

/// <summary>Crystals grow in patches of one colour, every colour is somewhere near, and the map shows them.</summary>
public sealed class CrystalsGrowInPatches : IScenario
{
    public async Task Run(Playtest play)
    {
        float first = play.Overworld.CrystalsByDistance[0].GlobalPosition.DistanceTo(play.Player.GlobalPosition);
        play.Check(first < 560, $"the first crystal is in view ({first:0}px)");
        ResourcePatch[] Crystals() => play.Overworld.Patches.Where(p => !play.Overworld.IsOre(p)).ToArray();
        await play.Until(() => Crystals().Length >= 6, 15, "patches to grow");
        await play.Seconds(1);
        play.Check(Crystals().Select(p => p.Data.Crystal).Distinct().Count() == 6, "every kind of crystal is growing somewhere");
        play.Check(play.Overworld.Patches.All(p => p.Standing.Any()), "no patch is empty");
        play.Note("sizes: " + string.Join(", ", play.Overworld.Patches.Select(p => $"{(play.Overworld.IsOre(p) ? "Ore" : p.Data.Crystal)} {p.Standing.Count()}")));
        await play.Shot("map");

        foreach (Node2D crystal in play.Overworld.Patches[0].Standing.ToList()) crystal.QueueFree();
        ResourcePatch gone = play.Overworld.Patches[0];
        await play.Until(() => !play.Overworld.Patches.Contains(gone), 3, "a harvested patch to go");
    }
}

/// <summary>Standing between two crystals mines both at once, in the time one takes.</summary>
public sealed class TwoCrystalsAtOnce : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.Until(() => play.Overworld.CrystalsByDistance.Count >= 10, 20, "the crystal field to fill");
        List<Node2D> pair = play.Overworld.CrystalsByDistance.TakeLast(2).ToList();
        Vector2 here = play.Player.GlobalPosition;
        pair[0].GlobalPosition = here + new Vector2(-62, 0);
        pair[1].GlobalPosition = here + new Vector2(62, 0);

        double start = play.GameTime, first = 0;
        await play.Seconds(0.7);
        await play.Shot("both");
        await play.Until(() =>
        {
            int left = pair.Count(c => GodotObject.IsInstanceValid(c) && !c.IsQueuedForDeletion());
            if (left < 2 && first == 0) first = play.GameTime;
            return left == 0;
        }, 8, "both to break");
        play.Check(play.GameTime - first < 0.2, $"they broke together, after {first - start:0.0}s");
    }
}
