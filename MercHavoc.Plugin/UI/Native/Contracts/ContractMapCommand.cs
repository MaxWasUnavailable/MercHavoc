using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The <c>merc-map</c> command: lists the strategic map's pins and offers, and presses a pin. Rows, their Details and the
///     sorting are pressed with <c>ui click</c>.
/// </summary>
internal sealed class ContractMapCommand : ICommand
{
    public string Name => "merc-map";

    public string Usage => "[pin <n> | none]";

    public string Description => "Lists the pins on the strategic map and the offers beside it as sorted, selects the offer of pin n, or selects none.";

    public string Execute(IReadOnlyList<string> args)
    {
        try
        {
            switch (args.Count > 0 ? args[0].ToLowerInvariant() : "")
            {
                case "":
                    return Describe();
                case "pin":
                    var pin = Pin(args);
                    ContractBoardMap.Select(pin.Contract.Id);
                    return $"Selected '{pin.Contract.Name}'";
                case "none":
                    ContractBoardMap.Select(null);
                    return "Selected none";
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
            $"{i}: {p.Contract.Map} at ({p.At.X:0},{p.At.Y:0}), box at ({p.Box.Center.X:0},{p.Box.Center.Y:0})");
        var offers = ContractBoardMap.Offers.Select(o =>
            $"{o.Contract.Name}, D{o.Contract.Difficulty}, {o.Contract.Pay}, {o.TravelDays}+{o.Contract.Days} days{(o.Contract.Id == ContractBoardMap.SelectedId ? " (selected)" : "")}");
        return $"Pins:\n{string.Join("\n", pins)}\nOffers:\n{string.Join("\n", offers)}";
    }

    private static OfferPin Pin(IReadOnlyList<string> args) =>
        args.Count > 1 && int.TryParse(args[1], out var index) && index >= 0 && index < ContractBoardMap.Pins.Count
            ? ContractBoardMap.Pins[index]
            : throw new CommandException($"Give an index; the map shows {ContractBoardMap.Pins.Count} pin(s).");
}
