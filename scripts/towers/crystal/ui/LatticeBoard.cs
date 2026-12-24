using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>
/// A turret's crystals as the player sees them: place or swap with the left button, take out with the
/// right. Holding a crystal over a slot shows what it would make before it is spent. The crystals stay
/// in one piece: a new one has to touch another, and one that holds others on cannot come out.
///
/// Lives in a half-size viewport that is shown doubled, so everything drawn here has the same chunky
/// pixels as the rest of the game. <see cref="LatticeView"/> is the development tool's version, which
/// draws the compiler's numbers instead.
/// </summary>
public partial class LatticeBoard : Control
{
    [Export] public float Border { get; set; } = 26;
    /// <summary>A lattice of a few slots would otherwise fill the board with giant crystals.</summary>
    [Export] public float LargestSide { get; set; } = 150;

    [ExportGroup("Colours")]
    [Export] public Color Slot { get; set; } = new("1c1b24");
    [Export] public Color SlotEdge { get; set; } = new("3a3850");
    /// <summary>Edge of a slot the next crystal may go in.</summary>
    [Export] public Color SlotOpen { get; set; } = new("7d79a8");
    [Export] public Color SlotHover { get; set; } = new("fff71d");
    [Export] public Color Flow { get; set; } = new("ffffff");
    [Export] public Color NoFlow { get; set; } = new("ff5a4c");
    [Export] public Color Plate { get; set; } = new("0e0d13");
    [Export] public Color PlateNew { get; set; } = new("0046a8");

    /// <summary>A crystal went in or came out.</summary>
    public event Action Changed;

    /// <summary>The mouse is over a different slot, so <see cref="Preview"/> may have changed.</summary>
    public event Action HoverChanged;

    public Lattice Lattice { get; private set; } = new(LatticeMask.Filled(2, 5));
    public CompileResult Result { get; private set; }

    /// <summary>What the lattice would be with the held crystal in the slot under the mouse, or null.</summary>
    public CompileResult Preview { get; private set; }

    public CrystalKind Selected
    {
        get => _selected;
        set { _selected = value; UpdatePreview(); }
    }

    private const float PulseSpeed = 0.9f;

    private readonly LatticeCamera _camera = new(new LatticeGeometry(side: 1));
    private readonly List<CellCoord> _slots = new();
    private CrystalKind _selected = CrystalKind.Ruby;
    private CrystalPurse _purse;
    private string _refusal;
    private double _energy;
    private CellCoord? _hover;
    private Lattice _imagined;
    private float _time;

    public override void _Ready()
    {
        Resized += Rebuild;
        MouseExited += () => Hover(null);
    }

    public void Setup(Lattice lattice, double energy, CrystalPurse purse)
    {
        Lattice = lattice;
        _energy = energy;
        _purse = purse;
        _hover = null;
        Rebuild();
    }

    /// <summary>
    /// Put a crystal in a slot, paid for from the purse, handing back the one it replaces. False if it
    /// may not go there or there is none.
    /// </summary>
    public bool TryPlace(CellCoord slot, CrystalKind kind)
    {
        if (!CanPut(slot, kind) || !(_purse?.TryTake(kind) ?? true)) return false;
        if (Lattice.At(slot.Row, slot.Col) is { } old) HandBack(old);
        Lattice.Place(slot.Row, slot.Col, kind);
        AfterEdit();
        return true;
    }

    /// <summary>Take a crystal out and hand it back. False if others hang on it.</summary>
    public bool TryTakeOut(CellCoord slot)
    {
        if (!Lattice.CanTakeOut(slot.Row, slot.Col)) return false;
        HandBack(Lattice.At(slot.Row, slot.Col));
        AfterEdit();
        return true;
    }

    /// <summary>Hand back everything in the turret and put these in instead, as far as they can be paid for.</summary>
    public void Refill(IEnumerable<PlacedCrystal> crystals)
    {
        foreach (Cell cell in Lattice.Cells.ToList()) HandBack(cell);
        foreach (PlacedCrystal c in crystals)
            if (Lattice.CanPlace(c.Row, c.Col) && (_purse?.TryTake(c.Kind) ?? true)) Lattice.Place(c.Row, c.Col, c.Kind);
        AfterEdit();
    }

    private void HandBack(Cell cell)
    {
        Lattice.Remove(cell.Row, cell.Col);
        _purse?.Give(cell.Kind);
    }

    private bool CanPut(CellCoord slot, CrystalKind kind) =>
        Lattice.At(slot.Row, slot.Col) is { } old ? old.Kind != kind : Lattice.CanJoin(slot.Row, slot.Col);

    private void AfterEdit()
    {
        Rebuild();
        Changed?.Invoke();
    }

    private void Rebuild()
    {
        _slots.Clear();
        _slots.AddRange(Lattice.Mask.Slots.OrderBy(slot => slot.Height).ThenBy(slot => slot.Col));

        double border = Border;
        _camera.Frame(_slots, Size.X, Size.Y, border);
        if (_camera.Scale > LargestSide)
        {
            // Frame takes a border, not a scale: widen it until a side is the size wanted.
            double width = (Size.X - 2 * border) / _camera.Scale, height = (Size.Y - 2 * border) / _camera.Scale;
            border = Math.Max((Size.X - width * LargestSide) / 2, (Size.Y - height * LargestSide) / 2);
            border = Math.Min(border, Math.Min(Size.X, Size.Y) / 2 - 1);
            _camera.Frame(_slots, Size.X, Size.Y, border);
        }

        Result = Compiler.Compile(Lattice, _energy);
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        Preview = null;
        if (_hover is { } slot && CanPut(slot, Selected) && (_purse?.CanTake(Selected) ?? true))
        {
            _imagined = LatticeSnapshot.Of(Lattice).Restore();
            _imagined.Remove(slot.Row, slot.Col);
            _imagined.Place(slot.Row, slot.Col, Selected);
            Preview = Compiler.Compile(_imagined, _energy);
        }
        HoverChanged?.Invoke();
    }

    // ── Mouse ────────────────────────────────────────────────────────────────────

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouse mouse) Hover(SlotAt(mouse.Position));
        if (@event is not InputEventMouseButton { Pressed: true } click || _hover is not { } slot) return;

        if (click.ButtonIndex == MouseButton.Left) TryPlace(slot, Selected);
        else if (click.ButtonIndex == MouseButton.Right)
        {
            if (Lattice.At(slot.Row, slot.Col) != null && !TryTakeOut(slot)) _refusal = "Others hang on this one";
        }
        else return;
        AcceptEvent();
    }

    private CellCoord? SlotAt(Vector2 at)
    {
        CellCoord slot = _camera.Locate(new ViewPoint(at.X, at.Y));
        return _slots.Contains(slot) ? slot : null;
    }

    private void Hover(CellCoord? slot)
    {
        if (slot == _hover) return;
        _hover = slot;
        _refusal = slot is { } at && Lattice.CanPlace(at.Row, at.Col) && !Lattice.CanJoin(at.Row, at.Col)
            ? "Must touch another crystal" : null;
        UpdatePreview();
    }

    /// <summary>Where the middle of a slot is in this control.</summary>
    public Vector2 CentreOf(CellCoord slot) => Px(_camera.CenterOf(slot));

    // ── Drawing ──────────────────────────────────────────────────────────────────

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _time += (float)delta;
        QueueRedraw();   // the energy moves
    }

    public override void _Draw()
    {
        CompileResult shown = Preview ?? Result;
        Lattice lattice = Preview != null ? _imagined : Lattice;
        if (shown == null) return;

        foreach (CellCoord slot in _slots) DrawSlot(slot);
        foreach (CellCoord slot in _slots)
        {
            if (Preview != null && slot == _hover) DrawCrystal(slot, Selected, IsFed(shown, lattice, slot), 0.6f);
            else if (Lattice.At(slot.Row, slot.Col) is { } cell) DrawCrystal(slot, cell.Kind, IsFed(shown, lattice, slot), 1f);
        }
        foreach (EdgeOp op in shown.Ops) DrawFlow(op);
        foreach (EdgeOp op in shown.Ops) DrawName(op);
        if (_hover is not { } hovered) return;
        DrawOutline(Shrunk(hovered, 0.94f), _refusal == null ? SlotHover : NoFlow, 2);
        if (_refusal != null) DrawPlate(CentreOf(hovered), _refusal, Plate, NoFlow);
    }

    /// <summary>A crystal above too many others gets nothing, and goes dark.</summary>
    private static bool IsFed(CompileResult result, Lattice lattice, CellCoord slot) =>
        result.Energy[lattice.At(slot.Row, slot.Col).Id].In > 0;

    private void DrawSlot(CellCoord slot)
    {
        Vector2[] corners = Shrunk(slot, 0.94f);
        DrawColoredPolygon(corners, Slot);
        DrawOutline(corners, Lattice.CanJoin(slot.Row, slot.Col) ? SlotOpen : SlotEdge, 1);
    }

    /// <summary>Three facets round a bright table, the way the crystal sprites are cut.</summary>
    private void DrawCrystal(CellCoord slot, CrystalKind kind, bool fed, float alpha)
    {
        Color tint = CrystalVisuals.Tint(kind);
        if (!fed) tint = tint.Darkened(0.6f);

        Vector2[] outer = Shrunk(slot, 0.86f), table = Shrunk(slot, 0.4f);
        DrawColoredPolygon(Shrunk(slot, 0.95f), new Color(Colors.Black, alpha));

        for (int i = 0; i < 3; i++)
        {
            int next = (i + 1) % 3;
            Vector2 middle = (outer[i] + outer[next]) / 2 - CentreOf(slot);
            // Lit from the top left.
            float light = middle.Normalized().Dot(new Vector2(-0.6f, -0.8f));
            Color facet = light > 0 ? tint.Lightened(light * 0.35f) : tint.Darkened(-light * 0.4f);
            DrawColoredPolygon(new[] { outer[i], outer[next], table[next], table[i] }, new Color(facet, alpha));
            DrawLine(outer[i], table[i], new Color(tint.Lightened(0.6f), alpha * 0.8f), 1);
        }
        DrawColoredPolygon(table, new Color(tint.Lightened(fed ? 0.3f : 0f), alpha));
        DrawOutline(table, new Color(tint.Lightened(0.7f), alpha), 1);
    }

    /// <summary>Energy running up from one crystal into the next.</summary>
    private void DrawFlow(EdgeOp op)
    {
        Vector2 from = CentreOf(op.Upstream.Coord), to = CentreOf(op.Downstream.Coord);
        DrawLine(from, to, Colors.Black, 5);
        DrawLine(from, to, op.Energy > 0 ? Flow : NoFlow, 2);
        if (op.Energy <= 0) return;

        for (int i = 0; i < 2; i++)
        {
            Vector2 at = from.Lerp(to, Mathf.PosMod(_time * PulseSpeed + i * 0.5f, 1f)).Round();
            DrawRect(new Rect2(at - Vector2.One * 4, Vector2.One * 8), Colors.Black);
            DrawRect(new Rect2(at - Vector2.One * 3, Vector2.One * 6), Flow);
        }
    }

    private void DrawName(EdgeOp op)
    {
        bool isNew = Preview != null && (op.Upstream.Coord == _hover || op.Downstream.Coord == _hover);
        DrawPlate(CentreOf(op.Upstream.Coord).Lerp(CentreOf(op.Downstream.Coord), 0.5f), ComboGuide.Of(op.Op).Name,
            isNew ? PlateNew : Plate, op.Energy > 0 ? Colors.White : NoFlow);
    }

    private void DrawPlate(Vector2 middle, string text, Color back, Color ink)
    {
        Font font = GetThemeDefaultFont();
        int size = GetThemeDefaultFontSize();
        Vector2 extents = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        Rect2 plate = new Rect2((middle - extents / 2).Round(), extents).Grow(3);
        DrawRect(plate.Grow(1), Colors.Black);
        DrawRect(plate, back);
        DrawString(font, plate.Position + new Vector2(3, 3 + font.GetAscent(size)), text,
            HorizontalAlignment.Left, -1, size, ink);
    }

    private void DrawOutline(Vector2[] corners, Color color, float width) =>
        DrawPolyline(corners.Append(corners[0]).ToArray(), color, width);

    private Vector2[] Shrunk(CellCoord slot, float scale)
    {
        Vector2 centre = CentreOf(slot);
        return _camera.CornersOf(slot).Select(corner => centre + (Px(corner) - centre) * scale).ToArray();
    }

    private static Vector2 Px(ViewPoint point) => new((float)point.X, (float)point.Y);
}
