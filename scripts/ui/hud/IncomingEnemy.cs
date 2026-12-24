using Godot;
using towerdefensegame.scripts.world.enemies;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>One kind of enemy in the coming wave, and how many.</summary>
public partial class IncomingEnemy : PanelContainer
{
    [Export] public TextureRect Picture { get; set; }
    [Export] public Label Count { get; set; }

    public void Show(EnemyType type, int count)
    {
        Picture.Texture = type.Sprite;
        Count.Text = $"\u00d7{count}";
        TooltipText = type.DisplayName;
    }
}
