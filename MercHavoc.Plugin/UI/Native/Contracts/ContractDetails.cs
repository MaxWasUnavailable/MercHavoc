using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Maps;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UI.Extensions;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     A contract in the contract window (<see cref="ContractWindow" />): a title line with its name and the job at a
///     glance, under it the map's satellite image (turned for a turned map) beside the briefing, the employer and the
///     target, and under those the objectives, what completing it changes and what failing it changes side by side. The
///     sections and rows are those of <see cref="ContractSheet" />.
/// </summary>
internal static class ContractDetails
{
    private const float Spacing = 12f;
    private const float FactSize = 22f;
    private const float CaptionSize = 15f;
    private const float BriefingSize = 28f;
    private const float SmallestBriefingSize = 18f;
    private const float PartySize = 26f;
    private const float RowSize = 22f;
    private const float RowSpacing = 10f;
    private const float RowNameWidth = 150f;
    private const float FrameWidth = 2f;
    private const int FramePadding = 14;

    // The height of a section with six rows, so the image keeps its size from one contract to the next.
    private const float OutcomesHeight = 300f;

    private static readonly Color FrameFill = new(0.15f, 0.15f, 0.15f);
    private static readonly TurnedImage Preview = new();

    /// <summary>
    ///     Builds <paramref name="contract" /> into <paramref name="root" />, a column, with what the outfit's
    ///     <paramref name="reputation" /> has to do with it, for a squad of up to <paramref name="squadLimit" /> units, and
    ///     what its sensors tell of the force, <paramref name="intel" />, and what completing it moves the front of its sector,
    ///     <paramref name="front" />, <paramref name="travelDays" /> away from the outfit. The satellite image's grid is a copy of <paramref name="grid" />.
    /// </summary>
    public static void Build(RectTransform root, Contract contract, Reputation reputation, int squadLimit, IReadOnlyList<SheetRow> intel,
        (Holder Side, int Segments)? front, int travelDays, UIGridRenderer? grid)
    {
        var sheet = ContractSheet.Of(contract, MissionTemplates.ObjectiveLines(contract), reputation, squadLimit, intel, front, travelDays).ToDictionary(section => section.Kind);
        Title(root, sheet[SheetSectionKind.Contract].Title, sheet[SheetSectionKind.Contract].Rows);

        var middle = Panes(root);
        NativeWidgets.Layout(middle).flexibleHeight = 1f;
        var satellite = Section(middle, "Satellite Image");
        // As the surroundings of the land on the game's pictures, so a picture runs on into its frame.
        satellite.GetComponent<Image>().color = Color.black;
        Satellite(satellite, contract, grid);
        var about = HubRows.Pane(middle, 1f, true);
        about.GetComponent<VerticalLayoutGroup>().spacing = Spacing;
        var briefing = Section(about, "Description");
        NativeWidgets.Layout(briefing.parent).flexibleHeight = 1f;
        Briefing(briefing, contract.Briefing ?? "");
        var parties = Panes(about);
        NativeWidgets.Layout(parties).flexibleHeight = 0f;
        Rows(parties, sheet[SheetSectionKind.Employer]);
        Rows(parties, sheet[SheetSectionKind.Target]);

        var outcomes = Panes(root);
        var outcomesLayout = NativeWidgets.Layout(outcomes);
        outcomesLayout.minHeight = OutcomesHeight;
        outcomesLayout.flexibleHeight = 0f;
        foreach (var kind in new[] { SheetSectionKind.Objectives, SheetSectionKind.Completed, SheetSectionKind.Failed })
            if (sheet.TryGetValue(kind, out var section))
                Rows(outcomes, section);
    }

    /// <summary>A text that fills its section and shrinks to fit it, so a long one takes no height from the sections around it.</summary>
    internal static void Briefing(Transform section, string text)
    {
        var label = Text(section, text, BriefingSize);
        label.enableAutoSizing = true;
        label.fontSizeMin = SmallestBriefingSize;
        label.fontSizeMax = BriefingSize;
        var layout = NativeWidgets.Layout(label);
        layout.preferredHeight = 0f;
        layout.flexibleHeight = 1f;
    }

    /// <summary>
    ///     A window's title line: <paramref name="title" />, and at the right each of <paramref name="facts" /> over its name,
    ///     set off by a rule as in the status bar.
    /// </summary>
    internal static void Title(Transform root, string title, IEnumerable<SheetRow> facts)
    {
        var line = NativeWidgets.Row(root, Spacing, false);
        line.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        NativeWidgets.Layout(line).flexibleHeight = 0f;
        NativeWidgets.Layout(NativeWidgets.Title(line, title)).flexibleWidth = 1f;
        foreach (var row in facts)
        {
            var layout = NativeWidgets.Layout(NativeWidgets.Fill(line, "MercHavoc.Rule", NativeWidgets.RuleColor));
            layout.minWidth = layout.preferredWidth = FrameWidth;
            layout.flexibleHeight = 1f;

            var fact = NativeWidgets.Column(line, 0f);
            NativeWidgets.Layout(fact).flexibleWidth = 0f;
            Text(fact, row.Value, FactSize, HubRows.ToneColor(row.Tone)).textWrappingMode = TextWrappingModes.NoWrap;
            Text(fact, row.Name, CaptionSize, NativeWidgets.MutedColor).textWrappingMode = TextWrappingModes.NoWrap;
        }
    }

    // The map's picture as large as its frame takes it in its own proportions, under the grid the game draws over it.
    private static void Satellite(RectTransform frame, Contract contract, UIGridRenderer? grid)
    {
        var mission = MissionTemplates.Find(contract.Mission);
        if (mission == null || mission.MapData == null)
            return;

        var picture = new GameObject("MercHavoc.SatelliteImage", typeof(RectTransform)).AddComponent<Image>();
        picture.transform.SetParent(frame, false);
        picture.raycastTarget = false;
        NativeWidgets.Layout(picture).ignoreLayout = true;
        var lines = grid == null ? null : NativeClone.Instantiate(grid.gameObject, picture.transform, "MercHavoc.Grid").GetComponent<UIGridRenderer>();
        if (lines != null)
        {
            var rect = lines.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        MapLayouts.Show(contract.Layout, mission.MapData, picture, lines);
        if (picture.sprite == null)
        {
            picture.gameObject.SetActive(false);
            return;
        }

        if (TurnedMap.Applies(contract))
            picture.sprite = Preview.Of(picture.sprite);
        var fit = picture.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio = picture.sprite.rect.width / picture.sprite.rect.height;
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
    }

    // A section of the sheet: names in a column as wide as the longest, values beside them. A row without a name takes the
    // section's width.
    private static void Rows(Transform parent, SheetSection section)
    {
        var body = Section(parent, section.Title);
        var names = new List<TMP_Text>();
        foreach (var row in section.Rows)
        {
            var color = HubRows.ToneColor(row.Tone);
            if (row.Name.Length == 0)
            {
                Text(body, row.Value, PartySize, color);
                continue;
            }

            var line = NativeWidgets.Row(body, Spacing, false);
            names.Add(Text(line, row.Name, RowSize, NativeWidgets.MutedColor));
            var value = NativeWidgets.Layout(Text(line, row.Value, RowSize, color));
            value.preferredWidth = 0f;
            value.flexibleWidth = 1f;
        }

        var width = names.Select(name => Mathf.Ceil(name.GetPreferredValues(name.text).x)).Append(RowNameWidth).Max();
        foreach (var layout in names.Select(NativeWidgets.Layout))
            layout.minWidth = layout.preferredWidth = width;
    }

    // A row of panes as tall as the tallest.
    private static RectTransform Panes(Transform parent)
    {
        var row = NativeWidgets.Row(parent, Spacing);
        row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;
        return row;
    }

    /// <summary>A window like the game's, a white header over a white frame filled dark, sharing its row's width; returns the frame's column.</summary>
    internal static RectTransform Section(Transform parent, string title) => Framed(parent, title);

    /// <summary>The frame of a <see cref="Section" /> without a header; returns its column.</summary>
    internal static RectTransform Frame(Transform parent) => Framed(parent, null);

    private static RectTransform Framed(Transform parent, string? title)
    {
        var window = HubRows.Pane(parent, 1f);
        window.name = title == null ? "MercHavoc.Frame" : $"MercHavoc.Section {title}";
        var group = window.GetComponent<VerticalLayoutGroup>();
        group.spacing = 0f;
        var width = (int)FrameWidth;
        group.padding = new RectOffset(width, width, title == null ? width : 0, width);
        window.gameObject.AddComponent<Image>().color = Color.white;
        if (title != null)
            NativeWidgets.Header(window, title);

        var body = NativeWidgets.Column(window, RowSpacing);
        NativeWidgets.Layout(body).flexibleHeight = 1f;
        body.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(FramePadding, FramePadding, FramePadding, FramePadding);
        body.gameObject.AddComponent<Image>().color = FrameFill;
        return body;
    }

    private static TMP_Text Text(Transform parent, string text, float size, Color? color = null)
    {
        var label = NativeWidgets.Label(parent, text, color);
        label.fontSize = size;
        return label;
    }
}
