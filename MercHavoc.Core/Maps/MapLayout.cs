using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Maps;

/// <summary>
///     A hand-made map as data (<see cref="MapLayoutFile" />): the pieces it places in the scene of one of the game's maps, its
///     shell (<see cref="MapShell" />), and the places contracts use. Coordinates are world units from the south-west corner,
///     rotations degrees counterclockwise.
/// </summary>
public sealed record MapLayout
{
    /// <summary>The file format's version (<see cref="MapLayoutFile.CurrentSchemaVersion" />).</summary>
    public int SchemaVersion { get; init; }

    /// <summary>Content id.</summary>
    public string Id { get; init; } = "";

    /// <summary>The map's name for the player.</summary>
    public string Name { get; init; } = "";

    /// <summary>The scene it is built in.</summary>
    public string Shell { get; init; } = "";

    /// <summary>The map's width.</summary>
    public int Width { get; init; }

    /// <summary>The map's height.</summary>
    public int Height { get; init; }

    /// <summary>The ground's colour on the map's picture (<see cref="MapPicture" />), as #RRGGBB.</summary>
    public string Ground { get; init; } = "";

    /// <summary>The roads' colour on the map's picture, as #RRGGBB.</summary>
    public string Road { get; init; } = "";

    /// <summary>The rocks.</summary>
    public IReadOnlyList<MapRock> Rocks { get; init; } = [];

    /// <summary>The water: no unit drives onto it, and shots and sight cross it.</summary>
    public IReadOnlyList<MapWater> Water { get; init; } = [];

    /// <summary>True when what the shell has painted on its ground, such as streets, goes and only the ground's texture stays.</summary>
    public bool ClearGround { get; init; }

    /// <summary>Tracks, mud and painted lines on the ground.</summary>
    public IReadOnlyList<MapLine> Lines { get; init; } = [];

    /// <summary>Copies of the shell's objects.</summary>
    public IReadOnlyList<MapPiece> Pieces { get; init; } = [];

    /// <summary>Buildings and floors painted with the shell's tiles.</summary>
    public IReadOnlyList<MapBuilding> Buildings { get; init; } = [];

    /// <summary>Groups of parts; <see cref="Unfolded" /> has their parts among its own.</summary>
    public IReadOnlyList<MapCompound> Compounds { get; init; } = [];

    /// <summary>Where the player's unit can start.</summary>
    public IReadOnlyList<Vector2> Spawns { get; init; } = [];

    /// <summary>Where the extraction can be.</summary>
    public IReadOnlyList<Vector2> Exits { get; init; } = [];

    /// <summary>The sectors enemies enter and hold.</summary>
    public IReadOnlyList<MapSector> Sectors { get; init; } = [];

    /// <summary>The ways a column can take; a contract picks one.</summary>
    public IReadOnlyList<IReadOnlyList<Vector2>> Convoys { get; init; } = [];

    /// <summary>The way the mission's escorted unit takes; empty when the map has none.</summary>
    public IReadOnlyList<Vector2> Escort { get; init; } = [];

    /// <summary>The places of the missions' own objective targets, by the objective's asset name and in its targets' order.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<MapPlace>> Targets { get; init; } = new Dictionary<string, IReadOnlyList<MapPlace>>();

    /// <summary>The scenes the units of <see cref="Guns" /> are copied from, by unit name.</summary>
    public IReadOnlyDictionary<string, string> Imports { get; init; } = new Dictionary<string, string>();

    /// <summary>Imported emplacements that stand on the map without working.</summary>
    public IReadOnlyList<MapPiece> Guns { get; init; } = [];

    /// <summary>Destroyed units that stand on the map.</summary>
    public IReadOnlyList<MapWreck> Wrecks { get; init; } = [];

    /// <summary>The lamps in the ground.</summary>
    public IReadOnlyList<MapLamp> Lamps { get; init; } = [];

    /// <summary>The layout with its compounds' parts among its own, in world units.</summary>
    internal MapLayout Unfolded() => this with
    {
        Lines = [.. Lines, .. Compounds.SelectMany(c => c.Lines.Select(l => l with { Points = l.Points.Select(c.Place).ToList() }))],
        Pieces = [.. Pieces, .. Compounds.SelectMany(c => c.Pieces.Select(p => p with { X = c.Place(p.At()).X, Y = c.Place(p.At()).Y, Rotation = p.Rotation + c.Rotation }))],
        Buildings = [.. Buildings, .. Compounds.SelectMany(c => c.Buildings.Select(b => b with { X = c.Place(b.At()).X, Y = c.Place(b.At()).Y, Rotation = b.Rotation + c.Rotation }))],
        Compounds = []
    };
}

/// <summary>A place of a layout.</summary>
public record MapPlace
{
    /// <summary>What the layout calls it.</summary>
    public string Id { get; init; } = "";

    /// <summary>Its x.</summary>
    public float X { get; init; }

    /// <summary>Its y.</summary>
    public float Y { get; init; }

    /// <summary>How it is turned.</summary>
    public float Rotation { get; init; }

    /// <summary>Its position.</summary>
    public Vector2 At() => new(X, Y);

    /// <summary>The world position of <paramref name="point" />, given in the place's own unturned units.</summary>
    public Vector2 Place(Vector2 point)
    {
        var angle = Rotation * Math.PI / 180;
        float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
        return At() + new Vector2(point.X * cos - point.Y * sin, point.X * sin + point.Y * cos);
    }
}

/// <summary>A copy of one of the shell's objects, its centre at the place.</summary>
public sealed record MapPiece : MapPlace
{
    /// <summary>The object's name in the shell (<see cref="MapShell.Pieces" />).</summary>
    public string Name { get; init; } = "";

    /// <summary>Its size against the shell's object.</summary>
    public float Scale { get; init; } = 1;
}

/// <summary>A destroyed unit: a burnt copy of what a chassis shows, its pivot at the place. It is solid and does nothing.</summary>
public sealed record MapWreck : MapPlace
{
    /// <summary>The chassis (<see cref="MapShellFile.Units" />).</summary>
    public string Unit { get; init; } = "";

    /// <summary>How far it is burnt, from 0 (as the unit stands) to 1.</summary>
    public float Burn { get; init; } = 1;

    /// <summary>The colour its own colours are multiplied with, as #RRGGBB.</summary>
    public string Tint { get; init; } = "#FFFFFF";

    /// <summary>The parts it lacks.</summary>
    public IReadOnlyList<string> Without { get; init; } = [];

    /// <summary>The parts that aren't in their place.</summary>
    public IReadOnlyList<MapWreckPart> Moved { get; init; } = [];
}

/// <summary>A part of a wreck, with the parts on it, away from its place on the unit.</summary>
public sealed record MapWreckPart
{
    /// <summary>The part's name on the chassis (<see cref="MapUnit.Parts" />).</summary>
    public string Part { get; init; } = "";

    /// <summary>How far it lies ahead of its place on the unit.</summary>
    public float X { get; init; }

    /// <summary>How far it lies to the left of its place on the unit.</summary>
    public float Y { get; init; }

    /// <summary>How it is turned against the way it stands on the unit.</summary>
    public float Rotation { get; init; }
}

/// <summary>A lamp in the ground, as the game's floor lights: units, shots and sight cross it, and nothing destroys it.</summary>
public sealed record MapLamp
{
    /// <summary>The colour of the light of the game's own lamps.</summary>
    public const string Amber = "#FF7A00";

    /// <summary>What the layout calls it.</summary>
    public string Id { get; init; } = "";

    /// <summary>Its x.</summary>
    public float X { get; init; }

    /// <summary>Its y.</summary>
    public float Y { get; init; }

    /// <summary>How far its light reaches; the game's lamps reach 10 and 5.</summary>
    public float Size { get; init; } = 10;

    /// <summary>The colour of its light, as #RRGGBB.</summary>
    public string Colour { get; init; } = Amber;

    /// <summary>Its position.</summary>
    public Vector2 At() => new(X, Y);
}

/// <summary>A rock.</summary>
public sealed record MapRock
{
    /// <summary>What the layout calls it.</summary>
    public string Id { get; init; } = "";

    /// <summary>Its outline.</summary>
    public IReadOnlyList<Vector2> Points { get; init; } = [];

    /// <summary>How round it is between its points, from 0 (straight) to 1.</summary>
    public float Round { get; init; } = 1;
}

/// <summary>A stretch of water, straight from point to point.</summary>
public sealed record MapWater
{
    /// <summary>What the layout calls it.</summary>
    public string Id { get; init; } = "";

    /// <summary>Its outline.</summary>
    public IReadOnlyList<Vector2> Points { get; init; } = [];

    /// <summary>True when <paramref name="place" /> is on it.</summary>
    public bool Contains(Vector2 place)
    {
        var inside = false;
        foreach (var (a, b) in Points.Select((p, i) => (p, Points[(i + 1) % Points.Count])))
            if (a.Y > place.Y != b.Y > place.Y && place.X < a.X + (place.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X))
                inside = !inside;
        return inside;
    }

    /// <summary>How far <paramref name="place" /> is from it, 0 on it; <see cref="float.MaxValue" /> without points.</summary>
    public float Distance(Vector2 place) => Contains(place)
        ? 0
        : Points.Select((p, i) => (A: p, Way: Points[(i + 1) % Points.Count] - p))
            .Select(e => Vector2.Distance(place, e.A + e.Way * Math.Max(0, Math.Min(1, Vector2.Dot(place - e.A, e.Way) / Math.Max(e.Way.LengthSquared(), 0.001f)))))
            .DefaultIfEmpty(float.MaxValue)
            .Min();
}

/// <summary>A line on the ground.</summary>
public sealed record MapLine
{
    /// <summary>What the layout calls it.</summary>
    public string Id { get; init; } = "";

    /// <summary>The shell's line it is drawn with (<see cref="MapShell.Lines" />).</summary>
    public string Name { get; init; } = "";

    /// <summary>Its width against the shell's line.</summary>
    public float Width { get; init; } = 1;

    /// <summary>True for an outline, straight from point to point and back to the first.</summary>
    public bool Closed { get; init; }

    /// <summary>True for a road on the map's picture.</summary>
    public bool Road { get; init; }

    /// <summary>Its points.</summary>
    public IReadOnlyList<Vector2> Points { get; init; } = [];
}

/// <summary>A building or a floor painted with the shell's tiles, its centre at the place.</summary>
public sealed record MapBuilding : MapPlace
{
    /// <summary>The kinds of tile a <see cref="Legend" /> paints.</summary>
    public static readonly IReadOnlyList<string> Kinds = ["wall", "window", "floor"];

    /// <summary>The shell's building whose tilemaps, colliders and destruction it takes.</summary>
    public string Template { get; init; } = "";

    /// <summary>World units a character of <see cref="Rows" /> covers.</summary>
    public float Cell { get; init; } = 1;

    /// <summary>What a character paints: a kind (<see cref="Kinds" />), a colon and a tile's name.</summary>
    public IReadOnlyDictionary<string, string> Legend { get; init; } = new Dictionary<string, string>();

    /// <summary>The floor tile under walls and windows; empty for none.</summary>
    public string Under { get; init; } = "";

    /// <summary>Rows of legend characters and spaces, from the top.</summary>
    public IReadOnlyList<string> Rows { get; init; } = [];

    /// <summary>The width and the height of a floor of the legend's only entry, in place of <see cref="Rows" />.</summary>
    public IReadOnlyList<float> Size { get; init; } = [];

    /// <summary>Its width and height.</summary>
    public Vector2 Extent() => Size.Count == 2 ? new Vector2(Size[0], Size[1]) : new Vector2(Rows.Max(r => r.Length), Rows.Count) * Cell;

    /// <summary>The tiles it paints with, in the legend and <see cref="Under" />.</summary>
    public IEnumerable<string> Tiles() => Legend.Values.Select(v => v.Substring(v.IndexOf(':') + 1)).Concat(Under == "" ? [] : [Under]);

    /// <summary>
    ///     The tile it has of <paramref name="kind" /> at (<paramref name="x" />, <paramref name="y" />) from its bottom left
    ///     corner, unturned, or null for none.
    /// </summary>
    public string? Tile(string kind, float x, float y)
    {
        var painted = Size.Count == 2 ? Legend.Values.First() : Painted(x, y);
        if (painted == null)
            return null;
        if (painted.StartsWith(kind + ":", StringComparison.Ordinal))
            return painted.Substring(kind.Length + 1);
        return kind == "floor" && Under != "" ? Under : null;
    }

    /// <summary>
    ///     The cells of a grid of the map, <paramref name="cell" /> units wide from its bottom left corner, whose middle one of its
    ///     floor tiles covers.
    /// </summary>
    public IEnumerable<(int X, int Y, string Tile)> Paved(float cell)
    {
        var half = Extent() / 2;
        var angle = Rotation * Math.PI / 180;
        float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
        var reach = new Vector2(Math.Abs(half.X * cos) + Math.Abs(half.Y * sin), Math.Abs(half.X * sin) + Math.Abs(half.Y * cos));
        for (var y = (int)Math.Floor((Y - reach.Y) / cell); y * cell < Y + reach.Y; y++)
        for (var x = (int)Math.Floor((X - reach.X) / cell); x * cell < X + reach.X; x++)
        {
            var off = new Vector2((x + 0.5f) * cell, (y + 0.5f) * cell) - At();
            var own = new Vector2(off.X * cos + off.Y * sin, off.Y * cos - off.X * sin);
            if (Math.Abs(own.X) < half.X && Math.Abs(own.Y) < half.Y && Tile("floor", own.X + half.X, own.Y + half.Y) is { } tile)
                yield return (x, y, tile);
        }
    }

    private string? Painted(float x, float y)
    {
        int column = (int)(x / Cell), row = (int)(Rows.Count - y / Cell);
        return column < Rows[row].Length && Legend.TryGetValue(Rows[row][column].ToString(), out var paint) ? paint : null;
    }
}

/// <summary>Parts laid out around a place, in its own unturned units, and placed and turned together.</summary>
public sealed record MapCompound : MapPlace
{
    /// <summary>Its lines.</summary>
    public IReadOnlyList<MapLine> Lines { get; init; } = [];

    /// <summary>Its pieces.</summary>
    public IReadOnlyList<MapPiece> Pieces { get; init; } = [];

    /// <summary>Its painted buildings.</summary>
    public IReadOnlyList<MapBuilding> Buildings { get; init; } = [];
}

/// <summary>A sector: an area, the points enemies enter it at and the points they hold.</summary>
public sealed record MapSector
{
    /// <summary>Its name, which contracts and forces use.</summary>
    public string Name { get; init; } = "";

    /// <summary>The game's sector priority.</summary>
    public int Priority { get; init; } = 2;

    /// <summary>Its area's outline.</summary>
    public IReadOnlyList<Vector2> Area { get; init; } = [];

    /// <summary>Where enemies enter.</summary>
    public IReadOnlyList<Vector2> Spawn { get; init; } = [];

    /// <summary>What they hold.</summary>
    public IReadOnlyList<Vector2> Defend { get; init; } = [];

    /// <summary>The sectors that help it.</summary>
    public IReadOnlyList<string> Connected { get; init; } = [];
}
