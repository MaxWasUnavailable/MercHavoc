using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     <see cref="ForceOrder.Assault" /> steering: with the hunt orders, every few seconds, the units of each assaulting
///     copy are sent (<see cref="Unit.SetTargetPosition" />) to the site of the contract's active protect objectives
///     standing nearest the copy (<see cref="ProtectTarget.AssaultedSites" />), where their perception finds it and they
///     open fire, and its vehicles' goals with them (the variant part); with no site standing they close on the player's
///     unit as hunting units do.
/// </summary>
internal sealed partial class ForceDirector
{
    // How far from a site assaulting units are sent.
    private const float AssaultSpread = 10f;

    private sealed partial class Field
    {
        private void Assault()
        {
            var copies = Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Assault).ToList();
            if (copies.Count == 0)
                return;
            var sites = ProtectTarget.AssaultedSites().ToList();
            var player = PlayerUnit.Position();
            foreach (var copy in copies)
            {
                var units = (_groups.TryGetValue(copy.Id, out var groups) ? groups.Where(Alive) : [])
                    .SelectMany(g => g.GetComponentsInChildren<Unit>())
                    .Where(u => u._unitPosition != null)
                    .ToList();
                var vehicles = Vehicles(copy).ToList();
                Vector2? from = units.Count > 0 ? units[0]._unitPosition.transform.position : vehicles.Count > 0 ? vehicles[0].Position : null;
                if (from is not { } position)
                    continue;
                var target = sites.Count > 0 ? sites.OrderBy(s => Vector2.Distance(s, position)).First() : player;
                var spread = sites.Count > 0 ? AssaultSpread : HuntSpread;
                if (target is not { } at)
                    continue;
                foreach (var unit in units)
                    unit.SetTargetPosition(at + Random.insideUnitCircle * spread);
                SteerVehicles(copy, at, spread);
            }
        }
    }
}
