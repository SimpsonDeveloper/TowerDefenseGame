namespace towerdefensegame.scripts.combat.core;

/// <summary>
/// Every state an op can write on an enemy — the rows of
/// <c>docs/tower-design/effect-vocab/vocab-overview/states.md</c>.
///
/// Naming only. A state's <b>shape</b> (ladder vs. flat) is not encoded here: it is decided by
/// which <see cref="EnemyState"/> method writes it, and how it merges follows from that
/// (<c>merge.md</c> — stacks sum uncapped, timed flats take the longer timer).
///
/// <b>Mind is not here.</b> It is an innate meter, not a written-and-consumed state, so it lives as
/// a field on <see cref="EnemyState"/> (<c>illusion.md</c>).
/// </summary>
public enum StateId
{
    None = 0,

    // ladders — stacks that tick, and that a spend verb can eat
    Burn,
    Chill,
    Corrode,

    /// <summary>
    /// Corrode's bout, mid-burn: its stack count <b>is</b> the ticks of acid left. Bookkeeping
    /// wearing a state's clothes — nothing consumes it and no combo writes it — but holding it
    /// here means it ends itself through <see cref="EnemyState.TakeStacks"/> like any other pile,
    /// and shows up in the debug readout for free (<c>effect-vocab/ops/primitives/corrode.md</c>).
    /// </summary>
    Corroding,

    // flats — on/off gates, some with a timer, some spent by one consumer
    Freeze,
    Brittle,

    /// <summary>
    /// A timed tag with no effect of its own, written by Mark and read by Focus and Detonate —
    /// neither of which exists yet, so today it is carried and never cashed in. That is the
    /// design: the op is the window, the consumer is the payoff.
    /// </summary>
    Mark,
    ShieldDown,

    /// <summary>
    /// This enemy is crowded by its own kind and healing for it — the one enemy <b>buff</b>
    /// (<c>buffs.md</c>). Mirrored from the proximity count every frame rather than written by an
    /// op, because it has no source to kill: it is true for exactly as long as the pack holds
    /// together. Purify is what answers it.
    /// </summary>
    Regenerating,

    Hexed,

    /// <summary>Burn turned cold: ticks chill. A ladder like Burn.</summary>
    Frostburn,

    /// <summary>Damage over time ticks faster. Timed.</summary>
    Accelerated,

    /// <summary>Lost Mind makes freezing easier. Timed.</summary>
    Numbed,
}
