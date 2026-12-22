using System;
using System.Linq;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Outfits;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The sections of the outfit's base as a list: each one's name, a mark per level (one in all for modules) lit up to
///     what is fitted, and what is in work or, without work, that it is damaged or the entry fitted.
/// </summary>
internal static class BaseSectionList
{
    private const float EntryHeight = 40f;
    private const float EntrySpacing = 4f;
    private const float NameWidth = 260f;
    private const float TextSize = 20f;
    private const float MarkWidth = 28f;
    private const float MarkHeight = 10f;
    private const float MarkSpacing = 6f;

    private static readonly Color UnlitColor = new(1f, 1f, 1f, 0.18f);

    /// <summary>The height of a list of <paramref name="count" /> sections.</summary>
    public static float Height(int count) => count * (EntryHeight + EntrySpacing) - EntrySpacing;

    /// <summary>
    ///     Adds the list to <paramref name="parent" />, the section <paramref name="selected" /> marked; pressing one runs
    ///     <paramref name="select" /> with its id. Returns what moves the mark.
    /// </summary>
    public static SelectionMarks<string> Build(Transform parent, Company company, string selected, Action<string> select)
    {
        var list = NativeWidgets.Column(parent, EntrySpacing);
        var marks = company.Base.Sections.ToDictionary(section => section.Id, section => Entry(list, company, section, () => select(section.Id)));
        marks[selected](true);
        return new SelectionMarks<string>(selected, (id, marked) => marks[id](marked));
    }

    // A section's row; returns what marks it as the selected one or not.
    private static Action<bool> Entry(Transform list, Company company, BaseSection section, Action onClick)
    {
        var row = NativeWidgets.BareButton(list, section.Label, onClick, (button, text) =>
        {
            Line(text, Color.white, TextAlignmentOptions.Left);
            var name = NativeWidgets.Layout(text);
            name.minWidth = name.preferredWidth = NameWidth;
            var group = button.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(16, 16, 0, 0);
            group.spacing = MarkSpacing;
            group.childAlignment = TextAnchor.MiddleLeft;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = group.childForceExpandHeight = false;
            var layout = NativeWidgets.Layout(button);
            layout.minHeight = layout.preferredHeight = EntryHeight;
            NativeWidgets.MarkEntry(button, false);
        });

        var fitted = company.Base.EntryIn(section.Id);
        var levels = section.Kind == BaseSectionKind.Levels;
        var reached = fitted == null ? 0 : levels ? section.Entries.TakeWhile(entry => entry != fitted).Count() + 1 : 1;
        var lit = Enumerable.Range(0, levels ? section.Entries.Count : 1).Select(index => Mark(row.transform, index < reached)).ToList().Take(reached).ToList();

        var work = company.Base.InstallationIn(section.Id);
        var damaged = company.Base.IsDamaged(section.Id);
        var state = NativeWidgets.Label(row.transform, work != null
            ? $"{(work.EntryId == null ? "Repaired" : section.Entry(work.EntryId)!.Label)} {MercText.DaysLeft(company.Date, work.Completes)}"
            : damaged ? "Damaged" : fitted?.Label ?? "Empty");
        Line(state, work != null ? Color.white : damaged ? NativeWidgets.RefusalColor : NativeWidgets.MutedColor, TextAlignmentOptions.Right);
        var rest = NativeWidgets.Layout(state);
        rest.preferredWidth = 0f;
        rest.flexibleWidth = 1f;

        return marked =>
        {
            NativeWidgets.MarkEntry(row, marked);
            foreach (var mark in lit)
                mark.color = marked ? NativeWidgets.SelectedColor : Color.white;
        };
    }

    private static Image Mark(Transform row, bool lit)
    {
        var mark = NativeWidgets.Fill(row, "MercHavoc.Level", lit ? Color.white : UnlitColor).GetComponent<Image>();
        var layout = NativeWidgets.Layout(mark);
        layout.minWidth = layout.preferredWidth = MarkWidth;
        layout.minHeight = layout.preferredHeight = MarkHeight;
        return mark;
    }

    private static void Line(TMP_Text text, Color color, TextAlignmentOptions alignment)
    {
        text.fontSize = TextSize;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }
}
