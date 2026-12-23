using Godot;
using towerdefensegame.scripts.combat.core;

namespace towerdefensegame.scripts.combat;

/// <summary>One jump of an arc: a jagged bolt that is gone in a blink. Colour says what conducted it.</summary>
public partial class ArcFlash : Line2D
{
    private const float Life = 0.14f;
    private const float Kink = 10f;

    public static void Show(Node parent, Vector2 from, Vector2 to, StateId conductor)
    {
        ArcFlash flash = new()
        {
            Width = 4f,
            ZIndex = 50,
            DefaultColor = conductor switch
            {
                StateId.Burn => new Color("ff5a3c"),
                StateId.Chill => new Color("6fd3ff"),
                _ => new Color("5cf27a"),
            },
        };

        const int Segments = 5;
        Vector2 side = from.DirectionTo(to).Orthogonal();
        for (int i = 0; i <= Segments; i++)
        {
            float sway = i is 0 or Segments ? 0f : (float)GD.RandRange(-Kink, Kink);
            flash.AddPoint(from.Lerp(to, (float)i / Segments) + side * sway);
        }

        parent.AddChild(flash);
        Tween fade = flash.CreateTween();
        fade.TweenProperty(flash, "modulate:a", 0f, Life);
        fade.TweenCallback(Callable.From(flash.QueueFree));
    }
}
