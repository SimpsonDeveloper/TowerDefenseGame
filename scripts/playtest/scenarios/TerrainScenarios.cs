using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.run.core;
using towerdefensegame.scripts.terrain;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>Every kind of ground is near the start and can be walked to, with room to move among the crags.</summary>
public sealed class GroundIsVaried : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.Until(() => play.Overworld.Ground != null, 5, "the ground to be surveyed");
        TerrainSurvey survey = play.Overworld.Survey;
        IReadOnlyList<GroundCell> open = play.Overworld.Ground.Cells;
        GroundCell home = TerrainSurvey.CellAt(play.Player.GlobalPosition);

        const int Around = 33;   // about as far as the minimap shows
        List<TerrainType> all = new();
        for (int y = -Around; y <= Around; y++)
            for (int x = -Around; x <= Around; x++) all.Add(survey.At(new GroundCell(home.X + x, home.Y + y)).Terrain);
        play.Note("ground: " + string.Join(", ", all.GroupBy(t => t).OrderByDescending(g => g.Count())
            .Select(g => $"{g.Key} {100 * g.Count() / all.Count}%")) + $"; {100 * open.Count / all.Count}% walkable");
        play.Check(open.Count > all.Count * 0.45, "most of the land can be walked to");

        foreach (TerrainType kind in new[] { TerrainType.Stone, TerrainType.Meadow, TerrainType.Sand })
        {
            // The middle of the biggest piece of it, not a stray corner.
            List<GroundCell> cells = open.Where(c => survey.At(c).Terrain == kind).ToList();
            play.Note($"{kind}: {cells.Count} open squares, nearest {(cells.Count == 0 ? "none" : $"{play.Overworld.Ground.StepsFrom(cells[0])} steps")}");
            if (kind == TerrainType.Stone) play.Check(cells.Count >= 60, "there is stony ground to walk to");
            if (cells.Count == 0) continue;
            HashSet<GroundCell> set = cells.ToHashSet();
            GroundCell middle = cells.MaxBy(c => Enumerable.Range(0, 49).Count(i => set.Contains(new GroundCell(c.X + i % 7 - 3, c.Y + i / 7 - 3))));
            play.Player.GlobalPosition = TerrainSurvey.CentreOf(middle);
            await play.Seconds(1.5);
            await play.Shot(kind.ToString().ToLowerInvariant());
        }
    }
}
