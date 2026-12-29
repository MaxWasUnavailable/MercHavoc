using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Damage.Core;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Damage.Pictures;

/// <summary>
///     Chassis pictures tinted by section damage. The masks are shipped as content (<see cref="FileName" /> next to the
///     plugin, read once at startup). A tinted picture is a recoloured copy of the game's sprite, the same size and shape,
///     so it takes the original's place in any image; it is made once per chassis, picture and shades and kept for the rest of the process.
/// </summary>
public static class SectionPictures
{
    /// <summary>The section picture content file's name.</summary>
    public const string FileName = "section-pictures.json";

    private static readonly Dictionary<string, Sprite> Tinted = new();
    private static readonly Dictionary<Sprite, byte[]?> Pixels = new();
    private static readonly HashSet<string> Failed = [];
    private static ILogger? _logger;

    /// <summary>The well-formed masks of the content file; empty if it couldn't be read.</summary>
    public static SectionPictureMap Map { get; private set; } = SectionPictureMap.Empty;

    /// <summary>
    ///     The sections <paramref name="chassis" /> is known to have before it spawns: those of its section map, else those
    ///     its masks name (an unmapped chassis's arms are only discovered on the spawned vehicle).
    /// </summary>
    public static IReadOnlyList<string> KnownSections(string chassis) =>
        SectionMaps.Map.For(chassis)?.Select(s => s.Name).ToList()
        ?? new[] { PictureKind.Drawing, PictureKind.Tile }.Select(kind => Map.For(chassis, kind)).FirstOrDefault(m => m != null)?.Sections
            .Select(s => s.Section).ToList()
        ?? [];

    /// <summary>
    ///     The mask of <paramref name="chassis" />'s <paramref name="kind" /> picture if it fits <paramref name="picture" />,
    ///     else null: the chassis has no mask, or its picture changed size since the mask was drawn.
    /// </summary>
    public static PictureMask? MaskFor(string chassis, PictureKind kind, Sprite? picture)
    {
        if (picture == null)
            return null;
        var mask = Map.For(chassis, kind);
        return mask != null && mask.Fits((int)picture.rect.width, (int)picture.rect.height) ? mask : null;
    }

    /// <summary>
    ///     <paramref name="picture" /> (<paramref name="chassis" />'s <paramref name="kind" /> picture) with each section's
    ///     line art in the colour of its shade, and with <paramref name="cross" /> an X over each destroyed section; null when
    ///     it can't be tinted (see <see cref="MaskFor" />, or a sprite that can't be read back or has nothing visible), and the caller shows the
    ///     schematic doll instead.
    /// </summary>
    public static Sprite? Tint(string chassis, PictureKind kind, Sprite? picture, PictureShades shades, bool cross)
    {
        if (MaskFor(chassis, kind, picture) == null)
            return null;
        var key = $"{chassis}|{(int)kind}|{picture.GetInstanceID()}|{cross}|{shades.Key}";
        if (Tinted.TryGetValue(key, out var cached) && cached != null)
            return cached;
        if (Failed.Contains(key) || Prepare(chassis, kind, picture, out var mask, out var pixels) != null)
            return null;
        try
        {
            var sprite = SpritePixels.Create(picture, PictureTint.Tint(pixels!, mask!, shades, cross), $"MercHavoc.Tinted {picture.name}");
            Tinted[key] = sprite;
            return sprite;
        }
        catch (Exception e)
        {
            _logger?.Error($"Could not tint the {kind} picture of chassis {chassis}", e);
            Failed.Add(key);
            return null;
        }
    }

    /// <summary>
    ///     Why <paramref name="chassis" />'s <paramref name="kind" /> picture is shown as the schematic doll instead of
    ///     tinted, or null if <see cref="Tint" /> gives a picture.
    /// </summary>
    public static string? WhyDoll(string chassis, PictureKind kind, Sprite? picture) => Prepare(chassis, kind, picture, out _, out _);

    // The mask and pixels a picture is tinted from, or why it can't be.
    private static string? Prepare(string chassis, PictureKind kind, Sprite? picture, out PictureMask? mask, out byte[]? pixels)
    {
        pixels = null;
        mask = null;
        if (picture == null)
            return "the chassis has no picture";
        var entry = Map.For(chassis, kind);
        if (entry == null)
            return "no mask";
        if (!entry.Fits((int)picture.rect.width, (int)picture.rect.height))
            return $"the mask is for {entry.Width}x{entry.Height}, the picture is {picture.rect.width}x{picture.rect.height}";
        pixels = PixelsOf(picture);
        if (pixels == null)
            return "the picture can't be read back";
        if (!PictureTint.HasVisiblePixels(pixels))
            return "the picture is transparent";
        mask = entry;
        return null;
    }

    /// <summary>The RGBA32 pixels of <paramref name="picture" />, row by row from the bottom, or null if it can't be read back.</summary>
    internal static byte[]? PixelsOf(Sprite picture)
    {
        if (!Pixels.TryGetValue(picture, out var pixels))
            Pixels[picture] = pixels = SpritePixels.Read(picture);
        return pixels;
    }

    internal static void Load(ILogger logger, string path)
    {
        _logger = logger;
        SectionPictureFile file;
        try
        {
            file = SectionPictureFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the section pictures from {path}: {e.Message}; every chassis shows the schematic doll");
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        Map = file.Map;
        logger.Info($"Loaded section pictures for {Map.Chassis.Count()} chassis; other chassis show the schematic doll");
    }
}
