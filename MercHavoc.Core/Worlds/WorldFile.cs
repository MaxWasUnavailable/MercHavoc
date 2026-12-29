using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Maps;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Worlds;

/// <summary>
///     The parsed world file: JSON with a <c>schemaVersion</c>, the sector an outfit <c>start</c>s in, the rules of the
///     <c>war</c> (<see cref="WarRules" />), the <c>encounters</c>' chances (<see cref="EncounterRules" />), the <c>sectors</c> and the <c>legs</c> between them. A sector has an <c>id</c>,
///     <c>name</c>, <c>biome</c>, <c>holder</c> (what factions have as <c>holds</c>), <c>home</c> (true for its holder's),
///     <c>contest</c> (<c>by</c> whom, and the <c>front</c>), a point in each of its <c>areas</c>, its <c>label</c> and
///     <c>stand</c>, and <c>places</c>, each a <c>map</c> or a <c>layout</c> and where it lies (<c>at</c>); its
///     <c>market</c> (<see cref="SectorMarket" />) can have <c>slots</c> by kind and <c>weights</c> by listing. A leg has the two
///     sectors it is <c>between</c>, its <c>days</c>, its <c>way</c> and <c>water</c> (true for one over water, whose <c>way</c> goes from shore to shore). Points are
///     <c>[x, y]</c>. Comments are allowed and unknown fields are errors.
/// </summary>
public sealed class WorldFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    // The kinds of offers as market.json names their slots.
    private static readonly IReadOnlyDictionary<string, ListingKind> SlotKinds = new Dictionary<string, ListingKind>
        { ["units"] = ListingKind.Unit, ["weapons"] = ListingKind.Weapon, ["modules"] = ListingKind.Module, ["pieces"] = ListingKind.Piece };

    private WorldFile(World? world, IReadOnlyList<string> errors)
    {
        World = world;
        Errors = errors;
    }

    /// <summary>The world, or null if the file has problems. A place on a layout there isn't is only left out.</summary>
    public World? World { get; }

    /// <summary>Problems found in the file, each with where it is.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses the <paramref name="json" /> of a world file against <paramref name="factions" /> and the hand-made maps
    ///     <paramref name="layouts" />. Problems are reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static WorldFile Parse(string json, IReadOnlyList<Faction> factions, IReadOnlyList<MapLayout> layouts)
    {
        var holders = factions.Where(f => f.Holds != null).GroupBy(f => f.Holds!).Select(side => new Holder(side.Key, side.ToList())).ToList();
        var left = new List<string>();
        var (world, errors) = ContentLines.Read<FileDto, World>(json, CurrentSchemaVersion, (file, lines) => ToWorld(file, holders, layouts, lines, left));
        return new WorldFile(world, errors.Concat(left).ToList());
    }

    private static World ToWorld(FileDto file, IReadOnlyList<Holder> holders, IReadOnlyList<MapLayout> layouts, ContentLines lines, List<string> left)
    {
        var sectors = (file.Sectors ?? []).Select((dto, i) => ToSector(dto ?? new SectorDto(), $"sectors[{i}]", holders, layouts, lines, left)).ToList();
        lines.Require(sectors.Count > 0, "sectors", "has no sector");
        CheckUnique(sectors.Select(s => s.Id), i => $"sectors[{i}].id", lines);
        CheckUnique(sectors.Select(s => s.Name), i => $"sectors[{i}].name", lines);
        foreach (var twice in sectors.SelectMany(s => s.Places.Select(p => (p.Map, Sector: s.Id))).GroupBy(p => p.Map).Where(g => g.Count() > 1))
            lines.Report("sectors", $"have the map '{twice.Key}' in more than one place: {string.Join(", ", twice.Select(p => p.Sector))}");
        foreach (var (holder, homes) in holders.Select(h => (h, sectors.Count(s => s.Home && s.Holder == h))).Where(h => h.Item2 != 1))
            lines.Report("sectors", $"must have one home of '{holder.Id}', not {homes}");

        var start = sectors.FirstOrDefault(s => s.Id == file.Start);
        lines.Require(start != null, "start", $"must be a sector's id, not '{file.Start}'");
        var legs = (file.Legs ?? []).Select((dto, i) => ToLeg(dto ?? new LegDto(), $"legs[{i}]", sectors, lines)).OfType<WorldLeg>().ToList();
        foreach (var twice in legs.GroupBy(l => string.Join(" and ", new[] { l.From.Id, l.To.Id }.OrderBy(id => id, StringComparer.Ordinal))).Where(g => g.Count() > 1))
            lines.Report("legs", $"join {twice.Key} more than once");
        var war = ToWar(file.War ?? new WarDto(), lines);
        var encounters = file.Encounters == null ? EncounterRules.None : ToEncounters(file.Encounters, lines);
        if (lines.Errors.Count > 0)
            return null!;

        foreach (var (holder, fields) in holders.Select(h => (h, sectors.Count(s => s.Holder == h) + sectors.Count(s => s.Contest?.By == h))).Where(h => h.Item2 > war.Limit))
            lines.Report("sectors", $"have '{holder.Id}' hold and attack {fields}, more than war.limit");
        foreach (var sector in World.Unreached(sectors, legs))
            lines.Report($"sectors[{sectors.IndexOf(sector)}]", $"'{sector.Id}' is reached by no leg from '{sectors[0].Id}'");
        return lines.Errors.Count > 0 ? null! : new World(holders, sectors, legs, start!, war) { Encounters = encounters };
    }

    private static EncounterRules ToEncounters(EncountersDto dto, ContentLines lines)
    {
        foreach (var (name, chance) in new[] { ("travel", dto.Travel), ("arrival", dto.Arrival), ("waiting", dto.Waiting) })
            lines.Require(chance is >= 0 and <= 100, $"encounters.{name}", "must be from 0 to 100");
        lines.Require(dto.Rest >= 1, "encounters.rest", "must be at least 1");
        lines.Require(dto.Again >= 1, "encounters.again", "must be at least 1");
        return new EncounterRules(dto.Travel, dto.Arrival, dto.Waiting, dto.Rest, dto.Again);
    }

    private static WarRules ToWar(WarDto dto, ContentLines lines)
    {
        const int moves = 2 * WarRules.Farthest + 1;
        lines.Require(dto.Moves is { Count: moves } && dto.Moves.All(m => m > 0), "war.moves", $"must be {moves} weights above 0");
        lines.Require(dto.Lean >= 0, "war.lean", "can't be negative");
        lines.Require(dto.Fronts is { Min: >= 0 } fronts && fronts.Max >= fronts.Min, "war.fronts", "must have a min of at least 0 and a max of at least that");
        lines.Require(dto.Opening is >= 1 and < SectorContest.Segments, "war.opening", $"must be from 1 to {SectorContest.Segments - 1}");
        lines.Require(dto.Rest >= 0, "war.rest", "can't be negative");
        lines.Require(dto.Limit >= 1, "war.limit", "must be at least 1");
        lines.Require(dto.Win >= 0, "war.win", "can't be negative");
        return new WarRules(dto.Moves ?? [], dto.Lean, dto.Fronts?.Min ?? 0, dto.Fronts?.Max ?? 0, dto.Opening, dto.Rest, dto.Limit, dto.Win);
    }

    private static Sector ToSector(SectorDto dto, string path, IReadOnlyList<Holder> holders, IReadOnlyList<MapLayout> layouts, ContentLines lines, List<string> left)
    {
        lines.Require(ContentId.IsValid(dto.Id ?? ""), $"{path}.id", $"isn't valid: {ContentId.Rule}");
        lines.Require(!string.IsNullOrWhiteSpace(dto.Name), $"{path}.name", "is missing");
        lines.Require(Sector.Biomes.Contains(dto.Biome ?? ""), $"{path}.biome", $"must be {string.Join(", ", Sector.Biomes)}, not '{dto.Biome}'");
        var holder = ToHolder(dto.Holder, $"{path}.holder", holders, lines);
        var contest = dto.Contest == null ? null : ToContest(dto.Contest, holder, $"{path}.contest", holders, lines);
        lines.Require(contest == null || !dto.Home, $"{path}.contest", "isn't possible: a home never changes hands");
        lines.Require(dto.Areas is { Count: > 0 }, $"{path}.areas", "must have a point in each area of the sector");
        return new Sector(dto.Id ?? "", dto.Name ?? "", dto.Biome ?? "", holder, dto.Home, contest, ToPoints(dto.Areas, $"{path}.areas", lines),
            ToPoint(dto.Label, $"{path}.label", lines), ToPoint(dto.Stand, $"{path}.stand", lines),
            (dto.Places ?? []).Select((place, i) => ToPlace(place ?? new PlaceDto(), $"{path}.places[{i}]", layouts, lines, left)).OfType<SectorPlace>().ToList())
        {
            Market = dto.Market == null ? SectorMarket.Plain : ToMarket(dto.Market, $"{path}.market", lines)
        };
    }

    private static SectorMarket ToMarket(MarketDto dto, string path, ContentLines lines)
    {
        var slots = new Dictionary<ListingKind, int>();
        foreach (var slot in dto.Slots ?? [])
        {
            lines.Require(SlotKinds.TryGetValue(slot.Key, out var kind), $"{path}.slots", $"must be of {string.Join(", ", SlotKinds.Keys)}, not '{slot.Key}'");
            lines.Require(slot.Value >= 0, $"{path}.slots.{slot.Key}", "can't be negative");
            slots[kind] = slot.Value;
        }

        foreach (var weight in dto.Weights ?? [])
            lines.Require(weight.Value >= 0, $"{path}.weights", $"has a weight below 0 for '{weight.Key}'");
        return new SectorMarket(slots, new Dictionary<string, double>(dto.Weights ?? [], StringComparer.OrdinalIgnoreCase));
    }

    private static Holder ToHolder(string? id, string path, IReadOnlyList<Holder> holders, ContentLines lines)
    {
        var holder = holders.FirstOrDefault(h => h.Id == id);
        lines.Require(holder != null, path, $"must be what a faction holds as ({string.Join(", ", holders.Select(h => h.Id))}), not '{id}'");
        return holder!;
    }

    private static SectorContest ToContest(ContestDto dto, Holder? holder, string path, IReadOnlyList<Holder> holders, ContentLines lines)
    {
        var by = ToHolder(dto.By, $"{path}.by", holders, lines);
        if (holder != null && by != null)
            lines.Require(by.IsHostileTo(holder), $"{path}.by", $"must be hostile to '{holder.Id}', which '{by.Id}' isn't");
        lines.Require(dto.Front is >= 1 and < SectorContest.Segments, $"{path}.front", $"must be from 1 to {SectorContest.Segments - 1}");
        return new SectorContest(by!, dto.Front);
    }

    private static SectorPlace? ToPlace(PlaceDto dto, string path, IReadOnlyList<MapLayout> layouts, ContentLines lines, List<string> left)
    {
        var at = ToPoint(dto.At, $"{path}.at", lines);
        lines.Require(string.IsNullOrWhiteSpace(dto.Map) != string.IsNullOrWhiteSpace(dto.Layout), path, "must have either a map or a layout");
        if (string.IsNullOrWhiteSpace(dto.Layout))
            return new SectorPlace(dto.Map ?? "", null, at);
        if (layouts.FirstOrDefault(l => l.Id == dto.Layout) is { } layout)
            return new SectorPlace(layout.Name, layout.Id, at);
        left.Add($"{path}: there is no layout '{dto.Layout}'; its place is left out");
        return null;
    }

    private static WorldLeg? ToLeg(LegDto dto, string path, IReadOnlyList<Sector> sectors, ContentLines lines)
    {
        lines.Require(dto.Days >= 1, $"{path}.days", "must be at least 1");
        var points = ToPoints(dto.Way, $"{path}.way", lines);
        var ends = (dto.Between ?? []).Select(id => sectors.FirstOrDefault(s => s.Id == id)).ToList();
        if (ends.Count == 2 && ends[0] is { } from && ends[1] is { } to && from != to)
            return new WorldLeg(from, to, dto.Days, points) { Water = dto.Water };
        lines.Report($"{path}.between", $"must be the ids of two sectors, not {string.Join(", ", (dto.Between ?? []).Select(id => $"'{id}'").DefaultIfEmpty("none"))}");
        return null;
    }

    private static IReadOnlyList<MapPoint> ToPoints(List<double[]?>? points, string path, ContentLines lines) =>
        (points ?? []).Select((point, i) => ToPoint(point, $"{path}[{i}]", lines)).ToList();

    private static MapPoint ToPoint(double[]? point, string path, ContentLines lines)
    {
        if (point is { Length: 2 })
            return new MapPoint(point[0], point[1]);
        lines.Report(path, "must be a point, [x, y]");
        return default;
    }

    private static void CheckUnique(IEnumerable<string> values, Func<int, string> path, ContentLines lines)
    {
        var seen = new HashSet<string>();
        foreach (var (value, i) in values.Select((value, i) => (value, i)))
            lines.Require(value == "" || seen.Add(value), path(i), $"'{value}' is used twice");
    }

    private sealed class FileDto : ContentDto
    {
        public string? Start { get; set; }
        public WarDto? War { get; set; }
        public EncountersDto? Encounters { get; set; }
        public List<SectorDto?>? Sectors { get; set; }
        public List<LegDto?>? Legs { get; set; }
    }

    private sealed class EncountersDto
    {
        public int Travel { get; set; }
        public int Arrival { get; set; }
        public int Waiting { get; set; }
        public int Rest { get; set; }
        public int Again { get; set; }
    }

    private sealed class WarDto
    {
        public List<int>? Moves { get; set; }
        public int Lean { get; set; }
        public FrontsDto? Fronts { get; set; }
        public int Opening { get; set; }
        public int Rest { get; set; }
        public int Limit { get; set; }
        public int Win { get; set; }
    }

    private sealed class FrontsDto
    {
        public int Min { get; set; }
        public int Max { get; set; }
    }

    private sealed class SectorDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Biome { get; set; }
        public string? Holder { get; set; }
        public bool Home { get; set; }
        public ContestDto? Contest { get; set; }
        public List<double[]?>? Areas { get; set; }
        public double[]? Label { get; set; }
        public double[]? Stand { get; set; }
        public List<PlaceDto?>? Places { get; set; }
        public MarketDto? Market { get; set; }
    }

    private sealed class MarketDto
    {
        public Dictionary<string, int>? Slots { get; set; }
        public Dictionary<string, double>? Weights { get; set; }
    }

    private sealed class ContestDto
    {
        public string? By { get; set; }
        public int Front { get; set; }
    }

    private sealed class PlaceDto
    {
        public string? Map { get; set; }
        public string? Layout { get; set; }
        public double[]? At { get; set; }
    }

    private sealed class LegDto
    {
        public List<string>? Between { get; set; }
        public int Days { get; set; }
        public bool Water { get; set; }
        public List<double[]?>? Way { get; set; }
    }
}
