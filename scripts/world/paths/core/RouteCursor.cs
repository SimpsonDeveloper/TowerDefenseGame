using System;
using System.Collections.Generic;

namespace towerdefensegame.scripts.world.paths.core;

/// <summary>Where one enemy is with respect to the route.</summary>
public enum RouteStage
{
    /// <summary>No route laid, so nothing to believe. Heads for the core and breaks off for turrets.</summary>
    Free,

    /// <summary>
    /// Heading for the far end of the route without having touched it yet, so not under its spell:
    /// still breaks off for turrets. This is what makes it matter where the wards are.
    /// </summary>
    Approaching,

    /// <summary>Walking toward <see cref="RouteCursor{T}.Target"/>, a ward on the route.</summary>
    Following,

    /// <summary>
    /// Past the last ward and on the final leg into the core. Still on the route — the core is its
    /// point 0 — so still railroaded. Wards laid after this do not pull it back out.
    /// </summary>
    Home,

    /// <summary>
    /// Saw through the route. Acts as if there were none, and never believes in one again.
    /// </summary>
    Deviated,
}

/// <summary>
/// One enemy's place on a route: which ward it is walking toward, and what happens to that when
/// the player edits the route under its feet. Design: <c>impl-planning/combat/paths.md</c> §8.
///
/// The route is listed <b>core-outward</b>, in placement order, and walked <b>backwards</b>:
/// <list type="bullet">
/// <item><b>Joining</b>: an enemy makes for the far end, the last ward placed. That is the entrance. If
///   it touches the route anywhere before that, it believes in it from there on and walks inward from
///   that spot (<see cref="TakeHold"/>).</item>
/// <item><b>Appending</b> a ward never moves anyone, because appending never shifts an index.</item>
/// <item><b>Lifting</b> the ward an enemy is walking toward sends it on to the next surviving ward
///   inward. The route rejoins over the gap, so the enemy does too.</item>
/// <item><b>Lifting every ward</b> leaves no route, and the enemy is free.</item>
/// </list>
///
/// Tracks its target by <b>identity</b>, not index — a removal shifts every index above it, so an
/// index alone would silently retarget the wrong ward. Engine-free and generic over the ward type
/// so it compiles into the test project; the game uses <c>Vector2I</c> tiles.
/// </summary>
public sealed class RouteCursor<T>
{
    /// <summary>The route as last seen, core-outward. Kept so a lifted target can be walked past.</summary>
    private readonly List<T> _seen = new();

    public RouteStage Stage { get; private set; } = RouteStage.Free;

    /// <summary>Index into the route of the ward being walked toward. -1 unless <see cref="HeadsForWard"/>.</summary>
    public int Index { get; private set; } = -1;

    /// <summary>The ward being walked toward. Meaningless unless <see cref="HeadsForWard"/>.</summary>
    public T Target => Index >= 0 ? _seen[Index] : default;

    /// <summary>True while a ward is where it wants to go, whether or not it believes in the route yet.</summary>
    public bool HeadsForWard => Stage is RouteStage.Approaching or RouteStage.Following;

    /// <summary>True while the enemy believes the route: following it, or on its last leg home.</summary>
    public bool OnRoute => Stage is RouteStage.Following or RouteStage.Home;

    /// <summary>
    /// Bring the cursor up to date with the route. Call on spawn and after every edit.
    /// Returns true when the destination changed — a new ward, or a new stage.
    /// </summary>
    public bool Sync(IReadOnlyList<T> route)
    {
        RouteStage stage = Stage;
        T target = Target;

        if (Stage == RouteStage.Deviated) return false;

        if (route.Count == 0)
        {
            Stage = RouteStage.Free;
            Index = -1;
        }
        else if (Stage is RouteStage.Free or RouteStage.Approaching)
        {
            Stage = RouteStage.Approaching;
            Index = route.Count - 1;
        }
        else if (Stage == RouteStage.Following)
        {
            Index = Resume(route);
            if (Index < 0) Stage = RouteStage.Home;
        }

        _seen.Clear();
        _seen.AddRange(route);

        // A shifted index with the same ward is not a new destination — the enemy keeps walking.
        return stage != Stage
            || (HeadsForWard && !EqualityComparer<T>.Default.Equals(target, Target));
    }

    /// <summary>
    /// The enemy touched the route: from here on it believes in it, and walks inward from the ward at
    /// <paramref name="index"/>, or straight home if that is -1. True if it did not believe before.
    /// </summary>
    public bool TakeHold(int index)
    {
        if (Stage != RouteStage.Approaching) return false;
        Index = Math.Min(index, Index);
        Stage = Index < 0 ? RouteStage.Home : RouteStage.Following;
        return true;
    }

    /// <summary>
    /// The target reached (or found unreachable): move one ward inward, or onto the last leg home.
    /// One that never touched the route has no leg home and is free instead. Returns true when there
    /// was somewhere to advance from.
    /// </summary>
    public bool Advance()
    {
        if (!HeadsForWard) return false;

        Index--;
        if (Index < 0) Stage = Stage == RouteStage.Following ? RouteStage.Home : RouteStage.Free;
        return true;
    }

    /// <summary>The enemy sees through the route. Returns true if it was on one.</summary>
    public bool Deviate()
    {
        if (!OnRoute) return false;
        Stage = RouteStage.Deviated;
        Index = -1;
        return true;
    }

    /// <summary>
    /// Where the current target sits in the new route — or, if it was lifted, the first ward inward
    /// of it that survived. -1 when nothing inward survived, which means home.
    /// </summary>
    private int Resume(IReadOnlyList<T> route)
    {
        for (int i = Index; i >= 0; i--)
        {
            int found = IndexOf(route, _seen[i]);
            if (found >= 0) return found;
        }

        return -1;
    }

    private static int IndexOf(IReadOnlyList<T> route, T ward)
    {
        for (int i = 0; i < route.Count; i++)
            if (EqualityComparer<T>.Default.Equals(route[i], ward)) return i;
        return -1;
    }
}
