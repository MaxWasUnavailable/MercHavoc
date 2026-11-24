using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Comms;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Comms;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Commands;

/// <summary>The comms lines (<see cref="MissionComms" />): listing, trying out, checking and rereading them.</summary>
internal sealed class CommsCommand : ICommand
{
    private const string ContractKey = "contract";

    public string Name => "comms";

    public string Usage => "[list [event]] | say <file>:<row> [key=value ...] | preview <event> [key=value ...] | fire <event> [key=value ...] | log | check | reload";

    public string Description =>
        "Lists the comms lines; says one in the box; shows the lines in an event's draw with their weights; raises an event in the running " +
        "mission whatever its chance; shows what became of the mission's events; checks the files; reads them again. Lines are filled from the " +
        "running contract's mission, else from a board contract (contract=<n>, default 0); other keys change what they find; a value can have spaces.";

    public string Execute(IReadOnlyList<string> args)
    {
        try
        {
            return (args.Count > 0 ? args[0].ToLowerInvariant() : "list") switch
            {
                "list" => List(args.Count > 1 ? Event(args[1]) : null),
                "say" when args.Count > 1 => Say(args),
                "preview" when args.Count > 1 => Preview(args),
                "fire" when args.Count > 1 => Fire(args),
                "log" => Log(),
                "check" => Report(CommsLibrary.Read()),
                "reload" => Reload(),
                _ => throw new CommandException($"Usage: {Name} {Usage}")
            };
        }
        catch (InvalidOperationException e)
        {
            throw new CommandException(e.Message);
        }
    }

    private static string List(CommsEvent? only)
    {
        var lines = Content().Lines.Where(l => only == null || l.Event == only).ToList();
        return Joined(lines.Select(l => $"{l.Event.Name} | {l.Source} | {l.When} | {string.Join(" / ", l.Messages.Select(m => $"{m.Speaker}: {m.Text}"))}"), "no lines");
    }

    private static string Say(IReadOnlyList<string> args)
    {
        var line = Content().Lines.FirstOrDefault(l => l.Source == args[1]) ?? throw new CommandException($"No line at {args[1]}; see comms list");
        var spoken = Content().Fill(line, Situation(args)) ?? throw new CommandException($"A placeholder of '{line.Text}' has no value; give it as key=value");
        if (!MissionComms.IsAvailable || !MissionComms.Say(spoken))
            throw new CommandException("There is no comms box");
        return MissionComms.Text(spoken);
    }

    private static string Preview(IReadOnlyList<string> args)
    {
        var candidates = Content().Candidates(Event(args[1]), Situation(args));
        return Joined(candidates.Select(c => $"{c.Line.Weight} | {c.Line.Source} | {MissionComms.Text(c)}"), "no line is in the draw");
    }

    private static string Fire(IReadOnlyList<string> args)
    {
        var @event = Event(args[1]);
        MissionComms.Fire(@event, situation => Changed(situation, args));
        return $"Raised {@event.Name}; see comms log";
    }

    private static string Log() => Joined(MissionComms.Log
        .Select(e => $"{Seconds(e.Raised)} {e.Event.Name}: {e.Outcome}{(e.Time > e.Raised ? $" after {Seconds(e.Time - e.Raised)}" : "")}{(e.Line is { } line ? $" {line.Source}" : "")}")
        .Concat(MissionComms.Waiting.Select(w => $"{Seconds(w.Raised)} {w.Event.Name}: waiting")), "no events");

    private static string Seconds(double seconds) => $"{seconds.ToString("0.0", CultureInfo.InvariantCulture)}s";

    private static string Reload()
    {
        CommsLibrary.Load();
        MissionComms.UseContent();
        return Report((CommsLibrary.Content, CommsLibrary.Problems));
    }

    private static string Report((CommsContent? Content, IReadOnlyList<string> Problems) read) =>
        string.Join("\n", read.Problems.Append(read.Content is { } content ? $"{content.Lines.Count} line(s), {read.Problems.Count} problem(s)" : "no comms"));

    private static CommsSituation Situation(IReadOnlyList<string> args)
    {
        if (!OutfitSession.IsActive)
            throw new CommandException("Filling lines needs a loaded outfit");
        var number = Pairs(args).Where(p => p.Key == ContractKey).Select(p => p.Value).FirstOrDefault();
        if (number == null && MissionComms.Situation() is { } running)
            return Changed(running, args);
        var contract = int.TryParse(number ?? "0", out var index) ? OutfitContracts.Board().ElementAtOrDefault(index) : null;
        var situation = contract == null ? throw new CommandException($"No contract {number} on the board") : MissionComms.Situation(contract);
        return Changed(situation ?? throw new CommandException("The contract content is unavailable"), args);
    }

    private static CommsSituation Changed(CommsSituation situation, IReadOnlyList<string> args) =>
        Pairs(args).Where(p => p.Key != ContractKey).Aggregate(situation, (current, pair) =>
            current.With(pair.Key, pair.Value) ?? throw new CommandException($"No key and value {pair.Key}={pair.Value}"));

    // The arguments after the first two; one without a key goes on with the value before it.
    private static IReadOnlyList<(string Key, string Value)> Pairs(IReadOnlyList<string> args)
    {
        var pairs = new List<(string Key, string Value)>();
        foreach (var arg in args.Skip(2))
        {
            if (arg.Split(['='], 2) is [var key, var value])
                pairs.Add((key, value));
            else if (pairs.Count > 0)
                pairs[pairs.Count - 1] = (pairs[pairs.Count - 1].Key, $"{pairs[pairs.Count - 1].Value} {arg}");
            else
                throw new CommandException($"'{arg}' is not key=value");
        }

        return pairs;
    }

    private static CommsEvent Event(string name) =>
        CommsEvent.Find(name) ?? throw new CommandException($"No event '{name}'; one of {string.Join(", ", CommsEvent.All.Select(e => e.Name))}");

    private static CommsContent Content() =>
        CommsLibrary.Content ?? throw new CommandException($"The comms content is unavailable; see the log for {CommsFile.FolderName}/");

    private static string Joined(IEnumerable<string> lines, string none) => string.Join("\n", lines.DefaultIfEmpty(none));
}
