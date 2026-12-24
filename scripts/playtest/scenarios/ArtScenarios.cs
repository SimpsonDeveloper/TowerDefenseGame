using System.Threading.Tasks;
using Godot;
using towerdefensegame.scripts.world;

namespace towerdefensegame.scripts.playtest.scenarios;

/// <summary>Shots of the drawn things up close, and the core going dark as it is hurt.</summary>
public sealed class LooksUpClose : IScenario
{
    public async Task Run(Playtest play)
    {
        await play.Seconds(0.5);
        await play.Shot("orb-still");
        await play.Hold(Key.D, true);
        await play.Seconds(0.4);
        await play.Shot("orb-moving");
        await play.Hold(Key.Space, true);
        await play.Seconds(0.08);
        await play.Shot("orb-dashing");
        await play.Hold(Key.Space, false);
        await play.Hold(Key.D, false);
        await play.Seconds(0.12);
        await play.Shot("orb-stopping");

        await play.EnterPocket();
        SpawnerPortal portal = play.WaveSpawner.PortalScene.Instantiate<SpawnerPortal>();
        play.Pocket.AddChild(portal);
        portal.GlobalPosition = play.Core.GlobalPosition + new Vector2(300, 0);
        await play.LookAt(play.Core.GlobalPosition + new Vector2(150, 0));
        await play.Seconds(1);
        Sprite2D heart = play.Core.GetNode<Sprite2D>("Heart");
        play.Check(heart.Frame == 0, "a whole core shows six lit crystals");
        await play.Shot("core-whole");

        play.Core.Health.TakeDamage(play.Core.Health.MaxHp * 0.6);
        portal.Flare();
        await play.Seconds(0.3);
        play.Check(heart.Frame == 3, $"at 40% three have gone dark (frame {heart.Frame})");
        await play.Shot("core-hurt");
    }
}
