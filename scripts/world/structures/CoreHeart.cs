using Godot;
using towerdefensegame.scripts.components;

namespace towerdefensegame.scripts.world.structures;

/// <summary>
/// The crystal hexagon in the core. One triangle goes dark for every sixth of its health lost, so
/// the core can be read at a glance. The glow quickens as it gets worse.
/// </summary>
[GlobalClass]
public partial class CoreHeart : Sprite2D
{
    [Export] public HealthComponent Health { get; set; }

    /// <summary>The bright centre, pulsed on its own.</summary>
    [Export] public CanvasItem Glow { get; set; }

    private double _beat;

    public override void _Process(double delta)
    {
        if (Health == null || Health.MaxHp <= 0) return;

        float left = Mathf.Clamp((float)(Health.Hp / Health.MaxHp), 0f, 1f);
        Frame = Hframes - 1 - Mathf.CeilToInt(left * (Hframes - 1));

        if (Glow == null) return;
        _beat += delta * Mathf.Lerp(9f, 2.5f, left);
        Glow.Visible = left > 0f;
        Glow.Modulate = new Color(1f, 1f, 1f, 0.25f + 0.25f * (float)Mathf.Sin(_beat));
    }
}
