using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using towerdefensegame.scripts.towers;
using towerdefensegame.scripts.towers.crystal.core;
using towerdefensegame.scripts.world.paths;

namespace towerdefensegame.scripts.run;

/// <summary>
/// Writes down how a run went: one line of JSON per wave and one at the end, in a file per run.
/// Whoever plays, the file is the same, so two runs can be laid side by side.
/// </summary>
public partial class RunLog : Node
{
    [Export] public RunDirector Run { get; set; }
    [Export] public OverworldDirector Overworld { get; set; }
    [Export] public MiragePath Wards { get; set; }

    /// <summary>Where the files go. Empty writes nothing.</summary>
    [Export] public string Folder { get; set; } = "user://runs";

    private FileAccess _file;
    private int _wave;
    private int _gathered;
    private int _purse;
    private int _gatheredOre;
    private int _ore;
    private bool _over;

    public override void _Ready()
    {
        Run.PhaseChanged += OnPhaseChanged;
        Run.Purse.Changed += CountGathered;
    }

    public override void _ExitTree()
    {
        Run.PhaseChanged -= OnPhaseChanged;
        Run.Purse.Changed -= CountGathered;
        if (Run.IsRunning) Write("quit");
        _file?.Dispose();
    }

    public override void _Process(double delta)
    {
        if (!Run.IsRunning || Run.Wave == _wave) return;
        _wave = Run.Wave;
        Write("wave");
    }

    private void OnPhaseChanged()
    {
        if (Run.IsRunning) Open();
        else if (Run.Phase is RunDirector.RunPhase.Won or RunDirector.RunPhase.Lost) Write(Run.Phase.ToString().ToLowerInvariant());
    }

    private void Open()
    {
        if (_file != null || string.IsNullOrEmpty(Folder)) return;
        DirAccess.MakeDirRecursiveAbsolute(Folder);
        string version = Run.Version.DisplayName.ToLowerInvariant().Replace(' ', '-');
        string path = $"{Folder}/{Time.GetDatetimeStringFromSystem().Replace(':', '-')}-{version}.jsonl";
        _file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (_file == null) GD.PushWarning($"{Name}: cannot write {path}");
    }

    private void CountGathered()
    {
        int now = Run.Purse.Total;
        if (now > _purse) _gathered += now - _purse;
        _purse = now;

        int ore = Run.Purse.Ore;
        if (ore > _ore) _gatheredOre += ore - _ore;
        _ore = ore;
    }

    private void Write(string what)
    {
        if (_file == null) return;

        List<TurretTower> turrets = GetTree().GetNodesInGroup("Towers").OfType<TurretTower>().ToList();
        _file.StoreLine(JsonSerializer.Serialize(new
        {
            what,
            difficulty = Run.Difficulty.DisplayName,
            wave = Run.Wave,
            seconds = Math.Round(Run.Elapsed),
            core = Math.Round(Run.Core.Health.Hp / Run.Core.Health.MaxHp, 3),
            gathered = _gathered,
            purse = Run.Purse.Total,
            gatheredOre = _gatheredOre,
            ore = Run.Purse.Ore,
            hunters = Overworld.HunterCount,
            wards = Wards.Wards.Count,
            turrets = turrets.Count,
            charge = turrets.Sum(t => t.Charge),
            lattices = turrets.Select(Describe).ToList(),
            turretsAt = turrets.Select(t => FromCore(t.GlobalPosition)).ToList(),
            wardsAt = Wards.Wards.Select(ward => FromCore(Wards.CentreOf(ward))).ToList(),
        }));
        _file.Flush();
    }

    /// <summary>Whole pixels right and down of the core.</summary>
    private int[] FromCore(Vector2 at) =>
        new[] { Mathf.RoundToInt(at.X - Run.Core.GlobalPosition.X), Mathf.RoundToInt(at.Y - Run.Core.GlobalPosition.Y) };

    /// <summary>A lattice as text, bottom row first: <c>R.S/.Q.</c></summary>
    private static string Describe(TurretTower turret)
    {
        if (turret.Lattice?.Mask?.Bounds is not { } bounds) return "";
        IEnumerable<string> rows = Enumerable.Range(bounds.MinRow, bounds.Rows).Select(row =>
            string.Concat(Enumerable.Range(bounds.MinCol, bounds.Cols)
                .Select(col => turret.Lattice.At(row, col) is { } cell ? cell.Kind.ToString()[0] : '.')));
        return string.Join("/", rows);
    }
}
