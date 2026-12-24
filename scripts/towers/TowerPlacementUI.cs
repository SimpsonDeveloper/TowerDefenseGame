using System.Collections.Generic;
using Godot;
using Godot.Collections;
using towerdefensegame.scripts.towers.crystal.ui;

namespace towerdefensegame.scripts.towers;

/// <summary>
/// Picks what the mouse does in the pocket dimension, by number key or from the HUD's build bar, and
/// opens a turret's crystals when one is clicked. The modes themselves live on
/// <see cref="TowerPlacementManager"/>.
///
/// Pressing 2 again while placing steps to the next tower in <see cref="AvailableTowers"/>.
///
/// Visibility is tied to the pocket dimension being the main viewport via the
/// WorldManager.DimensionSwapped signal, and keys are ignored while hidden.
/// </summary>
public partial class TowerPlacementUI : CanvasLayer
{
    [Export] public TowerPlacementManager PlacementManager { get; set; }
    [Export] public Array<TowerDef> AvailableTowers { get; set; } = new();

    /// <summary>
    /// The lattice editor, over in the scene's <c>WhenPaused</c> branch. See
    /// <see cref="OnTowerEditRequested"/> for why it has to live out there rather than under here.
    /// </summary>
    [Export] public CrystalLatticeEditor LatticeEditor { get; set; }

    private TurretTower _editing;

    /// <summary>Which of <see cref="AvailableTowers"/> key 2 places.</summary>
    private int _towerIndex;

    public override void _Ready()
    {
        Visible = false; // pocket starts as mini viewport; DimensionSwapped wired in scene

        if (LatticeEditor != null)
        {
            LatticeEditor.LatticeEdited += () => _editing?.Recompile();
            LatticeEditor.CloseRequested += CloseLatticeEditor;
            LatticeEditor.ChargeRequested += OnChargeRequested;
        }

        if (PlacementManager != null)
        {
            PlacementManager.TowerEditRequested += OnTowerEditRequested;
        }
    }

    public override void _ExitTree()
    {
        if (PlacementManager != null)
        {
            PlacementManager.TowerEditRequested -= OnTowerEditRequested;
        }
    }

    // ── Keys ─────────────────────────────────────────────────────────────────────

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || PlacementManager == null) return;

        if (@event.IsActionPressed("mode_pan") || @event.IsActionPressed("ui_cancel"))
            Select(TowerPlacementManager.BuildMode.Pan);
        else if (@event.IsActionPressed("mode_turrets"))
            Select(TowerPlacementManager.BuildMode.Turrets);
        else if (@event.IsActionPressed("mode_edit"))
            Select(TowerPlacementManager.BuildMode.Edit);
        else if (@event.IsActionPressed("mode_wards"))
            Select(TowerPlacementManager.BuildMode.Wards);
        else
            return;

        GetViewport().SetInputAsHandled();
    }

    public void Select(TowerPlacementManager.BuildMode mode)
    {
        switch (mode)
        {
            case TowerPlacementManager.BuildMode.Turrets: SelectTurrets(); break;
            case TowerPlacementManager.BuildMode.Edit: PlacementManager.BeginEditing(); break;
            case TowerPlacementManager.BuildMode.Wards: PlacementManager.BeginWarding(); break;
            default: PlacementManager.Cancel(); break;
        }
    }

    /// <summary>What the turret key 2 would place costs right now.</summary>
    public int NextTurretPrice => Towers() is { Count: > 0 } towers
        ? PlacementManager.PriceOf(towers[Mathf.Clamp(_towerIndex, 0, towers.Count - 1)]) : 0;

    /// <summary>Turret mode; again while in it, the next tower.</summary>
    private void SelectTurrets()
    {
        List<TowerDef> towers = Towers();
        if (towers.Count == 0) return;

        if (PlacementManager.Mode == TowerPlacementManager.BuildMode.Turrets)
            _towerIndex = (_towerIndex + 1) % towers.Count;

        _towerIndex = Mathf.Clamp(_towerIndex, 0, towers.Count - 1);
        PlacementManager.BeginPlacement(towers[_towerIndex]);
    }

    private List<TowerDef> Towers()
    {
        List<TowerDef> towers = new();
        foreach (TowerDef def in AvailableTowers)
            if (def != null) towers.Add(def);
        return towers;
    }

    // ── Crystal lattice editing ──────────────────────────────────────────────────

    /// <summary>
    /// Open the clicked tower's lattice full-screen, with the battle paused. Editing a lattice
    /// means reading a compile trace — doing that while a wave advances would make the tool a
    /// liability, and the tower would go on firing a stale shot besides.
    ///
    /// The editor itself is <b>not</b> a child of this node, and cannot be. This UI lives inside
    /// the pocket dimension's <c>SubViewport</c>, which receives input only because the
    /// <c>SubViewportContainer</c> above it forwards it — and a paused container forwards nothing.
    /// A modal hosted in here would go deaf the instant it paused the game, whatever
    /// <c>ProcessMode</c> it set on itself: <c>Always</c> governs whether an event is handled, not
    /// whether one arrives. So it hangs off the scene's <c>WhenPaused</c> branch instead, and this
    /// class only drives it.
    /// </summary>
    private void OnTowerEditRequested(Node2D tower)
    {
        if (LatticeEditor == null)
        {
            GD.PushWarning("[lattice] TowerPlacementUI has no LatticeEditor assigned");
            return;
        }

        if (tower is not TurretTower turret) return;
        if (turret.Lattice == null)
        {
            GD.Print("[lattice] that tower has no crystal lattice");
            return;
        }

        _editing = turret;

        LatticeEditor.Visible = true;
        ShowEditing();
        GetTree().Paused = true;
    }

    private void ShowEditing()
    {
        LatticeEditor.Edit(_editing.Lattice, _editing.DisplayName, _editing.CoreEnergy, PlacementManager.Purse);
        LatticeEditor.OfferCharge(_editing.ChargePrice);
    }

    private void OnChargeRequested()
    {
        if (_editing?.ChargePrice is not { } price || !PlacementManager.Purse.TryTakeAny(price)) return;
        _editing.ChargeUp();
        ShowEditing();
    }

    private void CloseLatticeEditor()
    {
        GetTree().Paused = false;
        if (LatticeEditor != null) LatticeEditor.Visible = false;

        // the lattice was edited in place, so the tower already holds the new shot
        _editing?.Recompile();
        _editing = null;
        // stays in edit mode: the next turret is one click away
    }

    // ── Signal handler ───────────────────────────────────────────────────────────

    private void OnDimensionSwapped(bool pocketIsMain)
    {
        Visible = pocketIsMain;
        // the editor is not below this node, so it does not hide with it — close it explicitly
        if (!pocketIsMain && LatticeEditor is { Visible: true }) CloseLatticeEditor();
    }
}
