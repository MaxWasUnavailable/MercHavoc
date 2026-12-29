using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Text;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Contracts;
using MercHavoc.Plugin.UI.Native.Hub;
using MercHavoc.Plugin.Worlds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Encounters;

/// <summary>
///     The content of the encounter window (<see cref="EncounterScreen" />): the title line of the contract window with who
///     is met, where and on which day of the trip, the text in a frame, and under it the choices on offer as numbered rows,
///     which all look the same. Once one is made, what came of it takes the place of the text, and what changed that of the
///     choices, over the button that closes the window.
/// </summary>
internal static class EncounterPage
{
    private const float Spacing = 16f;
    private const float ChoiceSpacing = 12f;
    private const float ChoiceHeight = 60f;
    private const float ChoiceSize = 24f;
    private const float SmallestChoiceSize = 16f;
    private const float NumberWidth = 48f;
    private const float RuleWidth = 2f;
    private const float ChangeSize = 22f;

    // The changes one column holds; more of them take two.
    private const int ColumnRows = 4;

    /// <summary>
    ///     Builds <paramref name="encounter" /> before its choice; pressing one runs <paramref name="onPick" /> with its index.
    ///     Returns the choices' buttons from the top.
    /// </summary>
    public static IReadOnlyList<Button> BuildChoices(RectTransform root, EncounterView encounter, Action<int> onPick)
    {
        var column = Begin(root, encounter, encounter.Text);
        var choices = NativeWidgets.Column(column, ChoiceSpacing);
        NativeWidgets.Layout(choices).flexibleHeight = 0f;
        var buttons = encounter.Choices.Select((choice, i) => Choice(choices, i + 1, choice.Text, () => onPick(choice.Index))).ToList();
        for (var i = 0; i < buttons.Count; i++)
            NavigationKeys.Link(buttons[i], up: i > 0 ? buttons[i - 1] : null, down: i < buttons.Count - 1 ? buttons[i + 1] : null);
        return buttons;
    }

    /// <summary>Builds what came of a choice in <paramref name="encounter" />; returns the button that runs <paramref name="onClose" />.</summary>
    public static Button BuildOutcome(RectTransform root, EncounterView encounter, AnsweredEncounter answered, Action onClose)
    {
        var column = Begin(root, encounter, answered.Text);
        var changes = answered.Changes.Where(change => change.Line != null).ToList();
        if (changes.Count > 0)
            Changes(column, changes);

        var footer = NativeWidgets.Row(column, Spacing, false);
        footer.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
        var close = ContractWindow.FooterButton(footer, "Continue", onClose);
        NavigationKeys.Link(close);
        return close;
    }

    // The title line and the text, which takes the height the rest leaves.
    private static RectTransform Begin(RectTransform root, EncounterView encounter, string text)
    {
        var column = NativeWidgets.Column(root, Spacing);
        ContractDetails.Title(column, encounter.Title, Facts(encounter));
        var frame = ContractDetails.Frame(column);
        NativeWidgets.Layout(frame.parent).flexibleHeight = 1f;
        ContractDetails.Briefing(frame, text);
        return column;
    }

    private static IEnumerable<SheetRow> Facts(EncounterView encounter)
    {
        if (encounter.With != null)
            yield return new SheetRow("Met", HolderLook.FactionOf(encounter.With)?.Label ?? encounter.With);
        yield return new SheetRow("Location", encounter.Sector.Name);
        if (encounter.Moment != EncounterMoment.Waiting && OutfitWorld.Journey is { } journey)
            yield return new SheetRow("Travel Day", Formats.Share(journey.DaysOut(ActiveOutfit.Company!.Date), journey.DaysInAll));
    }

    private static Button Choice(Transform parent, int number, string text, Action onClick) =>
        NativeWidgets.BareButton(parent, text, onClick, (button, label) =>
        {
            ButtonStyle.Offer.Apply(button);
            var size = NativeWidgets.Layout(button);
            size.minHeight = size.preferredHeight = ChoiceHeight;
            size.flexibleHeight = 0f;
            var group = button.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(0, (int)Spacing, 0, 0);
            group.spacing = Spacing;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = true;

            var digit = NativeWidgets.Label(button.transform, number.ToString(), Color.white);
            digit.fontSize = ChoiceSize;
            digit.alignment = TextAlignmentOptions.Center;
            var cell = NativeWidgets.Layout(digit);
            cell.minWidth = cell.preferredWidth = NumberWidth;
            var rule = NativeWidgets.Layout(NativeWidgets.Fill(digit.transform, "MercHavoc.Rule", Color.white));
            var edge = (RectTransform)rule.transform;
            edge.anchorMin = Vector2.right;
            edge.anchorMax = Vector2.one;
            edge.pivot = new Vector2(1f, 0.5f);
            edge.sizeDelta = new Vector2(RuleWidth, 0f);

            label.transform.SetAsLastSibling();
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = SmallestChoiceSize;
            label.fontSizeMax = ChoiceSize;
            var rest = NativeWidgets.Layout(label);
            rest.preferredWidth = 0f;
            rest.flexibleWidth = 1f;
            _ = new EdgeFrame(button.transform, Color.white, RuleWidth);
        });

    private static void Changes(Transform parent, IReadOnlyList<EncounterChange> changes)
    {
        var frame = ContractDetails.Frame(parent);
        NativeWidgets.Layout(frame.parent).flexibleHeight = 0f;
        var row = NativeWidgets.Row(frame, Spacing);
        var perColumn = changes.Count > ColumnRows ? (changes.Count + 1) / 2 : changes.Count;
        for (var start = 0; start < changes.Count; start += perColumn)
        {
            var pane = HubRows.Pane(row, 1f);
            foreach (var change in changes.Skip(start).Take(perColumn))
                NativeWidgets.Label(pane, change.Line!, HubRows.ToneColor(change.Tone)).fontSize = ChangeSize;
        }
    }
}
