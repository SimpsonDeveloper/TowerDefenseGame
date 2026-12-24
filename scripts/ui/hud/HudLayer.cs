using Godot;
using towerdefensegame.scripts.run;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>Holds everything drawn over the game while it is played. Hidden behind the title screen.</summary>
public partial class HudLayer : CanvasLayer
{
    [Export] public RunDirector Run { get; set; }

    public override void _Ready()
    {
        Layer = UiLayer.Hud;
        Run.PhaseChanged += Refresh;
        Refresh();
    }

    public override void _ExitTree() => Run.PhaseChanged -= Refresh;

    private void Refresh() => Visible = Run.Phase != RunDirector.RunPhase.Title;
}
