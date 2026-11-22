using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of an objective with a place on the map (<see cref="ObjectiveSpec.Place" />). The place is the
///     objective's objects, which are the target's <c>Target</c> from the start (so the game gives it a HUD indicator) and
///     hidden until placed: once the objective is active and the player's unit (<see cref="PlayerUnit" />) is in the
///     scene, or after <see cref="PlayerWait" /> seconds, it is picked from the candidates of its placement
///     (<see cref="ScenePlaces" />) and marked on the tac map, radar and HUD.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal abstract class PlacedTarget : ContractTarget
{
    /// <summary>Seconds of mission time to wait for the player's unit before a place is picked without it.</summary>
    internal const float PlayerWait = 15f;

    private bool _placed;

    /// <summary>True once the objective's objects are at their place.</summary>
    public bool IsPlaced => _placed;

    /// <summary>Where the objective's objects are: its place once placed, a recover objective's delivery point once its cargo is carried.</summary>
    public Vector2 Spot => Objects.transform.position;

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        Target = objects;
    }

    /// <inheritdoc />
    protected sealed override ObjectiveInput? Input()
    {
        var player = PlayerUnit.Position();
        if (!_placed && !Place(player))
            return null;
        return Input(player);
    }

    /// <summary>What the objective's check reads from the mission this frame once placed, given the position of the player's unit.</summary>
    protected abstract ObjectiveInput Input(Vector2? player);

    /// <summary>Called once the objective's objects are at their place, before they are shown.</summary>
    protected virtual void Placed(Vector3 place)
    {
    }

    private bool Place(Vector2? player)
    {
        if (player == null && Time.timeSinceLevelLoad < PlayerWait)
        {
            Objects.SetActive(false);
            return false;
        }

        var placement = Objective.Spec!.Place ?? ForcePlacement.Sectors;
        var (candidates, where) = ScenePlaces.Candidates(Objective.Id, placement);
        Vector3 place;
        if (candidates.Count == 0)
        {
            MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}': the map has no place for it; it is placed at the player's unit");
            place = player is { } at ? at : transform.position;
        }
        else
        {
            place = candidates[ObjectivePlaces.Pick(candidates.Select(c => ScenePlaces.ToVector(c)).ToList(), player is { } from ? ScenePlaces.ToVector(from) : null, Seed)];
        }

        Objects.transform.position = place;
        Placed(place);
        Objects.SetActive(true);
        _placed = true;
        MercHavocPlugin.Log.Info($"Objective '{Objective.Id}' placed at {where} ({place.x:0}, {place.y:0})" +
                                 (player is { } unit ? $", offset ({place.x - unit.x:0}, {place.y - unit.y:0}) from the player's unit" : ""));
        return true;
    }
}
