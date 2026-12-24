using System;
using Godot;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.ui;

namespace towerdefensegame.scripts.run.ui;

/// <summary>
/// Escape during play: carry on, back to the title, or out of the game. Leaving asks first, because a run
/// cannot be saved. Escape closes a screen or puts a tool away before it opens this.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    [Export] public RunDirector Run { get; set; }
    [Export] public TowerPlacementManager Builder { get; set; }

    [ExportGroup("Parts")]
    [Export] public Control Choices { get; set; }
    [Export] public Button Resume { get; set; }
    [Export] public Button MainMenu { get; set; }
    [Export] public Button Quit { get; set; }
    [Export] public Control Asking { get; set; }
    [Export] public Button Leave { get; set; }
    [Export] public Button Stay { get; set; }

    private bool _toolWasOut;
    private Action _leave;

    private bool InPlay => Run.IsRunning || Run.Phase is RunDirector.RunPhase.Tutorial or RunDirector.RunPhase.Sandbox;

    public override void _Ready()
    {
        Layer = UiLayer.PauseMenu;
        Visible = false;
        Resume.Pressed += Close;
        MainMenu.Pressed += () => Ask(Run.Restart);
        Quit.Pressed += () => Ask(() => GetTree().Quit());
        Leave.Pressed += () => { Visible = false; _leave(); };
        Stay.Pressed += ShowChoices;
    }

    // Remembered from the frame before: the pocket has already put its tool away when the key gets here.
    public override void _Process(double delta) => _toolWasOut = Builder.Mode != TowerPlacementManager.BuildMode.Pan;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return;
        if (Visible)
        {
            if (Asking.Visible) ShowChoices();
            else Close();
        }
        else if (InPlay && !GetTree().Paused && !_toolWasOut) Open();
        else return;
        GetViewport().SetInputAsHandled();
    }

    private void Open()
    {
        GetTree().Paused = true;
        ShowChoices();
        Visible = true;
    }

    private void Close()
    {
        Visible = false;
        GetTree().Paused = false;
    }

    private void ShowChoices()
    {
        Choices.Visible = true;
        Asking.Visible = false;
    }

    private void Ask(Action leave)
    {
        _leave = leave;
        Choices.Visible = false;
        Asking.Visible = true;
    }
}
