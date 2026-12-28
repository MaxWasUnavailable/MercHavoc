using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Pilots;

/// <summary>A pixel of a face.</summary>
public enum FacePixel
{
    /// <summary>Nothing is drawn there.</summary>
    Empty,

    /// <summary>Dark, over whatever is behind the face.</summary>
    Dark,

    /// <summary>Part of a line.</summary>
    Lit
}

/// <summary>A face as a picture of <see cref="Width" /> by <see cref="Height" /> pixels.</summary>
public sealed class PilotFace
{
    /// <summary>Pixels across.</summary>
    public const int Width = 24;

    /// <summary>Pixels from top to bottom.</summary>
    public const int Height = 26;

    private readonly FacePixel[,] _pixels = new FacePixel[Width, Height];

    /// <summary>The face of <paramref name="parts" />, each drawn over the ones before.</summary>
    internal PilotFace(IEnumerable<FacePart> parts)
    {
        foreach (var part in parts)
            part.DrawOn(_pixels);
    }

    /// <summary>The pixel at column <paramref name="x" /> of row <paramref name="y" />, both from 0, from the top left.</summary>
    public FacePixel this[int x, int y] => _pixels[x, y];
}

/// <summary>A part of a face, such as a cap, as rows of <c>#</c> (lit), <c>.</c> (dark) and spaces (what is below shows).</summary>
/// <param name="Id">Its name in the content file.</param>
/// <param name="Top">The row its first line is on.</param>
/// <param name="Rows">Its rows: the left half of the face, or for a part with a <paramref name="Left" /> the whole part.</param>
/// <param name="Left">The column an unmirrored part starts at, or null for a mirrored one.</param>
public sealed record FacePart(string Id, int Top, IReadOnlyList<string> Rows, int? Left = null)
{
    /// <summary>What the rows can hold.</summary>
    internal const string Pixels = "#. ";

    internal void DrawOn(FacePixel[,] pixels)
    {
        for (var y = 0; y < Rows.Count; y++)
        for (var x = 0; x < Rows[y].Length; x++)
        {
            if (Rows[y][x] == ' ')
                continue;
            var pixel = Rows[y][x] == '#' ? FacePixel.Lit : FacePixel.Dark;
            pixels[(Left ?? 0) + x, Top + y] = pixel;
            if (Left == null)
                pixels[PilotFace.Width - 1 - x, Top + y] = pixel;
        }
    }
}

/// <summary>The parts faces are put together from, as <c>faces.json</c> has them.</summary>
public sealed class FaceBook
{
    /// <summary>The <c>schemaVersion</c> <see cref="Parse" /> reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private readonly IReadOnlyList<FacePart> _necks;
    private readonly IReadOnlyList<FacePart> _heads;
    private readonly IReadOnlyList<FacePart> _eyes;
    private readonly IReadOnlyList<FacePart> _mouths;
    private readonly IReadOnlyList<FacePart> _tops;
    private readonly FacePart[] _baseCrew;

    // baseCrew holds the base crew's neck, head, eyes, mouth and top.
    private FaceBook(IReadOnlyList<FacePart> necks, IReadOnlyList<FacePart> heads, IReadOnlyList<FacePart> eyes, IReadOnlyList<FacePart> mouths,
        IReadOnlyList<FacePart> tops, FacePart[] baseCrew)
    {
        _necks = necks;
        _heads = heads;
        _eyes = eyes;
        _mouths = mouths;
        _tops = tops;
        _baseCrew = baseCrew;
        BaseCrew = new PilotFace(baseCrew);
    }

    /// <summary>The base crew's face.</summary>
    public PilotFace BaseCrew { get; }

    /// <summary>The face drawn from <paramref name="number" />, the same for the same number and parts. It never has the base crew's eyes, mouth and top together.</summary>
    public PilotFace Of(int number)
    {
        var random = new SeededRandom(number);
        var neck = random.Pick(_necks);
        var head = random.Pick(_heads);
        var eyes = random.Pick(_eyes);
        var top = random.Pick(_tops);
        var mouths = eyes == _baseCrew[2] && top == _baseCrew[4] ? _mouths.Where(mouth => mouth != _baseCrew[3]).ToList() : _mouths;
        return new PilotFace([neck, head, eyes, random.Pick(mouths), top]);
    }

    /// <summary>Parses the parts; problems are returned with their lines, never thrown.</summary>
    public static (FaceBook? Faces, IReadOnlyList<string> Errors) Parse(string json) => ContentLines.Read<FileDto, FaceBook>(json, CurrentSchemaVersion, ToBook);

    private static FaceBook ToBook(FileDto file, ContentLines lines)
    {
        var necks = ToParts(file.Necks, "necks", 1, lines);
        var heads = ToParts(file.Heads, "heads", 1, lines);
        var eyes = ToParts(file.Eyes, "eyes", 1, lines);
        var mouths = ToParts(file.Mouths, "mouths", 2, lines);
        var tops = ToParts(file.Tops, "tops", 1, lines);
        var crew = file.BaseCrew ?? new BaseCrewDto();
        return new FaceBook(necks, heads, eyes, mouths, tops,
        [
            Find(necks, crew.Neck, "baseCrew.neck", lines), Find(heads, crew.Head, "baseCrew.head", lines), Find(eyes, crew.Eyes, "baseCrew.eyes", lines),
            Find(mouths, crew.Mouth, "baseCrew.mouth", lines), Find(tops, crew.Top, "baseCrew.top", lines)
        ]);
    }

    private static List<FacePart> ToParts(List<PartDto?>? list, string path, int least, ContentLines lines)
    {
        lines.Require(list?.Count >= least, path, $"needs at least {least} part{(least == 1 ? "" : "s")}");
        var parts = new List<FacePart>();
        foreach (var (entry, i) in (list ?? []).Select((entry, i) => (entry ?? new PartDto(), i)))
        {
            var rows = (entry.Rows ?? []).Select(row => row ?? "").ToList();
            var where = $"{path}[{i}]";
            var room = entry.Left is { } left ? PilotFace.Width - left : PilotFace.Width / 2;
            var problems = lines.Errors.Count;
            lines.Require(ContentId.IsValid(entry.Id ?? ""), $"{where}.id", $"is invalid: {ContentId.Rule}");
            lines.Require(parts.All(part => part.Id != entry.Id), $"{where}.id", $"'{entry.Id}' is used more than once");
            lines.Require(entry.Left is null or (>= 0 and < PilotFace.Width), $"{where}.left", $"must be from 0 to {PilotFace.Width - 1}");
            lines.Require(rows.Count > 0, $"{where}.rows", "are missing");
            lines.Require(entry.Top >= 0 && entry.Top + rows.Count <= PilotFace.Height, where, $"goes beyond the {PilotFace.Height} rows of a face");
            for (var y = 0; y < rows.Count; y++)
            {
                lines.Require(rows[y].Length <= room, $"{where}.rows[{y}]", $"is wider than {room}");
                lines.Require(rows[y].All(pixel => FacePart.Pixels.IndexOf(pixel) >= 0), $"{where}.rows[{y}]", "has something other than '#', '.' and spaces");
            }

            if (lines.Errors.Count == problems)
                parts.Add(new FacePart(entry.Id!, entry.Top, rows, entry.Left));
        }

        return parts;
    }

    private static FacePart Find(IEnumerable<FacePart> parts, string? id, string path, ContentLines lines)
    {
        var found = parts.FirstOrDefault(part => part.Id == id);
        lines.Require(found != null, path, $"names no part: '{id}'");
        return found ?? new FacePart("", 0, []);
    }

    private sealed class FileDto : ContentDto
    {
        public BaseCrewDto? BaseCrew { get; set; }
        public List<PartDto?>? Necks { get; set; }
        public List<PartDto?>? Heads { get; set; }
        public List<PartDto?>? Eyes { get; set; }
        public List<PartDto?>? Mouths { get; set; }
        public List<PartDto?>? Tops { get; set; }
    }

    private sealed class BaseCrewDto
    {
        public string? Neck { get; set; }
        public string? Head { get; set; }
        public string? Eyes { get; set; }
        public string? Mouth { get; set; }
        public string? Top { get; set; }
    }

    private sealed class PartDto
    {
        public string? Id { get; set; }
        public int Top { get; set; }
        public int? Left { get; set; }
        public List<string?>? Rows { get; set; }
    }
}
