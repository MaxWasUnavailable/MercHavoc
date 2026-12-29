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
///     per day, the location and the target, the front it would move, and Details. One with allies has the target's emblem
///     beside the employer's under stripes of both sides, and "Allied Support" in place of its type.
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
    private const float BandHeight = 9f;
    private const float TextLeft = 73f;
    private const float TextRight = 12f;
    private const float NameSize = 21f;
    private const float LineSize = 16.5f;
    private const float SmallestLineSize = 12f;
    // The middle of the row's lines from its top, and the height of a line's box in font sizes; one too low for the font shows nothing.
    private const float NameCentre = 21f;
    private const float LineCentre = 47.5f;
    private const float LineShare = 1.8f;
    private const float PayWidth = 90f;
    private const float DaysWidth = 66f;
    private const float FactsHeight = 125f;
    private const float FactsWithFrontHeight = 177f;
    private const float FactSize = 18f;
    private const float SmallestFactSize = 13f;
    private const float CaptionSize = 14.5f;
    private const float FactsLeft = 13f;
    private const float FactStep = 123f;
    private const float FactLine = 55f;

    // The names of a map and a faction are longer than the figures above them.
    private const float LocationWidth = 188f;
    // What is left of the second line beside Details.
    private const float TargetWidth = 160f;
    private const float FrontWidth = 248f;
    private const float FrontHeight = 16.5f;

    private static readonly Color FactsFill = new(0.085f, 0.08f, 0.08f);
    private static readonly Vector2 DetailsSize = new(110f, 34.5f);

    private const float ActionHeight = 38f;
    private const float ActionGap = 12f;

    private readonly RectTransform _root;
    private readonly TMP_Text[] _texts;
    private RectTransform? _facts;
    private TMP_Text? _travel;
    private TMP_Text? _done;
    private TMP_Text? _perDay;

    /// <summary>
    ///     Adds the row of <paramref name="offer" /> to the column <paramref name="parent" />; a click runs
    ///     <paramref name="onClick" />. The accepted contract's has <paramref name="status" /> in place of its type.
    /// </summary>
    public OfferRow(Transform parent, BoardOffer offer, string? status, Action onClick)
    {
        Offer = offer;
        Status = status;
        var contract = offer.Contract;
        _root = NativeWidgets.Column(parent, 0f);
        _root.name = $"MercHavoc.Offer {contract.Name}";

        var employer = HolderLook.FactionOf(contract.EmployerId);
        if (contract.Allies != null)
        {
            var band = NativeWidgets.Fill(_root, "MercHavoc.Band", Color.white);
            var height = NativeWidgets.Layout(band);
            height.minHeight = height.preferredHeight = BandHeight;
            HolderLook.Stripes(band, employer, HolderLook.FactionOf(contract.TargetId));
        }

        TMP_Text name = null!;
        Button = NativeWidgets.BareButton(_root, contract.Name, onClick, (button, text) =>
        {
            name = text;
            ButtonStyle.Offer.Apply(button);
            var layout = NativeWidgets.Layout(button);
            layout.minHeight = layout.preferredHeight = RowHeight;
        });
        var chip = new Vector2(contract.Allies == null ? ChipSide : ChipSide / 2f, ChipSide);
        HolderLook.Chip(Button.transform, employer, new Vector2(Border, Border), chip);
        if (contract.Allies != null)
            HolderLook.Chip(Button.transform, HolderLook.FactionOf(contract.TargetId), new Vector2(Border + chip.x, Border), chip);
        Band(name, NameSize, TextAlignmentOptions.Left, NameCentre, PayWidth);
        var line = Line(Terms(contract, status), LineSize, TextAlignmentOptions.Left, LineCentre, DaysWidth);
        line.enableAutoSizing = true;
        line.fontSizeMin = SmallestLineSize;
        line.fontSizeMax = LineSize;
        TextChips.Attach(line);
        _texts =
        [
            name, line, Line(Formats.Amount(contract.Pay), NameSize, TextAlignmentOptions.Right, NameCentre, 0f),
            Line(Formats.Days(offer.Days), LineSize, TextAlignmentOptions.Right, LineCentre, 0f)
        ];
        name.color = Color.white;
        _ = new EdgeFrame(Button.transform, Color.white, Border);
    }

    /// <summary>What it offers.</summary>
    public BoardOffer Offer { get; private set; }

    /// <summary>How the accepted contract stands, or null for an offer.</summary>
    public string? Status { get; private set; }

    /// <summary>The button of the accepted contract that goes on with it, while the row is open; else null.</summary>
    public Button? Action { get; private set; }

    /// <summary>The row itself.</summary>
    public Button Button { get; }

    /// <summary>Its Details button while it is open, or null.</summary>
    public Button? Details { get; private set; }

    /// <summary>
    ///     Selects and opens the row, with its days counted from <paramref name="today" />, the <paramref name="state" /> of
    ///     its sector and the segments <paramref name="won" /> with it, or null. Details runs <paramref name="onDetails" />, and
    ///     the accepted contract's <see cref="Action" /> runs <paramref name="onAction" />.
    /// </summary>
    public void Open(CalendarDate today, SectorState? state, (Holder Side, int Segments)? won, Action onDetails, Action onAction)
    {
        Close();
        Paint(ButtonStyle.SelectedOffer, SelectedInk);

        var contract = Offer.Contract;
        var contest = won == null ? null : state?.Contest;
        _facts = NativeWidgets.Fill(_root, "MercHavoc.OfferFacts", FactsFill);
        var layout = NativeWidgets.Layout(_facts);
        var height = contest != null ? FactsWithFrontHeight : contract.Allies != null ? FactsHeight + FactLine : FactsHeight;
        layout.minHeight = layout.preferredHeight = height + (Status == null ? 0f : ActionHeight + ActionGap);
        _ = new EdgeFrame(_facts, Color.white, Border);

        _travel = Fact(0f, 0f, FactStep, Offer.TravelDays.ToString(), "Travel Days");
        Fact(FactStep, 0f, FactStep, contract.Days.ToString(), "Work Days");
        _done = Fact(2f * FactStep, 0f, FactStep, Formats.Day(Offer.DoneOn(today)), "Done");
        _perDay = Fact(3f * FactStep, 0f, FactStep, Formats.Amount(Offer.PayPerDay), "Pay per Day");
        var target = HolderLook.FactionOf(contract.TargetId)?.Label ?? contract.TargetName;
        Fact(0f, FactLine, LocationWidth, contract.Map, "Location");
        Fact(LocationWidth, FactLine, contest == null && contract.Allies == null ? TargetWidth : 3f * FactStep - LocationWidth, target, "Target");
        var detailsTop = 13f + FactLine;
        if (contract.Allies is { } allies)
        {
            // Without a front, the allies take its line and Details stands beside them.
            Fact(contest == null ? 0f : 3f * FactStep, contest == null ? 2f * FactLine : FactLine, FactStep, allies.Size, "Allies");
            detailsTop += FactLine;
        }

        if (contest != null)
        {
            var top = 15f + 2f * FactLine;
            HolderLook.Front(_facts, state!.Holder, contest, new Vector2(FactsLeft, top), new Vector2(FrontWidth, FrontHeight), won);
            Text(_facts, "Front", CaptionSize, NativeWidgets.MutedColor, new Vector2(FactsLeft, top + 20f), FrontWidth, TextAlignmentOptions.Left);
            Text(_facts, $"{Formats.Signed(won!.Value.Segments)} {won.Value.Side.Label} If Won", CaptionSize, NativeWidgets.SelectedColor, new Vector2(FactsLeft, top + 20f), FrontWidth,
                TextAlignmentOptions.Right);
            detailsTop = top;
        }

        Details = NativeWidgets.Button(_facts, "Details", onDetails);
        var rect = (RectTransform)Details.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-FactsLeft, -detailsTop);
        rect.sizeDelta = DetailsSize;
        if (Status == null)
            return;

        Action = NativeWidgets.Button(_facts, "", onAction);
        rect = (RectTransform)Action.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.right;
        rect.pivot = new Vector2(0.5f, 0f);
        rect.offsetMin = new Vector2(FactsLeft, ActionGap);
        rect.offsetMax = new Vector2(-FactsLeft, ActionGap + ActionHeight);
    }

    /// <summary>Shows <paramref name="offer" />, the same contract on another day, and its <paramref name="status" /> in the texts the row has.</summary>
    public void Update(BoardOffer offer, string? status, CalendarDate today)
    {
        Offer = offer;
        if (status != Status)
        {
            Status = status;
            _texts[1].text = Terms(offer.Contract, status);
            Fit();
        }

        _texts[3].text = Formats.Days(offer.Days);
        if (_facts == null)
            return;
        _travel!.text = offer.TravelDays.ToString();
        _done!.text = Formats.Day(offer.DoneOn(today));
        _perDay!.text = Formats.Amount(offer.PayPerDay);
    }

    /// <summary>
    ///     Leaves the employer out of the accepted contract's line where it would shrink and the row shows both sides'
    ///     emblems; to be called once the row has its width.
    /// </summary>
    public void Fit()
    {
        var line = _texts[1];
        if (Status != null && Offer.Contract.Allies != null && line.GetPreferredValues(line.text).x > line.rectTransform.rect.width)
            line.text = Terms(Offer.Contract, Status, false);
    }

    /// <summary>Closes the row and takes its mark away.</summary>
    public void Close()
    {
        Details = null;
        Action = null;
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

    private static string Terms(Contract contract, string? status, bool named = true)
    {
        var difficulty = DifficultyChip(contract);
        var employer = named ? $"  {HolderLook.FactionOf(contract.EmployerId)?.Label ?? contract.EmployerName}" : "";
        // Beside the difficulty and in place of the type, away from the chips for the target's reinforcements.
        var allies = contract.Allies == null ? "" : $"   {TextChips.Mark($"<color=#FFFFFF>{ContractAllies.Label}</color>")} ";
        var type = status != null ? $"   {TextChips.Mark($"<color=#FFFFFF>{status}</color>")}"
            : contract.Type == null || contract.Allies != null ? "" :$"  <alpha=#A8>{ContractTemplate.TypeName(contract.Type)}<alpha=#FF>";
        var twist = contract.Twist?.Label is { } condition ? $"   {TextChips.Mark($"<color=#FFFFFF>{condition}</color>")}" : "";
        var hostility = Hostilities.Label(contract.Hostility) is { } word ? $"   {TextChips.Mark(HubRows.Toned(word, Hostilities.Tone(contract.Hostility)))}" : "";
        return $" {difficulty}{allies}{employer}{type}{twist}{hostility}";
    }

    /// <summary>The chip of a contract's difficulty, readable whatever the colour of the text around it.</summary>
    public static string DifficultyChip(Contract contract)
    {
        var label = Difficulties.Label(contract.Difficulty);
        var tone = Difficulties.Tone(contract.Difficulty);
        return TextChips.Mark(tone == StatusTone.Normal ? $"<color=#FFFFFF>{label}</color>" : HubRows.Toned(label, tone));
    }

    private void Paint(ButtonStyle style, Color ink)
    {
        style.Apply(Button);
        foreach (var text in _texts)
            text.color = ink;
    }

    // A value over its caption with a rule at its left, its top-left corner from that of the open part's first one.
    private TMP_Text Fact(float x, float y, float width, string value, string caption)
    {
        HolderLook.Place(NativeWidgets.Fill(_facts!, "MercHavoc.Rule", NativeWidgets.RuleColor), new Vector2(FactsLeft + x, 10f + y), new Vector2(1.5f, 42f));
        var figure = Text(_facts!, value, FactSize, Color.white, new Vector2(FactsLeft + x + 10f, 5f + y), width - 14f, TextAlignmentOptions.Left);
        // A long name shrinks to its column.
        figure.enableAutoSizing = true;
        figure.fontSizeMin = SmallestFactSize;
        figure.fontSizeMax = FactSize;
        Text(_facts!, caption, CaptionSize, NativeWidgets.MutedColor, new Vector2(FactsLeft + x + 10f, 29f + y), width - 14f, TextAlignmentOptions.Left);
        return figure;
    }

    private static TMP_Text Text(Transform parent, string value, float size, Color colour, Vector2 at, float width, TextAlignmentOptions alignment)
    {
        var text = NativeWidgets.Label(parent, value, colour);
        Style(text, size, alignment);
        HolderLook.Place(text.rectTransform, at, new Vector2(width, size * LineShare));
        return text;
    }

    private TMP_Text Line(string value, float size, TextAlignmentOptions alignment, float centre, float reserved)
    {
        var text = NativeWidgets.Label(Button.transform, value, Color.white);
        Band(text, size, alignment, centre, reserved);
        return text;
    }

    // A line across the row beside its emblem, its middle at centre from the top, without what is reserved at its right.
    private static void Band(TMP_Text text, float size, TextAlignmentOptions alignment, float centre, float reserved)
    {
        Style(text, size, alignment);
        var rect = text.rectTransform;
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(TextLeft, -centre - size * LineShare / 2f);
        rect.offsetMax = new Vector2(-TextRight - reserved, -centre + size * LineShare / 2f);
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
