using Godot;
using towerdefensegame.scripts.run;
using towerdefensegame.scripts.run.core;
using towerdefensegame.scripts.terrain;
using towerdefensegame.scripts.towers.crystal.ui;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.ui.hud;

/// <summary>
/// The overworld around the player, one block per 64px of ground: where each colour of crystal grows
/// and where the hunters are. Shown while the overworld fills the screen.
/// </summary>
public partial class Minimap : Control
{
    [Export] public OverworldDirector Overworld { get; set; }
    [Export] public WorldManager Worlds { get; set; }
    /// <summary>Drawn in here.</summary>
    [Export] public Control Map { get; set; }

    /// <summary>Screen pixels per block.</summary>
    [Export] public int Block { get; set; } = 4;

    /// <summary>Terrain is darkened by this much, so what is on it stands out.</summary>
    [Export] public float Dim { get; set; } = 0.45f;

    private byte[] _pixels = [];
    private int _side;
    private ImageTexture _ground;
    private GroundCell? _drawnAt;

    public override void _Ready() => Map.Draw += DrawMap;

    public override void _Process(double delta)
    {
        Visible = !Worlds.PocketIsMain && Overworld.Player != null;
        if (!Visible) return;

        GroundCell centre = TerrainSurvey.CellAt(Overworld.Player.GlobalPosition);
        if (centre != _drawnAt) PaintGround(centre);
        Map.QueueRedraw();
    }

    private void PaintGround(GroundCell centre)
    {
        _drawnAt = centre;
        // Two blocks over, so it can slide smoothly under the frame.
        int side = Mathf.CeilToInt(Map.Size.X / Block) + 2;
        if (side != _side)
        {
            _side = side;
            _pixels = new byte[side * side * 3];
            _ground = null;
        }

        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                TerrainType terrain = Overworld.Survey.At(new GroundCell(centre.X + x - side / 2, centre.Y + y - side / 2)).Terrain;
                Color color = terrain.GetColor().Darkened(Dim);
                int at = (y * side + x) * 3;
                _pixels[at] = (byte)color.R8;
                _pixels[at + 1] = (byte)color.G8;
                _pixels[at + 2] = (byte)color.B8;
            }

        Image image = Image.CreateFromData(side, side, false, Image.Format.Rgb8, _pixels);
        if (_ground == null) _ground = ImageTexture.CreateFromImage(image);
        else _ground.Update(image);
    }

    private void DrawMap()
    {
        if (_ground == null || _drawnAt is not { } centre) return;

        Vector2 corner = new((centre.X - _side / 2) * TerrainSurvey.CellSize, (centre.Y - _side / 2) * TerrainSurvey.CellSize);
        Map.DrawTextureRect(_ground, new Rect2(OnMap(corner), Vector2.One * _side * Block), false);

        foreach (CrystalPatch patch in Overworld.Patches) Diamond(OnMap(patch.Centre), CrystalVisuals.Tint(patch.Kind));
        foreach (Node2D hunter in Overworld.Hunters) Dot(OnMap(hunter.GlobalPosition), new Color("ff3b30"), 8);
        Dot(OnMap(Overworld.Player.GlobalPosition), Colors.White, 8);
    }

    private Vector2 OnMap(Vector2 world) =>
        (Map.Size / 2 + (world - Overworld.Player.GlobalPosition) * Block / TerrainSurvey.CellSize).Round();

    private void Dot(Vector2 at, Color color, float size)
    {
        if (!Map.GetRect().Grow(-size).HasPoint(at + Map.Position)) return;
        Map.DrawRect(new Rect2(at - Vector2.One * (size / 2 + 2), Vector2.One * (size + 4)), Colors.Black);
        Map.DrawRect(new Rect2(at - Vector2.One * size / 2, Vector2.One * size), color);
    }

    private void Diamond(Vector2 at, Color color)
    {
        for (int row = -4; row <= 4; row++) Bar(at, row, 5 - Mathf.Abs(row), Colors.Black);
        for (int row = -3; row <= 3; row++) Bar(at, row, 4 - Mathf.Abs(row), row < 0 ? color.Lightened(0.25f) : color);
    }

    // One row of a diamond, in pixels of two like the rest of the interface.
    private void Bar(Vector2 at, int row, int half, Color color) =>
        Map.DrawRect(new Rect2(at + new Vector2(-half * 2 + 1, row * 2 - 1), new Vector2(half * 4 - 2, 2)), color);
}
