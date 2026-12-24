using System;
using System.Linq;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.towers.crystal.core;
using Xunit;

namespace towerdefensegame.tests.crystal;

public class ShotTallyTests
{
    private static void Fire(ShotTally tally, EnemyState enemy, params (OpId Op, double Energy)[] shot)
    {
        ShotResolver.Resolve(shot.Select(op => new ShotOp(op.Op, op.Energy)).ToArray(), enemy, tally: tally);
        tally.Shots++;
    }

    /// <summary>As the enemy's component does it once a frame, with everything coming off.</summary>
    private static double Settle(EnemyState enemy, double share = 1)
    {
        double owed = enemy.TakeHpDamage();
        enemy.SettleHpDamage(share);
        return owed * share;
    }

    [Fact]
    public void Damage_over_time_is_credited_to_the_combo_that_started_it()
    {
        ShotTally tally = new();
        EnemyState enemy = new();
        Fire(tally, enemy, (OpId.Burn, 100));
        Assert.Equal(0, tally.Of(OpId.Burn).Damage);

        double total = 0;
        for (int i = 0; i < 40; i++) { enemy.Tick(0.5, CombatRules.Default); total += Settle(enemy); }

        Assert.True(total > 0);
        Assert.Equal(total, tally.Of(OpId.Burn).Damage, 6);
        Assert.Equal(total, tally.Damage, 6);
    }

    [Fact]
    public void Two_turrets_share_a_fire_by_what_each_put_in()
    {
        ShotTally weak = new(), strong = new();
        EnemyState enemy = new();
        Fire(weak, enemy, (OpId.Burn, 100));
        Fire(strong, enemy, (OpId.Burn, 300));
        enemy.Tick(1, CombatRules.Default);
        double total = Settle(enemy);

        Assert.Equal(total, weak.Damage + strong.Damage, 6);
        Assert.InRange(strong.Damage / weak.Damage, 2.5, 3.5);
    }

    [Fact]
    public void A_bout_of_acid_is_credited_whichever_way_it_starts()
    {
        ShotTally tally = new();
        EnemyState enemy = new(new EnemyVitals(MaxHp: 200));
        Fire(tally, enemy, (OpId.Corrode, 400));
        double total = 0;
        for (int i = 0; i < 40; i++) { enemy.Tick(0.5, CombatRules.Default); total += Settle(enemy); }

        Assert.True(total > 0);
        Assert.Equal(total, tally.Of(OpId.Corrode).Damage, 6);
    }

    [Fact]
    public void A_burst_goes_to_the_combo_that_spends_and_only_as_far_as_there_was_health()
    {
        ShotTally tally = new();
        EnemyState enemy = new();
        Fire(tally, enemy, (OpId.Burn, 100), (OpId.Flareup, 100));
        double real = Settle(enemy, share: 0.25);

        Assert.True(real > 0);
        Assert.Equal(real, tally.Of(OpId.Flareup).Damage, 6);
        Assert.Equal(0, tally.Of(OpId.Burn).Damage);
    }

    [Fact]
    public void An_arc_is_credited_on_the_enemy_it_hits()
    {
        ShotTally tally = new();
        EnemyState from = new(), to = new();
        Fire(tally, from, (OpId.Burn, 100), (OpId.FireArc, 100));
        Fire(new ShotTally(), to, (OpId.Burn, 20));
        foreach (var arc in from.TakeArcs()) Assert.True(to.ReceiveArc(arc));

        Assert.Equal(Settle(to), tally.Of(OpId.FireArc).Damage, 6);
        Assert.True(tally.Of(OpId.FireArc).Damage > 0);
    }

    [Fact]
    public void What_a_hex_spreads_is_the_hexs_doing()
    {
        ShotTally tally = new();
        EnemyState dying = new(), next = new();
        Fire(tally, dying, (OpId.Burn, 100), (OpId.Hex, 100));
        dying.SpreadTo(next);
        next.Tick(1, CombatRules.Default);

        Assert.Equal(Settle(next), tally.Of(OpId.Hex).Damage, 6);
        Assert.True(tally.Of(OpId.Hex).Damage > 0);
    }

    [Fact]
    public void Chill_counts_freezes_and_mind_drain_counts_mind()
    {
        ShotTally tally = new();
        EnemyState enemy = new(new EnemyVitals(MaxHp: 200) { Mind = 3 });
        Fire(tally, enemy, (OpId.ChillFreeze, 60));
        Assert.Equal("1 time", tally.Describe(OpId.ChillFreeze));
        Fire(tally, enemy, (OpId.ChillFreeze, 1000), (OpId.MindDamage, 100));

        Assert.Equal("1 freeze", tally.Describe(OpId.ChillFreeze));
        Assert.Equal("3 mind", tally.Describe(OpId.MindDamage));
    }

    [Fact]
    public void A_combo_with_nothing_to_work_on_says_so()
    {
        ShotTally tally = new();
        Fire(tally, new EnemyState(), (OpId.Detonate, 100), (OpId.Scramble, 100), (OpId.Purify, 100));

        Assert.Equal("0 damage", tally.Describe(OpId.Detonate));
        Assert.Equal("0 times", tally.Describe(OpId.Scramble));
        Assert.Equal("0 times", tally.Describe(OpId.Purify));

        Fire(tally, new EnemyState(new EnemyVitals { Shield = 50 }), (OpId.Scramble, 100));
        Assert.Equal("1 time", tally.Describe(OpId.Scramble));
    }

    [Fact]
    public void Since_counts_only_what_came_after()
    {
        ShotTally tally = new() { Shots = 3, Gun = 10 };
        tally.Of(OpId.Burn).Damage = 50;
        ShotTally then = tally.Copy();
        tally.Of(OpId.Burn).Damage += 7;
        tally.Of(OpId.Flareup).Damage += 5;
        tally.Shots++;

        ShotTally since = tally.Since(then);
        Assert.Equal(1, since.Shots);
        Assert.Equal(7, since.Of(OpId.Burn).Damage);
        Assert.Equal(12, since.Damage);
        Assert.Equal(50, then.Of(OpId.Burn).Damage);
    }

    [Fact]
    public void Every_combo_but_focus_has_something_to_say()
    {
        ShotTally tally = new() { Shots = 1 };
        foreach (OpId op in Enum.GetValues<OpId>())
            Assert.Equal(op == OpId.Focus, tally.Describe(op) == "");
    }
}
