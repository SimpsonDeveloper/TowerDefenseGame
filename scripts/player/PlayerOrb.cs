using Godot;

namespace towerdefensegame.scripts.player;

/// <summary>
/// Feeds the void orb shader. The body stays as it is; the tendrils hang off it on a spring, so they
/// trail when it sets off, swing past when it stops, and flare up in a dash.
/// </summary>
[GlobalClass]
public partial class PlayerOrb : MeshInstance2D
{
    [Export] public PlayerController Player { get; set; }

    /// <summary>How hard the tendrils are pulled into line. Higher swings faster.</summary>
    [Export] public float Stiffness { get; set; } = 90f;

    /// <summary>How soon the swinging dies down. Below twice the root of the stiffness they overshoot.</summary>
    [Export] public float Damping { get; set; } = 8f;

    /// <summary>How fast a dash wears off.</summary>
    [Export] public float Calming { get; set; } = 7f;

    private ShaderMaterial _look;
    private Vector2 _drag;
    private Vector2 _swing;
    private float _rage;

    public override void _Ready() => _look = Material as ShaderMaterial;

    public override void _Process(double delta)
    {
        if (_look == null || Player == null) return;

        // A long frame would fling a spring apart.
        float dt = Mathf.Min((float)delta, 1f / 30f);
        Vector2 rest = (-Player.Velocity / Player.MoveSpeed).LimitLength(1.4f);
        _swing += ((rest - _drag) * Stiffness - _swing * Damping) * dt;
        _drag += _swing * dt;
        _rage = Player.IsDashing ? 1f : Mathf.Lerp(_rage, 0f, 1f - Mathf.Exp(-Calming * dt));

        _look.SetShaderParameter("drag", _drag.LimitLength(1.6f));
        _look.SetShaderParameter("rage", _rage);
    }
}
