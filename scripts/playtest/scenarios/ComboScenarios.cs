using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.combat;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.world.enemies;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>The combos that reach past the enemy that was shot.</summary>
public sealed class CombosReachOtherEnemies : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();

        // A row 100px apart: two burning, one not.
        List<EnemyNavController> row = Enumerable.Range(0, 3)
            .Select(i => play.SpawnEnemy(new Vector2(1000 + 100 * i, 1300))).ToList();
        await play.Frames(3);
        List<EnemyStateComponent> states = row.Select(play.Part<EnemyStateComponent>).ToList();
        foreach (EnemyStateComponent s in states) s.Shield.MaxShield = 0;
        states[0].State.AddStacks(StateId.Burn, 1);
        states[1].State.AddStacks(StateId.Burn, 1);

        double[] before = states.Select(s => s.Health.Hp).ToArray();
        CombatRules.Default.Op(OpId.FireArc).Apply(default, 200, states[0].State);
        await play.Frames(2);
        await play.Shot("arc");
        await play.Frames(2);
        play.Check(states[1].Health.Hp < before[1], "a fire arc strikes the burning neighbour");
        play.Check(states[2].Health.Hp >= before[2], "and passes over the one that is not burning");

        states[0].State.AddStacks(StateId.Chill, 4);
        states[0].State.SetFlag(StateId.Hexed, 5);
        states[0].Health.TakeDamage(1e6);
        await play.Frames(2);
        play.Check(states[1].State.Stacks(StateId.Chill) > 0, "a hexed enemy leaves its chill to its neighbours");
        states[1].State.SetFlag(StateId.Mark, 5);
        await play.Frames(2);
        await play.LookAt(states[1].GetParent<Node2D>().GlobalPosition);
        await play.Shot("icons");
    }
}

/// <summary>Focus turns a turret onto a marked enemy even when another is closer.</summary>
public sealed class FocusPicksTheMarked : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.EnterPocket();
        await play.Press(Key.Key2);
        await play.ClickWorld(new Vector2(1024, 1024));

        TurretTower turret = play.Turrets[0];
        foreach (Cell cell in turret.Lattice.Cells.ToList()) turret.Lattice.Remove(cell.Row, cell.Col);
        turret.Lattice.Place(0, 0, CrystalKind.Amethyst);
        turret.Lattice.Place(0, 1, CrystalKind.Quartz);
        turret.Recompile();
        play.Check(turret.Shot.Shot.Any(op => op.Op == OpId.Focus), "amethyst and quartz make Focus");

        EnemyNavController near = play.SpawnEnemy(new Vector2(1250, 1024));
        EnemyNavController far = play.SpawnEnemy(new Vector2(1024, 1400));
        foreach (EnemyNavController enemy in new[] { near, far })
        {
            play.Part<HealthComponent>(enemy).MaxHp = 1e6;
            play.Part<HealthComponent>(enemy).Shield.MaxShield = 0;
        }
        play.Part<EnemyStateComponent>(far).State.SetFlag(StateId.Mark, 30);

        await play.Until(() => play.Part<HealthComponent>(far).Hp < 1e6, 5, "the marked enemy to be shot");
        play.Check(play.Part<HealthComponent>(near).Hp >= 1e6, "the closer one was left alone");
    }
}
