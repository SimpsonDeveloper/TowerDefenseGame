using Godot;

namespace towerdefensegame.scripts.player;

/// <summary>Feeds the void orb shader: tendrils stream behind the movement and flare up in a dash.</summary>
[GlobalClass]
public partial class PlayerOrb : MeshInstance2D
{
    [Export] public PlayerController Player { get; set; }

    /// <summary>How fast the tendrils catch up with a change of direction.</summary>
    [Export] public float Responsiveness { get; set; } = 7f;

    private ShaderMaterial _look;
    private Vector2 _drag;
    private float _rage;

    public override void _Ready() => _look = Material as ShaderMaterial;

    public override void _Process(double delta)
    {
        if (_look == null || Player == null) return;

        float blend = 1f - Mathf.Exp(-Responsiveness * (float)delta);
        _drag = _drag.Lerp((-Player.Velocity / Player.MoveSpeed).LimitLength(), blend);
        _rage = Player.IsDashing ? 1f : Mathf.Lerp(_rage, 0f, blend);

        _look.SetShaderParameter("drag", _drag);
        _look.SetShaderParameter("rage", _rage);
    }
}
