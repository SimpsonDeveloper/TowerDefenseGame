using System.Linq;
using Godot;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>A turret's crystals at a glance: shape and colours, no words.</summary>
public partial class LatticeThumb : Control
{
    [Export] public Color Empty { get; set; } = new("3a3850");

    private readonly LatticeCamera _camera = new(new LatticeGeometry(side: 1));
    private Lattice _lattice;

    public void Show(Lattice lattice)
    {
        _lattice = lattice;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_lattice?.Mask == null) return;
        _camera.Frame(_lattice.Mask.Slots, Size.X, Size.Y, 2);
        foreach (CellCoord slot in _lattice.Mask.Slots)
        {
            Vector2[] corners = _camera.CornersOf(slot).Select(c => new Vector2((float)c.X, (float)c.Y)).ToArray();
            Vector2 centre = (corners[0] + corners[1] + corners[2]) / 3;
            corners = corners.Select(c => centre + (c - centre) * 0.86f).ToArray();
            if (_lattice.At(slot.Row, slot.Col) is { } cell) DrawColoredPolygon(corners, CrystalVisuals.Tint(cell.Kind));
            else DrawPolyline(corners.Append(corners[0]).ToArray(), Empty, 1);
        }
    }
}
