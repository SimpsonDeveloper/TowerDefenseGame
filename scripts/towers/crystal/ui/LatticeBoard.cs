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

    /// <summary>Width of a stream that carries all the energy the turret has, against a crystal's side.</summary>
    [Export] public float WidestStream { get; set; } = 0.2f;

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
    private readonly List<Rect2> _tolls = new();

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
            CellEnergy Energy() => EnergyOf(shown, lattice, slot);
            float Left() => Mathf.Clamp((float)(Energy().Out * shown.Sources.Count / _energy), 0, 1);
            if (Preview != null && slot == _hover) DrawCrystal(slot, Selected, !Energy().InDebt, Left(), 0.6f);
            else if (Lattice.At(slot.Row, slot.Col) is { } cell) DrawCrystal(slot, cell.Kind, !Energy().InDebt, Left(), 1f);
        }
        DrawStreams(shown, lattice);
        _tolls.Clear();
        foreach (Cell cell in lattice.Cells) DrawToll(cell);

        if (_hover is { } hovered)
        {
            bool destroys = Preview != null && Lattice.At(hovered.Row, hovered.Col) != null;
            bool runsDry = Preview != null && EnergyOf(shown, lattice, hovered).InDebt;
            DrawOutline(Shrunk(hovered, 0.94f), _refusal == null && !destroys && !runsDry ? SlotHover : NoFlow, 2);
        }

        _names.Clear();
        foreach (EdgeOp op in shown.Ops.OrderBy(IsNew).ThenBy(op => CentreOf(op.Upstream.Coord).X + CentreOf(op.Downstream.Coord).X))
            DrawName(op);   // the new ones make room for the rest
        if (_refusal != null && _hover is { } refused) DrawPlate(PlateFor(CentreOf(refused), _refusal), _refusal, Plate, NoFlow);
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
    /// that gets past it runs low, against an even share for every way in. One that needs more than reaches it goes dark, with a red edge.
    /// </summary>
    private void DrawCrystal(CellCoord slot, CrystalKind kind, bool fed, float left, float alpha)
    {
        Color tint = CrystalVisuals.Tint(kind).Darkened(fed ? 0.4f * (1 - left) : 0.65f);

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

    /// <summary>
    /// Energy coming up from the core and on from crystal to crystal, as wide as its share of all the
    /// turret has. In every crystal a branch turns off into the tip and ends there: what the crystal
    /// keeps. So what comes in is as wide as that and what goes on together.
    /// </summary>
    private void DrawStreams(CompileResult shown, Lattice lattice)
    {
        List<(Vector2 From, Vector2 To, double Energy)> streams = new();
        foreach (Terminal source in shown.Sources)
        {
            Vector2 to = CentreOf(source.Cell.Coord);
            float foot = Shrunk(source.Cell.Coord, 1f).Max(corner => corner.Y);
            streams.Add((new Vector2(to.X, foot + Border * 0.7f), to, source.Energy));
        }
        foreach (EdgeOp op in shown.Ops)
            streams.Add((CentreOf(op.Upstream.Coord), CentreOf(op.Downstream.Coord), op.Energy));

        // The widest on top, and every edge under every stream, so they join without seams.
        streams.Sort((a, b) => a.Energy.CompareTo(b.Energy));
        // What crystals keep goes underneath, so it comes out of the stream.
        foreach (Cell cell in lattice.Cells)
        {
            CellEnergy energy = shown.Energy[cell.Id];
            if (energy.In > 0)
                streams.Insert(0, (CentreOf(cell.Coord), TollEnd(cell.Coord), Math.Min(energy.In, energy.Cost)));
        }

        foreach ((Vector2 from, Vector2 to, double energy) in streams) DrawStream(from, to, Colors.Black, StreamWidth(energy) + 4);
        foreach ((Vector2 from, Vector2 to, double energy) in streams) DrawStream(from, to, energy > 0 ? Flow : NoFlow, StreamWidth(energy));
        foreach ((Vector2 from, Vector2 to, double energy) in streams)
        {
            if (energy <= 0) continue;
            Vector2 spark = Vector2.One * Mathf.Clamp(Mathf.Round(StreamWidth(energy) * 0.5f), 2, 7);
            for (int i = 0; i < 2; i++)
            {
                Vector2 at = from.Lerp(to, Mathf.PosMod(_time * PulseSpeed + i * 0.5f, 1f)).Round();
                DrawRect(new Rect2(at - spark / 2, spark), FlowSpark);
            }
        }
    }

    private float StreamWidth(double energy) =>
        Mathf.Max(2, (float)(energy / _energy * _camera.Scale) * WidestStream);

    /// <summary>Toward the tip, the one side of a crystal no stream ever uses.</summary>
    private Vector2 TollEnd(CellCoord slot)
    {
        Vector2 centre = CentreOf(slot);
        Vector2 tip = _camera.CornersOf(slot).Select(Px).MaxBy(corner => Mathf.Abs(corner.Y - centre.Y));
        return centre.Lerp(tip, 0.47f);
    }

    /// <summary>
    /// What the crystal keeps, in its tip, where the branch leads. Only shown for the one pointed at, but
    /// every crystal holds the place free, so names stay put as the mouse moves.
    /// </summary>
    private void DrawToll(Cell cell)
    {
        string text = $"-{CrystalStats.Default.Cost(cell.Kind):0}";
        Font font = GetThemeDefaultFont();
        int size = GetThemeDefaultFontSize();
        Vector2 extents = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        Vector2 centre = CentreOf(cell.Coord), end = TollEnd(cell.Coord);
        Vector2 middle = end + (end - centre).Normalized() * (extents.Y / 2 + 1);
        Vector2 at = (middle - extents / 2 + new Vector2(0, font.GetAscent(size))).Round();
        _tolls.Add(new Rect2(middle - extents / 2, extents));
        if (cell.Coord != _hover) return;

        // The pixel font has no outline of its own.
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                DrawString(font, at + new Vector2(x, y), text, HorizontalAlignment.Left, -1, size, Colors.Black);
        DrawString(font, at, text, HorizontalAlignment.Left, -1, size, Colors.White);
    }

    private void DrawStream(Vector2 from, Vector2 to, Color color, float width)
    {
        DrawLine(from, to, color, width);
        DrawCircle(from, width / 2, color);
        DrawCircle(to, width / 2, color);
    }

    private void DrawName(EdgeOp op)
    {
        // With a crystal pointed at, the energy in the combos it is part of.
        bool counted = op.Upstream.Coord == _hover || op.Downstream.Coord == _hover;
        string name = ComboGuide.Of(op.Op).Name + (counted ? $" {Math.Max(0, op.Energy):0}" : "");
        Vector2 middle = CentreOf(op.Upstream.Coord).Lerp(CentreOf(op.Downstream.Coord), 0.5f);
        DrawPlate(ClearOfNames(PlateFor(middle, name)), name, IsNew(op) ? PlateNew : Plate,
            op.Energy > 0 ? Colors.White : NoFlow);
    }

    private bool IsNew(EdgeOp op) => Preview != null && (op.Upstream.Coord == _hover || op.Downstream.Coord == _hover);

    /// <summary>
    /// Names side by side in a row are wider than the crystals they join. One that would cover another
    /// moves a little aside, or else up or down, to the nearest free place, keeping off what the crystals keep as well if it can.
    /// </summary>
    private Rect2 ClearOfNames(Rect2 plate)
    {
        float step = plate.Size.Y + 2;
        IEnumerable<Vector2> aside = new[] { 0, 3, -3, 6, -6, 9, -9, 12, -12, 15, -15, 18, -18 }.Select(x => new Vector2(x, 0));
        IEnumerable<Vector2> away = new[] { 0.5f, -0.5f, 0.75f, -0.75f, 1, -1, 1.5f, -1.5f }.Select(y => new Vector2(0, Mathf.Round(y * step)));
        Rect2[] places = aside.Concat(away).Select(shift => new Rect2(plate.Position + shift, plate.Size))
            .Where(place => !_names.Any(name => name.Grow(1).Intersects(place))).ToArray();
        if (places.Length > 0)
            plate = places.OrderBy(place => _tolls.Any(toll => place.Intersects(toll)) ? 1 : 0).First();   // keeps the order otherwise
        _names.Add(plate);
        return plate;
    }

    private Rect2 PlateFor(Vector2 middle, string text)
    {
        Vector2 extents = GetThemeDefaultFont().GetStringSize(text, HorizontalAlignment.Left, -1, GetThemeDefaultFontSize());
        return new Rect2((middle - extents / 2).Round(), extents).Grow(3);
    }

    private void DrawPlate(Rect2 plate, string text, Color back, Color ink)
    {
        Font font = GetThemeDefaultFont();
        int size = GetThemeDefaultFontSize();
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
