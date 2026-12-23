using Godot;

namespace towerdefensegame.scripts.ui;

/// <summary>F3 flips <see cref="DebugView"/>. Also hides the terrain and camera sliders with it.</summary>
public partial class DebugToggle : Node
{
    [Export] public CanvasLayer Sliders { get; set; }

    public override void _Ready() => DebugView.Follow(Sliders);

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Keycode: Key.F3, Pressed: true, Echo: false }) DebugView.Toggle();
    }
}
