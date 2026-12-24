using System;
using System.Collections.Generic;
using Godot;
using towerdefensegame.scripts.ui;

namespace towerdefensegame.scripts.terrain;

public partial class TerrainGen : Node2D, ISimplexGenConfigurable
{
    [Export] public SimplexGenData Config { get; set; }
    [Export] public SimplexGen[] SimplexGens;

    /// <summary>What goes where. Without one it is all the first of <see cref="SimplexGens"/>.</summary>
    [Export] public TerrainMix Mix { get; set; }

    [Export] public ChunkManager ChunkManager;

    public System.Collections.Generic.Dictionary<TerrainType, SimplexGen> SimplexGensMapped { get; private set; }
        
    /// <summary>How high the ground lies. The debug sliders turn this one.</summary>
    private FastNoiseLite _noise;
    private FastNoiseLite _rugged;
    private FastNoiseLite _crags;

    /// <summary>
    /// Whether the TerrainGen has been initialized and is ready for chunk generation.
    /// </summary>
    public bool IsInitialized { get; private set; }
    
    public override void _ExitTree()
    {
        // Proper cleanup when node is removed from the scene tree
        _noise?.Dispose();
        _rugged?.Dispose();
        _crags?.Dispose();
        _noise = _rugged = _crags = null;
    }
    
    [Export] public bool AllowRegenerate { get; set; } = true;

    public override void _Input(InputEvent @event)
    {
        // Only with the debug view on: Space is ui_accept, and Space is also dash.
        if (AllowRegenerate && DebugView.On && @event.IsActionPressed("ui_accept"))
        {
            foreach (FastNoiseLite noise in new[] { _noise, _rugged, _crags })
                if (noise != null) noise.Seed = (int)GD.Randi();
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

        for (int x = -1; x <= width; x++)
            for (int y = -1; y <= height; y++)
                chunkData[x, y] = TypeAt(startX + x, startY + y);

        return chunkData;
    }

    /// <summary>What a tile is or will be, whether or not its chunk has been built.</summary>
    public TerrainType TypeAt(int tileX, int tileY) => Mix == null
        ? SimplexGens[0].TerrainType
        : Mix.TypeFor(_noise.GetNoise2D(tileX, tileY), _rugged.GetNoise2D(tileX, tileY), _crags.GetNoise2D(tileX, tileY));

    public void InitNoiseConfig(double frequency, double lacunarity, double octaves, double gain)
    {
        if (ProcessMode == ProcessModeEnum.Disabled)
        {
            QueueFree();
            return;
        }
        
        ValidateConfig();
        _noise = NewNoise(frequency, lacunarity, octaves, gain);
        GD.Print($"Seed: {_noise.Seed}");
        if (Mix != null)
        {
            _rugged = NewNoise(Mix.Rugged.Frequency, Mix.Rugged.Lacunarity, Mix.Rugged.Octaves, Mix.Rugged.Gain);
            _crags = NewNoise(Mix.Crags.Frequency, Mix.Crags.Lacunarity, Mix.Crags.Octaves, Mix.Crags.Gain);
        }

        SimplexGensMapped = BuildSimplexGenLookup();

        // Don't generate terrain here - ChunkManager handles generation
        IsInitialized = true;
    }
    
    private static FastNoiseLite NewNoise(double frequency, double lacunarity, double octaves, double gain) => new()
    {
        Seed = (int)GD.Randi(),
        NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex,
        FractalType = FastNoiseLite.FractalTypeEnum.Fbm,   // or octaves, lacunarity and gain do nothing
        Frequency = (float)frequency,
        FractalLacunarity = (float)lacunarity,
        FractalOctaves = (int)octaves,
        FractalGain = (float)gain,
    };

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