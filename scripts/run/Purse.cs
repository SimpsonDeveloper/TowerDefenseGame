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
/// What the player can spend: ore, which pays for turrets, wards and charging, and crystals, which only
/// go inside turrets. A view onto their <see cref="Inventory"/>, so nothing else need know about items.
///
/// In the sandbox everything is free: taking always works and nothing is counted.
/// </summary>
public partial class Purse : Node
{
    /// <summary>One resource per crystal kind.</summary>
    [Export] public ResourceData[] Crystals { get; set; } = [];
    [Export] public ResourceData OreData { get; set; }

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

    public int Ore => _inventory?.Count(OreData.ResourceId) ?? 0;

    /// <summary>Crystals of every kind.</summary>
    public int Total => Enum.GetValues<CrystalKind>().Sum(Count);

    public bool CanTake(CrystalKind kind) => Free || Count(kind) > 0;

    /// <summary>Is there this much ore?</summary>
    public bool CanPay(int ore) => Free || Ore >= ore;

    public bool TryTake(CrystalKind kind) => Free || (_inventory?.TryRemove(_ids[kind]) ?? false);

    /// <summary>All of the price in ore, or nothing.</summary>
    public bool TryPay(int ore)
    {
        if (Free) return true;
        if (Ore < ore) return false;
        for (int i = 0; i < ore; i++) _inventory.TryRemove(OreData.ResourceId);
        return true;
    }

    public void GiveOre(int amount)
    {
        if (Free) return;
        for (int i = 0; i < amount; i++) _inventory?.AddItem(OreData.ResourceId);
    }

    public void Give(CrystalKind kind, int amount = 1)
    {
        if (Free) return;
        for (int i = 0; i < amount; i++) _inventory?.AddItem(_ids[kind]);
    }
}
