using System;
using System.Collections.Generic;
using System.Linq;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.combat.core.ops;
using towerdefensegame.scripts.towers.crystal.core;
using Xunit;

namespace CrystalCore.Tests;

/// <summary>
/// Every interactive op does nothing without the state it reacts to, and something with it. That
/// is the definition of interactive (overview.md), so it is tested for all of them.
/// </summary>
public class InteractiveOpTests
{
    private const double Energy = 100;

    private static EnemyState Enemy(double hp = 200, double mind = 100) =>
        new(new EnemyVitals(MaxHp: hp, MaxMind: mind));

    private static void Hit(EnemyState enemy, OpId op, double energy = Energy) =>
        CombatRules.Default.Op(op).Apply(new ShotContext(Array.Empty<ShotOp>(), 0), energy, enemy);

    private static double Damage(EnemyState enemy, OpId op)
    {
        enemy.TakeHpDamage();
        Hit(enemy, op);
        return enemy.TakeHpDamage();
    }

    private static void Freeze(EnemyState enemy)
    {
        while (!enemy.IsActive(StateId.Freeze)) Hit(enemy, OpId.ChillFreeze);
    }

    [Fact]
    public void EveryOpInTheMatrixIsBuiltExceptFocusWhichIsAiming()
    {
        IEnumerable<OpId> missing = Enum.GetValues<OpId>()
            .Where(op => op is not (OpId.None or OpId.Focus) && CombatRules.Default.Op(op) == null);
        Assert.Empty(missing);
    }

    public static IEnumerable<object[]> Bursts() => new[]
    {
        new object[] { OpId.Flareup, StateId.Burn },
        new object[] { OpId.Dissolve, StateId.Corrode },
        new object[] { OpId.Detonate, StateId.Mark },
        new object[] { OpId.ShortCircuit, StateId.ShieldDown },
        new object[] { OpId.Shatter, StateId.Brittle },
    };

    [Theory, MemberData(nameof(Bursts))]
    public void BurstNeedsItsStateAndSpendsIt(OpId op, StateId charge)
    {
        EnemyState enemy = Enemy();
        Assert.Equal(0, Damage(enemy, op));

        if (charge is StateId.Burn or StateId.Corrode) enemy.AddStacks(charge, 8);
        else enemy.SetFlag(charge, 5);

        Assert.True(Damage(enemy, op) > 0);
        Assert.False(enemy.IsActive(charge));
        Assert.Equal(0, Damage(enemy, op));
    }

    [Fact]
    public void BurstsScaleWithEnergy()
    {
        EnemyState weak = Enemy(), strong = Enemy();
        weak.SetFlag(StateId.Mark, 5);
        strong.SetFlag(StateId.Mark, 5);
        Hit(weak, OpId.Detonate, 50);
        Hit(strong, OpId.Detonate, 150);
        Assert.Equal(weak.TakeHpDamage() * 3, strong.TakeHpDamage(), 6);
    }

    [Fact]
    public void DissolveLeavesBrittleWhichShatterSpends()
    {
        EnemyState enemy = Enemy();
        enemy.AddStacks(StateId.Corrode, 5);
        Hit(enemy, OpId.Dissolve);
        Assert.True(enemy.IsActive(StateId.Brittle));
        Assert.True(Damage(enemy, OpId.Shatter) > 0);
    }

    [Fact]
    public void ShatterSpendsTheChillThatFroze()
    {
        EnemyState enemy = Enemy();
        Freeze(enemy);
        int held = enemy.Stacks(StateId.Freeze) + enemy.Stacks(StateId.Chill);
        Assert.True(held >= new ChillTuning().FreezeThreshold);
        Assert.Equal(held * new SpendTuning().ShatterPerStack, Damage(enemy, OpId.Shatter), 6);
        Assert.False(enemy.IsActive(StateId.Freeze));
        Assert.Equal(1, enemy.SpeedScale(CombatRules.Default));
    }

    [Fact]
    public void FrostburnTurnsBurnIntoChill()
    {
        EnemyState enemy = Enemy();
        Hit(enemy, OpId.Frostburn);
        Assert.False(enemy.IsActive(StateId.Frostburn));

        enemy.AddStacks(StateId.Burn, 6);
        Hit(enemy, OpId.Frostburn);
        Assert.False(enemy.IsActive(StateId.Burn));
        Assert.Equal(6, enemy.Stacks(StateId.Frostburn));

        enemy.Tick(1.01, CombatRules.Default);
        Assert.True(enemy.Stacks(StateId.Chill) > 0);
        Assert.Equal(0, enemy.TakeHpDamage());
    }

    [Fact]
    public void AccelerantSpeedsDamageOverTimeAndNothingElse()
    {
        double Burned(bool accelerated)
        {
            EnemyState enemy = Enemy();
            if (accelerated) Hit(enemy, OpId.Accelerant);
            enemy.AddStacks(StateId.Burn, 20);
            enemy.Tick(2.05, CombatRules.Default);
            return enemy.TakeHpDamage();
        }
        Assert.True(Burned(true) > Burned(false));

        EnemyState bare = Enemy();
        Hit(bare, OpId.Accelerant);
        bare.Tick(2, CombatRules.Default);
        Assert.Equal(0, bare.TakeHpDamage());
    }

    [Fact]
    public void NumbFreezesABrokenMindSooner()
    {
        Chill chill = new();
        EnemyState whole = Enemy();
        EnemyState broken = new(new BrokenMind());
        int normal = chill.ThresholdFor(broken);
        Hit(whole, OpId.Numb);
        Hit(broken, OpId.Numb);
        Assert.Equal(normal, chill.ThresholdFor(whole));
        Assert.True(chill.ThresholdFor(broken) < normal);
    }

    private sealed class BrokenMind : IEnemyVitals
    {
        public double Hp => 200;
        public double MaxHp => 200;
        public double Mind => 0;
        public double MaxMind => 100;
        public double MoveSpeed => 100;
    }

    [Fact]
    public void WeatherGrowsWithEveryThawUpToACap()
    {
        EnemyState enemy = Enemy();
        Assert.Equal(0, Damage(enemy, OpId.Weather));

        double last = 0;
        for (int i = 0; i < 6; i++)
        {
            Freeze(enemy);
            enemy.Clear(StateId.Freeze);
            double now = Damage(enemy, OpId.Weather);
            Assert.True(now > last);
            last = now;
        }
        Freeze(enemy);
        enemy.Clear(StateId.Freeze);
        Assert.Equal(last, Damage(enemy, OpId.Weather));
    }

    [Theory]
    [InlineData(OpId.FireArc, StateId.Burn)]
    [InlineData(OpId.FrostArc, StateId.Chill)]
    [InlineData(OpId.AcidArc, StateId.Corrode)]
    public void ArcOnlyLeavesAnEnemyCarryingItsConductor(OpId arc, StateId conductor)
    {
        EnemyState enemy = Enemy();
        Hit(enemy, arc);
        Assert.Empty(enemy.TakeArcs());

        enemy.AddStacks(conductor, 1);
        Hit(enemy, arc);
        Assert.Equal(conductor, Assert.Single(enemy.TakeArcs()).Conductor);
        Assert.Empty(enemy.TakeArcs());
    }

    [Fact]
    public void HexSpreadsWhatItCarriesButNotItself()
    {
        EnemyState dying = Enemy(), other = Enemy();
        Hit(dying, OpId.Hex);
        dying.AddStacks(StateId.Burn, 5);
        dying.SetFlag(StateId.Mark, 3);
        dying.SetFlag(StateId.ShieldDown, 0);
        other.AddStacks(StateId.Burn, 2);

        dying.SpreadTo(other);
        Assert.Equal(7, other.Stacks(StateId.Burn));
        Assert.True(other.IsActive(StateId.Mark));
        Assert.False(other.IsActive(StateId.Hexed));
        Assert.False(other.IsActive(StateId.ShieldDown));
    }
}
