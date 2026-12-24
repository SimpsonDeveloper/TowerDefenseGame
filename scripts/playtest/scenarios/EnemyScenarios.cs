using towerdefensegame.scripts.world.enemies.targeting;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.combat;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.ui.hud;
using towerdefensegame.scripts.world.enemies;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>The coming wave names each kind's answer, and armour can be seen to close and open.</summary>
public sealed class EnemiesShowTheirWeakness : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        RunConfig config = play.Run.Config;
        EnemyType[] kinds = { config.Swarm, config.Line, config.Brute, config.Boss };
        foreach (EnemyType type in kinds) play.WaveSpawner.Enqueue(type);
        await play.Frames(3);

        IncomingEnemy[] rows = play.Run.GetTree().Root.FindChildren("*", nameof(PanelContainer), true, false)
            .OfType<IncomingEnemy>().Where(row => row.IsVisibleInTree()).ToArray();
        play.Check(rows.Length == kinds.Length, "every kind in the wave is listed");
        play.Check(rows.All(row => row.Weakness.Visible && row.Weakness.Texture != null), "each beside the crystal that answers it");

        EnemyNavController brute = play.SpawnEnemy(new Vector2(1000, 1300), config.Brute);
        play.SpawnEnemy(new Vector2(1150, 1300), config.Line);
        await play.Frames(3);
        EnemyState state = play.Part<EnemyStateComponent>(brute).State;
        play.Check(state.IsArmoured, "a brute arrives armoured");
        await play.LookAt(brute.GlobalPosition);
        await play.Shot("armoured");

        state.AddStacks(StateId.Corrode, 1);
        await play.Frames(3);
        play.Check(!state.IsArmoured, "a drop of acid opens its armour");
        await play.Shot("opened");
    }
}

/// <summary>What wards are for: a brute led past a turret leaves it alone, one that is free does not.</summary>
public sealed class WardsProtectTurrets : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        await play.Press(Key.Key4);
        await play.ClickWorld(new Vector2(1100, 600));
        await play.ClickWorld(new Vector2(1100, 1500));
        await play.Press(Key.Key2);
        await play.ClickWorld(new Vector2(1210, 1100));
        play.Check(play.Turrets.Count == 1, "a turret stands beside the route");

        HealthComponent turret = play.Turrets[0].Health;
        turret.MaxHp = 1e6;
        HealthComponent core = play.Core.Health;
        EnemyNavController brute = play.SpawnEnemy(new Vector2(1100, 1700), play.Run.Config.Brute);
        play.Part<HealthComponent>(brute).MaxHp = 1e6;
        play.Part<EnemyStateComponent>(brute).State.DealMindDamage(1e9);   // or it may see through the route

        float nearest = float.MaxValue;
        await play.Until(() =>
        {
            nearest = Mathf.Min(nearest, brute.GlobalPosition.DistanceTo(play.Turrets[0].GlobalPosition));
            return core.Hp < core.MaxHp;
        }, 60, "the brute to reach the core and hit it");
        play.Note($"the brute passed {nearest:0}px from the turret's centre");
        play.Check(nearest < 170, "it passed close by the turret");
        play.Check(turret.Hp >= turret.MaxHp, "led by wards, it never touched the turret");

        await play.Press(Key.Key4);
        foreach (Vector2 ward in new[] { new Vector2(1100, 600), new Vector2(1100, 1500) })
            await play.ClickWorld(ward, MouseButton.Right);
        brute.QueueFree();
        play.SpawnEnemy(new Vector2(1500, 1500), play.Run.Config.Brute);
        await play.Until(() => turret.Hp < turret.MaxHp, 40, "a free brute to go for the turret");
        await play.Shot("free");
    }
}

/// <summary>
/// Past the last ward an enemy goes on to the core, whatever its range for turrets. A range of 0 was
/// once read as no limit, so every Skitter turned back there and walked to the nearest turret.
/// </summary>
public sealed class LedEnemiesGoToTheCore : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        await play.Press(Key.Key2);
        await play.ClickWorld(new Vector2(1260, 1100));
        play.Check(play.Turrets.Count == 1, "a turret stands on the map");
        play.Turrets[0].Health.MaxHp = 1e6;

        EnemyType never = (EnemyType)play.Run.Config.Swarm.Duplicate();
        never.AggroRadius = 0;
        await ReachesTheCore(play, never, "with a range of 0 and no wards");

        await play.Press(Key.Key4);
        await play.ClickWorld(new Vector2(1100, 600));
        await play.ClickWorld(new Vector2(1100, 1500));
        await ReachesTheCore(play, never, "with a range of 0, led by wards");
        await ReachesTheCore(play, play.Run.Config.Swarm, "led by wards");
    }

    private static async Task ReachesTheCore(Playtest play, EnemyType type, string how)
    {
        EnemyNavController skitter = play.SpawnEnemy(new Vector2(1100, 1700), type);
        play.Part<HealthComponent>(skitter).MaxHp = 1e6;
        play.Part<EnemyStateComponent>(skitter).State.DealMindDamage(1e9);   // or it may see through the route
        bool hunted = false;
        double before = play.Core.Health.Hp;
        await play.Until(() =>
        {
            hunted |= skitter.Target != null && GodotObject.IsInstanceValid(skitter.Target) && skitter.Target.IsInGroup("Towers");
            return play.Core.Health.Hp < before;
        }, 40, $"a skitter to hit the core {how}");
        play.Check(!hunted, $"{how}, it never went for the turret");
        skitter.QueueFree();
        await play.Frames(4);
    }
}

/// <summary>Where the wards are decides whether they work: the trail has to reach an enemy before a turret does.</summary>
public sealed class WardsOnlyHoldWhatTouchesThem : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        await play.Press(Key.Key2);
        await play.ClickWorld(new Vector2(1100, 1100));
        HealthComponent turret = play.Turrets[0].Health;
        turret.MaxHp = 1e6;

        await play.Press(Key.Key4);
        await play.ClickWorld(new Vector2(800, 700));
        await play.ClickWorld(new Vector2(1100, 1350));   // in its way, but well inside the ring
        await play.LookAt(new Vector2(1000, 1100));
        await play.Shot("inside");
        EnemyNavController first = Brute(play);
        await play.Until(() => turret.Hp < turret.MaxHp, 40, "a brute to hit the turret, having noticed it before the trail");
        first.QueueFree();

        await play.ClickWorld(new Vector2(800, 1700));
        await play.LookAt(new Vector2(1000, 1300));
        await play.Shot("outside");
        double before = turret.Hp;
        double core = play.Core.Health.Hp;
        EnemyNavController second = Brute(play);
        EnemyStructureTargeter targeter = play.Part<EnemyStructureTargeter>(second);
        await play.Until(() => targeter.Railroaded, 20, "the trail to take hold");
        play.Part<EnemyStateComponent>(second).State.DealMindDamage(1e9);
        await play.LookAt(second.GlobalPosition);
        await play.Shot("led");
        await play.Until(() => play.Core.Health.Hp < core, 60, "it to be led to the core");
        play.Check(turret.Hp >= before, "with the trail out in front, the turret is left alone");
    }

    private static EnemyNavController Brute(Playtest play)
    {
        EnemyNavController brute = play.SpawnEnemy(new Vector2(1100, 1950), play.Run.Config.Brute);
        play.Part<HealthComponent>(brute).MaxHp = 1e6;
        return brute;
    }
}
