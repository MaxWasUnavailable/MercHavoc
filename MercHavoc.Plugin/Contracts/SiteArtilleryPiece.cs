using AI.Units;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     A site artillery piece's root: the spot it was placed on and its artillery's shots so far. It holds the piece on
///     its spot: a <see cref="UnitBrain" /> reads its pathing speed into <see cref="UnitBrain._defaultMoveSpeed" /> in its
///     <c>Start</c> and stops its follower while that speed, times its move behaviours' modifiers, is 0.5 or less, so the
///     speed is set to 0 once its brains have started; and its bodies' positions are frozen, so its own recoil and the hits it takes don't push it.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(UnitBrain), nameof(UnitBrain._defaultMoveSpeed))]
internal sealed class SiteArtilleryPiece : MonoBehaviour
{
    private UnitBrain[] _brains = [];

    /// <summary>The spot the piece was placed on.</summary>
    public Vector2 Spot { get; private set; }

    /// <summary>The shots its artillery has fired.</summary>
    public int Shots { get; private set; }

    /// <summary>Marks the piece placed on <paramref name="spot" />.</summary>
    public void Place(Vector2 spot)
    {
        Spot = spot;
        _brains = GetComponentsInChildren<UnitBrain>(true);
        foreach (var body in GetComponentsInChildren<Rigidbody2D>(true))
            body.constraints |= RigidbodyConstraints2D.FreezePosition;
    }

    /// <summary>Counts one shot of its artillery.</summary>
    public void CountShot() => Shots++;

    // On the piece's first frame, after its brains' Start (every Start of an activation runs before its first Update).
    private void Update()
    {
        foreach (var brain in _brains)
            if (brain != null)
                brain._defaultMoveSpeed = 0f;
        _brains = [];
    }
}
