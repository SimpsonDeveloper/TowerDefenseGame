using towerdefensegame.scripts.combat.core.ops;
using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.combat;

/// <summary>
/// An enemy's carried states, and the bridge between them and the scene tree. Attach as a child
/// of anything a compiled shot can land on, beside its <see cref="HealthComponent"/>.
///
/// The rules themselves live in <see cref="EnemyState"/>, which is engine-free. This node owns
/// only what needs an engine: the clock (<c>_Process</c>) and the hand-off of accrued damage to
/// the HP component. Keeping the split here is what lets every op be tested without a scene.
/// </summary>
[GlobalClass]
public partial class EnemyStateComponent : Node, IEnemyVitals
{
    /// <summary>Where damage-over-time lands. Without it, states still run but nothing dies.</summary>
    [Export] public HealthComponent Health;

    /// <summary>Where mind-damage lands. Without it, Am–Am shots resolve and drain nothing.</summary>
    [Export] public MindComponent Mind;

    /// <summary>
    /// The shield in front of HP, if this enemy carries one. Most do not, and Scramble being
    /// wasted on them is the design, not a gap.
    /// </summary>
    [Export] public ShieldComponent Shield;

    /// <summary>
    /// The enemy's crowding buff, if it has one. Read-only from here — this node only mirrors it
    /// into a state so ops can see it (<see cref="MirrorRegenerating"/>).
    /// </summary>
    [Export] public HuddleRegenComponent Huddle;

    /// <summary>Share of damage turned away until acid opens it. Set by the enemy's type.</summary>
    [Export] public float Armour { get; set; }

    /// <summary>How far a Hexed enemy's states spread when it dies, in pixels.</summary>
    [Export] public float HexRadius { get; set; } = 160f;

    /// <summary>
    /// Built on construction, not in <c>_Ready</c>, so a sibling can subscribe to it in its own
    /// <c>_Ready</c> whatever order the two run in — the same guarantee a <c>HealthComponent</c>
    /// gives its bar by being a node. Its <see cref="EnemyState.Vitals"/> arrive later.
    /// </summary>
    public EnemyState State { get; } = new EnemyState();

    /// <summary>The owner, if it can be slowed. Null is fine — states just will not move it.</summary>
    private IMoveSpeed _movement;

    /// <summary>
    /// Speed before anything slowed it, captured once. Read back off the owner every frame and a
    /// slow would compound against its own output.
    /// </summary>
    private float _baseMoveSpeed;
    private double _shieldRearm;

    /// <summary>Seconds before a downed shield can be shorted again.</summary>
    private const double ShieldRearm = 1.0;

    // ---- IEnemyVitals: the port ops read the enemy through ------------------------------------

    double IEnemyVitals.Hp => Health?.Hp ?? 0;

    double IEnemyVitals.MaxHp => Health?.MaxHp ?? 0;

    double IEnemyVitals.Mind => Mind?.Mind ?? 0;

    double IEnemyVitals.MaxMind => Mind?.MaxMind ?? 0;

    double IEnemyVitals.Armour => Armour;

    double IEnemyVitals.Shield => Shield?.Shield ?? 0;

    double IEnemyVitals.MoveSpeed => _baseMoveSpeed;

    /// <summary>Everything states have dealt over this enemy's life. Readouts only.</summary>
    public double DotDamageDealt { get; private set; }

    public override void _Ready()
    {
        // Read once here rather than watched: an enemy's type is applied before it enters the
        // tree, precisely so component _Ready sees the final numbers
        // (EnemyNavController.ApplyType). Anything that later changes max HP reassigns
        // State.Vitals.
        _movement = GetParent() as IMoveSpeed;
        _baseMoveSpeed = _movement?.MoveSpeed ?? 0f;

        // The component IS the port: ops read through it and get live values, rather than a
        // snapshot taken here that would be wrong the moment the enemy is shot.
        State.Vitals = this;

        if (Health != null) Health.Destroyed += SpreadIfHexed;
        if (Health == null)
            GD.PushWarning($"[combat] {GetParent()?.Name} has states but no HealthComponent — damage-over-time will go nowhere");

        if (Mind == null)
            GD.PushWarning($"[combat] {GetParent()?.Name} has states but no MindComponent — mind-damage will go nowhere");
    }

    /// <summary>
    /// Spend a shot on this enemy. The whole ordered list resolves in this call
    /// (<c>vocab-overview/states.md</c> → *Shot resolution*).
    /// </summary>
    /// <param name="tally">Where to write down what each combo did, or null.</param>
    public void Receive(CompileResult shot, ShotTally tally = null)
    {
        if (shot != null) ShotResolver.Resolve(shot.Shot, State, tally: tally);
    }

    public override void _Process(double delta)
    {
        State.Tick(delta, CombatRules.Default);

        ApplyMovement();

        // Pulled rather than pushed: EnemyState is engine-free and cannot reach a
        // HealthComponent, so it queues what it dealt and this drains it once a frame.
        Mind?.Drain(State.TakeMindDamage());
        Shield?.Disable(State.TakeShieldDisable());
        Huddle?.Suppress(State.TakeBuffSuppress());
        MirrorShieldDown(delta);
        MirrorRegenerating();
        foreach (PendingArc arc in State.TakeArcs()) Discharge(arc);

        double damage = State.TakeHpDamage();
        if (damage <= 0) return;

        DotDamageDealt += damage;
        double taken = Health?.TakeDamage(damage) ?? 0;
        State.SettleHpDamage(taken / damage);
    }

    /// <summary>
    /// Keep the <c>Shield-down</c> state in step with the shield itself. Watched every frame,
    /// because the shield goes down two ways and comes back up on its own timer. Short-circuit
    /// spends the state, so it comes back a moment later rather than on the next frame.
    ///
    /// The state exists so ops can read it — Short-circuit consumes it — while the shield stays a
    /// plain component that knows nothing about the vocabulary.
    /// </summary>
    private void MirrorShieldDown(double delta)
    {
        if (Shield == null) return;

        if (!Shield.IsDown)
        {
            State.Clear(StateId.ShieldDown);
            _shieldRearm = 0;
            return;
        }

        if (State.IsActive(StateId.ShieldDown)) _shieldRearm = ShieldRearm;
        else if ((_shieldRearm -= delta) <= 0) State.SetFlag(StateId.ShieldDown, 0);
    }

    /// <summary>
    /// Keep <c>Regenerating</c> in step with the crowding buff, for the same reason
    /// <see cref="MirrorShieldDown"/> exists: the buff is true for as long as the pack holds and
    /// has no source to kill, so anything stored would need every enemy's movement to remember to
    /// update it.
    ///
    /// Purify's shutdown is deliberately <b>not</b> mirrored alongside it. A state exists so ops
    /// can read it, and no op asks how long is left on another op's timer — that is bookkeeping,
    /// and it already has a home on the component. The debug readout reads it from there.
    /// </summary>
    private void MirrorRegenerating()
    {
        if (Huddle == null) return;

        if (Huddle.IsRegenerating) State.SetFlag(StateId.Regenerating, 0);
        else State.Clear(StateId.Regenerating);
    }

    /// <summary>
    /// Rewrite the owner's speed from its captured base. Always from the base, never from the
    /// current value: scaling what is already scaled compounds every frame and an enemy that was
    /// chilled once would crawl forever.
    /// </summary>
    /// <summary>
    /// Walk an arc from enemy to enemy: each jump goes to the nearest one in reach that carries the
    /// conductor and has not been struck yet, or failing that grounds in the nearest that does not.
    /// </summary>
    private void Discharge(PendingArc arc)
    {
        Node2D from = GetParent<Node2D>();
        HashSet<EnemyStateComponent> struck = new() { this };

        for (int jump = 0; jump < arc.MaxJumps; jump++)
        {
            EnemyStateComponent next = null;
            float nearest = float.MaxValue;
            foreach (EnemyStateComponent other in Neighbours())
            {
                if (struck.Contains(other)) continue;
                float distance = other.GetParent<Node2D>().GlobalPosition.DistanceTo(from.GlobalPosition);
                if (distance > arc.Reach) continue;
                if (!other.State.Conducts(arc.Conductor)) distance += (float)arc.Reach;   // last resort
                if (distance >= nearest) continue;
                nearest = distance;
                next = other;
            }
            if (next == null) return;

            Node2D to = next.GetParent<Node2D>();
            ArcFlash.Show(GetParent().GetParent(), from.GlobalPosition, to.GlobalPosition, arc.Conductor);
            if (!next.State.ReceiveArc(arc)) return;
            struck.Add(next);
            from = to;
        }
    }

    /// <summary>Hex: what this enemy carried lands on everyone standing close when it dies.</summary>
    private void SpreadIfHexed()
    {
        if (!State.IsActive(StateId.Hexed)) return;

        Vector2 here = GetParent<Node2D>().GlobalPosition;
        foreach (EnemyStateComponent other in Neighbours())
            if (other.GetParent<Node2D>().GlobalPosition.DistanceTo(here) <= HexRadius)
                State.SpreadTo(other.State);
    }

    /// <summary>The living enemies in this world, other than this one.</summary>
    private IEnumerable<EnemyStateComponent> Neighbours()
    {
        foreach (Node node in GetTree().GetNodesInGroup("enemies"))
        {
            if (node == GetParent() || node.IsQueuedForDeletion() || node.GetViewport() != GetViewport()) continue;
            foreach (Node child in node.GetChildren())
                if (child is EnemyStateComponent { Health.IsDead: false } states) yield return states;
        }
    }

    private void ApplyMovement()
    {
        if (_movement == null) return;

        _movement.MoveSpeed = (float)(_baseMoveSpeed * State.SpeedScale(CombatRules.Default));
    }
}
