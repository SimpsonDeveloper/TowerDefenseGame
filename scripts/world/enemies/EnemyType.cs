using Godot;
using towerdefensegame.scripts.world.enemies.targeting;

namespace towerdefensegame.scripts.world.enemies;

/// <summary>
/// Variant data for the shared pocket-dimension enemy. The enemy *scene* owns
/// the component structure (health/attacker/sprite/nav wiring); an EnemyType
/// supplies the per-variant numbers and the targeting strategy, which
/// <see cref="EnemyNavController.ApplyType"/> pushes into those components at
/// spawn time. This keeps one source of truth: structure in the scene, tuning
/// here.
/// </summary>
[GlobalClass]
public partial class EnemyType : Resource
{
    [Export] public string DisplayName { get; set; } = "Enemy";

    /// <summary>Sprite texture applied to the enemy's SpriteComponent.</summary>
    [Export] public Texture2D Sprite { get; set; }

    /// <summary>How big it is drawn, against the usual sprite size. Its footprint does not change.</summary>
    [Export] public float Size { get; set; } = 1f;

    [Export] public int MaxHp { get; set; } = 100;
    [Export] public float MoveSpeed { get; set; } = 220f;

    /// <summary>
    /// Shield pool in front of HP; 0 for an unshielded variant. This is the <b>shield : HP
    /// split</b> that makes Scramble a bet on the wave rather than a flat tax
    /// (<c>docs/tower-design/effect-vocab/vocab-overview/shield.md</c>).
    /// </summary>
    [Export] public float MaxShield { get; set; }

    /// <summary>Share of damage its armour turns away, 0 to 1, until acid opens it.</summary>
    [Export(PropertyHint.Range, "0,0.95,0.05")] public float Armour { get; set; }

    /// <summary>The crystal that answers it, shown beside it in the coming wave.</summary>
    [Export] public ResourceData Weakness { get; set; }

    /// <summary>Named as the boss in the coming wave.</summary>
    [Export] public bool IsBoss { get; set; }

    /// <summary>One line on what makes it hard and what to do about it.</summary>
    [Export] public string Hint { get; set; } = "";

    /// <summary>Illusion resistance at full — how long this variant resists being railroaded.</summary>
    [Export] public float MaxMind { get; set; } = 100f;

    /// <summary>HP removed per attack tick (→ AttackerComponent.Damage).</summary>
    [ExportGroup("Attack")]
    [Export] public int Damage { get; set; } = 10;
    /// <summary>Seconds between attack ticks (→ AttackerComponent.AttackInterval).</summary>
    [Export] public float AttackInterval { get; set; } = 0.5f;
    
    /// <summary>Reach of the enemy's attack, added to agent radius for standoff.</summary>
    [Export] public float AttackRange { get; set; }

    /// <summary>Which targeting strategy this variant uses. Builds the targeter
    /// node at spawn; null leaves the scene's default targeter in place.</summary>
    [ExportGroup("Targeting")]
    [Export] public TargetingPattern Targeting { get; set; }

    /// <summary>
    /// How close a turret's nearest edge has to be before this enemy breaks off the way to the core
    /// to kill it, in pixels. Measured to the edge, not the centre, so the debug ring means what it
    /// shows. Zero walks past everything. Ignored while the enemy is railroaded on a route it
    /// believes in (<c>impl-planning/combat/paths.md</c>).
    /// </summary>
    [Export] public float AggroRadius { get; set; } = 240f;

    /// <summary>Damage multiplier against turrets. Set by the wave it comes in.</summary>
    public float AgainstTurrets { get; private set; } = 1f;

    /// <summary>A copy for a later wave: more HP and shield, and harder on turrets. Itself when both are 1.</summary>
    public EnemyType Scaled(float scale, float againstTurrets)
    {
        if (Mathf.IsEqualApprox(scale, 1f) && Mathf.IsEqualApprox(againstTurrets, 1f)) return this;

        EnemyType copy = (EnemyType)Duplicate();
        copy.MaxHp = Mathf.RoundToInt(MaxHp * scale);
        copy.MaxShield = MaxShield * scale;
        copy.AgainstTurrets = againstTurrets;
        return copy;
    }
}