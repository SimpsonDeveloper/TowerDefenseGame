using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.inventory;
using towerdefensegame.scripts.player;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.run;

/// <summary>
/// The crystals the player can spend. A view onto their <see cref="Inventory"/> in terms of
/// <see cref="CrystalKind"/>, so lattices and turrets need not know about items.
///
/// In the sandbox everything is free: taking always works and nothing is counted.
/// </summary>
public partial class CrystalPurse : Node
{
    /// <summary>One resource per crystal kind.</summary>
    [Export] public ResourceData[] Crystals { get; set; } = [];

    public event Action Changed;

    public bool Free { get; set; } = true;

    private readonly Dictionary<CrystalKind, ResourceId> _ids = new();
    private Inventory _inventory;

    public override void _Ready()
    {
        foreach (ResourceData data in Crystals) _ids[data.Crystal] = data.ResourceId;

        foreach (CrystalKind kind in Enum.GetValues<CrystalKind>())
            if (!_ids.ContainsKey(kind)) GD.PushWarning($"{Name}: no resource for {kind}");
    }

    /// <summary>Called via the PlayerSpawner.PlayerSpawned signal.</summary>
    public void OnPlayerSpawned(PlayerController player)
    {
        _inventory = player.GetNode<Inventory>("Inventory");
        _inventory.InventoryChanged += () => Changed?.Invoke();
    }

    public int Count(CrystalKind kind) => _inventory?.Count(_ids[kind]) ?? 0;

    public int Total => Enum.GetValues<CrystalKind>().Sum(Count);

    public bool CanTake(CrystalKind kind) => Free || Count(kind) > 0;

    public bool CanTakeAny(int amount) => Free || Total >= amount;

    public bool TryTake(CrystalKind kind) => Free || (_inventory?.TryRemove(_ids[kind]) ?? false);

    /// <summary>Pay with whatever there is most of, so a price never eats the last of a rare kind first.</summary>
    public bool TryTakeAny(int amount)
    {
        if (Free) return true;
        if (Total < amount) return false;

        for (int i = 0; i < amount; i++)
            TryTake(Enum.GetValues<CrystalKind>().MaxBy(Count));
        return true;
    }

    public void Give(CrystalKind kind, int amount = 1)
    {
        if (Free) return;
        for (int i = 0; i < amount; i++) _inventory?.AddItem(_ids[kind]);
    }

    public void GiveAll(Lattice lattice)
    {
        if (lattice == null) return;
        foreach (Cell cell in lattice.Cells.ToList()) Give(cell.Kind);
    }
}
