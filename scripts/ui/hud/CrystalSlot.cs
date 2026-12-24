using Godot;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>One colour of crystal and how many there are. Faded when there are none.</summary>
public partial class CrystalSlot : PanelContainer
{
    [Export] public TextureRect Icon { get; set; }
    [Export] public Label Count { get; set; }

    /// <summary>What the icon is multiplied by when there are none.</summary>
    [Export] public Color NoneLeft { get; set; } = new(1, 1, 1, 0.25f);

    private int _count = -1;

    public void Show(int count)
    {
        if (count == _count) return;
        bool grew = _count >= 0 && count > _count;
        _count = count;

        Count.Text = count.ToString();
        Icon.Modulate = count > 0 ? Colors.White : NoneLeft;
        if (grew) Pop();
    }

    /// <summary>A small hop, so a crystal picked up is seen to land here.</summary>
    private void Pop()
    {
        Icon.PivotOffset = Icon.Size / 2;
        Tween hop = CreateTween();
        hop.TweenProperty(Icon, "scale", Vector2.One * 1.35f, 0.06);
        hop.TweenProperty(Icon, "scale", Vector2.One, 0.12);
    }
}
