using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.ui;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.towers.crystal.ui;

/// <summary>
/// The crystal screen: pick a crystal on the left, put it in the turret in the middle, read what the
/// shot does on the right. The right side has three pages: this turret, every combo (those of the picked
/// crystal first), and builds to start from.
///
/// Layout is in <c>turret_editor.tscn</c>. The game is paused behind it, so it hangs off the scene's
/// <c>WhenPaused</c> branch; <see cref="TowerPlacementUI"/> opens it.
/// </summary>
public partial class TurretEditor : Control
{
    [ExportGroup("Crystals")]
    [Export] public Container Palette { get; set; }
    [Export] public PackedScene CrystalButtonScene { get; set; }

    [ExportGroup("Turret")]
    [Export] public Label Title { get; set; }
    [Export] public SubViewportContainer BoardFrame { get; set; }
    [Export] public LatticeBoard Board { get; set; }
    [Export] public ProgressBar EnergyBar { get; set; }
    [Export] public Label EnergyText { get; set; }
    [Export] public Button Charge { get; set; }
    [Export] public Label ChargeGain { get; set; }
    [Export] public Button Done { get; set; }
    /// <summary>What the mouse buttons do.</summary>
    [Export] public Label MouseHint { get; set; }
    /// <summary>The practice range, only there in practice.</summary>
    [Export] public PracticeRange Range { get; set; }

    [ExportGroup("Pages")]
    [Export] public Button ShotTab { get; set; }
    [Export] public Button BookTab { get; set; }
    [Export] public Button BuildsTab { get; set; }
    [Export] public Label PageHint { get; set; }
    [Export] public ScrollContainer Scroll { get; set; }
    [Export] public Container Rows { get; set; }
    [Export] public Label RestHint { get; set; }
    /// <summary>The combos the picked crystal has no part in.</summary>
    [Export] public Container Rest { get; set; }
    [Export] public PackedScene ComboRowScene { get; set; }
    [Export] public PackedScene BuildRowScene { get; set; }

    public event Action Closed;

    /// <summary>The turret's shot changed.</summary>
    public event Action Edited;

    private readonly Dictionary<CrystalKind, CrystalButton> _buttons = new();
    private readonly Dictionary<CrystalKind, Texture2D> _icons = new();
    private readonly HashSet<OpId> _elsewhere = new();
    private readonly List<(ComboRow Row, OpId Op)> _live = new();
    private ComboRow _base;
    private bool _practising;
    private double _untilResults;
    private IReadOnlyList<PlacedCrystal> _lastBuild = [];
    private TurretTower _turret;
    private Purse _purse;

    public override void _Ready()
    {
        if (GetParent() is CanvasLayer host) host.Layer = UiLayer.TurretEditor;

        ButtonGroup pages = new();
        foreach (Button tab in new[] { ShotTab, BookTab, BuildsTab })
        {
            tab.ButtonGroup = pages;
            tab.Toggled += on => { if (on) ShowPage(); };
        }
        Board.Changed += OnBoardChanged;
        Board.HoverChanged += () => { if (_turret != null && ShotTab.ButtonPressed) ShowPage(); };
        Charge.Pressed += OnCharge;
        Done.Pressed += Close;
        Range.StartOver.Pressed += () => { Range.Begin(); Open(Range.Turret, _purse, []); };
    }

    /// <summary>A turret of its own to try things on, firing at whatever the player picks.</summary>
    public void OpenPractice(Purse purse)
    {
        SetPractising(true);
        Range.Begin();
        Open(Range.Turret, purse, []);
    }

    private void SetPractising(bool on)
    {
        _practising = Board.CanTakeOut = Range.Visible = on;
        MouseHint.Text = on ? "Left click puts it in\nRight click takes it out" : "Left click puts it in";
        Done.Text = on ? "Back to the menu" : "Done";
    }

    /// <summary>In practice the turret is firing while this is open.</summary>
    public override void _Process(double delta)
    {
        if (!Visible || !_practising || (_untilResults -= delta) > 0) return;
        _untilResults = 0.25;
        ShowResults();
    }

    /// <param name="others">The player's other turrets, whose combos can set up this one's.</param>
    public void Open(TurretTower turret, Purse purse, IEnumerable<TurretTower> others)
    {
        if (_purse != purse)
        {
            if (_purse != null) _purse.Changed -= Refresh;
            _purse = purse;
            BuildPalette();
            _purse.Changed += Refresh;
        }
        _turret = turret;   // after the palette: nothing draws until there is a turret
        _elsewhere.Clear();
        foreach (TurretTower other in others)
            if (other != turret && other.Shot != null) _elsewhere.UnionWith(other.Shot.Shot.Select(op => op.Op));

        Title.Text = turret.DisplayName;
        Visible = true;
        Board.Setup(turret.Lattice, turret.CoreEnergy, purse);
        // Someone with an empty turret needs ideas; anyone else came to see what theirs does.
        (turret.Lattice.Cells.Count == 0 ? BuildsTab : ShotTab).ButtonPressed = true;
        Refresh();
        ShowPage();
    }

    public void Close()
    {
        if (_turret.Lattice.Cells.Count > 0) _lastBuild = LatticeSnapshot.Of(_turret.Lattice).Crystals.ToList();
        Visible = false;
        _turret = null;
        if (_practising)
        {
            Range.End();
            SetPractising(false);
        }
        Closed?.Invoke();
    }

    public override void _Input(InputEvent @event)
    {
        if (!Visible) return;

        if (@event.IsActionPressed("ui_cancel") || @event.IsActionPressed("swap_dimensions"))
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
        else if (@event is InputEventKey { Pressed: true } key && key.PhysicalKeycode - Key.Key1 is >= 0 and < 6 and { } index)
        {
            _buttons[(CrystalKind)(int)index].ButtonPressed = true;
            GetViewport().SetInputAsHandled();
        }
    }

    // ── Crystals ─────────────────────────────────────────────────────────────────

    private void BuildPalette()
    {
        foreach (Node old in Palette.GetChildren()) old.QueueFree();
        foreach (ResourceData data in _purse.Crystals) _icons[data.Crystal] = data.DropTexture;

        ButtonGroup group = new();
        foreach (CrystalKind kind in Enum.GetValues<CrystalKind>())
        {
            CrystalKind captured = kind;
            CrystalButton button = CrystalButtonScene.Instantiate<CrystalButton>();
            Palette.AddChild(button);
            button.ButtonGroup = group;
            button.Picture.Texture = _icons[kind];
            button.KeyLabel.Text = $"{(int)kind + 1}";
            button.NameLabel.Text = kind.ToString();
            button.Energy.Text = $"uses {CrystalStats.Default.Cost(kind):0}";
            button.Toggled += on => { if (on) Pick(captured); };
            _buttons[kind] = button;
        }
        _buttons[Board.Selected].ButtonPressed = true;
    }

    private void Pick(CrystalKind kind)
    {
        Board.Selected = kind;
        if (!BookTab.ButtonPressed) return;
        ShowPage();
        Scroll.ScrollVertical = 0;
    }

    // ── The turret ───────────────────────────────────────────────────────────────

    private void OnBoardChanged()
    {
        _turret.Recompile();
        Refresh();
        // The first crystal is in: from here on, what the shot does is the thing to read.
        if (BuildsTab.ButtonPressed && _turret.Lattice.Cells.Count > 0) ShotTab.ButtonPressed = true;
        else if (!BookTab.ButtonPressed) ShowPage();
        Edited?.Invoke();
    }

    private void OnCharge()
    {
        if (_turret.ChargePrice is not { } price || !_purse.TryPay(price)) return;
        _turret.ChargeUp();
        Board.Setup(_turret.Lattice, _turret.CoreEnergy, _purse);
        Refresh();
        ShowPage();
        Edited?.Invoke();
    }

    private void Refresh()
    {
        if (_turret == null) return;

        foreach ((CrystalKind kind, CrystalButton button) in _buttons)
        {
            button.Count.Text = _purse.Free ? "" : $"\u00d7{_purse.Count(kind)}";
            button.Count.ThemeTypeVariation = _purse.CanTake(kind) ? "Price" : "PriceShort";
        }

        CompileResult result = Board.Result;
        double left = Math.Max(0, result.CoreEnergy - result.UsedCost);
        EnergyBar.Value = left / result.CoreEnergy;
        EnergyText.Text = result.Over ? "Not enough energy for every crystal" : $"{left:0} of {result.CoreEnergy:0} energy left";
        EnergyText.ThemeTypeVariation = result.Over ? "PriceShort" : "Label";

        int? price = _turret.ChargePrice;
        Charge.Text = price is { } cost ? (_purse.Free ? "Charge up" : $"Charge up  {cost} ore") : "Fully charged";
        Charge.Disabled = price is not { } needed || !_purse.CanPay(needed);
        ChargeGain.Visible = price != null;
    }

    // ── Pages ────────────────────────────────────────────────────────────────────

    private void ShowPage()
    {
        if (_turret == null) return;
        foreach (Container list in new[] { Rows, Rest })
            foreach (Node old in list.GetChildren()) { list.RemoveChild(old); old.QueueFree(); }
        _live.Clear();
        _base = null;
        RestHint.Visible = Rest.Visible = BookTab.ButtonPressed;

        if (ShotTab.ButtonPressed) ShowShot();
        else if (BookTab.ButtonPressed) ShowBook();
        else ShowBuilds();
    }

    private void ShowShot()
    {
        CompileResult shown = Board.Preview ?? Board.Result;
        HashSet<OpId> now = Board.Result.Shot.Select(op => op.Op).ToHashSet();
        HashSet<OpId> ready = shown.Shot.Select(op => op.Op).Concat(_elsewhere).ToHashSet();

        foreach (IGrouping<OpId, ShotOp> op in shown.Shot.GroupBy(op => op.Op))
            _live.Add((AddCombo(Rows, ComboGuide.Of(op.Key), !now.Contains(op.Key), ready), op.Key));

        _base = ComboRowScene.Instantiate<ComboRow>();
        Rows.AddChild(_base);
        _base.ShowBase(_turret.BaseDamage);
        ShowResults();
    }

    /// <summary>What the turret has done so far, beside each combo that did it.</summary>
    private void ShowResults()
    {
        if (_turret == null || !ShotTab.ButtonPressed) return;
        ShotTally tally = _turret.SinceEdit;
        foreach ((ComboRow row, OpId op) in _live) row.ShowResult(tally, op);
        _base?.ShowBaseResult(tally);
        PageHint.Text = _live.Count == 0 ? "Two crystals that touch make a combo.\nThis turret has none yet, so its shots are weak."
            : tally.Shots == 0 ? "Every shot does this:"
            : _turret.TallyIsOld ? $"{tally.Damage:0} damage before this change:"
            : $"{tally.Damage:0} damage with these crystals:";
    }

    private void ShowBook()
    {
        PageHint.Text = $"What {Board.Selected} makes beside another crystal:";
        HashSet<OpId> ready = Board.Result.Shot.Select(op => op.Op).Concat(_elsewhere).ToHashSet();
        foreach (ComboInfo info in ComboGuide.All)
        {
            bool picked = info.Pair.A == Board.Selected || info.Pair.B == Board.Selected;
            AddCombo(picked ? Rows : Rest, info, ready.Contains(info.Op), ready);
        }
    }

    private ComboRow AddCombo(Container list, ComboInfo info, bool lit, ISet<OpId> ready)
    {
        ComboRow row = ComboRowScene.Instantiate<ComboRow>();
        list.AddChild(row);
        row.Show(info, _icons, lit, ready);
        return row;
    }

    private void ShowBuilds()
    {
        PageHint.Text = "Good places to start:";
        if (_lastBuild.Count > 0) AddBuild(new ReadyBuild("Your last build", "What you built last", _lastBuild));
        foreach (ReadyBuild build in ReadyBuild.All) AddBuild(build);
    }

    private void AddBuild(ReadyBuild build)
    {
        BuildRow row = BuildRowScene.Instantiate<BuildRow>();
        Rows.AddChild(row);
        row.Show(build.Name, build.GoodFor, build.Crystals.Select(c => c.Kind), _icons);
        row.Use.Disabled = !CanBuild(build);
        row.Picked += () => Build(build);
    }

    /// <summary>
    /// A build only adds: everything already in the turret has to be part of it, and the rest paid for.
    /// In practice it takes the place of whatever is there.
    /// </summary>
    private bool CanBuild(ReadyBuild build)
    {
        Lattice lattice = _turret.Lattice;
        if (_practising) return build.Crystals.All(c => lattice.Mask.Slots.Contains(new CellCoord(c.Row, c.Col)));
        List<PlacedCrystal> missing = build.Crystals.Where(c => lattice.At(c.Row, c.Col)?.Kind != c.Kind).ToList();
        return missing.Count > 0
            && missing.Count + lattice.Cells.Count == build.Crystals.Count
            && missing.All(c => lattice.CanPlace(c.Row, c.Col))
            && (_purse.Free || missing.GroupBy(c => c.Kind).All(kind => _purse.Count(kind.Key) >= kind.Count()));
    }

    private void Build(ReadyBuild build)
    {
        if (_practising)
            foreach (Cell cell in _turret.Lattice.Cells.ToList()) _turret.Lattice.Remove(cell.Row, cell.Col);
        Board.Fill(build.Crystals);
        ShotTab.ButtonPressed = true;
    }

    /// <summary>Where the middle of a slot is on screen.</summary>
    public Vector2 ScreenOf(CellCoord slot) =>
        BoardFrame.GlobalPosition + (Board.GlobalPosition + Board.CentreOf(slot)) * BoardFrame.StretchShrink;
}
