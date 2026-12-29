using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;
using UnityEngine;
using UnityEngine.UI.Extensions;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The sectors of the strategic map, filled under its outlines in their holders' colours, contested ones with stripes of
///     both sides'. The areas are found once a session, from the points of the map's own lines (<see cref="MapAreas" />). A
///     sector's area that isn't found stays dark, with a line in the log.
/// </summary>
[Feature("Sector fills")]
[RequiresMember(typeof(UILineRenderer), nameof(UILineRenderer.Points))]
[RequiresMember(typeof(UILineRenderer), nameof(UILineRenderer.RelativeSize))]
internal sealed class SectorFills
{
    private const float FillAlpha = 0.6f;
    private const float StripeAlpha = 0.7f;

    // The objects beside the crosshair whose lines are coasts and borders; the others hold the grid and the frame.
    private static readonly string[] OutlineGroups = ["Outskirts", "Desert", "NorthPole", "EndGame"];

    private static MapAreas? _areas;

    private readonly Dictionary<string, (AreaFill Fill, SectorState? Shown)> _fills = new();

    private SectorFills()
    {
    }

    /// <summary>Adds the fills of <paramref name="world" />'s sectors under the lines of <paramref name="crosshair" />'s map; null when there is nothing to fill.</summary>
    public static SectorFills? Create(World world, SelectedLocationLineRenderers crosshair)
    {
        var logger = ContractBoardMap.Logger;
        if (!Features.IsEnabled(typeof(SectorFills)))
        {
            logger.Warn("The strategic map's sectors stay unfilled: their feature is unavailable");
            return null;
        }

        var clock = Stopwatch.StartNew();
        var frame = (RectTransform)crosshair.transform;
        var lines = _areas != null ? [] : Outlines(frame);
        var areas = _areas ?? MapAreas.Find(lines, new MapPoint(frame.rect.width, frame.rect.height));
        if (areas.All.Count == 0)
        {
            logger.Warn($"The strategic map's sectors stay unfilled: its {lines.Count} outline(s) enclose no area");
            return null;
        }

        _areas = areas;
        var root = new GameObject("MercHavoc.SectorFills", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(frame.parent, false);
        root.SetAsFirstSibling();
        (root.anchorMin, root.anchorMax, root.pivot) = (frame.anchorMin, frame.anchorMax, frame.pivot);
        (root.anchoredPosition, root.sizeDelta) = (frame.anchoredPosition, frame.sizeDelta);

        var fills = new SectorFills();
        // Where a border is missing, two sectors' points lie in one area; it is the first one's.
        var taken = new HashSet<OutlinedArea>();
        foreach (var sector in world.Sectors)
        {
            var found = new List<OutlinedArea>();
            foreach (var point in sector.Areas)
                if (areas.At(point) is { } area && taken.Add(area))
                    found.Add(area);
                else
                    logger.Warn($"An area of sector '{sector.Id}' stays unfilled: the outlines enclose none of its own at {point.X:0},{point.Y:0}");
            fills._fills[sector.Id] = (AreaFill.Create(root, $"MercHavoc.SectorFill {sector.Id}", found), null);
        }

        logger.Info($"Filled {taken.Count} of the strategic map's {areas.All.Count} areas in {clock.Elapsed.TotalMilliseconds:0} ms");
        return fills;
    }

    /// <summary>Colours the sectors by their <paramref name="states" />; one that hasn't changed isn't drawn anew.</summary>
    public void Show(IReadOnlyDictionary<string, SectorState> states)
    {
        foreach (var (id, state) in states.Select(s => (s.Key, s.Value)))
        {
            if (!_fills.TryGetValue(id, out var fill) || fill.Shown == state)
                continue;
            if (state.Contest is { } contest)
                fill.Fill.Show(HolderLook.Colour(state.Holder.Stripe, StripeAlpha), HolderLook.Colour(contest.By.Stripe, StripeAlpha));
            else
                fill.Fill.Show(HolderLook.Colour(state.Holder.Colour, FillAlpha));
            _fills[id] = (fill.Fill, state);
        }
    }

    /// <summary>The points of the map's outlines, from the bottom-left corner of <paramref name="frame" />, the crosshair's rect.</summary>
    public static List<IReadOnlyList<MapPoint>> Outlines(RectTransform frame) =>
        OutlineGroups.Select(name => frame.parent.Find(name)).Where(group => group != null)
            .SelectMany(group => group.GetComponentsInChildren<UILineRenderer>())
            .Where(line => line.Points != null)
            .Select(line => (IReadOnlyList<MapPoint>)line.Points.Select(point => ToMap(line, point, frame)).ToList()).ToList();

    // A line renderer draws its points from its pivot, as shares of its size or in units.
    private static MapPoint ToMap(UILineRenderer line, Vector2 point, RectTransform frame)
    {
        var rect = line.rectTransform;
        var scale = line.RelativeSize ? rect.rect.size : Vector2.one;
        var local = frame.InverseTransformPoint(rect.TransformPoint(Vector2.Scale(point - rect.pivot, scale)));
        return new MapPoint(local.x - frame.rect.xMin, local.y - frame.rect.yMin);
    }
}
