using System.Collections.Generic;
using System.Linq;
using Godot;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.run;

/// <summary>A few crystals of one kind, or lumps of ore, close together. Gone when the last is harvested.</summary>
public sealed class ResourcePatch
{
    public Vector2 Centre { get; init; }
    public ResourceData Data { get; init; }
    public List<Node2D> Nodes { get; } = new();

    public IEnumerable<Node2D> Standing =>
        Nodes.Where(n => GodotObject.IsInstanceValid(n) && !n.IsQueuedForDeletion());
}
