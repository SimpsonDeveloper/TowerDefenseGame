using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.towers.crystal.core;
using Xunit;

namespace towerdefensegame.tests.crystal;

/// <summary>Armour turns damage away until acid, or what acid leaves behind, opens it.</summary>
public class ArmourTests
{
    private static EnemyState Armoured() => new(new EnemyVitals(MaxHp: 1000) { Armour = 0.75 });

    private static void Hit(EnemyState enemy, OpId op, double energy) =>
        ShotResolver.Resolve(new[] { new ShotOp(op, energy) }, enemy);

    [Fact]
    public void ArmourTurnsAwayItsShare()
    {
        EnemyState enemy = Armoured();
        enemy.DealHpDamage(100);
        Assert.Equal(25, enemy.TakeHpDamage(), 6);
    }

    [Fact]
    public void AcidOpensItForEveryone()
    {
        EnemyState enemy = Armoured();
        Hit(enemy, OpId.Corrode, 20);
        enemy.TakeHpDamage();
        enemy.DealHpDamage(100);
        Assert.Equal(100, enemy.TakeHpDamage(), 6);
    }

    [Fact]
    public void DissolvingTheAcidStillHitsInFull()
    {
        EnemyState bare = new(new EnemyVitals(MaxHp: 1000)), armoured = Armoured();
        foreach (EnemyState enemy in new[] { bare, armoured })
        {
            Hit(enemy, OpId.Corrode, 100);
            Hit(enemy, OpId.Dissolve, 100);
        }
        double full = bare.TakeHpDamage();
        Assert.True(full > 0);
        Assert.Equal(full, armoured.TakeHpDamage(), 6);
    }
}
