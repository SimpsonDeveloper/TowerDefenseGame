using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.combat.core.ops;

/// <summary>
/// How hard the ops that spend a state hit. All of them scale with the energy that reached them:
/// <c>quantity / ReferenceEnergy</c> is 1 at the reference.
/// </summary>
public sealed record SpendTuning(
    double ReferenceEnergy = 100,
    double FlareupPerStack = 7.5,
    double DissolvePerStack = 5.0,
    double BrittleSeconds = 5.0,
    double ShatterPerStack = 3.5,
    double BrittleCharge = 10,
    double DetonateDamage = 54,
    double ShortCircuitDamage = 85)
{
    public double Scale(double quantity) => quantity / ReferenceEnergy;
}

/// <summary>Spends all Burn: the fire it had left to give, now. (<c>flareup.md</c>)</summary>
public sealed class Flareup(SpendTuning tuning = null) : IOp
{
    private readonly SpendTuning _tuning = tuning ?? new SpendTuning();
    public OpId Id => OpId.Flareup;

    public void Apply(ShotContext context, double quantity, EnemyState target)
    {
        int stacks = target.TakeStacks(StateId.Burn, target.Stacks(StateId.Burn));
        target.DealHpDamage(stacks * _tuning.FlareupPerStack * _tuning.Scale(quantity));
    }
}

/// <summary>
/// Spends all Corrode, the stacks waiting and the bout under way, and leaves the target Brittle.
/// (<c>dissolve.md</c>)
/// </summary>
public sealed class Dissolve(SpendTuning tuning = null) : IOp
{
    private readonly SpendTuning _tuning = tuning ?? new SpendTuning();
    public OpId Id => OpId.Dissolve;

    public void Apply(ShotContext context, double quantity, EnemyState target)
    {
        int stacks = target.TakeStacks(StateId.Corrode, target.Stacks(StateId.Corrode))
                     + target.TakeStacks(StateId.Corroding, target.Stacks(StateId.Corroding));
        if (stacks == 0) return;

        // Brittle first: the acid is spent, and this is what keeps armour open for the hit.
        target.SetFlag(StateId.Brittle, _tuning.BrittleSeconds);
        target.DealHpDamage(stacks * _tuning.DissolvePerStack * _tuning.Scale(quantity));
    }
}

/// <summary>
/// Breaks a Frozen or Brittle target. A freeze is worth the chill that made it plus any piled on
/// since; Brittle is worth a fixed charge. (<c>shatter.md</c>)
/// </summary>
public sealed class Shatter(SpendTuning tuning = null) : IOp
{
    private readonly SpendTuning _tuning = tuning ?? new SpendTuning();
    public OpId Id => OpId.Shatter;

    public void Apply(ShotContext context, double quantity, EnemyState target)
    {
        double charge = 0;
        if (target.IsActive(StateId.Freeze))
        {
            charge = target.Stacks(StateId.Freeze) + target.Stacks(StateId.Chill);
            target.Clear(StateId.Chill);
            target.Clear(StateId.Freeze);
        }
        else if (target.IsActive(StateId.Brittle))
        {
            charge = _tuning.BrittleCharge;
        }
        target.DealHpDamage(charge * _tuning.ShatterPerStack * _tuning.Scale(quantity));
        target.Clear(StateId.Brittle);   // after the hit, which it lets past armour
    }
}

/// <summary>Spends the Mark for a burst. (<c>detonate.md</c>)</summary>
public sealed class Detonate(SpendTuning tuning = null) : IOp
{
    private readonly SpendTuning _tuning = tuning ?? new SpendTuning();
    public OpId Id => OpId.Detonate;

    public void Apply(ShotContext context, double quantity, EnemyState target)
    {
        if (!target.IsActive(StateId.Mark)) return;
        target.Clear(StateId.Mark);
        target.DealHpDamage(_tuning.DetonateDamage * _tuning.Scale(quantity));
    }
}

/// <summary>
/// Strikes an enemy whose shield is down. The state comes back a second later if the shield is
/// still down. (<c>short-circuit.md</c>)
/// </summary>
public sealed class ShortCircuit(SpendTuning tuning = null) : IOp
{
    private readonly SpendTuning _tuning = tuning ?? new SpendTuning();
    public OpId Id => OpId.ShortCircuit;

    public void Apply(ShotContext context, double quantity, EnemyState target)
    {
        if (!target.IsActive(StateId.ShieldDown)) return;
        target.Clear(StateId.ShieldDown);
        target.DealHpDamage(_tuning.ShortCircuitDamage * _tuning.Scale(quantity));
    }
}
