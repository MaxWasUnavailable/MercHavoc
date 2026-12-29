using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Core.Maps;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UI.Extensions;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Maps;

/// <summary>
///     The hand-made maps shipped as data next to the plugin, read once at startup: the shells in <see cref="ShellsFileName" /> and
///     a layout a file in <see cref="FolderName" />. A layout with problems, or whose shell turns out to lack something it names,
///     is refused, and contracts on it aren't offered.
/// </summary>
internal static class MapLayouts
{
    /// <summary>The layout folder's name; every <c>*.json</c> file in it is a layout.</summary>
    public const string FolderName = "maps";

    /// <summary>The shell file's name.</summary>
    public const string ShellsFileName = "map-shells.json";

    // How the game sizes a map's window and grid by the map's picture, a pixel a unit (TacMapHandler.SetMapImage, MissionInformationPanel.UpdatePanelInfo).
    private const float TitleHeight = 25f;
    private const float GridCell = 150f;

    private static readonly HashSet<string> Refused = [];
    private static readonly Dictionary<string, Sprite> Pictures = new();
    private static IReadOnlyDictionary<string, MapShell> _shells = new Dictionary<string, MapShell>();
    private static IReadOnlyDictionary<string, MapUnit> _units = new Dictionary<string, MapUnit>();

    /// <summary>The layouts without problems.</summary>
    public static IReadOnlyList<MapLayout> All { get; private set; } = [];

    internal static void Initialize(ILogger logger, string contentFolder)
    {
        string json;
        try
        {
            json = File.ReadAllText(Path.Combine(contentFolder, ShellsFileName));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read {ShellsFileName}; there are no hand-made maps: {e.Message}");
            return;
        }

        var shells = MapShellFile.Parse(json);
        foreach (var error in shells.Errors)
            logger.Error($"{ShellsFileName}: {error}");
        if (ContentFolder.Read(Path.Combine(contentFolder, FolderName), "map layouts", logger) is not { } files)
            return;

        (_shells, _units) = (shells.Shells, shells.Units);
        var layouts = MapLayoutFile.Parse(files, shells);
        foreach (var error in layouts.Errors)
            logger.Error($"{FolderName}/{error}");
        All = layouts.Layouts;
        logger.Info($"Loaded {All.Count} map layout(s): {string.Join(", ", All.Select(l => l.Id))}");
    }

    /// <summary>The layout with <paramref name="id" />, or null.</summary>
    public static MapLayout? Find(string? id) => All.FirstOrDefault(l => l.Id == id);

    /// <summary>Refuses a layout for the rest of the session, logging why.</summary>
    public static void Refuse(MapLayout layout, IReadOnlyCollection<string> problems, ILogger logger)
    {
        Refused.Add(layout.Id);
        logger.Error($"Map layout '{layout.Id}' is refused: {string.Join("; ", problems)}");
    }

    /// <summary>Why <paramref name="mission" /> can't be played on the layout <paramref name="id" />; empty when it can, and without a layout.</summary>
    public static IEnumerable<string> Problems(string? id, MissionData mission)
    {
        if (id == null)
            yield break;
        if (Find(id) is not { } layout)
        {
            yield return $"map layout '{id}' not found";
            yield break;
        }

        if (!BuiltMap.Available)
            yield return $"map layout '{id}' is needed, but feature '{BuiltMap.FeatureName}' is disabled";
        if (Refused.Contains(id))
            yield return $"map layout '{id}' is refused; see the log";
        if (mission.MapData == null || mission.MapData.MissionScene != layout.Shell)
            yield return $"map layout '{id}' is built in {layout.Shell}, which isn't the scene of mission '{mission.name}'";
    }

    /// <summary>
    ///     Shows the picture of <paramref name="layout" /> in <paramref name="image" />, with its <paramref name="window" /> and
    ///     <paramref name="grid" /> sized for it.
    /// </summary>
    public static void Show(MapLayout layout, Image? image, RectTransform? window, UIGridRenderer? grid)
    {
        if (image != null)
            image.sprite = Picture(layout);
        if (window != null)
            window.sizeDelta = new Vector2(layout.Width, layout.Height + TitleHeight);
        SetGrid(grid, layout.Width, layout.Height);
    }

    /// <summary>
    ///     Shows the picture of the map played on the layout <paramref name="id" />, or without one of <paramref name="map" />
    ///     itself, in <paramref name="image" />, with <paramref name="grid" /> set for it.
    /// </summary>
    public static void Show(string? id, MapData map, Image image, UIGridRenderer? grid)
    {
        if (Find(id) is { } layout)
        {
            Show(layout, image, null, grid);
            return;
        }

        image.sprite = map.MapPreview;
        if (map.MapPreview != null)
            SetGrid(grid, map.MapPreview.textureRect.width, map.MapPreview.textureRect.height);
    }

    private static void SetGrid(UIGridRenderer? grid, float width, float height)
    {
        if (grid == null)
            return;
        grid.GridColumns = Mathf.RoundToInt(width / GridCell);
        grid.GridRows = Mathf.RoundToInt(height / GridCell);
    }

    // The layout's picture (MapPicture), a pixel a unit; drawn once.
    private static Sprite Picture(MapLayout layout)
    {
        if (Pictures.TryGetValue(layout.Id, out var image) && image != null)
            return image;
        var texture = new Texture2D(layout.Width, layout.Height, TextureFormat.RGBA32, false) { name = $"Map {layout.Id}", wrapMode = TextureWrapMode.Clamp };
        texture.LoadRawTextureData(MapPicture.Draw(layout, _shells[layout.Shell], _units));
        texture.Apply(false, true);
        image = Sprite.Create(texture, new Rect(0, 0, layout.Width, layout.Height), new Vector2(0.5f, 0.5f), 100);
        image.name = texture.name;
        return Pictures[layout.Id] = image;
    }
}
