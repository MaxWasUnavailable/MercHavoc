using System;

namespace MercHavoc.Core.Squads;

/// <summary>
///     When each unit of a squad entering a mission by drop pod is called down and out of its pod. Units are placed in
///     order: the main unit first (place 0), then the lancemates, each one <see cref="Stagger" /> after the one before.
///     A unit is out once its pod has fallen and opened.
/// </summary>
/// <param name="FallSeconds">From the call until the pod lands.</param>
/// <param name="OpenSeconds">From the landing until the pod opens.</param>
public sealed record DropPlan(float FallSeconds, float OpenSeconds)
{
    /// <summary>Seconds between the calls of consecutive units.</summary>
    public const float Stagger = 0.6f;

    /// <summary>The smallest scale of a pod against its prefab: pods never shrink below the game's size.</summary>
    public const float MinPodScale = 1f;

    /// <summary>The largest scale of a pod against its prefab.</summary>
    public const float MaxPodScale = 6f;

    /// <summary>Seconds after the drop starts that the unit at <paramref name="place" /> is called down.</summary>
    public float CallAt(int place) => place * Stagger;

    /// <summary>Seconds from a unit's call until it is out of its pod.</summary>
    public float InPodSeconds => FallSeconds + OpenSeconds;

    /// <summary>Seconds after the drop starts that the unit at <paramref name="place" /> is out of its pod.</summary>
    public float OutAt(int place) => CallAt(place) + InPodSeconds;

    /// <summary>
    ///     The scale that makes a pod of <paramref name="podSize" /> as large as a unit of <paramref name="unitSize" />,
    ///     within <see cref="MinPodScale" /> and <see cref="MaxPodScale" />; 1 when the pod's size is unknown.
    /// </summary>
    public static float PodScale(float unitSize, float podSize) =>
        podSize <= 0f ? 1f : Math.Min(MaxPodScale, Math.Max(MinPodScale, unitSize / podSize));
}
