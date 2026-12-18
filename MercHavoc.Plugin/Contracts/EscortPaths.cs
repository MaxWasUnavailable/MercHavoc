using System.Collections.Generic;
using System.Linq;
using AI.Units;
using MercHavoc.Common.Requirements;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The loaded scene's escort paths (<see cref="EscortController._escortPoints" />), the ways of the game's escort missions:
///     each from where its escorted unit stands, where it has one, along its points.
/// </summary>
[RequiresMember(typeof(EscortController), nameof(EscortController._escortPoints))]
[RequiresMember(typeof(EscortController), nameof(EscortController._escorteeBehaviour))]
internal static class EscortPaths
{
    /// <summary>Each escort path's points in its driving order.</summary>
    public static IReadOnlyList<IReadOnlyList<Numerics.Vector2>> All() =>
        Object.FindObjectsByType<EscortController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(Of).ToList();

    private static IReadOnlyList<Numerics.Vector2> Of(EscortController controller)
    {
        var escortee = controller._escorteeBehaviour != null ? controller._escorteeBehaviour : controller.GetComponentInChildren<UnitEscorteeBehaviour>(true);
        var points = (controller._escortPoints ?? []).Where(p => p != null).Select(p => (Vector2)p.position);
        return (escortee != null ? points.Prepend(escortee.transform.position) : points).Select(ScenePlaces.ToVector).ToList();
    }
}
