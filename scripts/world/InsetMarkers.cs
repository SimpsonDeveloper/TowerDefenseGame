using Godot;

namespace towerdefensegame.scripts.world;

/// <summary>
/// Marks every enemy in the pocket while it is the small inset, where their sprites are only a few
/// pixels across.
/// </summary>
[GlobalClass]
public partial class InsetMarkers : Node2D
{
    /// <summary>World pixels across.</summary>
    [Export] public float MarkerSize { get; set; } = 60f;
    [Export] public Color Fill { get; set; } = new(1f, 0.16f, 0.16f);
    [Export] public Color Outline { get; set; } = Colors.Black;

    public override void _Ready() => ZIndex = 95;

    public override void _Process(double delta)
    {
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (Node node in GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not Node2D enemy || enemy.GetViewport() != GetViewport()) continue;

            Vector2 at = ToLocal(enemy.GlobalPosition);
            DrawRect(Square(at, MarkerSize + 24f), Outline);
            DrawRect(Square(at, MarkerSize), Fill);
        }
    }

    private static Rect2 Square(Vector2 centre, float size) => new(centre - Vector2.One * size / 2f, Vector2.One * size);

    private void OnDimensionSwapped(bool pocketIsMain) => Visible = !pocketIsMain;
}
