using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.combat;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.world.enemies;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>
/// Turrets kill an enemy, and their crystals put their states on it along the way. Three of them:
/// one turret alone loses to one Chonky.
/// </summary>
public sealed class TurretsKillEnemy : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        await play.Press(Key.Key2);
        foreach (int x in new[] { 850, 1024, 1200 }) await play.ClickWorld(new Vector2(x, 1024));
        play.Check(play.Turrets.Count == 3, "three clicks place three turrets");

        EnemyNavController enemy = play.SpawnEnemy(new Vector2(1500, 1500));
        HealthComponent health = play.Part<HealthComponent>(enemy);
        EnemyState state = play.Part<EnemyStateComponent>(enemy).State;
        HashSet<StateId> seen = new();

        await play.Until(() =>
        {
            if (!GodotObject.IsInstanceValid(enemy)) return true;
            seen.UnionWith(state.ActiveStates);
            return health.Hp < health.MaxHp;
        }, 20, "a turret to hurt the enemy");
        await play.Shot("under_fire");

        await play.Until(() =>
        {
            if (!GodotObject.IsInstanceValid(enemy)) return true;
            seen.UnionWith(state.ActiveStates);
            return false;
        }, 60, "the enemy to die");

        play.Note($"turrets left: {play.Turrets.Count} of 3");
        play.Note($"states seen: {string.Join(", ", seen)}");
        play.Check(play.Enemies.Count == 0, "the turrets killed the enemy");
        play.Check(seen.Contains(StateId.Burn), "the starter lattice set it burning");
    }
}

/// <summary>Lay wards with the mouse; an enemy joins at the far end and walks them inward to the core.</summary>
public sealed class EnemyWalksWards : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        await play.Press(Key.Key4);

        Vector2[] spots = { new(1100, 600), new(1100, 1400), new(1700, 1400) };
        foreach (Vector2 spot in spots) await play.ClickWorld(spot);
        play.Check(play.Wards.Wards.Count == spots.Length, "three clicks lay three wards");
        play.Check(!play.Wards.IsBroken, "every leg of the route is walkable");

        EnemyNavController enemy = play.SpawnEnemy(new Vector2(1800, 700));
        HealthComponent core = play.Part<HealthComponent>(play.Core);
        List<int> visited = new();

        await play.LookAt(new Vector2(1200, 1000));
        await play.Seconds(3);
        await play.Shot("walking");

        await play.Until(() =>
        {
            for (int i = 0; i < spots.Length; i++)
                if (!visited.Contains(i) && enemy.GlobalPosition.DistanceTo(spots[i]) < 32) visited.Add(i);
            return core.Hp < core.MaxHp;
        }, 60, "the enemy to reach the core and hit it");

        play.Note($"wards visited in order: {string.Join(", ", visited)}");
        play.Check(visited.Count == 3 && visited[0] == 2 && visited[1] == 1 && visited[2] == 0,
                   "it walked the wards from the far end inward");
        await play.LookAt(play.Core.GlobalPosition);
        await play.Shot("at_core");
    }
}

/// <summary>With no wards, an enemy that passes a turret leaves its course to attack it.</summary>
public sealed class FreeEnemyAttacksTurret : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        await play.Press(Key.Key2);
        await play.ClickWorld(new Vector2(1024, 1024));
        if (play.Turrets.Count != 1) throw new PlaytestFailure("the turret was not placed");

        HealthComponent turret = play.Turrets[0].Health;
        HealthComponent core = play.Part<HealthComponent>(play.Core);
        for (int i = 0; i < 4; i++) play.SpawnEnemy(new Vector2(1450 + i * 50, 1500));

        await play.Until(() => turret.Hp < turret.MaxHp || core.Hp < core.MaxHp, 40, "an enemy to attack something");
        await play.Shot("attacked");
        play.Check(turret.Hp < turret.MaxHp, "the turret was attacked");
        play.Check(core.Hp >= core.MaxHp, "the core was not reached first");
    }
}

/// <summary>Left alone, the overworld enemy finds the player and sends a wave to the pocket.</summary>
public sealed class OverworldContactSendsWave : IScenario
{
    public async Task Run(Playtest play)
    {
        play.SpawnOverworldEnemy(new Vector2(0, -90));
        await play.Until(() => play.WaveSpawner.QueueSize > 0, 30, "the overworld enemy to touch the player");
        play.Check(play.WaveSpawner.IsTimerActive, "contact starts the wave timer");
        await play.Shot("overworld");
    }
}

/// <summary>The real wave path: enemies queued from the overworld arrive through portals.</summary>
public sealed class WaveArrives : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();

        EnemyType type = GD.Load<EnemyType>("res://assets/enemies/chonky_enemy.tres");
        for (int i = 0; i < 6; i++) play.WaveSpawner.Enqueue(type);
        play.Check(play.WaveSpawner.IsTimerActive, "queueing enemies starts the wave timer");

        await play.Until(() => play.Enemies.Count == 6, play.WaveSpawner.WaveInterval + 10, "all six enemies to arrive");
        play.Check(true, "all six enemies arrived");
        await play.Shot("wave");

        HealthComponent core = play.Part<HealthComponent>(play.Core);
        await play.Until(() => core.Hp < core.MaxHp, 40, "the wave to reach the core");
        play.Check(true, "an undefended core gets hit");
    }
}
