using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>How far units and buildings of the game reach, by their colliders.</summary>
internal static class HullReach
{
    /// <summary>The reach of a thing without a solid collider, and the least of any.</summary>
    private const float Least = 2f;

    /// <summary>
    ///     How far the box round the solid colliders of <paramref name="thing" /> on <paramref name="layers" /> reaches from
    ///     <paramref name="from" />: the mean of its half sides, and how far its middle is off.
    /// </summary>
    public static float Of(GameObject thing, Vector2 from, int layers)
    {
        Bounds? around = null;
        foreach (var collider in thing.GetComponentsInChildren<Collider2D>())
        {
            if (collider.isTrigger || ((1 << collider.gameObject.layer) & layers) == 0)
                continue;
            var bounds = around ?? collider.bounds;
            bounds.Encapsulate(collider.bounds);
            around = bounds;
        }

        return around is { } box ? Mathf.Max(Least, (box.extents.x + box.extents.y) / 2 + ((Vector2)box.center - from).magnitude) : Least;
    }
}
