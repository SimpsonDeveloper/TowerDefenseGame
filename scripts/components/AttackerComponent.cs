using Godot;

namespace towerdefensegame.scripts.components;

/// <summary>
/// Mirrors <c>BreakerComponent</c>'s zone-poll loop, but drives a
/// <see cref="HealthComponent"/> instead of a <c>Breakable</c>. Each physics
/// frame, scans the HitBox for a body in <see cref="TargetGroup"/> that owns a
/// HealthComponent child, and applies <see cref="Damage"/> on a fixed
/// interval while in contact.
/// </summary>
[GlobalClass]
public partial class AttackerComponent : Node2D
{
    /// <summary>DetectionZone used to detect nearby damageable bodies.</summary>
    [Export] public DetectionZone HitBox { get; set; }

    /// <summary>Only bodies in this group are considered. Empty = any body.</summary>
    [Export] public string TargetGroup { get; set; } = "Towers";

    /// <summary>Narrows <see cref="TargetGroup"/> for as long as it is set.</summary>
    public string OnlyGroup { get; set; }

    /// <summary>While true it cannot strike, and its clock stops.</summary>
    public bool Held { get; set; }

    /// <summary>HP removed per tick.</summary>
    [Export] public int Damage { get; set; } = 1;

    /// <summary>
    /// Damage multiplier against turrets. Enemies on the trail never touch one, so this is the price
    /// of those that were not led.
    /// </summary>
    [Export] public float AgainstTurrets { get; set; } = 1f;

    /// <summary>Seconds between damage ticks while in contact with a target.</summary>
    [Export] public float AttackInterval { get; set; } = 0.5f;

    private HealthComponent _currentTarget;
    private float _tickTimer;
    private bool _onTurret;

    public override void _PhysicsProcess(double delta)
    {
        if (HitBox == null || Held) return;

        UpdateTarget();
        if (_currentTarget == null) return;

        _tickTimer += (float)delta;
        if (_tickTimer >= AttackInterval)
        {
            _tickTimer = 0f;
            _currentTarget.TakeDamage(_onTurret ? Damage * AgainstTurrets : Damage);
        }
    }

    private void UpdateTarget()
    {
        HealthComponent found = null;
        foreach (var body in HitBox.GetOverlappingBodies())
        {
            if (!string.IsNullOrEmpty(TargetGroup) && !body.IsInGroup(TargetGroup)) continue;
            if (!string.IsNullOrEmpty(OnlyGroup) && !body.IsInGroup(OnlyGroup)) continue;
            foreach (var child in body.GetChildren())
            {
                if (child is HealthComponent h && !h.IsDead)
                {
                    found = h;
                    break;
                }
            }
            if (found != null) break;
        }

        if (found == _currentTarget) return;

        // Target changed — disconnect old, connect new
        if (_currentTarget != null)
            _currentTarget.Destroyed -= OnTargetDestroyed;

        _currentTarget = found;
        _onTurret = found?.GetParent().IsInGroup("Towers") ?? false;
        _tickTimer = AttackInterval; // fire first tick on the next physics step

        if (_currentTarget != null)
            _currentTarget.Destroyed += OnTargetDestroyed;
    }

    private void OnTargetDestroyed()
    {
        if (_currentTarget != null)
            _currentTarget.Destroyed -= OnTargetDestroyed;
        _currentTarget = null;
        _tickTimer = 0f;
    }
}
