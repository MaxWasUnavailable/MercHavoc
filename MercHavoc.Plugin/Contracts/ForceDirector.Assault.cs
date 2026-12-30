using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Numerics = System.Numerics;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     <see cref="ForceOrder.Assault" /> steering: with the hunt orders, every few seconds, the units of each assaulting
///     copy are sent (<see cref="Unit.SetTargetPosition" />) to the site of the contract's active protect objectives
///     standing nearest the copy (<see cref="ProtectTarget.AssaultedSites" />), where their perception finds it and they
///     open fire, and its vehicles' goals with them (the variant part); with no site standing they close on the player's
///     unit as hunting units do, and hold a post where they are, kept clear of them, while escorted units stranded at a work objective wait
///     for the player's unit (<see cref="EscortGroup.AnyWaiting" />, <see cref="AssaultAim" />, <c>HoldWhileWaiting</c>), until a
///     site stands again.
/// </summary>
internal sealed partial class ForceDirector
{
    // How far from a site assaulting units are sent.
    private const float AssaultSpread = 10f;

    private sealed partial class Field
    {
        // Where the last assaulting copy entered, or its pod comes down.
        private Vector2? _lastAssault;

        private void NoteAssault(ForceCopy copy, Vector2 at)
        {
            if (copy.Spawn.Order == ForceOrder.Assault)
                _lastAssault = at;
        }

        private void Assault()
        {
            var copies = Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Assault).ToList();
            if (copies.Count == 0)
                return;
            var sites = ProtectTarget.AssaultedSites().Select(ScenePlaces.ToVector).ToList();
            var player = PlayerUnit.Position() is { } p ? ScenePlaces.ToVector(p) : (Numerics.Vector2?)null;
            var waiting = EscortGroup.AnyWaiting;
            foreach (var copy in copies)
            {
                var units = UnitsOf(copy);
                if (Lead(copy, units) is not { } position)
                    continue;
                if (AssaultAim.Target(ScenePlaces.ToVector(position), sites, waiting, player) is not { } target)
                {
                    if (waiting)
                        HoldWhileWaiting(copy, position);
                    continue;
                }

                ReleaseHold(copy.Id);
                var at = ToUnity(target);
                var spread = sites.Count > 0 ? AssaultSpread : HuntSpread;
                foreach (var unit in units)
                    unit.SetTargetPosition(at + Random.insideUnitCircle * spread);
                SteerVehicles(copy, at, spread);
            }
        }
    }
}
