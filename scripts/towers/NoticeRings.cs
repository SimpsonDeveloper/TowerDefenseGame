using System.Linq;
using Godot;
using towerdefensegame.scripts.run;

namespace towerdefensegame.scripts.towers;

/// <summary>
/// While wards are being laid, a ring round each turret: an enemy that gets inside it before it has
/// touched the trail turns on the turret. So the trail has to come out past the rings.
/// </summary>
public partial class NoticeRings : Node2D
{
    [Export] public TowerPlacementManager Builder { get; set; }
    [Export] public RunDirector Run { get; set; }
    [Export] public Color Ink { get; set; } = new("ff5a4a");

    /// <summary>Pixels between the dots of a ring.</summary>
    [Export] public float DotSpacing { get; set; } = 20f;

    /// <summary>The furthest any kind of enemy notices a turret from.</summary>
    private float Range => new[] { Run.Config.Swarm, Run.Config.Line, Run.Config.Brute, Run.Config.Boss }.Max(t => t.AggroRadius);

    public override void _Process(double delta)
    {
        Visible = Builder.Mode == TowerPlacementManager.BuildMode.Wards;
        if (Visible) QueueRedraw();
    }

    public override void _Draw()
    {
        float range = Range;
        TurretTower[] turrets = Builder.PlacedTowersContainer.GetChildren().OfType<TurretTower>()
            .Where(t => !t.IsQueuedForDeletion()).ToArray();
        foreach (TurretTower turret in turrets)
            Ring(turret, range, turrets);
    }

    /// <summary>The range is measured from the turret's edge. Dots inside another ring are left out, so rings merge.</summary>
    private void Ring(TurretTower turret, float range, TurretTower[] all)
    {
        int dots = Mathf.CeilToInt(Mathf.Tau * (range + Half) / DotSpacing);
        for (int i = 0; i < dots; i++)
        {
            Vector2 way = Vector2.FromAngle(Mathf.Tau * i / dots);
            Vector2 corner = new(Mathf.Clamp(way.X * 4 * Half, -Half, Half), Mathf.Clamp(way.Y * 4 * Half, -Half, Half));
            Vector2 dot = (turret.GlobalPosition + corner + way * range).Round();
            if (all.Any(other => other != turret && Away(other, dot) < range - 1)) continue;
            DrawRect(new Rect2(dot - new Vector2(5, 5), new Vector2(10, 10)), Colors.Black);
            DrawRect(new Rect2(dot - new Vector2(3, 3), new Vector2(6, 6)), Ink);
        }
    }

    /// <summary>Half a turret's side.</summary>
    private const float Half = 64f;

    private static float Away(Node2D turret, Vector2 point)
    {
        Vector2 off = (point - turret.GlobalPosition).Abs() - new Vector2(Half, Half);
        return off.Max(Vector2.Zero).Length();
    }
}
