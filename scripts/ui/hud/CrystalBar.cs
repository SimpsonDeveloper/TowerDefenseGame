using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>What the player is carrying: always the same six crystals in the same places, and the total.</summary>
public partial class CrystalBar : Control
{
    [Export] public CrystalPurse Purse { get; set; }

    [ExportGroup("Parts")]
    [Export] public Container Slots { get; set; }
    [Export] public PackedScene SlotScene { get; set; }
    [Export] public Label Total { get; set; }

    private readonly System.Collections.Generic.Dictionary<CrystalKind, CrystalSlot> _slots = new();

    public override void _Ready()
    {
        foreach (CrystalKind kind in System.Enum.GetValues<CrystalKind>())
        {
            CrystalSlot slot = SlotScene.Instantiate<CrystalSlot>();
            slot.TooltipText = kind.ToString();
            Slots.AddChild(slot);
            foreach (ResourceData data in Purse.Crystals)
                if (data.Crystal == kind) slot.Icon.Texture = data.DropTexture;
            _slots[kind] = slot;
        }
        Purse.Changed += Refresh;
        Refresh();
    }

    public override void _ExitTree() => Purse.Changed -= Refresh;

    private void Refresh()
    {
        foreach ((CrystalKind kind, CrystalSlot slot) in _slots) slot.Show(Purse.Count(kind));
        Total.Text = Purse.Total.ToString();
    }
}
