using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.towers.crystal;
using towerdefensegame.scripts.ui;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>
/// The dev-facing shell around <see cref="LatticeView"/> — the in-engine successor to the
/// archived browser playground (`lattice-ui.md`). A crystal palette on the left, the lattice in
/// the middle, and the live compile readout on the right.
///
/// Both surfaces the doc describes live here behind one toggle: **build** places crystals on a
/// fixed mask, **paint mask** sculpts the contour itself (§4). The in-game builder is the same
/// <see cref="LatticeView"/> with painting off.
///
/// Two entry points, one editor. Standing alone (`scenes/crystal_lattice_editor.tscn`) it makes
/// its own scratch lattice; <see cref="Edit"/> points it at one that already exists — a tower's,
/// opened from the world.
/// </summary>
public partial class CrystalLatticeEditor : Control
{
    [Export] public int MaskRows { get; set; } = 4;
    [Export] public int MaskCols { get; set; } = 7;
    /// <summary>
    /// Enough to actually light a full default mask. Shipping costs are steep (a Ruby is 28), so
    /// a 4×7 board runs ~300 — at 100 the whole lattice is in debt and every op reads ×0, which
    /// is correct but useless to look at.
    /// </summary>
    [Export] public double CoreEnergy { get; set; } = 600;

    /// <summary>Where authored templates live. Design-time assets, so <c>res://</c>.</summary>
    private const string TemplateDir = "res://resources/crystal_templates";

    private LatticeView _view;
    private Label _readout;
    private LineEdit _templateName;
    private Label _status;
    private Label _hint;
    private FileDialog _dialog;
    private Button _close;
    private Button _charge;
    private int? _chargePrice;
    private SpinBox _coreSpin;
    private bool _editingExisting;
    private CrystalPurse _purse;
    private Control _authoring;
    private CheckBox _paint;
    private readonly Dictionary<CrystalKind, Button> _swatches = new();

    /// <summary>The lattice changed. A host editing a tower's lattice recompiles on this.</summary>
    public event Action LatticeEdited;

    /// <summary>The user asked to leave. Only reachable when hosted — see <see cref="Edit"/>.</summary>
    public event Action CloseRequested;

    /// <summary>The player asked to charge the turret whose lattice is open.</summary>
    public event Action ChargeRequested;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);

        // Hosted over the world, this Control is wrapped in a CanvasLayer whose number decides
        // both what it covers and what gets the mouse first. It is claimed here rather than in the
        // scene so every layer in the game reads from UiLayer and only from there. Standing alone
        // in the dev scene there is no wrapper, hence the type test.
        if (GetParent() is CanvasLayer host) host.Layer = UiLayer.LatticeEditor;

        BuildUI();
        ShowHint();
        NewLattice();
    }

    public override void _Input(InputEvent @event)
    {
        // Only when hosted: the standalone dev scene has nothing to escape to.
        if (!_editingExisting || !Visible) return;
        if (!@event.IsActionPressed("ui_cancel")) return;

        GetViewport().SetInputAsHandled();
        CloseRequested?.Invoke();
    }

    /// <summary>
    /// Point the editor at a lattice that already exists — a placed tower's — instead of the
    /// scratch one it builds for itself. Call after adding to the tree.
    /// </summary>
    public void Edit(Lattice lattice, string title, double coreEnergy, CrystalPurse purse = null)
    {
        _editingExisting = true;
        SetPurse(purse);
        CoreEnergy = coreEnergy;

        _coreSpin.Value = coreEnergy;      // fires ValueChanged → view.CoreEnergy + Rebuild
        _templateName.Text = title;
        _view.Setup(lattice);
        _close.Visible = true;
        Refresh();
    }

    /// <summary>
    /// In a run the player spends what they harvested, so the authoring tools go away: a turret's
    /// energy and contour are the game's to decide, and templates would be free crystals.
    /// </summary>
    /// <summary>Offer to charge the open turret at this price, or say it is full.</summary>
    public void OfferCharge(int? price)
    {
        _chargePrice = price;
        _charge.Visible = true;
        _charge.Text = price is { } cost ? $"Charge up  (any {cost})" : "Fully charged";
        _charge.Disabled = price is not { } needed || !(_purse?.CanTakeAny(needed) ?? true);
    }

    private void SetPurse(CrystalPurse purse)
    {
        if (_purse != null) _purse.Changed -= RefreshCounts;
        _purse = purse;
        if (_purse != null) _purse.Changed += RefreshCounts;

        _view.Purse = purse;
        _authoring.Visible = purse == null || purse.Free;
        _paint.Visible = _authoring.Visible;
        _paint.ButtonPressed = false;
        RefreshCounts();
    }

    private void RefreshCounts()
    {
        bool counted = _purse is { Free: false };
        foreach ((CrystalKind kind, Button swatch) in _swatches)
        {
            swatch.Text = counted
                ? $"{kind}  ×{_purse.Count(kind)}"
                : $"{kind}  ({CrystalStats.Default.Cost(kind):0})";
            swatch.TooltipText = $"Draws {CrystalStats.Default.Cost(kind):0} energy";
        }
        if (_charge.Visible) OfferCharge(_chargePrice);
    }

    // ── UI construction ──────────────────────────────────────────────────────────

    private void BuildUI()
    {
        // One assignment styles the whole editor: a Theme cascades to every descendant, so the
        // controls built below ask for nothing and inherit everything.
        Theme = UiTheme.Load(UiTheme.CrystalEditor);

        ColorRect background = new ColorRect { Color = new Color("11141c") };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);

        HBoxContainer columns = new HBoxContainer();
        columns.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(columns);

        columns.AddChild(BuildPalette());

        _view = new LatticeView
        {
            CoreEnergy = CoreEnergy,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _view.LatticeChanged += () => { Refresh(); LatticeEdited?.Invoke(); };
        columns.AddChild(_view);

        columns.AddChild(BuildReadout());

        _dialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Resources,   // templates ship with the build
            Filters = new[] { "*.tres ; Crystal template" },
            UseNativeDialog = false,
        };
        _dialog.FileSelected += OnFileChosen;
        AddChild(_dialog);
    }

    private Control BuildPalette()
    {
        MarginContainer outer = new MarginContainer { CustomMinimumSize = new Vector2(172, 0) };

        VBoxContainer panel = new VBoxContainer();
        outer.AddChild(panel);

        panel.AddChild(new Label { Text = "Crystal" });

        // A ButtonGroup keeps exactly one swatch pressed and un-presses the rest, so "which
        // crystal is armed" is Godot's state to hold rather than this class's. That is the whole
        // reason these are toggles: `pressed` is then the selected look, and every pixel of it
        // comes from the theme.
        ButtonGroup group = new ButtonGroup();

        foreach (CrystalKind kind in Enum.GetValues<CrystalKind>())
        {
            CrystalKind captured = kind;
            Button button = new Button
            {
                Text = $"{kind}  ({CrystalStats.Default.Cost(kind):0})",
                Alignment = HorizontalAlignment.Left,
                ToggleMode = true,
                ButtonGroup = group,
                ButtonPressed = kind == CrystalKind.Ruby,
                ThemeTypeVariation = UiTheme.Swatch(kind),
            };
            button.Toggled += on => { if (on) _view.SelectedKind = captured; };
            _swatches[kind] = button;
            panel.AddChild(button);
        }

        foreach (CrystalKind kind in UiTheme.MissingSwatches(Theme))
            GD.PushWarning($"[ui] theme has no {UiTheme.Swatch(kind)} — that swatch will look plain");

        panel.AddChild(new HSeparator());

        _hint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        panel.AddChild(_hint);
        panel.AddChild(new HSeparator());

        // the two modes bind the SAME two buttons to different verbs, so the hint has to follow
        CheckBox paint = new CheckBox { Text = "Paint mask" };
        paint.Toggled += on =>
        {
            _view.PaintMask = on;
            _view.Rebuild();
            ShowHint();
            Refresh();
        };
        panel.AddChild(paint);
        _paint = paint;

        CheckBox ops = new CheckBox { Text = "Show ops", ButtonPressed = true };
        ops.Toggled += on => { _view.ShowOps = on; _view.QueueRedraw(); };
        panel.AddChild(ops);

        CheckBox energy = new CheckBox { Text = "Show energy" };
        energy.Toggled += on => { _view.ShowEnergy = on; _view.QueueRedraw(); };
        panel.AddChild(energy);

        VBoxContainer authoring = new VBoxContainer();
        _authoring = authoring;

        authoring.AddChild(new HSeparator());
        authoring.AddChild(new Label { Text = "Core energy" });

        _coreSpin = new SpinBox { MinValue = 0, MaxValue = 5000, Step = 25, Value = CoreEnergy };
        _coreSpin.ValueChanged += value => { _view.CoreEnergy = value; _view.Rebuild(); Refresh(); };
        authoring.AddChild(_coreSpin);

        Button reset = new Button { Text = "Clear" };
        reset.Pressed += NewLattice;
        panel.AddChild(reset);

        _charge = new Button { Visible = false, TooltipText = "More energy, more health, one more row" };
        _charge.Pressed += () => ChargeRequested?.Invoke();
        panel.AddChild(_charge);

        // Only meaningful when hosted over the world; the standalone dev scene has nowhere to go.
        _close = new Button { Text = "Done", Visible = false };
        _close.Pressed += () => CloseRequested?.Invoke();
        panel.AddChild(_close);

        panel.AddChild(authoring);
        authoring.AddChild(new HSeparator());
        authoring.AddChild(new Label { Text = "Template" });

        _templateName = new LineEdit { Text = "Untitled", PlaceholderText = "name" };
        authoring.AddChild(_templateName);

        Button save = new Button { Text = "Save…" };
        save.Pressed += () => ShowFileDialog(FileDialog.FileModeEnum.SaveFile);
        authoring.AddChild(save);

        Button load = new Button { Text = "Load…" };
        load.Pressed += () => ShowFileDialog(FileDialog.FileModeEnum.OpenFile);
        authoring.AddChild(load);

        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        authoring.AddChild(_status);

        return outer;
    }

    // ── templates ────────────────────────────────────────────────────────────────

    private void ShowFileDialog(FileDialog.FileModeEnum mode)
    {
        DirAccess.MakeDirRecursiveAbsolute(TemplateDir);

        _dialog.FileMode = mode;
        _dialog.Title = mode == FileDialog.FileModeEnum.SaveFile ? "Save template" : "Load template";
        _dialog.CurrentDir = TemplateDir;
        _dialog.CurrentFile = $"{_templateName.Text.ToLowerInvariant().Replace(' ', '_')}.tres";
        _dialog.PopupCentered(new Vector2I(760, 520));
    }

    private void OnFileChosen(string path)
    {
        if (_dialog.FileMode == FileDialog.FileModeEnum.SaveFile) Save(path);
        else Load(path);
    }

    private void Save(string path)
    {
        CrystalTemplate template = CrystalTemplate.From(_view.Lattice, _templateName.Text);
        Error error = ResourceSaver.Save(template, path);

        Report(error == Error.Ok
            ? $"saved {template.Mask.Count} slots / {template.Crystals.Count} crystals"
            : $"save failed: {error}");
    }

    private void Load(string path)
    {
        CrystalTemplate template = ResourceLoader.Load<CrystalTemplate>(path, cacheMode: ResourceLoader.CacheMode.Ignore);
        if (template == null) { Report("not a crystal template"); return; }

        // a hand-edited file can describe something unbuildable — say so instead of half-loading
        LatticeSnapshot snapshot = template.ToSnapshot();
        IReadOnlyList<string> problems = snapshot.Problems();
        if (problems.Count > 0) { Report(string.Join("\n", problems)); return; }

        Lattice lattice = snapshot.Restore();
        _templateName.Text = template.DisplayName;
        _view.Setup(lattice);
        Refresh();
        Report($"loaded \"{template.DisplayName}\"");
    }

    private void Report(string message)
    {
        _status.Text = message;
        GD.Print($"[lattice] {message}");
    }

    private Control BuildReadout()
    {
        PanelContainer panel = new PanelContainer { CustomMinimumSize = new Vector2(230, 0) };
        MarginContainer margin = new MarginContainer();
        panel.AddChild(margin);

        _readout = new Label { VerticalAlignment = VerticalAlignment.Top };
        margin.AddChild(_readout);
        return panel;
    }

    private void ShowHint() => _hint.Text = _view.PaintMask
        ? "left click: add cell\nright click: remove cell"
        : "left click: place\nright click: remove";


    // ── state ────────────────────────────────────────────────────────────────────

    private void NewLattice()
    {
        // Editing a tower's lattice, "Clear" must empty the SAME Lattice object — the tower holds
        // a reference to it, so swapping in a fresh one would quietly disconnect the two.
        if (_editingExisting && _view?.Lattice != null)
        {
            foreach (Cell cell in _view.Lattice.Cells.ToList())
            {
                _view.Lattice.Remove(cell.Row, cell.Col);
                _purse?.Give(cell.Kind);
            }

            _view.Rebuild();
            Refresh();
            LatticeEdited?.Invoke();
            return;
        }

        LatticeMask mask = LatticeMask.Filled(MaskRows, MaskCols);
        _view.Setup(new Lattice(mask));
        Refresh();
    }

    /// <summary>
    /// Mirrors the playground's trace panel, on the result the runtime would actually fire —
    /// the preview is the compiler, not a model of it.
    /// </summary>
    private void Refresh()
    {
        CompileResult result = _view.Result;
        if (result == null) return;

        string shot = result.Shot.Count == 0
            ? "  (no combos yet)"
            : string.Join("\n", result.Shot.Select((ShotOp op, int i) => $"  {i + 1}. {op}"));

        _readout.Text = string.Join("\n", new[]
        {
            $"core       {result.CoreEnergy:0.#}",
            $"crystals   {_view.Lattice.Cells.Count}",
            $"cost       {result.UsedCost:0.#}" + (result.Over ? "   OVER BUDGET" : ""),
            $"weapon     {result.WeaponEnergy:0.#}",
            "",
            $"sources  {string.Join(", ", result.Sources.Select(t => t.Label))}",
            $"sinks    {string.Join(", ", result.Sinks.Select(t => t.Label))}",
            "",
            "shot (fires in order):",
            shot,
        });
    }
}
