using System.Linq;
using Godot;
using towerdefensegame.scripts.run;

namespace towerdefensegame.scripts.towers;

/// <summary>
/// While wards are being laid, an outline round the turrets: an enemy that gets inside it before it has
/// touched the trail turns on a turret. So the trail has to come out past it. A fainter line shows how
/// far the turrets shoot, since a trail beyond that is out of their help. The look is all in the
/// material (<c>notice_ring.gdshader</c>).
/// </summary>
public partial class NoticeRings : Node2D
{
    [Export] public TowerPlacementManager Builder { get; set; }
    [Export] public RunDirector Run { get; set; }

    /// <summary>As many turrets as the shader has room for.</summary>
    private const int Most = 64;

    /// <summary>Half a turret's side: the range is measured from its edge.</summary>
    private const float Half = 64f;

    private Vector2[] _turrets = [];
    private float _reach;

    /// <summary>The furthest any kind of enemy notices a turret from.</summary>
    private float Range => new[] { Run.Config.Swarm, Run.Config.Line, Run.Config.Brute, Run.Config.Boss }.Max(t => t.AggroRadius);

    public override void _Process(double delta)
    {
        Visible = Builder.Mode == TowerPlacementManager.BuildMode.Wards;
        if (!Visible) return;

        TurretTower[] placed = Builder.PlacedTowersContainer.GetChildren().OfType<TurretTower>()
            .Where(t => !t.IsQueuedForDeletion()).Take(Most).ToArray();
        Vector2[] turrets = placed.Select(t => ToLocal(t.GlobalPosition)).ToArray();
        if (turrets.SequenceEqual(_turrets)) return;

        _turrets = turrets;
        float[] reaches = placed.Select(t => t.Reach).ToArray();
        _reach = reaches.DefaultIfEmpty().Max();

        ShaderMaterial material = (ShaderMaterial)Material;
        material.SetShaderParameter("turrets", turrets);
        material.SetShaderParameter("reaches", reaches);
        material.SetShaderParameter("turret_count", turrets.Length);
        material.SetShaderParameter("half_side", Half);
        material.SetShaderParameter("range", Range);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_turrets.Length == 0) return;

        Rect2 area = new(_turrets[0], Vector2.Zero);
        foreach (Vector2 turret in _turrets) area = area.Expand(turret);
        DrawRect(area.Grow(Mathf.Max(Range + Half, _reach)), Colors.White);
    }
}
