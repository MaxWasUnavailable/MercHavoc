using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;
using Units.ComponentSystem;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The escorted units of the running mission (<see cref="EscortGroup" />): their state, an order to come or wait, a unit
///     destroyed through its health, moved along its way as a stuck one is, or made to take damage again.
/// </summary>
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler.ToggleInvulnerable))]
internal sealed class EscortCommand : ICommand
{
    public string Name => "merc-escort";

    public string Usage => "[status | come | wait | kill <n> | nudge <n> | vulnerable]";

    public string Description => "Shows the escorted units of the running mission, has them come or wait, destroys one, moves one along its way, or makes them take damage again after invulnerable.";

    public string Execute(IReadOnlyList<string> args)
    {
        var group = EscortGroup.All.FirstOrDefault() ?? throw new CommandException("No escorted units in the field");
        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "status")
        {
            case "status":
                return EscortGroup.Status();
            case "come":
            case "wait":
                group.Order(args[0].ToLowerInvariant() == "come");
                return EscortGroup.Status();
            case "kill" when args.Count > 1:
                var unit = Unit(group, args[1]);
                if (unit.Lost || unit.Home)
                    throw new CommandException($"{unit.Name} isn't on its way");
                unit.Vehicle.Health.ApplyDamage(unit.Vehicle.Health._currentHealth + unit.Vehicle.Health._currentArmor + unit.Vehicle.Health._currentShield + 1);
                return $"Destroyed {unit.Name}";
            case "vulnerable":
                foreach (var escorted in group.Units.Where(u => !u.Lost && !u.Home))
                    escorted.Vehicle.Health.ToggleInvulnerable(false);
                return EscortGroup.Status();
            case "nudge" when args.Count > 1:
                return group.Nudge(Number(group, args[1])) ? EscortGroup.Status() : throw new CommandException("That unit isn't on its way");
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    private static EscortGroup.Escortee Unit(EscortGroup group, string number) => group.Units[Number(group, number) - 1];

    private static int Number(EscortGroup group, string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 && number <= group.Units.Count
            ? number
            : throw new CommandException($"No escorted unit {text}; 1 to {group.Units.Count}");
}
