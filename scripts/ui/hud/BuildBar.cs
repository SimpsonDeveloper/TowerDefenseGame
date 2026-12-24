using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.world;
using static towerdefensegame.scripts.towers.TowerPlacementManager;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>
/// The tools of the pocket dimension, by click or by key, with their prices, and the way to see how the
/// turrets are doing. While something is
/// being placed, a tag beside the mouse says what it costs, or why it cannot go there.
/// </summary>
public partial class BuildBar : Control
{
    [Export] public TowerPlacementManager Builder { get; set; }
    [Export] public TowerPlacementUI Tools { get; set; }
    [Export] public Purse Purse { get; set; }
    [Export] public WorldManager Worlds { get; set; }

    [ExportGroup("Parts")]
    [Export] public ToolButton Pan { get; set; }
    [Export] public ToolButton Turrets { get; set; }
    [Export] public ToolButton Edit { get; set; }
    [Export] public ToolButton Wards { get; set; }
    [Export] public ToolButton Overview { get; set; }
    [Export] public Control Tag { get; set; }
    [Export] public Control TagPrice { get; set; }
    [Export] public Label TagCost { get; set; }
    [Export] public Label TagHave { get; set; }
    [Export] public Label TagProblem { get; set; }

    /// <summary>Where the tag sits from the mouse.</summary>
    [Export] public Vector2 TagOffset { get; set; } = new(28, 20);

    public override void _Ready()
    {
        Pan.Pressed += () => Pick(BuildMode.Pan);
        Turrets.Pressed += () => Pick(BuildMode.Turrets);
        Edit.Pressed += () => Pick(BuildMode.Edit);
        Wards.Pressed += () => Pick(BuildMode.Wards);
        Overview.Pressed += Tools.OpenOverview;
    }

    private void Pick(BuildMode mode)
    {
        Tools.Select(mode);
        ShowMode();   // a click has already flipped the button, whether or not the mode took
    }

    public override void _Process(double delta)
    {
        Visible = Worlds.PocketIsMain;
        if (!Visible) return;

        ShowMode();
        int turret = Tools.NextTurretPrice;
        bool warding = Builder.Mode == BuildMode.Wards;
        int ward = warding ? Builder.WardPrice : 1;
        Turrets.ShowPrice(Purse.Free ? null : turret, Purse.CanPay(turret));
        Wards.ShowPrice(Purse.Free ? null : ward, Purse.CanPay(ward), orMore: !warding);
        ShowTag(Builder.Mode == BuildMode.Turrets ? turret : ward);
    }

    private void ShowMode()
    {
        Pan.SetPressedNoSignal(Builder.Mode == BuildMode.Pan);
        Turrets.SetPressedNoSignal(Builder.Mode == BuildMode.Turrets);
        Edit.SetPressedNoSignal(Builder.Mode == BuildMode.Edit);
        Wards.SetPressedNoSignal(Builder.Mode == BuildMode.Wards);
    }

    private void ShowTag(int price)
    {
        bool placing = Builder.Mode is BuildMode.Turrets or BuildMode.Wards;
        bool overUi = GetViewport().GuiGetHoveredControl() is { } under && IsAncestorOf(under);
        bool onTurret = Builder.Mode == BuildMode.Turrets && Builder.Problem == PlacementProblem.OnTurret;
        TagPrice.Visible = !Purse.Free && !onTurret;
        TagProblem.ThemeTypeVariation = onTurret ? "Label" : "PriceShort";
        TagProblem.Text = Builder.Problem switch
        {
            PlacementProblem.TooExpensive => "Not enough ore",
            PlacementProblem.Blocked => "Blocked",
            PlacementProblem.OnTurret => "Click to open its crystals",
            _ => "",
        };
        TagProblem.Visible = TagProblem.Text != "";
        Tag.Visible = placing && !overUi && (TagPrice.Visible || TagProblem.Visible);
        if (!Tag.Visible) return;

        TagCost.Text = price.ToString();
        TagCost.ThemeTypeVariation = Purse.CanPay(price) ? "Price" : "PriceShort";
        TagHave.Text = $"of {Purse.Ore}";
        Tag.ResetSize();
        Tag.GlobalPosition = GetGlobalMousePosition() + TagOffset;
    }
}
