using Godot;

namespace towerdefensegame.scripts.ui;

/// <summary>An arrow that bobs over something on screen, or turns at the edge toward something off it.</summary>
public partial class Pointer : Sprite2D
{
    [Export] public float Gap { get; set; } = 64f;
    [Export] public float Bob { get; set; } = 8f;
    [Export] public float EdgeMargin { get; set; } = 70f;

    private float _time;

    /// <summary>Point at a place in this layer, or hide on null.</summary>
    public void PointAt(Vector2? target)
    {
        Visible = target != null;
        if (target is not { } at) return;

        bool onScreen = GetViewportRect().HasPoint(at);
        Rect2 screen = GetViewportRect().Grow(-EdgeMargin);
        Vector2 way = onScreen ? Vector2.Down : (at - screen.GetCenter()).Normalized();
        Vector2 tip = onScreen ? at + Vector2.Up * Gap : at.Clamp(screen.Position, screen.End);

        // The art points down.
        Rotation = way.Angle() - Mathf.Pi / 2;
        Position = tip - way * (Bob + Mathf.Sin(_time * 6f) * Bob);
    }

    public override void _Process(double delta) => _time += (float)delta;
}
