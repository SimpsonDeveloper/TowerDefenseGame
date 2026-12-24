using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.run;

/// <summary>A few crystals of one kind growing together. Gone when the last is harvested.</summary>
public sealed class CrystalPatch
{
    public Vector2 Centre { get; init; }
    public ResourceData Data { get; init; }
    public List<Node2D> Crystals { get; } = new();

    public CrystalKind Kind => Data.Crystal;
    public IEnumerable<Node2D> Standing =>
        Crystals.Where(c => GodotObject.IsInstanceValid(c) && !c.IsQueuedForDeletion());
}
