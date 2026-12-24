using System;
using System.Collections.Generic;

using towerdefensegame.scripts.combat.core.ops;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.combat.core;

/// <summary>
/// Everything a shot can write on one enemy, and the only thing an op is handed to mutate:
/// stacks, flat states, and damage owed to the enemy's meters.
///
/// <b>Engine-free by contract</b> — the same rule the compiler core follows. It never touches a
/// <c>HealthComponent</c>; damage is queued here and taken by the Godot component that owns this
/// object (<see cref="TakeHpDamage"/>). That is what keeps every op's arithmetic testable without
/// a scene tree.
///
/// <b>This class holds state and time. It holds no policy.</b> Stacks sum and that is all — no
/// cap, no lifetime, no decay curve, because those differ per op and belong to the op
/// (<c>effect-vocab/ops/</c>). What lives here is only what every state shares: the numbers
/// themselves, and a tick clock per state.
///
/// The traffic across the boundary is <b>stats in, damage out</b>: <see cref="Vitals"/> is the
/// read port — live engine values, no snapshot — and everything written goes out through a queue
/// (<see cref="IEnemyVitals"/>).
/// </summary>
public sealed class EnemyState
{
    private readonly Dictionary<StateId, int> _stacks = new();
    private readonly Dictionary<StateId, double> _flags = new();

    /// <summary>
    /// Seconds until each ticking state's next tick. Keyed by state, not by op, so a state's
    /// rhythm is its own: it is armed when the state first appears and keeps its phase across
    /// later applications. Two ops ticking at the same interval therefore stay offset by whenever
    /// each one first landed, rather than snapping into lockstep.
    /// </summary>
    private readonly Dictionary<StateId, double> _tickTimers = new();

    private double _pendingHpDamage;
    private double _pendingMindDamage;
    private double _pendingShieldDisable;
    private double _pendingBuffSuppress;
    private readonly List<PendingArc> _pendingArcs = new();

    /// <summary>
    /// What ops may read about the enemy itself. Settable because the owner usually learns the real
    /// numbers after construction — in the running game it is the component that owns them.
    /// </summary>
    public IEnemyVitals Vitals
    {
        get => _vitals;
        set => _vitals = value ?? new EnemyVitals();
    }

    private IEnemyVitals _vitals = new EnemyVitals();

    public EnemyState(IEnemyVitals vitals = null)
    {
        if (vitals != null) _vitals = vitals;
    }

    /// <summary>
    /// Raised right after a state's op ticks. Exists for observers that must not influence
    /// anything — the debug readout, and effect visuals later — so it carries the state and
    /// nothing else. A handler that mutates the enemy is doing so mid-tick, and the tick loop
    /// will not have noticed.
    /// </summary>
    public event Action<StateId> Ticked;

    /// <summary>How many freezes this enemy has come out of. Never goes down.</summary>
    public int Thaws { get; private set; }

    /// <summary>Is this state on the enemy at all — as stacks or as a flag?</summary>
    public bool IsActive(StateId state) => _stacks.ContainsKey(state) || _flags.ContainsKey(state);

    /// <summary>Every state currently carried, in no particular order. For readouts.</summary>
    public IEnumerable<StateId> ActiveStates
    {
        get
        {
            foreach (StateId state in _stacks.Keys) yield return state;
            foreach (StateId state in _flags.Keys)
                if (!_stacks.ContainsKey(state)) yield return state;
        }
    }

    /// <summary>Seconds left on a flat state, 0 for a stack pile or a clockless charge.</summary>
    public double FlagTimeLeft(StateId state) => _flags.TryGetValue(state, out double left) ? left : 0;

    /// <summary>Seconds until this state's next tick, or 0 if nothing ticks it.</summary>
    public double TimeToNextTick(StateId state) => _tickTimers.TryGetValue(state, out double due) ? due : 0;

    /// <summary>
    /// What the enemy's speed should be multiplied by right now — 1 unhindered, 0 stopped dead.
    /// Every active modifier's scale multiplied together, so two slows compound.
    ///
    /// Derived on every call and never stored. A state that expires stops slowing the enemy by
    /// not being there, so nothing has to remember to undo itself.
    /// </summary>
    public double SpeedScale(CombatRules rules)
    {
        double scale = 1;

        foreach (IMovementModifier modifier in (rules ?? CombatRules.Default).MovementModifiers)
            if (IsActive(modifier.State))
                scale *= modifier.SpeedScale(this);

        return scale < 0 ? 0 : scale;
    }

    // ---- credit -----------------------------------------------------------------------------

    /// <summary>One combo of one turret, and how much of what is happening is its doing.</summary>
    private readonly record struct Credit(ShotTally Tally, OpId Op, double Share);

    /// <summary>Who has put how much of each state here. Kept after the state ends: a rough share is enough.</summary>
    private readonly Dictionary<StateId, List<Credit>> _givers = new();
    private readonly List<(Credit Credit, double Amount)> _owedTo = new();
    private static readonly List<Credit> Nobody = new();
    private List<Credit> _acting = Nobody;
    private bool _changed;

    /// <summary>Everything done in <paramref name="act"/> is this combo's doing.</summary>
    public void Act(ShotTally tally, OpId op, Action act)
    {
        if (tally == null) { act(); return; }
        _changed = false;
        ActAs(new List<Credit> { new(tally, op, 1) }, act);
        if (_changed) tally.Of(op).Uses++;
    }

    private void ActAs(List<Credit> who, Action act)
    {
        List<Credit> before = _acting;
        _acting = who;
        act();
        _acting = before;
    }

    /// <summary>Whose doing a state is, in shares that add up to 1.</summary>
    private List<Credit> GiversOf(StateId state)
    {
        // A bout of acid and a freeze are made of stacks that somebody else may have laid down.
        if (state == StateId.Corroding) state = StateId.Corrode;
        if (state == StateId.Freeze) state = StateId.Chill;
        if (!_givers.TryGetValue(state, out List<Credit> givers)) return Nobody;

        double total = 0;
        foreach (Credit giver in givers) total += giver.Share;
        List<Credit> shares = new(givers.Count);
        foreach (Credit giver in givers) shares.Add(giver with { Share = giver.Share / total });
        return shares;
    }

    private void Remember(StateId state, double amount)
    {
        _changed = true;
        if (_acting.Count == 0) return;
        if (!_givers.TryGetValue(state, out List<Credit> givers)) _givers[state] = givers = new List<Credit>();
        foreach (Credit credit in _acting)
        {
            int known = givers.FindIndex(giver => giver.Tally == credit.Tally && giver.Op == credit.Op);
            double added = credit.Share * amount;
            if (known < 0) givers.Add(credit with { Share = added });
            else givers[known] = credit with { Share = givers[known].Share + added };
        }
    }

    /// <summary>How much of the damage last taken really came off, 0 to 1: a dead enemy loses no more.</summary>
    public void SettleHpDamage(double share)
    {
        foreach ((Credit credit, double amount) in _owedTo) credit.Tally.Of(credit.Op).Damage += amount * share;
        _owedTo.Clear();
    }

    // ---- stacks -----------------------------------------------------------------------------

    public int Stacks(StateId state) => _stacks.TryGetValue(state, out int stacks) ? stacks : 0;

    /// <summary>
    /// Add stacks. Merge is a plain <b>sum</b> — two towers burning one enemy add up
    /// (<c>merge.md</c>) — and it is uncapped: how a pile of stacks stops being dangerous is the
    /// op's decay curve, not a ceiling here.
    /// </summary>
    public void AddStacks(StateId state, int amount)
    {
        if (amount <= 0) return;
        _stacks[state] = Stacks(state) + amount;
        Remember(state, amount);
    }

    /// <summary>
    /// Spend stacks — a consumer at hit time, or a ticking op eating its own. Returns how many it
    /// actually got, which is all it may convert (1-to-1 for now, <c>states.md</c>). Taking the
    /// last one ends the state, and its tick clock with it.
    /// </summary>
    public int TakeStacks(StateId state, int amount)
    {
        int held = Stacks(state);
        if (amount <= 0 || held == 0) return 0;

        int taken = amount < held ? amount : held;
        if (held - taken == 0) Clear(state);
        else _stacks[state] = held - taken;

        return taken;
    }

    // ---- flat states ------------------------------------------------------------------------

    /// <summary>
    /// Raise a flat state for a time. Merge is <b>max</b> — a refresh can only extend
    /// (<c>merge.md</c>). Pass a non-positive duration for a one-shot charge with no clock, like
    /// Brittle, which ends when its consumer eats it rather than when a timer runs out.
    /// </summary>
    public void SetFlag(StateId state, double duration)
    {
        if (state == StateId.Freeze)
            foreach (Credit giver in GiversOf(state)) giver.Tally.Of(giver.Op).Freezes += giver.Share;
        else Remember(state, 1);

        if (duration <= 0)
        {
            if (!_flags.ContainsKey(state)) _flags[state] = 0;
            return;
        }

        _flags[state] = _flags.TryGetValue(state, out double left) && left > duration ? left : duration;
    }

    /// <summary>Strip a state outright — Purify, or a consumer spending a one-shot charge.</summary>
    public void Clear(StateId state)
    {
        if (state == StateId.Freeze && IsActive(state)) Thaws++;
        _stacks.Remove(state);
        _flags.Remove(state);
        _tickTimers.Remove(state);
    }

    // ---- damage -----------------------------------------------------------------------------

    /// <summary>Acid on it, or the brittleness acid leaves, lets damage past its armour.</summary>
    public bool IsOpen => IsActive(StateId.Corrode) || IsActive(StateId.Corroding) || IsActive(StateId.Brittle);

    /// <summary>Armour that is still turning damage away.</summary>
    public bool IsArmoured => Vitals.Armour > 0 && !IsOpen;

    /// <summary>
    /// Queue HP damage, less what armour turns away. Fractional, and it stays fractional — HP is a double.
    /// </summary>
    public void DealHpDamage(double amount)
    {
        if (amount <= 0) return;
        double dealt = IsOpen ? amount : amount * (1 - Vitals.Armour);
        _pendingHpDamage += dealt;
        _changed = true;
        foreach (Credit credit in _acting) _owedTo.Add((credit, dealt * credit.Share));
    }

    /// <summary>
    /// Take the damage owed and reset the queue. Queued rather than applied directly because this
    /// class cannot see a <c>HealthComponent</c>; its owner drains it once a frame. Nothing is
    /// rounded or held back.
    /// </summary>
    public double TakeHpDamage()
    {
        double owed = _pendingHpDamage;
        _pendingHpDamage = 0;
        return owed;
    }

    /// <summary>Queue mind-damage. Queued like HP damage, and for the same batching reason.</summary>
    public void DealMindDamage(double amount)
    {
        if (amount <= 0) return;
        double drained = Math.Min(amount, Math.Max(0, Vitals.Mind - _pendingMindDamage));
        _pendingMindDamage += amount;
        if (drained <= 0) return;
        _changed = true;
        foreach (Credit credit in _acting) credit.Tally.Of(credit.Op).Mind += drained * credit.Share;
    }

    /// <summary>Take the mind-damage owed and reset the queue. The meter itself floors it at 0.</summary>
    public double TakeMindDamage()
    {
        double owed = _pendingMindDamage;
        _pendingMindDamage = 0;
        return owed;
    }

    /// <summary>
    /// Queue a shield shutdown, in seconds — Scramble's EMP. Queued out like damage because the
    /// shield is a component the core cannot see; the longest request wins, since this is a timed
    /// flat (<c>merge.md</c>) and two scrambles in one frame should not add up.
    /// </summary>
    public void DealShieldDisable(double seconds)
    {
        if (seconds > _pendingShieldDisable) _pendingShieldDisable = seconds;
        if (Vitals.Shield > 0) _changed = true;
    }

    /// <summary>Take the shutdown owed and reset the queue.</summary>
    public double TakeShieldDisable()
    {
        double owed = _pendingShieldDisable;
        _pendingShieldDisable = 0;
        return owed;
    }

    /// <summary>
    /// Queue a buff shutdown, in seconds — Purify's cleanse (<c>buffs.md</c>). Queued out like the
    /// shield's for the same reason: the buff is a component the core cannot see. Longest wins,
    /// since this is a timed flat.
    ///
    /// <b>Suppression, not removal.</b> There is no <c>Clear</c> that would work here — the enemy's
    /// buff is derived from its surroundings, so deleting it only lasts until the next frame
    /// recomputes it (<c>effect-vocab/ops/primitives/purify.md</c>).
    /// </summary>
    public void DealBuffSuppress(double seconds)
    {
        if (seconds > _pendingBuffSuppress) _pendingBuffSuppress = seconds;
        if (IsActive(StateId.Regenerating)) _changed = true;
    }

    /// <summary>Take the buff shutdown owed and reset the queue.</summary>
    public double TakeBuffSuppress()
    {
        double owed = _pendingBuffSuppress;
        _pendingBuffSuppress = 0;
        return owed;
    }

    // ---- reaching other enemies -------------------------------------------------------------

    /// <summary>Whether an arc of this kind can leave from, or land on, this enemy.</summary>
    public bool Conducts(StateId conductor) =>
        IsActive(conductor)
        || (conductor == StateId.Corrode && IsActive(StateId.Corroding))
        || (conductor == StateId.Chill && IsActive(StateId.Freeze));

    public void QueueArc(PendingArc arc)
    {
        List<Credit> who = _acting;
        _pendingArcs.Add(arc with { Strike = (struck, act) => struck.ActAs(who, act) });
    }

    /// <summary>
    /// Struck by an arc. One carrying the conductor is hurt and passes it on (true). One that is
    /// not grounds it (false): the chain ends there and leaves some of the state behind.
    /// </summary>
    public bool ReceiveArc(PendingArc arc)
    {
        bool conducts = Conducts(arc.Conductor);
        void Hit()
        {
            if (conducts) DealHpDamage(arc.Damage);
            else AddStacks(arc.Conductor, arc.Seed);
        }
        if (arc.Strike == null) Hit();
        else arc.Strike(this, Hit);
        return conducts;
    }

    /// <summary>Take the arcs waiting to leave. Empty most frames.</summary>
    public IReadOnlyList<PendingArc> TakeArcs()
    {
        if (_pendingArcs.Count == 0) return Array.Empty<PendingArc>();
        PendingArc[] owed = _pendingArcs.ToArray();
        _pendingArcs.Clear();
        return owed;
    }

    /// <summary>
    /// Copy what this enemy carries onto another, for Hex. Stacks add, timers keep the longer.
    /// The Hex itself stays behind, so it never chains, and so do states that only mirror a
    /// component of this enemy (its shield, its regeneration).
    /// </summary>
    public void SpreadTo(EnemyState other) => other.ActAs(GiversOf(StateId.Hexed), () => CopyTo(other));

    private void CopyTo(EnemyState other)
    {
        foreach (KeyValuePair<StateId, int> stack in _stacks)
            if (stack.Key != StateId.Freeze) other.AddStacks(stack.Key, stack.Value);
        foreach (KeyValuePair<StateId, double> flag in _flags)
            if (flag.Value > 0 && flag.Key is not (StateId.Hexed or StateId.Freeze))
                other.SetFlag(flag.Key, flag.Value);
    }

    // ---- time -------------------------------------------------------------------------------

    /// <summary>
    /// Advance every clock: flat timers expire, and every active ticking state fires its op.
    ///
    /// The tick itself is <b>one call</b> — <see cref="ITickingState.Tick"/> — and the op decides
    /// everything behind it: what damage to deal, how many of its own stacks to spend, whether to
    /// end. A state whose op is not registered simply never ticks, the same "missing handler =
    /// no-op" rule the op registry follows.
    /// </summary>
    public void Tick(double delta, CombatRules rules)
    {
        if (delta <= 0) return;

        TickFlags(delta);
        TickStates(delta, rules ?? CombatRules.Default);
    }

    private void TickFlags(double delta)
    {
        // Collected first: rewriting a value mid-enumeration invalidates the enumerator. A flag
        // at 0 has no clock — a one-shot charge, cleared by its consumer — so it is left alone.
        List<StateId> timed = null;

        foreach (KeyValuePair<StateId, double> flag in _flags)
            if (flag.Value > 0)
                (timed ??= new List<StateId>()).Add(flag.Key);

        if (timed == null) return;

        foreach (StateId state in timed)
        {
            double left = _flags[state] - delta;
            if (left > 0) _flags[state] = left;
            else Clear(state);
        }
    }

    /// <summary>
    /// Walks the registered tickers rather than the state dictionaries: a tick is free to write
    /// another state — Frostburn ticks chill — and iterating what it might mutate would be a
    /// live enumerator over a changing map.
    /// </summary>
    private void TickStates(double delta, CombatRules rules)
    {
        foreach (ITickingState ticker in rules.Tickers)
        {
            if (!IsActive(ticker.State)) continue;

            // Armed on first sight, so a fresh state waits a full interval before its first tick
            // instead of firing the instant it lands.
            if (!_tickTimers.TryGetValue(ticker.State, out double due))
                due = ticker.Interval;

            due -= delta * TickRate(ticker.State, rules);

            // A loop, not an `if`: one long frame owes more than one tick, and dropping the extra
            // would quietly make a lagging game cheaper for the enemy.
            while (due <= 0 && ticker.Interval > 0)
            {
                ActAs(GiversOf(ticker.State), () => ticker.Tick(this));
                Ticked?.Invoke(ticker.State);
                if (!IsActive(ticker.State)) break;   // the tick ended its own state
                due += ticker.Interval;
            }

            if (IsActive(ticker.State)) _tickTimers[ticker.State] = due;
        }
    }

    private double TickRate(StateId ticking, CombatRules rules)
    {
        double rate = 1;
        foreach (ITickRateModifier modifier in rules.TickRates)
            if (IsActive(modifier.State)) rate *= modifier.Rate(ticking);
        return rate;
    }
}
