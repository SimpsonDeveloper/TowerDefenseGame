using System;
using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.terrain;

/// <summary>
/// Draws the ground, one image pixel per sub-tile. Touches no nodes, so chunks are painted on the worker
/// thread that generates them: on the main thread it cost 10-20 ms each and the game stuttered whenever
/// the player walked into new ground.
///
/// On top of each terrain's own speckle: crags get an outline, a lit top and a dark face; water gets a
/// bank and foam; the rest blend raggedly into each other and carry a few tufts, pebbles and flowers.
/// </summary>
public static class TerrainPainter
{
    private static readonly Color Outline = new("#1d1a20");

    /// <summary>A small mark on one tile: which of its 4x4 sub-tiles, read row by row from the top left.</summary>
    private readonly record struct Mark(string Shape, Color Colour, Color Accent)
    {
        public Color? At(int x, int y) => Shape[y * 4 + x] switch { '#' => Colour, 'o' => Accent, _ => null };
    }

    private static readonly Dictionary<TerrainType, (int OneIn, Mark[] Marks)> Marks = new()
    {
        [TerrainType.Grass] = (22, [
            new("....#.#.#.#..#..", new Color("#008a41"), default),
            new(".....#...##.....", new Color("#008a41"), default),
            new("....#..#.#.#....", new Color("#2fd47c"), default)]),
        [TerrainType.Meadow] = (7, [
            new("#..##.#..##..#..", new Color("#006b3a"), default),
            new("....#.#.#.#..#..", new Color("#22b765"), default),
            new(".#..#o#..#......", new Color("#f4f1ff"), new Color("#ffd84a")),
            new(".....#..#o#..#..", new Color("#ff9ec4"), new Color("#ffd84a"))]),
        [TerrainType.Sand] = (26, [
            new("....##....##....", new Color("#d3a336"), default),
            new("......##.##.....", new Color("#ffdd7d"), default),
            new(".....o#..##.....", new Color("#b98d2e"), new Color("#ffe6a0"))]),
        [TerrainType.Stone] = (9, [
            new(".....oo..o##.##.", new Color("#5f5650"), new Color("#b3a89a")),
            new("....o#..##......", new Color("#5f5650"), new Color("#b3a89a")),
            new("#...##...#...##.", new Color("#6d635b"), default),
            new("...#..##.##.#...", new Color("#6d635b"), default)]),
    };

    public static byte[] Paint(ChunkData chunk, IReadOnlyDictionary<TerrainType, SimplexGen> gens, CoordConfig coords)
    {
        int per = coords.SubTileVariationsPerAxis;
        byte[] pixels = new byte[chunk.Width * per * chunk.Height * per * 4];
        for (int x = 0; x < chunk.Width; x++)
            for (int y = 0; y < chunk.Height; y++)
                PaintTile(pixels, chunk, x, y, gens, coords);
        return pixels;
    }

    public static void PaintTile(byte[] pixels, ChunkData chunk, int tileX, int tileY,
                                 IReadOnlyDictionary<TerrainType, SimplexGen> gens, CoordConfig coords)
    {
        int per = coords.SubTileVariationsPerAxis;
        Vector2I worldTile = new(chunk.StartX + tileX, chunk.StartY + tileY);
        TerrainType terrain = chunk[tileX, tileY];
        TerrainType up = chunk[tileX, tileY - 1], down = chunk[tileX, tileY + 1];
        TerrainType left = chunk[tileX - 1, tileY], right = chunk[tileX + 1, tileY];

        uint chance = Hash(worldTile.X, worldTile.Y);
        Mark? mark = per == 4 && Marks.TryGetValue(terrain, out (int OneIn, Mark[] Marks) set) && chance % set.OneIn == 0
            ? set.Marks[(chance >> 12) % set.Marks.Length] : null;

        for (int x = 0; x < per; x++)
        {
            for (int y = 0; y < per; y++)
            {
                Vector2 at = CoordHelper.TileToSubTile(worldTile, new Vector2I(x, y), coords);
                uint roll = Hash(worldTile.X * per + x, worldTile.Y * per + y);

                TerrainType shown = Blends(terrain) ? Ragged(terrain, x, y, per, up, down, left, right, roll) : terrain;
                if (!gens.TryGetValue(shown, out SimplexGen gen)) throw new Exception($"No SimplexGen for {shown}");
                Color color = shown.GetColor(gen.GetVariantIndex(at.X, at.Y, shown.GetVariantCount()));

                color = terrain switch
                {
                    TerrainType.Rock => Crag(color, x, y, per, up, down, left, right),
                    TerrainType.Water => Shore(color, x, y, per, up, down, left, right, roll),
                    _ when up == TerrainType.Rock && y < 2 => color.Darkened(y == 0 ? 0.42f : 0.2f),   // in its shadow
                    _ => mark?.At(x, y) ?? color,
                };

                int i = ((tileY * per + y) * chunk.Width * per + tileX * per + x) * 4;
                pixels[i] = (byte)color.R8;
                pixels[i + 1] = (byte)color.G8;
                pixels[i + 2] = (byte)color.B8;
                pixels[i + 3] = 255;
            }
        }
    }

    private static bool Blends(TerrainType type) => type is not (TerrainType.Rock or TerrainType.Water);

    /// <summary>Near a side that borders on other soft ground, some of that ground reaches in.</summary>
    private static TerrainType Ragged(TerrainType own, int x, int y, int per,
        TerrainType up, TerrainType down, TerrainType left, TerrainType right, uint roll)
    {
        TerrainType shown = own;
        void From(TerrainType side, int depth, uint dice)
        {
            if (side == own || !Blends(side)) return;
            if (depth == 0 && dice % 100 < 50 || depth == 1 && dice % 100 < 18) shown = side;
        }
        From(up, y, roll);
        From(down, per - 1 - y, roll >> 7);
        From(left, x, roll >> 14);
        From(right, per - 1 - x, roll >> 21);
        return shown;
    }

    private static Color Crag(Color color, int x, int y, int per,
        TerrainType up, TerrainType down, TerrainType left, TerrainType right)
    {
        bool openUp = up != TerrainType.Rock, openDown = down != TerrainType.Rock;
        if (openUp && y == 0 || openDown && y == per - 1) return Outline;
        if (left != TerrainType.Rock && x == 0 || right != TerrainType.Rock && x == per - 1) return Outline;
        if (openDown) return color.Darkened(0.35f);
        return openUp && y == 1 ? color.Lightened(0.3f) : color;
    }

    private static Color Shore(Color color, int x, int y, int per,
        TerrainType up, TerrainType down, TerrainType left, TerrainType right, uint roll)
    {
        if (up != TerrainType.Water && y == 0) return color.Darkened(0.45f);
        bool edge = up != TerrainType.Water && y == 1 || down != TerrainType.Water && y == per - 1
                    || left != TerrainType.Water && x == 0 || right != TerrainType.Water && x == per - 1;
        if (edge) return roll % 100 < 80 ? color.Lightened(0.55f) : color;
        return roll % 900 == 0 ? color.Lightened(0.3f) : color;
    }

    /// <summary>The same number for the same spot every time, whichever chunk it is painted with.</summary>
    private static uint Hash(int x, int y)
    {
        uint h = unchecked((uint)x * 374761393u + (uint)y * 668265263u);
        h = unchecked((h ^ (h >> 13)) * 1274126177u);
        return h ^ (h >> 16);
    }
}
