using System.Collections.Generic;
using towerdefensegame.scripts.combat.core.ops;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.combat.core;

/// <summary>
/// Which behaviour is wired to which op and which state — the whole combat vocabulary in one
/// lookup, so adding a primitive is a registration rather than a branch somewhere.
///
/// <b>A missing entry is a no-op, not an error.</b> That is the load-bearing property: 21 ops are
/// named (<see cref="OpId"/>) and 7 — every primitive — are written, yet a shot carrying any of
/// the 14 interactives still resolves end-to-end today. Nothing warns, because "not built yet" is
/// the expected state of this table for the whole of roadmap item 4.
///
/// The same holds in the other direction: a state nobody reads is as inert as an op nobody
/// implements. Mark is registered and writes its flag, and no op consumes it yet.
/// </summary>
public sealed class CombatRules
{
    private readonly Dictionary<OpId, IOp> _ops = new();
    private readonly Dictionary<StateId, ITickingState> _tickers = new();
    private readonly Dictionary<StateId, IMovementModifier> _movement = new();
    private readonly Dictionary<StateId, ITickRateModifier> _tickRates = new();

    /// <summary>Everything currently implemented. Tests build their own to isolate one op.</summary>
    public static CombatRules Default { get; } = new CombatRules()
        .Add(new Burn())
        .Add(new Corrode())
        .Add(new Chill())
        .Add(new Frozen())
        .Add(new MindDamage())
        .Add(new Scramble())
        .Add(new Mark())
        .Add(new Purify())
        .Add(new Frostburn(new Chill()))
        .Add(new Flareup())
        .Add(new Dissolve())
        .Add(new Shatter())
        .Add(new Detonate())
        .Add(new ShortCircuit())
        .Add(new Accelerant())
        .Add(new Numb())
        .Add(new Weather())
        .Add(new Hex())
        .Add(new Arc(OpId.FireArc, StateId.Burn))
        .Add(new Arc(OpId.FrostArc, StateId.Chill))
        .Add(new Arc(OpId.AcidArc, StateId.Corrode));

    /// <summary>
    /// Register a primitive. Generic rather than two overloads because a primitive usually
    /// implements <b>both</b> faces — Burn is one class that applies stacks and ticks them — and
    /// overloads would make that call ambiguous.
    /// </summary>
    public CombatRules Add<T>(T behavior)
    {
        if (behavior is IOp op) _ops[op.Id] = op;
        if (behavior is ITickingState ticker) _tickers[ticker.State] = ticker;
        if (behavior is IMovementModifier movement) _movement[movement.State] = movement;
        if (behavior is ITickRateModifier rate) _tickRates[rate.State] = rate;
        return this;
    }

    /// <summary>The handler for an op, or <c>null</c> if it is not written yet.</summary>
    public IOp Op(OpId id) => _ops.TryGetValue(id, out IOp op) ? op : null;

    /// <summary>
    /// Every state that ticks. <see cref="EnemyState"/> walks this rather than its own states,
    /// so a tick that writes a second state cannot invalidate the loop it is running inside.
    /// </summary>
    public IReadOnlyCollection<ITickingState> Tickers => _tickers.Values;

    /// <summary>Every state that changes movement. Walked fresh on each read, never cached.</summary>
    public IReadOnlyCollection<IMovementModifier> MovementModifiers => _movement.Values;

    public IReadOnlyCollection<ITickRateModifier> TickRates => _tickRates.Values;
}
