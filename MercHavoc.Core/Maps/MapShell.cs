using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Maps;

/// <summary>A map scene of the game that layouts are built in, with what they use of it.</summary>
public sealed record MapShell
{
    /// <summary>
    ///     The objects a layout can place copies of, by name, with the width and height of their solid parts, and for a gate
    ///     the width of the opening in its middle; empty for an object that isn't solid.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<float>> Pieces { get; init; } = new Dictionary<string, IReadOnlyList<float>>();

    /// <summary>The pieces that are stretches of road, with their width and height.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<float>> Roads { get; init; } = new Dictionary<string, IReadOnlyList<float>>();

    /// <summary>The ground lines a layout can draw, by name.</summary>
    public IReadOnlyList<string> Lines { get; init; } = [];

    /// <summary>The tiles a layout can paint with, by name.</summary>
    public IReadOnlyList<string> Tiles { get; init; } = [];

    /// <summary>The <see cref="Tiles" /> that are roads on the map's picture where they pave the <see cref="Ground" />.</summary>
    public IReadOnlyList<string> RoadTiles { get; init; } = [];

    /// <summary>
    ///     The piece that stands for a city's own paved ground. A <see cref="MapBuilding" /> with it as its template paints its floor
    ///     on that ground, over the floors before it, instead of on a copy.
    /// </summary>
    public const string Ground = "GroundTilemap";

    /// <summary>True when the shell has a piece of the name.</summary>
    public bool HasPiece(string name) => Pieces.ContainsKey(name) || Roads.ContainsKey(name);
}

/// <summary>A chassis layouts place wrecks of.</summary>
public sealed record MapUnit
{
    /// <summary>The length and width of its hull; an unturned unit faces right.</summary>
    public IReadOnlyList<float> Size { get; init; } = [];

    /// <summary>The parts a wreck can lack or have elsewhere, by name.</summary>
    public IReadOnlyList<string> Parts { get; init; } = [];
}

/// <summary>
///     The parsed shell file: JSON with a <c>schemaVersion</c>, the <c>shells</c> by scene name and the <c>units</c> by chassis
///     name. Comments are allowed and unknown fields are errors.
/// </summary>
public sealed class MapShellFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private MapShellFile(IReadOnlyDictionary<string, MapShell> shells, IReadOnlyDictionary<string, MapUnit> units, IReadOnlyList<string> errors)
    {
        Shells = shells;
        Units = units;
        Errors = errors;
    }

    /// <summary>The shells by scene name; empty if the file has problems.</summary>
    public IReadOnlyDictionary<string, MapShell> Shells { get; }

    /// <summary>The chassis layouts can place wrecks of, by name; empty if the file has problems.</summary>
    public IReadOnlyDictionary<string, MapUnit> Units { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a shell file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static MapShellFile Parse(string json)
    {
        var problems = new List<string>();
        if (MapJson.Read<FileDto>(json, problems) is not { } file)
            return Failed($"invalid shell file: {problems[0]}");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"unsupported shell file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = (from shell in file.Shells
            from piece in shell.Value.Pieces.Select(p => (p.Key, Fits: p.Value.Count is 0 or 2 or 3 && p.Value.All(IsSize) && (p.Value.Count < 3 || p.Value[2] < p.Value[0]))).Concat(shell.Value.Roads.Select(r => (r.Key, Fits: r.Value.Count == 2 && r.Value.All(IsSize))))
            where !piece.Fits
            select $"shell '{shell.Key}': piece '{piece.Key}' needs a width and a height, and a gate an opening narrower than it")
            .Concat(file.Units.Where(u => u.Value.Size.Count != 2 || !u.Value.Size.All(IsSize)).Select(u => $"unit '{u.Key}' needs a length and a width")).ToArray();
        return errors.Length > 0 ? Failed(errors) : new MapShellFile(file.Shells, file.Units, []);
    }

    private static bool IsSize(float size) => size is > 0 and <= MapLayoutFile.MaxSize;

    private static MapShellFile Failed(params string[] errors) => new(new Dictionary<string, MapShell>(), new Dictionary<string, MapUnit>(), errors);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public Dictionary<string, MapShell> Shells { get; set; } = [];
        public Dictionary<string, MapUnit> Units { get; set; } = [];
    }
}
