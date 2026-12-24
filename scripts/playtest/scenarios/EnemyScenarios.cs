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
