using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.components;

/// <summary>
/// Breaks every <see cref="Breakable"/> it touches, all at the same time. Polls the zone each physics
/// frame, which is reliable for static bodies.
/// </summary>
public partial class BreakerComponent : Node2D
{
    /// <summary>Seconds between hits. Each hit lands on everything touched.</summary>
    [Export] public float BreakTickInterval { get; set; } = 0.3f;

    /// <summary>DetectionZone used to detect nearby Breakables.</summary>
    [Export] public DetectionZone HitBox { get; set; }

    private readonly List<Breakable> _touched = new();
    private float _untilHit;

    public override void _PhysicsProcess(double delta)
    {
        if (HitBox == null) return;

        // Counts down while touching nothing, so the first touch hits at once.
        _untilHit = Mathf.Max(_untilHit - (float)delta, 0f);
        if (_untilHit > 0f) return;

        _touched.Clear();
        foreach (Node2D body in HitBox.GetOverlappingBodies())
        {
            if (body.IsQueuedForDeletion()) continue;
            foreach (Node child in body.GetChildren())
                if (child is Breakable breakable) _touched.Add(breakable);
        }
        if (_touched.Count == 0) return;

        _untilHit = BreakTickInterval;
        foreach (Breakable breakable in _touched) breakable.ApplyBreakTick();
    }
}
