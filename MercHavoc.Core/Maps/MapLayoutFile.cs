using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Maps;

/// <summary>
///     The parsed layout files, one hand-made map per file (<see cref="MapLayout" />), read against the shells
///     (<see cref="MapShell" />). Points are <c>[x, y]</c>. Comments are allowed and unknown fields are errors. A file with
///     problems leaves out only its layout.
/// </summary>
public sealed class MapLayoutFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>The least width and height of a map.</summary>
    public const int MinSize = 300;

    /// <summary>The most width and height of a map: the game's A* graphs are no larger.</summary>
    public const int MaxSize = 700;

    /// <summary>The largest scale of a piece.</summary>
    public const float MaxScale = 10f;

    /// <summary>How far the light of a lamp can reach.</summary>
    public const float MaxLampSize = 20f;

    /// <summary>How far from the map's edge enemies enter: their groups appear up to about 20 from their spawn point.</summary>
    public const float EntryMargin = 30f;

    // How far from their spawn point a group of enemies appears.
    private const float GroupReach = 20f;

    // How far beyond the map's edge its terrain reaches.
    private const float TerrainMargin = 20f;

    private static readonly Regex Colour = new(@"^#[0-9A-Fa-f]{6}\z");

    private MapLayoutFile(IReadOnlyList<MapLayout> layouts, IReadOnlyList<string> errors)
    {
        Layouts = layouts;
        Errors = errors;
    }

    /// <summary>The layouts without problems, in file order, with their compounds unfolded.</summary>
    public IReadOnlyList<MapLayout> Layouts { get; }

    /// <summary>Problems found in the files, each naming its file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses the layout files <paramref name="files" />, as (name, JSON) pairs in the order given, against
    ///     <paramref name="shells" />. Problems are reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static MapLayoutFile Parse(IEnumerable<(string Source, string Json)> files, MapShellFile shells)
    {
        var layouts = new List<MapLayout>();
        var errors = new List<string>();
        foreach (var (source, json) in files)
        {
            var problems = new List<string>();
            if (Read(json, problems) is { } layout)
            {
                problems.AddRange(Check(layout, shells.Shells, json));
                problems.AddRange(CheckWrecks(layout, shells.Units).Concat(CheckLamps(layout, json)).Select(p => $"line {MapJson.LineOf(json, p.Path)}: {p.Problem}"));
                if (layouts.Any(l => l.Id == layout.Id))
                    problems.Add($"the id '{layout.Id}' is used twice");
                if (problems.Count == 0)
                    layouts.Add(layout);
            }

            errors.AddRange(problems.Select(p => $"{source}: {p}"));
        }

        return new MapLayoutFile(layouts, errors);
    }

    private static MapLayout? Read(string json, List<string> problems)
    {
        var errors = new List<string>();
        if (MapJson.Read<MapLayout>(json, errors) is not { } layout)
            problems.Add($"invalid layout: {errors[0]}");
        else if (layout.SchemaVersion != CurrentSchemaVersion)
            problems.Add($"unsupported layout schemaVersion {layout.SchemaVersion}; expected {CurrentSchemaVersion}");
        else
            return layout.Unfolded();
        return null;
    }

    private static IEnumerable<string> Check(MapLayout layout, IReadOnlyDictionary<string, MapShell> shells, string json)
    {
        if (!ContentId.IsValid(layout.Id))
            yield return ContentId.Rule;
        if (string.IsNullOrWhiteSpace(layout.Name))
            yield return "the name is missing";
        if (layout.Width is < MinSize or > MaxSize || layout.Height is < MinSize or > MaxSize)
            yield return $"width and height must be from {MinSize} to {MaxSize}";
        if (!Colour.IsMatch(layout.Ground) || !Colour.IsMatch(layout.Road))
            yield return "ground and road must be colours as #RRGGBB";
        foreach (var problem in CheckPieces(layout, shells, json).Concat(CheckParts(layout, json)).Concat(CheckPlaces(layout, json)).Concat(CheckSectors(layout)))
            yield return problem;
    }

    // What a problem with a stretch of water calls it.
    private static string Name(MapWater water, string json) => $"water '{water.Id}'{MapJson.LineOf(json, "water", water.Id, "id")}";

    private static IEnumerable<string> CheckPieces(MapLayout layout, IReadOnlyDictionary<string, MapShell> shells, string json)
    {
        if (!shells.TryGetValue(layout.Shell, out var shell))
            return [$"unknown shell '{layout.Shell}'"];

        return layout.Pieces.Select(p => p.Name).Concat(layout.Buildings.Select(b => b.Template)).Distinct().Where(n => !shell.HasPiece(n))
            .Select(n => $"the shell '{layout.Shell}' has no piece '{n}'{MapJson.LineOf(json, "", n, "name", "template")}")
            .Concat(layout.Lines.Select(l => l.Name).Distinct().Where(n => !shell.Lines.Contains(n)).Select(n => $"the shell '{layout.Shell}' has no line '{n}'"))
            .Concat(layout.Buildings.SelectMany(b => b.Tiles()).Distinct().Where(n => !shell.Tiles.Contains(n)).Select(n => $"the shell '{layout.Shell}' has no tile '{n}'"))
            .Concat(layout.Guns.Select(g => g.Name).Distinct().Where(n => !layout.Imports.ContainsKey(n)).Select(n => $"gun '{n}' isn't imported"))
            .Concat(layout.Imports.Keys.Where(n => layout.Guns.All(g => g.Name != n)).Select(n => $"import '{n}' isn't used"))
            .Concat(layout.Imports.Where(i => i.Value == layout.Shell).Select(i => $"import '{i.Key}' is of the shell itself"));
    }

    private static IEnumerable<string> CheckParts(MapLayout layout, string json)
    {
        foreach (var water in layout.Water.Where(w => w.Points.Distinct().Count() < 3))
            yield return $"{Name(water, json)} needs three points or more";
        foreach (var rock in layout.Rocks.Where(r => r.Points.Distinct().Count() < 3 || r.Round is < 0 or > 1))
            yield return $"rock '{rock.Id}' needs three points or more and a round from 0 to 1";
        foreach (var line in layout.Lines.Where(l => l.Points.Count < (l.Closed ? 3 : 2) || l.Width <= 0))
            yield return $"line '{line.Id}' needs two points or more, three when it is closed, and a width above 0";
        foreach (var piece in layout.Pieces.Where(p => p.Scale is <= 0 or > MaxScale))
            yield return $"piece '{piece.Id}' needs a scale above 0, up to {MaxScale}";
        foreach (var building in layout.Buildings)
        {
            if (building.Cell <= 0 || building.Cell % 0.25f != 0)
                yield return $"building '{building.Id}' needs a cell of whole wall tiles of 0.25";
            if (building.Legend.Any(l => l.Key.Length != 1 || !MapBuilding.Kinds.Any(k => l.Value.StartsWith(k + ":", StringComparison.Ordinal))))
                yield return $"building '{building.Id}': a legend entry is a character and {string.Join(", ", MapBuilding.Kinds)}, a colon and a tile";
            if (building.Size.Count > 0)
            {
                if (building.Size.Count != 2 || building.Size.Any(s => s <= 0) || building.Rows.Count > 0 || building.Legend.Count != 1)
                    yield return $"building '{building.Id}': size is a width and a height, with one legend entry and without rows";
            }
            else if (building.Rows.Count == 0 || building.Rows.Any(r => r.Any(c => c != ' ' && !building.Legend.ContainsKey(c.ToString()))))
                yield return $"building '{building.Id}' needs rows of spaces and its legend's characters";
            if (building.Size.Any(s => s > MaxSize) || building.Rows.Count * building.Cell > MaxSize || building.Rows.Any(r => r.Length * building.Cell > MaxSize))
                yield return $"building '{building.Id}' is larger than any map";
        }

        var terrain = new MapExtent(new Vector2(-TerrainMargin), new Vector2(layout.Width + TerrainMargin, layout.Height + TerrainMargin));
        var parts = layout.Rocks.SelectMany(r => r.Points.Select(p => ($"rock '{r.Id}'", p)))
            .Concat(layout.Water.SelectMany(w => w.Points.Where(p => !terrain.Contains(p)).Select(p => (Name(w, json), p))))
            .Concat(layout.Lines.SelectMany(l => l.Points.Select(p => ($"line '{l.Id}'", p))))
            .Concat(layout.Pieces.Select(p => ($"piece '{p.Id}'", p.At())))
            .Concat(layout.Buildings.Select(b => ($"building '{b.Id}'", b.At())));
        foreach (var (what, at) in parts.Where(p => !terrain.Contains(p.Item2)))
            yield return FormattableString.Invariant($"{what} ({at.X}, {at.Y}) is off the map");
    }

    // Each problem with where in the file it is.
    private static IEnumerable<(string Path, string Problem)> CheckWrecks(MapLayout layout, IReadOnlyDictionary<string, MapUnit> units)
    {
        var map = new MapExtent(Vector2.Zero, new Vector2(layout.Width, layout.Height));
        foreach (var (wreck, i) in layout.Wrecks.Select((w, i) => (w, i)))
        {
            var (path, name) = ($"wrecks[{i}]", $"wreck '{wreck.Id}'");
            if (!map.Contains(wreck.At()))
                yield return (path, FormattableString.Invariant($"{name} ({wreck.X}, {wreck.Y}) is off the map"));
            if (wreck.Burn is < 0 or > 1)
                yield return ($"{path}.burn", $"{name} needs a burn from 0 to 1");
            if (!Colour.IsMatch(wreck.Tint))
                yield return ($"{path}.tint", $"{name} needs a tint as #RRGGBB");
            if (!units.TryGetValue(wreck.Unit, out var unit))
            {
                yield return (path, $"{name} is of unknown unit '{wreck.Unit}'");
                continue;
            }

            foreach (var (part, at) in wreck.Without.Select((p, n) => (p, $"{path}.without[{n}]")).Concat(wreck.Moved.Select((p, n) => (p.Part, $"{path}.moved[{n}]"))))
                if (!unit.Parts.Contains(part))
                    yield return (at, $"{name}: the {wreck.Unit} has no part '{part}'");
        }
    }

    // Each problem with where in the file it is.
    private static IEnumerable<(string Path, string Problem)> CheckLamps(MapLayout layout, string json)
    {
        var map = new MapExtent(Vector2.Zero, new Vector2(layout.Width, layout.Height));
        foreach (var (lamp, i) in layout.Lamps.Select((l, i) => (l, i)))
        {
            var (path, name) = ($"lamps[{i}]", $"lamp '{lamp.Id}'");
            if (!map.Contains(lamp.At()))
                yield return (path, FormattableString.Invariant($"{name} ({lamp.X}, {lamp.Y}) is off the map"));
            foreach (var water in layout.Water.Where(w => w.Contains(lamp.At())))
                yield return (path, FormattableString.Invariant($"{name} ({lamp.X}, {lamp.Y}) is on {Name(water, json)}"));
            if (lamp.Size is not (> 0 and <= MaxLampSize))
                yield return (path, $"{name} needs a size above 0, up to {MaxLampSize}");
            if (!Colour.IsMatch(lamp.Colour))
                yield return (path, $"{name} needs a colour as #RRGGBB");
        }
    }

    private static IEnumerable<string> CheckPlaces(MapLayout layout, string json)
    {
        if (layout.Spawns.Count == 0 || layout.Exits.Count == 0)
            yield return "spawns and exits need a place each";
        if (layout.Escort.Count == 1 || layout.Convoys.Any(c => c.Count < 2))
            yield return "a convoy or an escort needs two points or more";

        var places = layout.Spawns.Select(p => ("spawn", p, MapExtent.SiteMargin))
            .Concat(layout.Exits.Select(p => ("exit", p, MapExtent.SiteMargin)))
            .Concat(layout.Convoys.SelectMany(c => c).Select(p => ("convoy point", p, 0f)))
            .Concat(layout.Escort.Select(p => ("escort point", p, MapExtent.SiteMargin)))
            .Concat(layout.Targets.SelectMany(t => t.Value.Select(p => ($"target of '{t.Key}'", p.At(), MapExtent.SiteMargin))))
            .Concat(layout.Guns.Select(g => ("gun", g.At(), MapExtent.SiteMargin)))
            .Concat(layout.Sectors.SelectMany(s => s.Spawn.Select(p => ($"spawn of sector '{s.Name}'", p, EntryMargin))))
            .Concat(layout.Sectors.SelectMany(s => s.Defend.Select(p => ($"defend point of sector '{s.Name}'", p, MapExtent.SiteMargin))));
        var map = new MapExtent(Vector2.Zero, new Vector2(layout.Width, layout.Height));
        foreach (var (what, at, margin) in places)
        {
            if (at != map.Clamp(at, margin))
                yield return FormattableString.Invariant($"{what} ({at.X}, {at.Y}) must be on the map, {margin} or more from its edge");
            foreach (var water in layout.Water.Where(w => w.Contains(at)))
                yield return FormattableString.Invariant($"{what} ({at.X}, {at.Y}) is on {Name(water, json)}");
        }

        // An enemy that appears on water stays there.
        foreach (var (sector, at) in layout.Sectors.SelectMany(s => s.Spawn.Select(p => (s.Name, p))))
        foreach (var water in layout.Water.Where(w => w.Distance(at) is > 0 and < GroupReach))
            yield return FormattableString.Invariant($"spawn of sector '{sector}' ({at.X}, {at.Y}) must be {GroupReach} or more from {Name(water, json)}");
    }

    private static IEnumerable<string> CheckSectors(MapLayout layout)
    {
        if (layout.Sectors.Count == 0)
            yield return "needs a sector";
        if (layout.Sectors.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != layout.Sectors.Count)
            yield return "sector names must be unique";
        foreach (var sector in layout.Sectors)
        {
            if (sector.Area.Count < 3 || sector.Spawn.Count == 0 || sector.Defend.Count == 0)
                yield return $"sector '{sector.Name}' needs an area of three points or more, a spawn and a defend point";
            foreach (var other in sector.Connected.Where(c => layout.Sectors.All(s => s.Name != c)))
                yield return $"sector '{sector.Name}' is connected to unknown sector '{other}'";
        }

        foreach (var spawn in layout.Spawns.Where(p => !layout.Sectors.SelectMany(s => s.Spawn).Any(e => Vector2.Distance(p, e) >= SpawnSites.MinPlayerDistance)))
            yield return FormattableString.Invariant($"no sector spawn is {SpawnSites.MinPlayerDistance} or more from spawn ({spawn.X}, {spawn.Y})");
    }
}
