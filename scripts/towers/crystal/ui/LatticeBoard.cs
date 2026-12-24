using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.towers.crystal.core;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>
/// A turret's crystals as the player sees them. They are in for good: nothing hands one back, so a dying
/// turret cannot be emptied first. One put over another destroys it. Holding a crystal over a slot shows
/// what it would make before it is spent. The crystals stay in one piece: a new one has to touch another.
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

    /// <summary>Energy that draws the widest stream and fills a combo's bar.</summary>
    [Export] public float FullFlow { get; set; } = 120;
    [Export] public float WidestStream { get; set; } = 14;

    [ExportGroup("Colours")]
    [Export] public Color Slot { get; set; } = new("1c1b24");
    [Export] public Color SlotEdge { get; set; } = new("3a3850");
    /// <summary>Edge of a slot the next crystal may go in.</summary>
    [Export] public Color SlotOpen { get; set; } = new("7d79a8");
    [Export] public Color SlotHover { get; set; } = new("fff71d");
    /// <summary>The blue of the energy bar, so it reads as the same thing.</summary>
    [Export] public Color Flow { get; set; } = new("3c78ff");
    [Export] public Color FlowSpark { get; set; } = new("cfe2ff");
    [Export] public Color NoFlow { get; set; } = new("ff5a4c");
    [Export] public Color Plate { get; set; } = new("0e0d13");
    [Export] public Color PlateNew { get; set; } = new("0046a8");

    /// <summary>A crystal went in.</summary>
    public event Action Changed;

    /// <summary>The mouse is over a different slot, so <see cref="Preview"/> may have changed.</summary>
    public event Action HoverChanged;

    /// <summary>In practice a crystal comes out again with a right click.</summary>
    public bool CanTakeOut { get; set; }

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
    private readonly List<Rect2> _names = new();

    /// <summary>Where the combo names were last drawn.</summary>
    public IReadOnlyList<Rect2> NamePlates => _names;

    private CrystalKind _selected = CrystalKind.Ruby;
    private Purse _purse;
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

    public void Setup(Lattice lattice, double energy, Purse purse)
    {
        Lattice = lattice;
        _energy = energy;
        _purse = purse;
        _hover = null;
        Rebuild();
    }

    /// <summary>
    /// Put a crystal in a slot, paid for from the purse. One already there is destroyed. False if it may
    /// not go there or there is none.
    /// </summary>
    public bool TryPlace(CellCoord slot, CrystalKind kind)
    {
        if (!CanPut(slot, kind) || !(_purse?.TryTake(kind) ?? true)) return false;
        Lattice.Remove(slot.Row, slot.Col);
        Lattice.Place(slot.Row, slot.Col, kind);
        AfterEdit();
        return true;
    }

    /// <summary>Put in whichever of these are missing, as far as they can be paid for.</summary>
    public void Fill(IEnumerable<PlacedCrystal> crystals)
    {
        foreach (PlacedCrystal c in crystals)
            if (Lattice.CanPlace(c.Row, c.Col) && (_purse?.TryTake(c.Kind) ?? true)) Lattice.Place(c.Row, c.Col, c.Kind);
        AfterEdit();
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
        else if (click.ButtonIndex == MouseButton.Right && CanTakeOut && Lattice.At(slot.Row, slot.Col) != null)
        {
            Lattice.Remove(slot.Row, slot.Col);
            AfterEdit();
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
            if (Preview != null && slot == _hover) DrawCrystal(slot, Selected, EnergyOf(shown, lattice, slot), 0.6f);
            else if (Lattice.At(slot.Row, slot.Col) is { } cell) DrawCrystal(slot, cell.Kind, EnergyOf(shown, lattice, slot), 1f);
        }
        DrawStreams(shown);
        _names.Clear();
        foreach (EdgeOp op in shown.Ops.OrderBy(IsNew)) DrawName(op);   // the new ones make room for the rest
        if (_hover is not { } hovered) return;
        bool destroys = Preview != null && Lattice.At(hovered.Row, hovered.Col) != null;
        bool runsDry = Preview != null && EnergyOf(shown, lattice, hovered).InDebt;
        DrawOutline(Shrunk(hovered, 0.94f), _refusal == null && !destroys && !runsDry ? SlotHover : NoFlow, 2);
        if (_refusal != null) DrawPlate(PlateFor(CentreOf(hovered), _refusal), _refusal, Plate, NoFlow);
    }

    private static CellEnergy EnergyOf(CompileResult result, Lattice lattice, CellCoord slot) =>
        result.Energy[lattice.At(slot.Row, slot.Col).Id];

    private void DrawSlot(CellCoord slot)
    {
        Vector2[] corners = Shrunk(slot, 0.94f);
        DrawColoredPolygon(corners, Slot);
        DrawOutline(corners, Lattice.CanJoin(slot.Row, slot.Col) ? SlotOpen : SlotEdge, 1);
    }

    /// <summary>
    /// Three facets round a bright table, the way the crystal sprites are cut. It dims as the energy
    /// that gets past it runs low. One that needs more than reaches it goes dark, with a red edge.
    /// </summary>
    private void DrawCrystal(CellCoord slot, CrystalKind kind, CellEnergy energy, float alpha)
    {
        bool fed = !energy.InDebt;
        Color tint = CrystalVisuals.Tint(kind).Darkened(fed ? 0.4f * (1 - Fullness(energy.Out)) : 0.65f);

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
        if (!fed) DrawOutline(Shrunk(slot, 0.9f), NoFlow, 2);
    }

    private float Fullness(double energy) => Mathf.Clamp((float)energy / FullFlow, 0, 1);

    /// <summary>
    /// Energy coming up from the core and on from crystal to crystal. As wide as there is energy in it: a
    /// river at the bottom, a trickle where it runs low.
    /// </summary>
    private void DrawStreams(CompileResult shown)
    {
        List<(Vector2 From, Vector2 To, double Energy)> streams = new();
        foreach (Terminal source in shown.Sources)
        {
            Vector2 to = CentreOf(source.Cell.Coord);
            float foot = Shrunk(source.Cell.Coord, 1f).Max(corner => corner.Y);
            streams.Add((new Vector2(to.X, foot + Border * 0.7f), to, source.Energy));
        }
        foreach (EdgeOp op in shown.Ops) streams.Add((CentreOf(op.Upstream.Coord), CentreOf(op.Downstream.Coord), op.Energy));

        // The widest on top, and every edge under every stream, so they join without seams.
        streams.Sort((a, b) => a.Energy.CompareTo(b.Energy));
        foreach ((Vector2 from, Vector2 to, double energy) in streams) DrawStream(from, to, Colors.Black, StreamWidth(energy) + 4);
        foreach ((Vector2 from, Vector2 to, double energy) in streams) DrawStream(from, to, energy > 0 ? Flow : NoFlow, StreamWidth(energy));
        foreach ((Vector2 from, Vector2 to, double energy) in streams)
        {
            if (energy <= 0) continue;
            Vector2 spark = Vector2.One * Mathf.Max(2, Mathf.Round(StreamWidth(energy) * 0.5f));
            for (int i = 0; i < 2; i++)
            {
                Vector2 at = from.Lerp(to, Mathf.PosMod(_time * PulseSpeed + i * 0.5f, 1f)).Round();
                DrawRect(new Rect2(at - spark / 2, spark), FlowSpark);
            }
        }
    }

    private float StreamWidth(double energy) => energy > 0 ? Mathf.Lerp(2, WidestStream, Fullness(energy)) : 2;

    private void DrawStream(Vector2 from, Vector2 to, Color color, float width)
    {
        DrawLine(from, to, color, width);
        DrawCircle(from, width / 2, color);
        DrawCircle(to, width / 2, color);
    }

    private void DrawName(EdgeOp op)
    {
        string name = ComboGuide.Of(op.Op).Name;
        Vector2 middle = CentreOf(op.Upstream.Coord).Lerp(CentreOf(op.Downstream.Coord), 0.5f);
        Rect2 plate = DrawPlate(ClearOfNames(PlateFor(middle, name)), name, IsNew(op) ? PlateNew : Plate,
            op.Energy > 0 ? Colors.White : NoFlow);

        // How strong it is, under its name.
        Rect2 bar = new(plate.Position.X, plate.End.Y, plate.Size.X, 4);
        DrawRect(bar.Grow(1), Colors.Black);
        DrawRect(bar with { Size = new Vector2(Mathf.Ceil(bar.Size.X * Fullness(op.Energy)), bar.Size.Y) }, Flow);
    }

    private bool IsNew(EdgeOp op) => Preview != null && (op.Upstream.Coord == _hover || op.Downstream.Coord == _hover);

    /// <summary>
    /// Names side by side in a row are wider than the crystals they join. One that would cover another
    /// moves up or down to the nearest free place.
    /// </summary>
    private Rect2 ClearOfNames(Rect2 plate)
    {
        const float bar = 6;
        float step = plate.Size.Y + bar;
        Rect2 best = plate;
        foreach (float shift in new[] { 0, step / 2, -step / 2, step, -step, step * 1.5f, -step * 1.5f })
        {
            Rect2 tried = new(plate.Position + new Vector2(0, Mathf.Round(shift)), plate.Size + new Vector2(0, bar));
            if (_names.Any(name => name.Intersects(tried))) continue;
            best = new Rect2(tried.Position, plate.Size);
            break;
        }
        _names.Add(new Rect2(best.Position, best.Size + new Vector2(0, bar)));
        return best;
    }

    private Rect2 PlateFor(Vector2 middle, string text)
    {
        Vector2 extents = GetThemeDefaultFont().GetStringSize(text, HorizontalAlignment.Left, -1, GetThemeDefaultFontSize());
        return new Rect2((middle - extents / 2).Round(), extents).Grow(3);
    }

    private Rect2 DrawPlate(Rect2 plate, string text, Color back, Color ink)
    {
        Font font = GetThemeDefaultFont();
        int size = GetThemeDefaultFontSize();
        DrawRect(plate.Grow(1), Colors.Black);
        DrawRect(plate, back);
        DrawString(font, plate.Position + new Vector2(3, 3 + font.GetAscent(size)), text,
            HorizontalAlignment.Left, -1, size, ink);
        return plate;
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
