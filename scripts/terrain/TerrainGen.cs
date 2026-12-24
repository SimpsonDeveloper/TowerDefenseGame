using System;
using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.ui;

namespace towerdefensegame.scripts.terrain;

public partial class TerrainGen : Node2D, ISimplexGenConfigurable
{
    [Export] public SimplexGenData Config { get; set; }
    [Export] public SimplexGen[] SimplexGens;

    /// <summary>Remap the indices from SimplexGens to custom indices so you can specify which gen to use at a certain noise range.</summary>
    [Export] public Godot.Collections.Dictionary<GenRange, int> GenRanges;
    
    [Export] public ChunkManager ChunkManager;

    public System.Collections.Generic.Dictionary<TerrainType, SimplexGen> SimplexGensMapped { get; private set; }
        
    private FastNoiseLite _noise;
    
    private Godot.Collections.Dictionary<int, SimplexGen> _simplexGenIndices;

    private int _maxGenIndex;

    /// <summary>
    /// Whether the TerrainGen has been initialized and is ready for chunk generation.
    /// </summary>
    public bool IsInitialized { get; private set; }
    
    public override void _ExitTree()
    {
        // Proper cleanup when node is removed from the scene tree
        if (_noise != null)
        {
            _noise.Dispose();
            _noise = null;
        }
    }
    
    [Export] public bool AllowRegenerate { get; set; } = true;

    public override void _Input(InputEvent @event)
    {
        // Only with the debug view on: Space is ui_accept, and Space is also dash.
        if (AllowRegenerate && DebugView.On && @event.IsActionPressed("ui_accept"))
        {
            _noise.Seed = (int)GD.Randi();
            GD.Print($"Seed: {_noise.Seed}");
            ChunkManager.ClearAllChunks();
        }
    }
    
    public override void _Ready()
    {
        if (Config == null)
            throw new Exception("TerrainGen requires a Config resource.");
        InitNoiseConfig(Config.Frequency, Config.Lacunarity, Config.Octaves, Config.Gain);
    }

    private void ValidateConfig()
    {
        if (SimplexGens == null || SimplexGens.Length == 0)
        {
            throw new Exception("SimplexGens must not be null or empty!");
        }

        foreach (SimplexGen simplexGen in SimplexGens)
        {
            if (simplexGen == null)
            {
                throw new Exception("SimplexGens contents must not be null!");
            }
        }

        if (GenRanges == null || GenRanges.Count == 0)
        {
            throw new Exception("GenRanges must not be null or empty!");
        }
        
        // Validate index ranges are sorted, don't overlap, and min and max are equidistant from 0
        KeyValuePair<GenRange, int>? previous = null;
        int min = 0;
        int max = 0;
        foreach (KeyValuePair<GenRange, int> entry in GenRanges)
        {
            if (entry.Key == null)
            {
                throw new Exception("GenRanges contents must not be null or empty!");
            }
            if (entry.Value < 0)
            {
                throw new Exception("GenRanges contents must be greater than or equal to zero!");
            }
            if (entry.Value >= SimplexGens.Length)
            {
                throw new Exception("GenRanges indices must be less than or equal to SimplexGens.Length!");
            }
            
            int firstIndex = entry.Key.FirstIndex;
            int lastIndex = entry.Key.LastIndex;
            if (firstIndex < min)
            {
                min = firstIndex;
            }
            if (lastIndex > max)
            {
                max = lastIndex;
            }
            
            if (!previous.HasValue)
            {
                previous = entry;
                continue;
            }
            
            if (firstIndex > lastIndex)
            {
                throw new Exception("SimplexGen FirstIndex must be less than or equal to LastIndex!");
            }
            if (previous.Value.Key.LastIndex >= firstIndex)
            {
                throw new Exception("SimplexGen IndexRanges must not overlap!");
            }
        }

        if (min == 0 || max == 0)
        {
            throw new Exception("SimplexGen IndexRanges min/max must not be zero!");
        }
        if (min != -max)
        {
            throw new Exception("SimplexGen IndexRanges min must be -max!");
        }
    }

    /// <summary>
    /// Generates chunk data without calling SetCell. Thread-safe for background generation.
    /// </summary>
    /// <param name="chunkCoord">The chunk coordinate</param>
    /// <param name="startX">Starting tile X coordinate</param>
    /// <param name="startY">Starting tile Y coordinate</param>
    /// <param name="width">Width in tiles</param>
    /// <param name="height">Height in tiles</param>
    /// <returns>ChunkData containing all tile information</returns>
    public ChunkData GenerateChunkData(Vector2I chunkCoord, int startX, int startY, int width, int height)
    {
        ChunkData chunkData = new ChunkData(chunkCoord, startX, startY, width, height);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                int worldX = startX + x;
                int worldY = startY + y;

                // Get tile info from SimplexGen (thread-safe, no SetCell)
                TileInfo tileInfo = GenAt(worldX, worldY).GenerateTileInfo(worldX, worldY);

                chunkData.Tiles[x, y] = tileInfo;
            }
        }

        return chunkData;
    }

    /// <summary>What a tile is or will be, whether or not its chunk has been built.</summary>
    public TerrainType TypeAt(int tileX, int tileY) => GenAt(tileX, tileY).TerrainType;

    private SimplexGen GenAt(int tileX, int tileY) =>
        _simplexGenIndices[(int)Math.Round(_noise.GetNoise2D(tileX, tileY) * _maxGenIndex)];

    public void InitNoiseConfig(double frequency, double lacunarity, double octaves, double gain)
    {
        if (ProcessMode == ProcessModeEnum.Disabled)
        {
            QueueFree();
            return;
        }
        
        ValidateConfig();
        _noise = new FastNoiseLite();
        _noise.Seed = (int)GD.Randi(); // trying to debug the polygons issue north with this seed
        GD.Print("Init called");
        GD.Print($"Seed: {_noise.Seed}");
        _noise.NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex;
        
        // Enable fractal noise (required for octaves, lacunarity, gain)
        _noise.FractalType = FastNoiseLite.FractalTypeEnum.Fbm;
        
        _noise.Frequency = (float)frequency;
        _noise.FractalLacunarity = (float)lacunarity;
        _noise.FractalOctaves = (int)octaves;
        _noise.FractalGain = (float)gain;
        
        // set up Gen index ranges
        _simplexGenIndices = new Godot.Collections.Dictionary<int, SimplexGen>();
        foreach (KeyValuePair<GenRange, int> entry in GenRanges)
        {
            // assume validation passed. Validated index ranges are sorted, don't overlap, and min and max are equidistant from 0
            int firstIndex = entry.Key.FirstIndex;
            int lastIndex = entry.Key.LastIndex;
            // last range should have the largest index
            _maxGenIndex = lastIndex;
            for (int i = firstIndex; i <= lastIndex; i++)
            {
                _simplexGenIndices.Add(i, SimplexGens[entry.Value]);
            }
        }

        SimplexGensMapped = BuildSimplexGenLookup();

        // Don't generate terrain here - ChunkManager handles generation
        IsInitialized = true;
    }
    
    public void OnFrequencyChanged(double value)
    {
        _noise.Frequency = (float)value;
         ChunkManager.ClearAllChunks();
    }
    
    public void OnFractalOctavesChanged(double value)
    {
        _noise.FractalOctaves = (int)value;
         ChunkManager.ClearAllChunks();
    }
    
    public void OnFractalLacunarityChanged(double value)
    {
        _noise.FractalLacunarity = (float)value;
         ChunkManager.ClearAllChunks();
    }
    
    public void OnFractalGainChanged(double value)
    {
        _noise.FractalGain = (float)value;
         ChunkManager.ClearAllChunks();
    }
    
    /// <summary>
    /// Builds a lookup from TerrainType to its SimplexGen.
    /// </summary>
    private System.Collections.Generic.Dictionary<TerrainType, SimplexGen> BuildSimplexGenLookup()
    {
        var lookup = new Dictionary<TerrainType, SimplexGen>();
        foreach (var gen in SimplexGens)
            lookup[gen.TerrainType] = gen;
        return lookup;
    }
}