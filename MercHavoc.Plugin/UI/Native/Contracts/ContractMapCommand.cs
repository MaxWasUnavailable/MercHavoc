using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Worlds;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The <c>merc-map</c> command: lists the strategic map's contract pins and the open region popup's contracts,
///     presses a pin, hovers or leaves a popup row as the pointer would, and shows a sector with other holders. Rows are
///     selected and accepted with <c>ui click</c>.
/// </summary>
internal sealed class ContractMapCommand : ICommand
{
    public string Name => "merc-map";

    public string Usage => "[pin <n> | hover <n> | leave | hold <sector> <holder> [<attacker> <front>]]";

    public string Description =>
        "Lists the contract pins on the strategic map and the contracts of the open region popup, presses pin n, hovers " +
        "or leaves popup row n as the pointer would, or shows a sector held, and attacked, by others until the menu is left.";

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
                case "hold" when args.Count is 3 or 5:
                    return Hold(args);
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

    private static string Hold(IReadOnlyList<string> args)
    {
        var world = OutfitWorld.World;
        var sector = world.Sector(args[1]) ?? throw new CommandException($"No sector '{args[1]}'");
        SectorContest? contest = null;
        if (args.Count == 5)
            contest = int.TryParse(args[4], out var front) && front is > 0 and < SectorContest.Segments
                ? new SectorContest(Holder(args[3]), front)
                : throw new CommandException($"The front is from 1 to {SectorContest.Segments - 1}.");
        ContractBoardMap.Preview(sector.Id, new SectorState(sector, Holder(args[2]), contest));
        return $"The map shows {sector.Name} held by {Holder(args[2]).Label}{(contest == null ? "" : $", attacked by {contest.By.Label}")} until the menu is left";

        Holder Holder(string id) => world.Holders.FirstOrDefault(h => h.Id == id) ??
                                    throw new CommandException($"No holder '{id}'; there are {string.Join(", ", world.Holders.Select(h => h.Id))}");
    }

    private static int Index(IReadOnlyList<string> args) =>
        args.Count > 1 && int.TryParse(args[1], out var index) ? index : throw new CommandException("Give an index.");
}
