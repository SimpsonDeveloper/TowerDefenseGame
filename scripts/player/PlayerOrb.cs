using Godot;

namespace towerdefensegame.scripts.player;

/// <summary>
/// Feeds the void orb shader. Moving, it looks as it does at rest, with the tendrils in front tucked
/// in. A dash makes its seams burn hotter.
/// </summary>
[GlobalClass]
public partial class PlayerOrb : MeshInstance2D
{
    [Export] public PlayerController Player { get; set; }

    /// <summary>How fast the tendrils tuck in and come back out.</summary>
    [Export] public float Easing { get; set; } = 10f;

    /// <summary>How fast a dash wears off.</summary>
    [Export] public float Calming { get; set; } = 7f;

    private ShaderMaterial _look;
    private Vector2 _drag;
    private float _rage;

    public override void _Ready() => _look = Material as ShaderMaterial;

    public override void _Process(double delta)
    {
        if (_look == null || Player == null) return;

        float dt = (float)delta;
        Vector2 away = (-Player.Velocity / Player.MoveSpeed).LimitLength(1f);
        _drag = _drag.Lerp(away, 1f - Mathf.Exp(-Easing * dt));
        _rage = Player.IsDashing ? 1f : Mathf.Lerp(_rage, 0f, 1f - Mathf.Exp(-Calming * dt));

        _look.SetShaderParameter("drag", _drag);
        _look.SetShaderParameter("rage", _rage);
    }
}
