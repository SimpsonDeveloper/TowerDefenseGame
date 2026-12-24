using Godot;
using towerdefensegame.scripts.combat.core;
using towerdefensegame.scripts.world.enemies;
using towerdefensegame.scripts.world.enemies.targeting;

namespace towerdefensegame.scripts.combat;

/// <summary>
/// A row of small icons over an enemy, one for each state it carries, so the player can see what
/// their crystals are doing. Drawn by <c>tools/art/state_icons.py</c>.
/// </summary>
[GlobalClass]
public partial class StateIcons : Node2D
{
    private const int Frame = 9;

    /// <summary>The frames of <see cref="Icons"/>, in order.</summary>
    private static readonly StateId[] Order =
    {
        StateId.Burn, StateId.Chill, StateId.Corrode, StateId.Corroding, StateId.Freeze, StateId.Brittle,
        StateId.Mark, StateId.ShieldDown, StateId.Regenerating, StateId.Hexed, StateId.Frostburn,
    };

    /// <summary>The frame after the states: armour that nothing has opened yet.</summary>
    private static int ArmourFrame => Order.Length;

    /// <summary>The last frame: it follows the trail of wards and leaves turrets alone.</summary>
    private static int LedFrame => Order.Length + 1;

    [Export] public EnemyStateComponent States { get; set; }

    /// <summary>Optional. Says whether the trail has hold of it.</summary>
    [Export] public EnemyNavController Enemy { get; set; }
    [Export] public Texture2D Icons { get; set; }

    /// <summary>Screen pixels per icon pixel.</summary>
    [Export] public int PixelScale { get; set; } = 2;

    private int _shown;

    public override void _Ready() => ZIndex = 80;

    public override void _Process(double delta)
    {
        int active = 0;
        for (int i = 0; i < Order.Length; i++)
            if (States.State.IsActive(Order[i])) active |= 1 << i;

        if (States.State.IsArmoured) active |= 1 << ArmourFrame;
        if (Enemy?.Targeter is EnemyStructureTargeter { Railroaded: true }) active |= 1 << LedFrame;

        if (active == _shown) return;
        _shown = active;
        QueueRedraw();
    }

    public override void _Draw()
    {
        int size = Frame * PixelScale;
        int count = System.Numerics.BitOperations.PopCount((uint)_shown);
        float x = -count * size / 2f;

        for (int i = 0; i <= LedFrame; i++)
        {
            if ((_shown & 1 << i) == 0) continue;
            DrawTextureRectRegion(Icons, new Rect2(x, 0, size, size), new Rect2(i * Frame, 0, Frame, Frame));
            x += size;
        }
    }
}
