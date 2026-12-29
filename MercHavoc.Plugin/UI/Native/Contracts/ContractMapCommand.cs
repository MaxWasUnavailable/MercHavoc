using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using MercHavoc.Common.Commands;
using Newtonsoft.Json;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The <c>merc-map</c> command: lists the strategic map's pins and offers, and presses a pin. Rows, their Details and the
///     sorting are pressed with <c>ui click</c>.
/// </summary>
internal sealed class ContractMapCommand : ICommand
{
    public string Name => "merc-map";

    public string Usage => "[pin <n> | none | outlines]";

    public string Description =>
        "Lists the pins on the strategic map and the offers beside it as sorted, selects the offer of pin n, or selects none. " +
        "'outlines' writes the map's size and the points of its coasts and borders to dumps/map-outlines.json.";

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
                case "outlines":
                    return DumpOutlines();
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

    private static string DumpOutlines()
    {
        var crosshair = ContractBoardMap.Crosshair;
        if (crosshair == null)
            throw new CommandException("There is no strategic map here.");
        var frame = (RectTransform)crosshair.transform;
        var lines = SectorFills.Outlines(frame);
        var directory = Path.Combine(Paths.ConfigPath, "MercHavoc", "dumps");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "map-outlines.json");
        File.WriteAllText(path, JsonConvert.SerializeObject(new { size = new[] { frame.rect.width, frame.rect.height }, lines }));
        return $"Wrote {lines.Count} outline(s) to {path}";
    }

    private static OfferPin Pin(IReadOnlyList<string> args) =>
        args.Count > 1 && int.TryParse(args[1], out var index) && index >= 0 && index < ContractBoardMap.Pins.Count
            ? ContractBoardMap.Pins[index]
            : throw new CommandException($"Give an index; the map shows {ContractBoardMap.Pins.Count} pin(s).");
}
