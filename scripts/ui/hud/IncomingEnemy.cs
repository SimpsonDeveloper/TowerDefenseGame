using Godot;
using towerdefensegame.scripts.world.enemies;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>One kind of enemy in the coming wave, and how many.</summary>
public partial class IncomingEnemy : PanelContainer
{
    [Export] public TextureRect Picture { get; set; }
    [Export] public Label Count { get; set; }
    /// <summary>The crystal that answers it.</summary>
    [Export] public TextureRect Weakness { get; set; }

    public void Show(EnemyType type, int count)
    {
        Picture.Texture = type.Sprite;
        Count.Text = (type.IsBoss ? "BOSS " : "") + $"\u00d7{count}";
        Weakness.Texture = type.Weakness?.HarvestableTexture;
        Weakness.Visible = type.Weakness != null;
        TooltipText = $"{type.DisplayName}\n{type.Hint}";
    }
}
