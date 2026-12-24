using Godot;
using towerdefensegame.scripts.ui;

namespace towerdefensegame.scripts.run.ui;

/// <summary>
/// The screens around a run: pick a version, won, lost. Layout is in <c>run_menu.tscn</c> and the
/// look is in its theme; this only fills in text and wires buttons.
/// </summary>
public partial class RunMenu : CanvasLayer
{
    [Export] public RunDirector Director { get; set; }

    [ExportGroup("Parts")]
    [Export] public Control Title { get; set; }
    [Export] public Container VersionList { get; set; }
    [Export] public Container DifficultyList { get; set; }
    [Export] public Button Tutorial { get; set; }
    [Export] public Button Practice { get; set; }
    [Export] public Button Sandbox { get; set; }
    [Export] public Button Quit { get; set; }
    [Export] public Control Ended { get; set; }
    [Export] public Label Headline { get; set; }
    [Export] public Label Summary { get; set; }
    [Export] public Button Continue { get; set; }
    [Export] public Button Again { get; set; }

    public override void _Ready()
    {
        Layer = UiLayer.RunMenu;

        ButtonGroup levels = new();
        foreach (RunDifficulty difficulty in Director.Config.Difficulties)
        {
            RunDifficulty captured = difficulty;
            Button button = new()
            {
                Text = difficulty.DisplayName, ToggleMode = true, ButtonGroup = levels, FocusMode = Control.FocusModeEnum.None,
                ButtonPressed = difficulty == Director.Difficulty, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            button.Pressed += () => Director.Difficulty = captured;
            DifficultyList.AddChild(button);
        }

        foreach (RunVersion version in Director.Config.Versions)
        {
            RunVersion captured = version;
            Button button = new() { Text = version.DisplayName };
            button.Pressed += () => Director.Start(captured);
            VersionList.AddChild(button);
            VersionList.AddChild(new Label
            {
                Text = version.Description,
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });
        }

        Tutorial.Pressed += () => Director.StartTutorial(Director.Config.Versions[0]);
        Practice.Pressed += Director.StartPractice;
        Quit.Pressed += () => GetTree().Quit();
        Sandbox.Pressed += Director.StartSandbox;
        Continue.Pressed += Director.ContinueEndless;
        Again.Pressed += Director.Restart;
        Director.PhaseChanged += Refresh;
        Refresh();
    }

    public override void _ExitTree() => Director.PhaseChanged -= Refresh;

    private void Refresh()
    {
        RunDirector.RunPhase phase = Director.Phase;
        bool won = phase == RunDirector.RunPhase.Won;

        Title.Visible = phase == RunDirector.RunPhase.Title;
        Ended.Visible = won || phase == RunDirector.RunPhase.Lost;
        Visible = Title.Visible || Ended.Visible;
        if (!Ended.Visible) return;

        int minutes = (int)Director.Elapsed / 60;
        int seconds = (int)Director.Elapsed % 60;
        Headline.Text = won ? "The core holds" : "The core has fallen";
        Summary.Text = $"{Director.Version?.DisplayName}, {Director.Difficulty.DisplayName}\nWave {Director.Wave}\n{minutes}:{seconds:00}";
        Continue.Visible = won;
    }
}
