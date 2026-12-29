using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Core.Bases;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The pictures of the base's drawing, shipped next to the plugin in <see cref="FolderName" />: its layers, read once at
///     startup from <see cref="LayersFileName" />, and of each picture its lines and its mask, read when first shown. The
///     sprites made of them stay until the base shows other pictures.
/// </summary>
internal static class BaseArt
{
    /// <summary>The folder's name.</summary>
    public const string FolderName = "base";

    private const string LayersFileName = "layers.json";

    private static readonly Dictionary<string, LayerPixels?> Pixels = new();
    private static readonly HashSet<string> Reported = [];
    private static ILogger _logger = null!;
    private static string _folder = "";
    private static IReadOnlyList<LayerPicture> _shown = [];
    private static IReadOnlyList<LayerSprites> _sprites = [];

    /// <summary>The drawing's canvas and layers; null if they couldn't be read.</summary>
    public static BaseDrawing? Drawing { get; private set; }

    internal static void Initialize(ILogger logger, string folder)
    {
        _logger = logger;
        _folder = folder;
        try
        {
            var file = BaseDrawingFile.Parse(File.ReadAllText(Path.Combine(folder, LayersFileName)));
            foreach (var error in file.Errors)
                logger.Warn($"{FolderName}/{LayersFileName}: {error}; the Base page has no drawing");
            Drawing = file.Drawing;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Warn($"Could not read the base's drawing: {e.Message}; the Base page has none");
        }
    }

    /// <summary>What is seen of the drawing's layers for <paramref name="outfitBase" />, from back to front; empty without a drawing.</summary>
    public static IReadOnlyList<LayerSprites> Of(OutfitBase outfitBase)
    {
        if (Drawing == null)
            return [];

        var pictures = Drawing.Pictures(outfitBase, picture => PixelsOf(picture) != null);
        if (pictures.SequenceEqual(_shown) && _sprites.All(layer => layer.Lines != null && layer.Mask != null))
            return _sprites;

        foreach (var layer in pictures)
            if (layer.Missing != null && Reported.Add(layer.Missing))
                _logger.Warn($"The base's drawing lacks the picture '{layer.Missing}' or its mask; it shows {(layer.Picture == null ? "none" : $"'{layer.Picture}'")} in its place");
        foreach (var layer in _sprites)
        {
            Destroy(layer.Lines);
            Destroy(layer.Mask);
        }

        var drawn = pictures.Where(layer => layer.Picture != null).ToList();
        _sprites = Drawing.Compose(drawn.Select(layer => PixelsOf(layer.Picture!)!).ToList())
            .Zip(drawn, (visible, layer) => visible == null
                ? null
                : new LayerSprites(layer.Layer, new RectInt(visible.X, visible.Y, visible.Width, visible.Height),
                    ToSprite(layer.Picture!, visible, visible.Lines), ToSprite($"{layer.Picture}-mask", visible, visible.Mask)))
            .OfType<LayerSprites>()
            .ToList();
        _shown = pictures;
        return _sprites;
    }

    /// <summary>The picture <paramref name="name" /> of the base's folder on its own, at its own size and point filtered; null, with a warning, if it can't be read.</summary>
    public static Texture2D? Load(string name)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
        {
            name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        try
        {
            if (texture.LoadImage(File.ReadAllBytes(Path.Combine(_folder, $"{name}.png"))))
                return texture;
            _logger.Warn($"The base's picture '{name}' isn't an image");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.Warn($"Could not read the base's picture '{name}': {e.Message}");
        }

        Object.Destroy(texture);
        return null;
    }

    // The lines and the mask of a picture; null if either can't be read or isn't as large as the canvas.
    private static LayerPixels? PixelsOf(string picture)
    {
        if (!Pixels.TryGetValue(picture, out var pixels))
            Pixels[picture] = pixels = Read(picture) is { } lines && Read($"{picture}-mask") is { } mask ? new LayerPixels(lines, mask) : null;
        return pixels;
    }

    private static byte[]? Read(string name)
    {
        byte[] png;
        try
        {
            png = File.ReadAllBytes(Path.Combine(_folder, $"{name}.png"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            return texture.LoadImage(png) && texture.width == Drawing!.Width && texture.height == Drawing.Height
                ? Array.ConvertAll(texture.GetPixels32(), pixel => pixel.a)
                : null;
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    // Point filtered, and readable for the mask's hit test.
    private static Sprite ToSprite(string name, VisibleLayer area, byte[] opacity)
    {
        var texture = new Texture2D(area.Width, area.Height, TextureFormat.Alpha8, false)
        {
            name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        texture.LoadRawTextureData(opacity);
        texture.Apply(false);
        var sprite = Sprite.Create(texture, new Rect(0, 0, area.Width, area.Height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static void Destroy(Sprite sprite)
    {
        if (sprite == null)
            return;
        Object.Destroy(sprite.texture);
        Object.Destroy(sprite);
    }

    /// <summary>What is seen of a layer of the drawing: the area of the canvas it takes, from the bottom left, and its lines and mask there, white.</summary>
    internal sealed class LayerSprites(string layer, RectInt area, Sprite lines, Sprite mask)
    {
        public string Layer { get; } = layer;
        public RectInt Area { get; } = area;
        public Sprite Lines { get; } = lines;
        public Sprite Mask { get; } = mask;
    }
}
