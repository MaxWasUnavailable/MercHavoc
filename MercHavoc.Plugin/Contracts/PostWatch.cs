using AI.Units;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Keeps a holding unit group (<see cref="ForceOrder.Hold" />, or one holding while stranded escorted units wait) from
///     being called away from its post. Units raise alerts
///     (<see cref="AI_LocationAlerter.OnTargetDetected" />) that every detector in reach answers by going for their target:
///     an escorted unit does every 10 s while it drives, out to 200 units. The group's detectors hear only those whose
///     target is within <see cref="GuardPosts.Outer" /> of the post. What they see, or who hits them, they fight as ever.
/// </summary>
[Feature(ForceDirector.FeatureName)]
[RequiresMember(typeof(UnitDetector), nameof(UnitDetector.HandleAlertTarget))]
internal sealed class PostWatch : MonoBehaviour
{
    private UnitDetector[] _detectors = [];
    private Transform? _post;

    /// <summary>Has <paramref name="group" /> hear only what is at <paramref name="post" />.</summary>
    public static void Keep(GameObject group, Transform post)
    {
        var watch = group.AddComponent<PostWatch>();
        watch._post = post;
        watch._detectors = group.GetComponentsInChildren<UnitDetector>(true);
        foreach (var detector in watch._detectors)
            AI_LocationAlerter.OnTargetDetected -= detector.HandleAlertTarget;
    }

    /// <summary>Has <paramref name="group" /> hear every alert again.</summary>
    public static void Release(GameObject group)
    {
        if (!group.TryGetComponent<PostWatch>(out var watch))
            return;
        foreach (var detector in watch._detectors)
        {
            if (detector == null)
                continue;
            AI_LocationAlerter.OnTargetDetected -= detector.HandleAlertTarget;
            if (detector.isActiveAndEnabled)
                AI_LocationAlerter.OnTargetDetected += detector.HandleAlertTarget;
        }

        Destroy(watch);
    }

    private void OnEnable() => AI_LocationAlerter.OnTargetDetected += Hear;

    private void OnDisable() => AI_LocationAlerter.OnTargetDetected -= Hear;

    private void Hear(GameObject target, Vector2 location, float maxDistance, bool globalAlert, bool requireLOS)
    {
        if (target == null || _post == null || Vector2.Distance(target.transform.position, _post.position) > GuardPosts.Outer)
            return;
        foreach (var detector in _detectors)
            if (detector != null && detector.isActiveAndEnabled)
                detector.HandleAlertTarget(target, location, maxDistance, globalAlert, requireLOS);
    }
}
