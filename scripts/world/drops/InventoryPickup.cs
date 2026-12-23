using Godot;
using towerdefensegame.scripts.components;
using towerdefensegame.scripts.inventory;
using towerdefensegame.scripts.player;

namespace towerdefensegame.scripts.world.drops;

/// <summary>
/// Picks up the parent drop Node2D when the player enters the HitBox.
/// Also, despawns the drop after DespawnTime seconds if never collected.
/// Movement and magnetize behavior live in DropPhysics.
/// </summary>
public partial class InventoryPickup : Node2D
{

    [Export] public DetectionZone HitBox { get; set; }

    /// <summary>Seconds before an uncollected drop despawns. Default is 5 minutes.</summary>
    [Export] public float DespawnTime { get; set; } = 300f;

    /// <summary>Drops this close fly to the player.</summary>
    [Export] public float PullRadius { get; set; } = 220f;
    [Export] public float PullSpeed { get; set; } = 520f;

    public ResourceId ItemResourceId { get; set; } = ResourceId.Unknown;
    private bool  _pickedUp;
    private float _age;

    public override void _Ready()
    {
        if (HitBox == null)
            GD.PushWarning($"InventoryPickup on '{GetParent()?.Name}': HitBox is not set.");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_pickedUp || HitBox == null)
            return;

        _age += (float)delta;
        if (_age >= DespawnTime)
        {
            GetParent().QueueFree();
            return;
        }

        if (GetTree().GetFirstNodeInGroup("Player") is Node2D near
            && near.GlobalPosition.DistanceTo(GlobalPosition) < PullRadius)
        {
            Node2D drop = GetParent<Node2D>();
            drop.GlobalPosition = drop.GlobalPosition.MoveToward(near.GlobalPosition, PullSpeed * (float)delta);
        }

        foreach (var body in HitBox.GetOverlappingBodies())
        {
            if (body is not PlayerController player)
                continue;

            var inventory = player.GetNodeOrNull<Inventory>("Inventory");
            if (inventory == null)
            {
                GD.PushWarning("InventoryPickup: Player has no Inventory child node.");
                return;
            }

            _pickedUp = true;
            inventory.AddItem(ItemResourceId);
            GetParent().QueueFree();
            return;
        }
    }
}
