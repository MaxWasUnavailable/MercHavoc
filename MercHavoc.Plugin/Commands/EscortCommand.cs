using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Plugin.Contracts;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The escorted units of the running mission (<see cref="EscortGroup" />): their state and where the player's unit is, an order to come or wait, a unit
///     destroyed through its health, moved along its way as a stuck one is, or made to take damage again. <c>ride</c> has the
///     player's unit move along with the first one on its way.
/// </summary>
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler.ToggleInvulnerable))]
internal sealed class EscortCommand : ICommand
{
    public string Name => "merc-escort";

    public string Usage => "[status | come | wait | kill <n> | nudge <n> | vulnerable | ride (<dx> <dy> | off)]";

    public string Description => "Shows the escorted units of the running mission, has them come or wait, destroys one, moves one along its way, makes them take damage again after invulnerable, or keeps the player's unit at an offset from the first one on its way.";

    // The ride and the group it runs on, which is gone with its mission.
    private (EscortGroup Group, Coroutine Routine)? _ride;

    public string Execute(IReadOnlyList<string> args)
    {
        var group = EscortGroup.All.FirstOrDefault() ?? throw new CommandException("No escorted units in the field");
        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "status")
        {
            case "status":
                return Report();
            case "come":
            case "wait":
                group.Order(args[0].ToLowerInvariant() == "come");
                return Report();
            case "kill" when args.Count > 1:
                var unit = Unit(group, args[1]);
                if (unit.Lost || unit.Home)
                    throw new CommandException($"{unit.Name} isn't on its way");
                unit.Vehicle.Health.ApplyDamage(unit.Vehicle.Health._currentHealth + unit.Vehicle.Health._currentArmor + unit.Vehicle.Health._currentShield + 1);
                return $"Destroyed {unit.Name}";
            case "vulnerable":
                foreach (var escorted in group.Units.Where(u => !u.Lost && !u.Home))
                    escorted.Vehicle.Health.ToggleInvulnerable(false);
                return Report();
            case "nudge" when args.Count > 1:
                return group.Nudge(Number(group, args[1])) ? Report() : throw new CommandException("That unit isn't on its way");
            case "ride" when args.Count > 1:
                if (_ride is { } ride && ride.Group != null)
                    ride.Group.StopCoroutine(ride.Routine);
                _ride = args.Count > 2 ? (group, group.StartCoroutine(Ride(group, new Vector2(Offset(args[1]), Offset(args[2]))))) : null;
                return Report();
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    // Keeps the player's unit at the offset from the first escorted unit on its way.
    private static IEnumerator Ride(EscortGroup group, Vector2 offset)
    {
        while (PlayerUnit.Body() is { } body && body != null && group.Units.FirstOrDefault(u => !u.Lost && !u.Home) is { } first)
        {
            body.position = first.Position + offset;
            body.linearVelocity = Vector2.zero;
            yield return new WaitForFixedUpdate();
        }
    }

    private static float Offset(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var offset) ? offset : throw new CommandException($"'{text}' is not a number");

    // The groups' state and where the player's unit is.
    private static string Report() =>
        EscortGroup.Status() + (PlayerUnit.Position() is { } at ? $"; player's unit at ({at.x:0}, {at.y:0})" : "; no player's unit");

    private static EscortGroup.Escortee Unit(EscortGroup group, string number) => group.Units[Number(group, number) - 1];

    private static int Number(EscortGroup group, string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 && number <= group.Units.Count
            ? number
            : throw new CommandException($"No escorted unit {text}; 1 to {group.Units.Count}");
}
