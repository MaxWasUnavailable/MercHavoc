using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using Numerics = System.Numerics;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Where a duel's squad starts (<see cref="ContractTemplate.DuelType" />): each unit on a spot of its own out of sight
///     of the player's unit and the squadmates (<see cref="HiddenStart" />, <see cref="SightLines" />), on clear ground it
///     can leave for the player's unit. The spots are looked for round the spawn points of the sectors and the wave areas,
///     then over the map's ground. The game units among them join the sector of the spawn point they stand round, or the
///     nearest one's; round a wave area's point, the area's map and radar markers come on as for a wave. The squad holds
///     there for <see cref="HeadStart" /> seconds, fighting what comes to it, before it hunts the player's unit.
/// </summary>
[RequiresMember(typeof(Unit), nameof(Unit._unitPosition))]
internal sealed partial class ForceDirector
{
    // The least room a starting unit has to every side, and the gap between the room of two.
    private const float StartRoom = 5f;
    private const float StartGap = 4f;

    // The points of the map's ground looked at when no spawn point is hidden: how far apart, and from the map's edge.
    private const float GroundStep = 20f;
    private const float GroundMargin = 15f;

    // Seconds the squad holds its start before it hunts, so fast vehicles leave the player time to take a position too.
    private const float HeadStart = 8f;

    // Unity's Random is no fair draw here: the game reseeds it with the clock's milliseconds as units spawn.
    private static readonly System.Random StartDraw = new();

    private sealed partial class Field
    {
        private float _huntFrom;

        private bool StartsHidden => contract.Type == ContractTemplate.DuelType;

        // Spawns the copy's units on hidden spots; null, with a warning, when the map has none for them.
        private int? EnterHidden(ForceCopy copy)
        {
            var (sectors, waves) = Sites();
            var sites = sectors.Concat(waves).ToList();
            if (sites.Count == 0 || PlayerUnit.Position() is not { } player)
                return null;

            var prefabs = copy.Spawn.Groups.Select(Prefab).Where(p => p != null).Select(p => p!).ToList();
            var room = Mathf.Max(StartRoom, PodStrike.CargoSize(prefabs) / 2f);
            var ground = MapBounds.Current is { } map ? map.Grid(GroundStep, GroundMargin) : [];
            var picked = HiddenStart.Pick(sites.Select(s => ToVector(s.Point.transform.position)).ToList(), ground,
                SightLines.PlayerSide().Select(s => ScenePlaces.ToVector(s)).ToList(), copy.Spawn.Groups.Count, 2 * room + StartGap,
                spot => GroundSpots.Clear(ToUnity(spot), room) && GroundSpots.Joined(ToUnity(spot), player),
                (from, to) => SightLines.Open(ToUnity(from), ToUnity(to), room), StartDraw.Next);
            if (picked is not { } start)
            {
                Warn($"Force '{Force.Id}': the map has no hidden start for squad '{copy.Spawn.Squad}' ({copy.Spawn.Groups.Count} unit(s), room {room:0.#})");
                return null;
            }

            var spots = start.Spots.Select(ToUnity).ToList();
            _logger.Info($"Force '{Force.Id}': hidden start of squad '{copy.Spawn.Squad}' at {string.Join(" ", spots.Select(s => $"({s.x:0}, {s.y:0})"))}, room {room:0.#}");
            _huntFrom = Time.time + HeadStart;
            var site = start.Site is { } index ? sites[index] : sites.OrderBy(s => Vector2.Distance(s.Point.transform.position, spots[0])).First();
            return Enter(copy, site, (prefab, place) => PlaceGroup(prefab, spots[place]), spots[0], null, spots,
                start.Site == null ? null : site.Area);
        }

        // Spawns a unit group turned any way with its units' centre, which may lie off the group's own, on the spot.
        private static GameObject PlaceGroup(GameObject prefab, Vector2 spot)
        {
            var turn = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var units = prefab.GetComponentsInChildren<Unit>(true).Where(u => u._unitPosition != null)
                .Select(u => u._unitPosition.transform.position - prefab.transform.position).ToList();
            var centre = units.Count == 0 ? Vector3.zero : units.Aggregate(Vector3.zero, (sum, u) => sum + u) / units.Count;
            return Object.Instantiate(prefab, (Vector3)spot - turn * Quaternion.Inverse(prefab.transform.rotation) * centre, turn);
        }
    }
}
