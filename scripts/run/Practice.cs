using Godot;
using towerdefensegame.scripts.towers.crystal.ui;

namespace towerdefensegame.scripts.run;

/// <summary>
/// Crystal practice, from the title and back to it: the crystal screen with a firing range in it. The
/// game stands still behind it, but the tree does not pause, because pausing stops all physics.
/// </summary>
public partial class Practice : Node
{
    [Export] public RunDirector Run { get; set; }
    [Export] public TurretEditor Editor { get; set; }
    [Export] public Node Game { get; set; }

    private bool _on;

    public override void _Ready()
    {
        Run.PhaseChanged += OnPhaseChanged;
        Editor.Closed += OnEditorClosed;
    }

    public override void _ExitTree()
    {
        Run.PhaseChanged -= OnPhaseChanged;
        Editor.Closed -= OnEditorClosed;
    }

    private void OnPhaseChanged()
    {
        if (Run.Phase != RunDirector.RunPhase.Practice) return;
        _on = true;
        Game.ProcessMode = ProcessModeEnum.Disabled;
        Editor.ProcessMode = ProcessModeEnum.Always;
        Editor.OpenPractice(Run.Purse);
    }

    private void OnEditorClosed()
    {
        if (!_on) return;
        _on = false;
        Editor.ProcessMode = ProcessModeEnum.Inherit;
        Game.ProcessMode = ProcessModeEnum.Pausable;
        Run.EndPractice();
    }
}
