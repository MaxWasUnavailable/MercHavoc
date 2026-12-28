using System;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Text;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     An offer in the list beside the strategic map: its employer's emblem, its name and pay over its difficulty, employer,
///     type, conditions and days in all. Opened, it has under it the days of travel and work, the day it is done, the pay
///     per day, the location and the target, the front it would move, and Details.
/// </summary>
internal sealed class OfferRow
{
    /// <summary>The fill of an offer that isn't selected.</summary>
    public static readonly Color Fill = ButtonStyle.Offer.Rest;

    /// <summary>The text colour on <see cref="NativeWidgets.SelectedColor" />.</summary>
    public static readonly Color SelectedInk = new(0.1f, 0.1f, 0.1f);

    private const float RowHeight = 67.5f;
    private const float Border = 2.25f;
    private const float ChipSide = RowHeight - 2f * Border;
    private const float TextLeft = 73f;
    private const float TextRight = 12f;
    private const float NameSize = 21f;
    private const float LineSize = 16.5f;
    private const float SmallestLineSize = 12f;
    private const float PayWidth = 90f;
    private const float DaysWidth = 66f;
    private const float FactsHeight = 125f;
    private const float FactsWithFrontHeight = 177f;
    private const float FactSize = 18f;
    private const float CaptionSize = 14.5f;
    private const float FactsLeft = 13f;
    private const float FactStep = 129f;
    private const float FactLine = 55f;

    // The names of a map and a faction are longer than the figures above them.
    private const float LocationWidth = 172f;
    private const float FrontWidth = 248f;
    private const float FrontHeight = 16.5f;

    private static readonly Color FactsFill = new(0.085f, 0.08f, 0.08f);
    private static readonly Vector2 DetailsSize = new(140f, 34.5f);

    private readonly RectTransform _root;
    private readonly TMP_Text[] _texts;
    private RectTransform? _facts;

    /// <summary>Adds the row of <paramref name="offer" /> to the column <paramref name="parent" />; a click runs <paramref name="onClick" />.</summary>
    public OfferRow(Transform parent, BoardOffer offer, Action onClick)
    {
        Offer = offer;
        var contract = offer.Contract;
        _root = NativeWidgets.Column(parent, 0f);
        _root.name = $"MercHavoc.Offer {contract.Name}";

        TMP_Text name = null!;
        Button = NativeWidgets.BareButton(_root, contract.Name, onClick, (button, text) =>
        {
            name = text;
            ButtonStyle.Offer.Apply(button);
            var layout = NativeWidgets.Layout(button);
            layout.minHeight = layout.preferredHeight = RowHeight;
        });
        HolderLook.Chip(Button.transform, HolderLook.FactionOf(contract.EmployerId), new Vector2(Border, Border), ChipSide);
        Band(name, NameSize, TextAlignmentOptions.Left, 8f, PayWidth);
        var line = Line(Terms(contract), LineSize, TextAlignmentOptions.Left, 37f, DaysWidth);
        line.enableAutoSizing = true;
        line.fontSizeMin = SmallestLineSize;
        line.fontSizeMax = LineSize;
        TextChips.Attach(line);
        _texts =
        [
            name, line, Line(Formats.Amount(contract.Pay), NameSize, TextAlignmentOptions.Right, 8f, 0f),
            Line(Formats.Days(offer.Days), LineSize, TextAlignmentOptions.Right, 37f, 0f)
        ];
        _ = new EdgeFrame(Button.transform, Color.white, Border);
    }

    /// <summary>What it offers.</summary>
    public BoardOffer Offer { get; }

    /// <summary>The row itself.</summary>
    public Button Button { get; }

    /// <summary>Its Details button while it is open, or null.</summary>
    public Button? Details { get; private set; }

    /// <summary>
    ///     Selects and opens the row, with its days counted from <paramref name="today" />, the <paramref name="state" /> of
    ///     its sector and the segments <paramref name="won" /> with it, or null. Details runs <paramref name="onDetails" />.
    /// </summary>
    public void Open(CalendarDate today, SectorState? state, (Holder Side, int Segments)? won, Action onDetails)
    {
        Close();
        Paint(ButtonStyle.SelectedOffer, SelectedInk);

        var contract = Offer.Contract;
        var contest = won == null ? null : state?.Contest;
        _facts = NativeWidgets.Fill(_root, "MercHavoc.OfferFacts", FactsFill);
        var layout = NativeWidgets.Layout(_facts);
        layout.minHeight = layout.preferredHeight = contest == null ? FactsHeight : FactsWithFrontHeight;
        _ = new EdgeFrame(_facts, Color.white, Border);

        Fact(0f, 0f, FactStep, Offer.TravelDays.ToString(), "Travel Days");
        Fact(FactStep, 0f, FactStep, contract.Days.ToString(), "Work Days");
        Fact(2f * FactStep, 0f, FactStep, Formats.Day(Offer.DoneOn(today)), "Done");
        Fact(3f * FactStep, 0f, FactStep, Formats.Amount(Offer.PayPerDay), "Pay per Day");
        var target = HolderLook.FactionOf(contract.TargetId)?.Label ?? contract.TargetName;
        Fact(0f, FactLine, LocationWidth, contract.Map, "Location");
        Fact(LocationWidth, FactLine, 3f * FactStep - LocationWidth, target, "Target");

        var detailsTop = 13f + FactLine;
        if (contest != null)
        {
            var top = 15f + 2f * FactLine;
            HolderLook.Front(_facts, state!.Holder, contest, new Vector2(FactsLeft, top), new Vector2(FrontWidth, FrontHeight), won);
            Text(_facts, "Front", CaptionSize, NativeWidgets.MutedColor, new Vector2(FactsLeft, top + 20f), FrontWidth, TextAlignmentOptions.Left);
            Text(_facts, $"{Formats.Signed(won!.Value.Segments)} {won.Value.Side.Label} if Won", CaptionSize, NativeWidgets.SelectedColor, new Vector2(FactsLeft, top + 20f), FrontWidth,
                TextAlignmentOptions.Right);
            detailsTop = top;
        }

        Details = NativeWidgets.Button(_facts, "Details", onDetails);
        var rect = (RectTransform)Details.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-FactsLeft, -detailsTop);
        rect.sizeDelta = DetailsSize;
    }

    /// <summary>Closes the row and takes its mark away.</summary>
    public void Close()
    {
        Details = null;
        if (_facts == null)
            return;

        // Destroyed at the end of the frame, as it can hold the control being pressed.
        _facts.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(_facts.gameObject);
        _facts = null;
        Paint(ButtonStyle.Offer, Color.white);
    }

    /// <summary>Puts the row after those before it in the list.</summary>
    public void MoveToEnd() => _root.SetAsLastSibling();

    /// <summary>What the row and its open part cover.</summary>
    public RectTransform Rect => _root;

    private static string Terms(Contract contract)
    {
        var difficulty = TextChips.Mark(HubRows.Toned(Difficulties.Label(contract.Difficulty), Difficulties.Tone(contract.Difficulty)));
        var employer = HolderLook.FactionOf(contract.EmployerId)?.Label ?? contract.EmployerName;
        var type = contract.Type == null ? "" : $"  <alpha=#A8>{ContractTemplate.TypeName(contract.Type)}<alpha=#FF>";
        var twist = contract.Twist?.Label is { } condition ? $"   {TextChips.Mark($"<color=#FFFFFF>{condition}</color>")}" : "";
        var hostility = Hostilities.Label(contract.Hostility) is { } word ? $"   {TextChips.Mark(HubRows.Toned(word, Hostilities.Tone(contract.Hostility)))}" : "";
        return $" {difficulty}  {employer}{type}{twist}{hostility}";
    }

    private void Paint(ButtonStyle style, Color ink)
    {
        style.Apply(Button);
        foreach (var text in _texts)
            text.color = ink;
    }

    // A value over its caption with a rule at its left, its top-left corner from that of the open part's first one.
    private void Fact(float x, float y, float width, string value, string caption)
    {
        HolderLook.Place(NativeWidgets.Fill(_facts!, "MercHavoc.Rule", NativeWidgets.RuleColor), new Vector2(FactsLeft + x, 10f + y), new Vector2(1.5f, 42f));
        Text(_facts!, value, FactSize, Color.white, new Vector2(FactsLeft + x + 10f, 9f + y), width - 14f, TextAlignmentOptions.Left);
        Text(_facts!, caption, CaptionSize, NativeWidgets.MutedColor, new Vector2(FactsLeft + x + 10f, 32f + y), width - 14f, TextAlignmentOptions.Left);
    }

    private static void Text(Transform parent, string value, float size, Color colour, Vector2 at, float width, TextAlignmentOptions alignment)
    {
        var text = NativeWidgets.Label(parent, value, colour);
        Style(text, size, alignment);
        HolderLook.Place(text.rectTransform, at, new Vector2(width, size * 1.3f));
    }

    private TMP_Text Line(string value, float size, TextAlignmentOptions alignment, float top, float reserved)
    {
        var text = NativeWidgets.Label(Button.transform, value, Color.white);
        Band(text, size, alignment, top, reserved);
        return text;
    }

    // A line across the row beside its emblem, without what is reserved at its right.
    private static void Band(TMP_Text text, float size, TextAlignmentOptions alignment, float top, float reserved)
    {
        Style(text, size, alignment);
        var rect = text.rectTransform;
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(TextLeft, -top - size * 1.3f);
        rect.offsetMax = new Vector2(-TextRight - reserved, -top);
    }

    private static void Style(TMP_Text text, float size, TextAlignmentOptions alignment)
    {
        text.fontSize = size;
        text.alignment = alignment;
        text.margin = Vector4.zero;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
    }
}
