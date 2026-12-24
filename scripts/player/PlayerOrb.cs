using Godot;

namespace towerdefensegame.scripts.player;

/// <summary>
/// Makes the orb give as it moves. The shader bends it along <c>drag</c>, which follows the player on
/// a soft spring, so it leans into a start and settles after a stop. Moving also tears scraps off it,
/// which stay behind in the world and dissolve. A dash bends it further and sheds more.
/// </summary>
[GlobalClass]
public partial class PlayerOrb : MeshInstance2D
{
    [Export] public PlayerController Player { get; set; }
    [Export] public GpuParticles2D Wisps { get; set; }

    /// <summary>How hard the shape is pulled to where it should be. Higher answers sooner.</summary>
    [Export] public float Stiffness { get; set; } = 110f;

    /// <summary>How soon it settles. Below twice the root of the stiffness it wobbles.</summary>
    [Export] public float Damping { get; set; } = 13f;

    /// <summary>The most it bends. Walking is 1.</summary>
    [Export] public float MostDrag { get; set; } = 1.6f;

    /// <summary>Share of the wisps shed while walking. A dash sheds all of them.</summary>
    [Export] public float WalkingWisps { get; set; } = 0.45f;

    /// <summary>How far behind the middle the scraps come off, in pixels.</summary>
    [Export] public float WispsBehind { get; set; } = 16f;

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
        Vector2 rest = (-Player.Velocity / Player.MoveSpeed).LimitLength(MostDrag);
        _swing += ((rest - _drag) * Stiffness - _swing * Damping) * dt;
        _drag = (_drag + _swing * dt).LimitLength(MostDrag);
        _rage = Player.IsDashing ? 1f : Mathf.Lerp(_rage, 0f, 1f - Mathf.Exp(-Calming * dt));

        // The orb is drawn on a quad mesh, where up is positive.
        _look.SetShaderParameter("drag", new Vector2(_drag.X, -_drag.Y));
        _look.SetShaderParameter("rage", _rage);

        Wisps.Emitting = Player.Velocity.Length() > Player.MoveSpeed * 0.3f;
        Wisps.AmountRatio = Player.IsDashing ? 1f : WalkingWisps;
        Wisps.Position = _drag.LimitLength(1f) * WispsBehind;
    }
}
