using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.ui;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.player;

namespace towerdefensegame.scripts.world.enemies;

/// <summary>
/// Enemy variant that navigates via raycasts and a chain of "last seen" checkpoints.
/// Cheaper than NavigationAgent2D — requires no nav mesh, no NavBaker, no PolygonTerrainManager data.
///
/// States
/// ──────
/// Waiting       — No target visible. Decelerates and waits until it gains direct line-of-sight.
/// Chasing       — Direct LoS to target. Moves straight toward it.
/// FollowingChain — Target hidden. Walks a chain of checkpoints (oldest first) while the
///                 most-recent checkpoint keeps raycasting toward the target to extend the chain.
///
/// Checkpoint chain layout
/// ───────────────────────
///   Enemy → C[0] (oldest) → C[1] → … → C[n] (active raycaster) ⟶ Target (current position)
///
/// • C[n] raycasts to Target every frame. On sight loss (after debounce) it records the last
///   clear-sight position as C[n+1] and becomes inert.
/// • If the enemy regains direct LoS to Target at any time, the chain is discarded.
/// • If the enemy makes no progress toward C[0] for ChainStuckTimeout seconds, the chain
///   is abandoned and the enemy returns to Waiting.
///
/// Performance: max 2 PhysicsDirectSpaceState2D queries per enemy per physics frame
/// (direct LoS check + active raycaster), plus RayCount steering queries every SteeringUpdateInterval.
/// </summary>
[GlobalClass]
public partial class EnemyRaycastController : CharacterBody2D, IMoveSpeed
{
    // ── State ──────────────────────────────────────────────────────────────

    private enum NavState { Waiting, Chasing, FollowingChain }
    
    // ── Sprite ─────────────────────────────────────────────────────────────
    [ExportGroup("Sprite")]
    [Export] SpriteComponent Sprite { get; set; }

    // ── Configuration ──────────────────────────────────────────────────────

    [ExportGroup("Movement")]
    [Export] public float MoveSpeed { get; set; } = 160f;
    [Export] public float Acceleration { get; set; } = 10f;

    /// <summary>
    /// How far the enemy (and each checkpoint raycaster) can see the target, in pixels.
    /// Also serves as the total trail budget: the sum of all checkpoint-segment lengths
    /// plus the enemy's current distance to C[0] cannot exceed this value. One value
    /// governs both perception range and maximum follow distance.
    /// </summary>
    [ExportGroup("Navigation")]
    [Export] public CollisionShape2D Hitbox { get; set; }
    [Export] public float SightRange { get; set; } = 800f;

    /// <summary>
    /// How close the enemy must get to a checkpoint position before it is considered reached.
    /// one tile width is a reasonable default.
    /// </summary>
    [Export] public float CheckpointReachDistance { get; set; } = 16f;

    /// <summary>Safety cap on the checkpoint chain length.</summary>
    [Export] public int MaxCheckpoints { get; set; } = 100;

    /// <summary>
    /// Seconds the active raycaster must lose sight before a new checkpoint is recorded.
    /// Prevents checkpoint spam when the target hovers near a wall edge.
    /// </summary>
    [Export] public float LostSightDebounce { get; set; } = 0.15f;

    /// <summary>
    /// Seconds without making progress toward C[0] before the chain is abandoned.
    /// Progress is measured purely by distance: the timer resets whenever the enemy
    /// gets closer to C[0] than it has ever been since that checkpoint became active.
    /// This catches both LoS-blocked cases and narrow-gap cases where the enemy can
    /// see through a gap it cannot physically pass.
    /// </summary>
    [Export] public float ChainStuckTimeout { get; set; } = 2.0f;

    /// <summary>
    /// Collision mask for all LoS raycasts. Should include terrain/wall layers only —
    /// not the player, not other enemies.
    /// </summary>
    [Export] public uint RaycastCollisionMask { get; set; } = 1u;

    /// <summary>Number of rays cast per steering update. 8 is a good default; increase to 16 for tighter corners.</summary>
    [ExportGroup("Steering")]
    [Export] public int RayCount { get; set; } = 8;

    /// <summary>How far each danger ray travels to probe for obstacles (pixels).</summary>
    [Export] public float RayLength { get; set; } = 48f;

    /// <summary>
    /// Seconds between full steering recalculations. Enemies stagger their first
    /// update automatically so a batch spawning together doesn't spike the same frame.
    /// </summary>
    [Export] public float SteeringUpdateInterval { get; set; } = 0.12f;

    /// <summary>
    /// When true, draws raycasts and checkpoints each frame using distinct colors:
    ///   Lime     — direct LoS ray (enemy → target, sight clear)
    ///   OrangeRed — direct LoS ray (enemy → target, sight blocked / debouncing)
    ///   Yellow   — path integrity ray (enemy → next checkpoint)
    ///   Orange   — inert chain segment (checkpoint → checkpoint)
    ///   Cyan     — active raycaster ray (last checkpoint → target)
    ///   White    — inert checkpoint dot
    ///   Cyan     — active checkpoint dot (larger)
    ///   Magenta  — last-clear-sight position dot
    /// </summary>
    [ExportGroup("Debug")]
    [Export] public bool DebugDraw { get; set; }

    [ExportGroup("Target")]
    [Export] public string TargetGroup { get; set; } = "Player";

    /// <summary>
    /// Enemy variant this attacker represents. When the enemy collides with the
    /// player, this type is queued on the pocket-dimension spawner so the same
    /// variant emerges in the defense wave. Required.
    /// </summary>
    [ExportGroup("Spawn-on-hit")]
    [Export] public EnemyType EnemyType { get; set; }

    /// <summary>
    /// Knows the way round obstacles: given where the enemy is, where to walk next. With one, the
    /// enemy always hunts, never loses its target, and needs no raycasts. Without, it relies on
    /// sight and steering.
    /// </summary>
    public System.Func<Vector2, Vector2?> Guide { get; set; }

    /// <summary>Become this enemy. Call before entering the tree.</summary>
    public void ApplyType(EnemyType type, float speedScale)
    {
        EnemyType = type;
        MoveSpeed = type.MoveSpeed * speedScale;
        if (type.Sprite != null) Sprite.Texture = type.Sprite;
        Sprite.Scale *= type.Size;
    }

    // ── Virtual hooks for subclasses ───────────────────────────────────────

    protected virtual void OnReady() { }

    /// <param name="delta">Physics delta in seconds.</param>
    /// <param name="distanceToTarget">Straight-line distance to target, or float.MaxValue.</param>
    protected virtual void OnPhysicsTick(double delta, float distanceToTarget) { }

    // ── Internal state ─────────────────────────────────────────────────────

    private NavState _state = NavState.Waiting;
    private NavState _prevState = NavState.Waiting;
    private Node2D _target;

    // Index 0 = oldest waypoint (next to walk toward); Last index = active raycaster.
    private readonly List<Vector2> _checkpoints = [];

    // Last target position where the active raycaster had clear LoS.
    private Vector2 _lastClearSightPos;

    // Seconds since the active raycaster lost sight of the target.
    private float _lostSightTimer;

    // Stuck detection for C[0]. Timer accumulates while no new closest-distance is achieved.
    private float _stuckTimer;
    private float _bestDistToC0 = float.MaxValue;

    // Summed length of all checkpoint-to-checkpoint segments in the current chain.
    // Does NOT include the enemy-to-C[0] distance — that is factored in dynamically.
    private float _chainSegmentLength;

    // True when the last checkpoint was created with zero (or negative) remaining budget.
    // While set, C[Last] is inert — it does not raycast and the chain will not extend.
    private bool _chainIsCapped;

    // ── Context steering ───────────────────────────────────────────────────

    // The position the enemy is currently trying to reach (set each nav tick).
    private Vector2 _steeringDestination;

    // The velocity the steering system wants to achieve (applied every frame).
    private Vector2 _desiredVelocity;

    // Allocated once in _Ready — avoids per-frame heap allocation.
    private float[] _interest;
    private float[] _danger;
    private Vector2[] _rayDirs;

    private float _steeringTimer;
    private float _delta;
    private static int _globalStaggerCounter;

    /// <summary>Assumed physics frame duration (seconds) used to convert time intervals to frame counts for stagger calculations.</summary>
    private const float PhysicsFrameDuration = 1f / 60f;

    // ── Debug draw state (written each physics frame, read in _Draw) ───────

    private Vector2 _dbgTargetPos;
    private bool _dbgEnemyCanSeeTarget;
    private bool _dbgActiveCanSee;
    private bool _dbgChainIsCapped;

    private readonly List<(Vector2 HitPos, string ColliderName)> _dbgHits = [];

    // ── Lifecycle ──────────────────────────────────────────────────────────

    public sealed override void _Ready()
    {
        _interest = new float[RayCount];
        _danger   = new float[RayCount];
        _rayDirs  = new Vector2[RayCount];
        for (int i = 0; i < RayCount; i++)
            _rayDirs[i] = Vector2.Right.Rotated(i * Mathf.Tau / RayCount);

        // Stagger first update so enemies spawning together don't all raycast the same frame.
        int staggerSteps = Mathf.Max(1, Mathf.RoundToInt(SteeringUpdateInterval / PhysicsFrameDuration));
        _steeringTimer = (_globalStaggerCounter % staggerSteps) * PhysicsFrameDuration;
        _globalStaggerCounter++;
        
        if (Hitbox?.Shape is CircleShape2D circle)
            circle.Radius = GlobalEnemyConfig.AgentRadius;
        else
            GD.PushWarning($"{Name}: Hitbox missing or not a CircleShape2D — physical radius won't match EnemyGlobalConfig.");

        AddToGroup("enemies");
        ResolveTarget();
        OnReady();
    }

    public sealed override void _PhysicsProcess(double delta)
    {
        _delta = (float)delta;

        if (_target == null)
            ResolveTarget();

        float distToTarget = _target != null
            ? GlobalPosition.DistanceTo(_target.GlobalPosition)
            : float.MaxValue;

        if (_target != null)
            NavigationTick();

        _steeringTimer -= (float)delta;
        if (_steeringTimer <= 0f && Guide == null)
        {
            _steeringTimer = SteeringUpdateInterval;
            RecalculateSteering();
        }

        Velocity = Velocity.Lerp(_desiredVelocity, Acceleration * (float)delta);
        MoveAndSlide();

        if (TryConsumeOnPlayerCollision())
            return;

        if (Velocity.X > 0)
            Sprite.FlipH = true;
        else if (Velocity.X < 0)
            Sprite.FlipH = false;
        if (DebugDraw)
            QueueRedraw();
        OnPhysicsTick(delta, distToTarget);
    }

    // Inspect this physics tick's MoveAndSlide hits for the player. If found,
    // queue this enemy's type on the pocket-dim spawner and self-destruct.
    private bool TryConsumeOnPlayerCollision()
    {
        int count = GetSlideCollisionCount();
        for (int i = 0; i < count; i++)
        {
            var collision = GetSlideCollision(i);
            if (collision?.GetCollider() is not Node node) continue;
            if (!node.IsInGroup(TargetGroup)) continue;
            if (node is PlayerController { IsDashing: true }) continue;

            if (EnemyType == null)
                GD.PushWarning($"{Name}: EnemyType not assigned — player hit was not queued.");
            else if (world.WorldManager.Instance != null)
                world.WorldManager.Instance.QueueEnemySpawn(EnemyType);

            QueueFree();
            return true;
        }
        return false;
    }

    // ── Navigation tick ────────────────────────────────────────────────────

    private void NavigationTick()
    {
        if (DebugDraw) _dbgHits.Clear();

        Vector2 targetPos = _target.GlobalPosition;
        if (Guide != null)
        {
            _steeringDestination = Guide(GlobalPosition) ?? targetPos;
            _desiredVelocity = GlobalPosition.DirectionTo(_steeringDestination) * MoveSpeed;
            return;
        }

        bool enemySeesTarget = HasLineOfSight(GlobalPosition, targetPos, SightRange);

        // Cache for _Draw — physics fields must not be read on the render thread.
        _dbgTargetPos = targetPos;
        _dbgEnemyCanSeeTarget = enemySeesTarget;

        // Direct LoS always wins — discard the chain immediately and chase.
        if (enemySeesTarget && _state != NavState.Chasing)
        {
            _checkpoints.Clear();
            _chainSegmentLength = 0f;
            _chainIsCapped = false;
            _lostSightTimer = 0f;
            _lastClearSightPos = targetPos;
            _state = NavState.Chasing;
        }

        switch (_state)
        {
            case NavState.Waiting:
                break;

            case NavState.Chasing:
                TickChasing(targetPos, enemySeesTarget);
                break;

            case NavState.FollowingChain:
                TickFollowingChain(targetPos);
                break;
        }

        if (DebugDraw && _state != _prevState)
        {
            GD.Print($"[{Name}] {_prevState} → {_state}");
            _prevState = _state;
        }
    }

    private void TickChasing(Vector2 targetPos, bool canSee)
    {
        if (canSee)
        {
            _lastClearSightPos = targetPos;
            _lostSightTimer = 0f;
            _steeringDestination = targetPos;
            return;
        }

        // Distinguish why sight was lost.
        // If the target walked out of range, walk to the last confirmed position but don't
        // create further checkpoints — the active raycaster won't extend the chain since the
        // target is out of range, so the enemy investigates and then waits.
        if (GlobalPosition.DistanceTo(targetPos) > SightRange)
        {
            EnterFollowingChain();
            return;
        }

        // Obstruction — keep moving toward last known position while debouncing.
        _lostSightTimer += _delta;
        _steeringDestination = _lastClearSightPos;

        if (_lostSightTimer >= LostSightDebounce)
            EnterFollowingChain();
    }

    private void TickFollowingChain(Vector2 targetPos)
    {
        if (_checkpoints.Count == 0)
        {
            _state = NavState.Waiting;
            return;
        }

        float distToC0 = GlobalPosition.DistanceTo(_checkpoints[0]);

        if (TickStuckDetection(distToC0))
            return;

        if (TickCheckpointProgress(targetPos, distToC0))
            return;

        TickActiveRaycaster(targetPos);
    }

    // Timer resets whenever the enemy achieves a new closest distance to C[0].
    // This works regardless of LoS: a narrow gap the enemy can see through but
    // cannot pass will also trigger the timeout.
    // Returns true if the chain was abandoned.
    private bool TickStuckDetection(float distToC0)
    {
        if (distToC0 < _bestDistToC0)
        {
            _bestDistToC0 = distToC0;
            _stuckTimer = 0f;
            return false;
        }

        _stuckTimer += _delta;
        if (_stuckTimer < ChainStuckTimeout)
            return false;

        if (DebugDraw)
            GD.Print($"[{Name}] Stuck on C[0] at {_checkpoints[0]} for {ChainStuckTimeout:F1}s — abandoning chain ({_checkpoints.Count} checkpoints)");
        AbandonChain();
        return true;
    }

    // Walks toward C[0] and removes it when reached. On the last checkpoint, tries
    // to resume direct chasing or falls back to Waiting.
    // Returns true if the caller should stop processing this tick.
    private bool TickCheckpointProgress(Vector2 targetPos, float distToC0)
    {
        _steeringDestination = _checkpoints[0];

        if (distToC0 > CheckpointReachDistance)
            return false;

        if (_checkpoints.Count >= 2)
            _chainSegmentLength -= _checkpoints[0].DistanceTo(_checkpoints[1]);
        else
            _chainSegmentLength = 0f;
        _checkpoints.RemoveAt(0);
        _stuckTimer = 0f;
        _bestDistToC0 = float.MaxValue;

        if (_checkpoints.Count == 0)
        {
            // All checkpoints consumed. Try to pick up direct sight.
            if (HasLineOfSight(GlobalPosition, targetPos, SightRange))
            {
                _lastClearSightPos = targetPos;
                _state = NavState.Chasing;
            }
            else
            {
                _state = NavState.Waiting;
            }
            return true;
        }

        return false;
    }

    // C[Last] casts toward the current target position to extend or cap the chain.
    // C[Last] is inert when _chainIsCapped — it's the final walk target, not a raycaster.
    private void TickActiveRaycaster(Vector2 targetPos)
    {
        if (_chainIsCapped)
        {
            _dbgActiveCanSee = false;
            _dbgChainIsCapped = true;
            return;
        }

        _dbgChainIsCapped = false;
        Vector2 activePos = _checkpoints[^1];

        // Budget = how far C[Last] is allowed to see. Accounts for the enemy's current
        // distance to C[0] so the budget grows as the enemy closes in.
        float budget = SightRange
            - GlobalPosition.DistanceTo(_checkpoints[0])
            - _chainSegmentLength;

        // If the enemy drifted far enough that budget went negative, cap immediately.
        if (budget <= 0f)
        {
            _chainIsCapped = true;
            _dbgActiveCanSee = false;
            _dbgChainIsCapped = true;
            return;
        }

        // Separate the two loss reasons before raycasting to avoid an unnecessary query.
        bool beyondBudget = activePos.DistanceTo(targetPos) > budget;
        bool activeCanSee = !beyondBudget && HasLineOfSight(activePos, targetPos);
        _dbgActiveCanSee = activeCanSee;

        if (activeCanSee)
        {
            _lastClearSightPos = targetPos;
            _lostSightTimer = 0f;
            return;
        }

        if (beyondBudget)
        {
            // Distance loss — player walked out of the remaining budget range.
            // Cap immediately with no debounce: the player is definitively out of reach
            // and there is no ambiguity that a debounce would resolve.
            _lostSightTimer = 0f;
            if (_lastClearSightPos.DistanceTo(activePos) > CheckpointReachDistance
                && _checkpoints.Count < MaxCheckpoints)
            {
                _chainSegmentLength += activePos.DistanceTo(_lastClearSightPos);
                _checkpoints.Add(_lastClearSightPos);
            }
            _chainIsCapped = true;
            return;
        }

        // Obstruction loss — debounce to prevent checkpoint spam near wall edges.
        _lostSightTimer += _delta;

        if (_lostSightTimer < LostSightDebounce)
            return;

        _lostSightTimer = 0f;

        if (_checkpoints.Count >= MaxCheckpoints)
            return; // Safety cap.

        // Only add a checkpoint if _lastClearSightPos is meaningfully different from
        // the current active checkpoint, preventing duplicates when the raycaster never
        // acquired sight of the target.
        if (_lastClearSightPos.DistanceTo(activePos) > CheckpointReachDistance)
        {
            _chainSegmentLength += activePos.DistanceTo(_lastClearSightPos);
            _checkpoints.Add(_lastClearSightPos);

            // If the new segment exhausted the budget, the checkpoint we just added
            // is the final one — cap the chain.
            float newBudget = SightRange
                - GlobalPosition.DistanceTo(_checkpoints[0])
                - _chainSegmentLength;
            if (newBudget <= 0f)
                _chainIsCapped = true;
        }
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    private void EnterFollowingChain()
    {
        // _checkpoints is always empty when called from TickChasing.
        _checkpoints.Add(_lastClearSightPos);
        _lostSightTimer = 0f;
        _stuckTimer = 0f;
        _bestDistToC0 = float.MaxValue;
        _chainSegmentLength = 0f;
        _chainIsCapped = false;
        _state = NavState.FollowingChain;
    }

    private void AbandonChain()
    {
        _checkpoints.Clear();
        _chainSegmentLength = 0f;
        _chainIsCapped = false;
        _lostSightTimer = 0f;
        _stuckTimer = 0f;
        _bestDistToC0 = float.MaxValue;
        _state = NavState.Waiting;
    }

    private void RecalculateSteering()
    {
        if (_state == NavState.Waiting || _target == null)
        {
            _desiredVelocity = Vector2.Zero;
            return;
        }

        Vector2 toDestination = (_steeringDestination - GlobalPosition).Normalized();
        var spaceState = GetWorld2D().DirectSpaceState;

        for (int i = 0; i < RayCount; i++)
        {
            // Interest: how much this ray points toward the destination.
            _interest[i] = Mathf.Max(0f, _rayDirs[i].Dot(toDestination));

            // Danger: 1 if the ray hits any physics body the enemy collides with.
            var query = PhysicsRayQueryParameters2D.Create(
                GlobalPosition,
                GlobalPosition + _rayDirs[i] * RayLength,
                CollisionMask
            );
            query.Exclude = [GetRid()];
            _danger[i] = spaceState.IntersectRay(query).Count > 0 ? 1f : 0f;
        }

        Vector2 chosen = Vector2.Zero;
        for (int i = 0; i < RayCount; i++)
        {
            float weight = _interest[i] - _danger[i];
            if (weight > 0f)
                chosen += _rayDirs[i] * weight;
        }

        // Fallback: if every forward direction is blocked, push straight toward
        // the destination and let MoveAndSlide handle the slide.
        if (chosen == Vector2.Zero)
            chosen = toDestination;

        _desiredVelocity = chosen.Normalized() * MoveSpeed;
    }

    /// <summary>
    /// Returns true if there is an unobstructed line between <paramref name="from"/> and
    /// <paramref name="to"/>. Pass a positive <paramref name="range"/> to add a distance cap.
    /// Omit or pass a negative value for an uncapped raycast.
    /// </summary>
    private bool HasLineOfSight(Vector2 from, Vector2 to, float range = -1f)
    {
        if (range > 0f && from.DistanceTo(to) > range)
            return false;

        var spaceState = GetWorld2D().DirectSpaceState;
        var query = PhysicsRayQueryParameters2D.Create(from, to, RaycastCollisionMask);
        query.Exclude = [GetRid()];

        var result = spaceState.IntersectRay(query);

        if (DebugDraw && result.Count > 0)
        {
            var hitPos = result["position"].AsVector2();
            string colliderName = result["collider"].As<GodotObject>() is Node n ? n.Name : "unknown";
            _dbgHits.Add((hitPos, colliderName));
        }

        return result.Count == 0;
    }

    // ── Debug drawing ──────────────────────────────────────────────────────

    public override void _Draw()
    {
        if (!DebugDraw || !DebugView.On) return;

        switch (_state)
        {
            case NavState.Waiting:
                // Dim circle — enemy is idle, no LoS.
                DrawCircle(Vector2.Zero, 5f, Colors.DimGray);
                break;

            case NavState.Chasing:
                // Line from enemy to target: lime = sight clear, orange-red = debouncing/blocked.
                Color losColor = _dbgEnemyCanSeeTarget ? Colors.Lime : Colors.OrangeRed;
                DrawLine(Vector2.Zero, ToLocal(_dbgTargetPos), losColor, 1f);
                DrawCircle(Vector2.Zero, 4f, losColor);
                break;

            case NavState.FollowingChain:
                if (_checkpoints.Count == 0) break;

                // Yellow — enemy → C[0] (current steering destination).
                DrawLine(Vector2.Zero, ToLocal(_checkpoints[0]), Colors.Yellow, 1f);
                DrawCircle(Vector2.Zero, 4f, Colors.Yellow);

                // Orange — inert chain segments between consecutive checkpoints.
                for (int i = 0; i < _checkpoints.Count - 1; i++)
                    DrawLine(ToLocal(_checkpoints[i]), ToLocal(_checkpoints[i + 1]), Colors.Orange, 1f);

                // White dots — inert checkpoint positions.
                for (int i = 0; i < _checkpoints.Count - 1; i++)
                    DrawCircle(ToLocal(_checkpoints[i]), 3f, Colors.White);

                // Last checkpoint: cyan = active raycaster (has budget), orange = final/inert (budget exhausted).
                Vector2 activeLocal = ToLocal(_checkpoints[^1]);
                if (_dbgChainIsCapped)
                {
                    DrawCircle(activeLocal, 5f, Colors.Orange);
                }
                else
                {
                    if (_dbgActiveCanSee)
                        DrawLine(activeLocal, ToLocal(_dbgTargetPos), Colors.Cyan, 1f);
                    DrawCircle(activeLocal, 5f, Colors.Cyan);
                }
                break;
        }

        // Magenta — last position the active raycaster saw the target clearly.
        // Visible in all states as a breadcrumb of where the target was last confirmed.
        DrawCircle(ToLocal(_lastClearSightPos), 4f, Colors.Magenta);

        // Red — where each blocked raycast actually hit geometry this frame.
        foreach (var (hitPos, _) in _dbgHits)
            DrawCircle(ToLocal(hitPos), 4f, Colors.Red);
    }

    // ── Public API ─────────────────────────────────────────────────────────

    public void SetTarget(Node2D target)
    {
        _target = target;
    }

    public void ClearTarget()
    {
        _target = null;
        _checkpoints.Clear();
        _chainSegmentLength = 0f;
        _chainIsCapped = false;
        _lostSightTimer = 0f;
        _state = NavState.Waiting;
        Velocity = Vector2.Zero;
    }

    public Node2D Target => _target;

    /// <summary>Read-only snapshot of the current checkpoint chain for debug drawing.</summary>
    public IReadOnlyList<Vector2> Checkpoints => _checkpoints;

    // ── Internal ──────────────────────────────────────────────────────────

    private void ResolveTarget()
    {
        if (!string.IsNullOrEmpty(TargetGroup))
        {
            var nodes = GetTree().GetNodesInGroup(TargetGroup);
            if (nodes.Count > 0)
                _target = nodes[0] as Node2D;
        }
    }
}
