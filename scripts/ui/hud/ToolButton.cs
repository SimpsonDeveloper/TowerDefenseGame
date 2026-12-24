using Godot;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>A build tool: its key, its picture, its name, and what using it costs.</summary>
public partial class ToolButton : Button
{
    [Export] public string KeyName { get; set; } = "";
    [Export] public string ToolName { get; set; } = "";
    [Export] public Texture2D Picture { get; set; }

    [ExportGroup("Parts")]
    [Export] public Label KeyLabel { get; set; }
    [Export] public Label NameLabel { get; set; }
    [Export] public TextureRect PictureRect { get; set; }
    [Export] public Control PriceRow { get; set; }
    [Export] public Label PriceLabel { get; set; }

    public override void _Ready()
    {
        KeyLabel.Text = KeyName;
        NameLabel.Text = ToolName;
        PictureRect.Texture = Picture;
        PriceRow.Visible = false;
    }

    /// <summary>Null shows no price. <paramref name="orMore"/> marks it as the least it can cost.</summary>
    public void ShowPrice(int? price, bool affordable, bool orMore = false)
    {
        PriceRow.Visible = price != null;
        PriceLabel.Text = orMore ? $"{price}+" : $"{price}";
        PriceLabel.ThemeTypeVariation = affordable ? "Price" : "PriceShort";
    }
}
