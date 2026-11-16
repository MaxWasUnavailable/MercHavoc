using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The <c>merc-map</c> command: lists the strategic map's contract pins and the open region popup's contracts,
///     presses a pin, and hovers or leaves a popup row as the pointer would. Rows are selected and accepted with
///     <c>ui click</c>.
/// </summary>
internal sealed class ContractMapCommand : ICommand
{
    public string Name => "merc-map";

    public string Usage => "[pin <n> | hover <n> | leave]";

    public string Description =>
        "Lists the contract pins on the strategic map and the contracts of the open region popup, presses pin n, or hovers " +
        "or leaves popup row n as the pointer would.";

    public string Execute(IReadOnlyList<string> args)
    {
        try
        {
            switch (args.Count > 0 ? args[0].ToLowerInvariant() : "")
            {
                case "":
                    return Describe();
                case "pin":
                    ContractBoardMap.OpenPin(Index(args));
                    return $"Pressed pin {Index(args)}";
                case "hover":
                    var contract = ContractPopup.Contracts.ElementAtOrDefault(Index(args)) ??
                                   throw new CommandException($"The popup lists {ContractPopup.Contracts.Count()} contract(s).");
                    ContractPopup.Hover(contract.Id);
                    return $"Hovering '{contract.Name}'";
                case "leave":
                    ContractPopup.Unhover();
                    return "Left the hovered row";
                default:
                    throw new CommandException($"Usage: {Name} {Usage}");
            }
        }
        catch (InvalidOperationException e)
        {
            throw new CommandException(e.Message);
        }
    }

    private static string Describe()
    {
        var pins = ContractBoardMap.Pins.Select((p, i) =>
            $"{i}: {p.Map} at ({p.Location.X:0},{p.Location.Y:0}){(p.Position == p.Location ? "" : $" drawn at ({p.Position.X:0},{p.Position.Y:0})")}, contracts {string.Join(", ", p.Contracts)}");
        var rows = ContractPopup.Contracts.Select((c, i) => $"{i}: {c.Name}{(c.Id == ContractPopup.SelectedId ? " (selected)" : "")}");
        return $"Pins:\n{string.Join("\n", pins)}\nPopup:\n{string.Join("\n", rows)}";
    }

    private static int Index(IReadOnlyList<string> args) =>
        args.Count > 1 && int.TryParse(args[1], out var index) ? index : throw new CommandException("Give an index.");
}
