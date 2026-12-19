using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Reputations;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.UI.Native.Deployment;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The strategic map's region popup (<see cref="MissionPanelHandler" />) as the region's contract board: its list
///     holds a row per contract on the region's missions instead of the game's mission buttons, copied from the list's
///     own mission button. Hovering a row shows its contract in the game's mission information panel
///     (<see cref="ContractDetails" />), clicking it selects it, and leaving it shows the selected one again. An "Accept"
///     button next to Close opens the squad selection for the selected contract (<see cref="SquadSelection.Begin" />),
///     whose Deploy accepts it and launches its mission; a refusal shows in red under the buttons.
/// </summary>
[Feature(ContractBoardMap.FeatureName)]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector._targetImage))]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector._missionNameText))]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector._availableIndicator))]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector._availableColor))]
[RequiresMember(typeof(MissionPanelHandler), nameof(MissionPanelHandler._content))]
[RequiresMember(typeof(MissionListBuilder), nameof(MissionListBuilder._scrollRect))]
[RequiresMember(typeof(MissionListBuilder), nameof(MissionListBuilder._scrollCoroutine))]
internal static class ContractPopup
{
    private const string ModPrefix = "MercHavoc.";
    private const string AcceptName = ModPrefix + "AcceptButton";
    private const string RefusalName = ModPrefix + "Refusal";
    private const string AcceptLabel = "Accept";
    private const string Title = "Contracts";
    private const float Gap = 8f;
    private const float RefusalHeight = 90f;
    private const float RefusalSize = 18f;

    // Keeps a chip at a line's end inside the row, whose right edge lies a little under the list's scroll bar.
    private const float RowMargin = 8f;

    private static readonly List<Row> Rows = [];
    private static readonly Vector3[] Corners = new Vector3[4];
    private static MissionInformationPanel? _details;
    private static TMP_Text? _refusal;
    private static string? _preselected;

    /// <summary>The id of the contract selected in the popup, or null.</summary>
    public static string? SelectedId { get; private set; }

    /// <summary>The contracts of the popup's rows, in order.</summary>
    public static IEnumerable<Contract> Contracts => Rows.Select(r => r.Contract);

    /// <summary>Forgets the popup of the scene that was left.</summary>
    internal static void Reset()
    {
        Rows.Clear();
        _details = null;
        _refusal = null;
        _preselected = null;
        SelectedId = null;
    }

    /// <summary>Makes the contract with id <paramref name="contractId" /> the selected one when the popup is next built with it.</summary>
    internal static void Preselect(string contractId) => _preselected = contractId;

    /// <summary>
    ///     Replaces the mission buttons <see cref="MissionListBuilder.BuildList" /> just made for
    ///     <paramref name="missions" /> with a row per contract on those missions, adds the popup's Accept button and
    ///     refusal line if it has none, and shows the preselected contract and the waiting notice (<see cref="Notices" />).
    ///     The list opens at its first row.
    /// </summary>
    public static void Build(MissionListBuilder builder, List<MissionData> missions)
    {
        KeepAtTop(builder);
        HideMissionButtons(builder);
        Rows.Clear();
        var popup = builder.GetComponentInParent<MissionPanelHandler>(true);
        _details = builder.GetComponentInParent<MissionInformationPanel>(true);
        _refusal = popup == null ? null : Controls(popup, builder.transform);
        Refuse(null);

        var preselected = _preselected;
        _preselected = null;
        SelectedId = null;
        IReadOnlyList<Contract> board;
        try
        {
            board = OutfitContracts.Board();
        }
        catch (InvalidOperationException e)
        {
            Refuse(e.Message);
            return;
        }

        foreach (var index in ContractMap.Contracts(board, missions.Where(m => m != null).Select(m => m.name)))
            Rows.Add(AddRow(builder, board[index]));
        if (Rows.Any(r => r.Contract.Id == preselected))
            Select(preselected!);
        if (Notices.Take() is { } notice)
            Refuse(notice);
    }

    // BuildList starts a scroll to the list's last row for the next frame; it is stopped and the list shown from the top.
    private static void KeepAtTop(MissionListBuilder builder)
    {
        if (builder._scrollCoroutine != null)
        {
            builder.StopCoroutine(builder._scrollCoroutine);
            builder._scrollCoroutine = null;
        }

        if (builder._scrollRect != null)
            builder._scrollRect.verticalNormalizedPosition = 1f;
    }

    /// <summary>Selects the row of the contract with id <paramref name="contractId" /> and shows it.</summary>
    public static void Select(string contractId)
    {
        SelectedId = contractId;
        Refuse(null);
        foreach (var row in Rows.Where(r => r.Background != null))
            row.Background!.color = row.Contract.Id == contractId ? NativeWidgets.SelectedColor : row.Color;
        Show(contractId);
    }

    /// <summary>Shows the contract with id <paramref name="contractId" /> while its row is hovered.</summary>
    public static void Hover(string contractId) => Show(contractId);

    /// <summary>Shows the selected contract again, or nothing, once a row is left.</summary>
    public static void Unhover()
    {
        if (SelectedId != null)
            Show(SelectedId);
        else if (_details != null)
            ContractDetails.Hide(_details);
    }

    /// <summary>Opens the squad selection for the selected contract, or shows why it can't.</summary>
    public static void Accept()
    {
        Refuse(null);
        var refusal = MenuAction.Run(() =>
        {
            var board = OutfitContracts.Board();
            var index = IndexOf(board, SelectedId);
            if (index < 0)
                throw new InvalidOperationException("Pick a contract first.");
            SquadSelection.Begin(index);
        }, ContractBoardMap.Logger);
        if (refusal != null)
            Refuse(refusal);
    }

    /// <summary>Shows the waiting notice (<see cref="Notices" />) on the refusal line while the popup is open; false while it isn't.</summary>
    internal static bool ShowNotice()
    {
        if (_refusal == null || !_refusal.isActiveAndEnabled)
            return false;
        Refuse(Notices.Take());
        return true;
    }

    private static void Show(string contractId)
    {
        var row = Rows.FirstOrDefault(r => r.Contract.Id == contractId);
        if (row == null || _details == null)
            return;

        try
        {
            ContractDetails.Show(_details, row.Contract, OutfitContracts.Book().Reputation);
        }
        catch (Exception e)
        {
            ContractBoardMap.Logger.Error($"Failed to show contract '{row.Contract.Name}'", e);
        }
    }

    /// <summary>Shows <paramref name="message" /> on the popup's refusal line, or clears it for null.</summary>
    internal static void Refuse(string? message)
    {
        if (_refusal != null)
            _refusal.text = message ?? "";
    }

    private static int IndexOf(IReadOnlyList<Contract> board, string? contractId)
    {
        for (var i = 0; i < board.Count; i++)
            if (board[i].Id == contractId)
                return i;
        return -1;
    }

    // Hidden at once and destroyed at the end of the frame, after BuildList has made them.
    private static void HideMissionButtons(PrefabList builder)
    {
        foreach (Transform child in builder.ContentList)
            if (child.GetComponentInChildren<MissionSelector>(true) != null || child.name.StartsWith(ModPrefix, StringComparison.Ordinal))
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
    }

    // A copy of the list's mission button: the contract's name over its difficulty, mission type, employer, pay, condition
    // and what its target sends on top of its force, in the available colour.
    private static Row AddRow(PrefabList builder, Contract contract)
    {
        var copy = NativeClone.Stage(builder.ListItemPrefab, $"{ModPrefix}Contract {contract.Name}");
        var selector = copy.GetComponentInChildren<MissionSelector>(true);
        var background = selector == null ? null : selector._targetImage;
        var label = selector == null ? null : selector._missionNameText;
        var color = selector == null ? Color.white : selector._availableColor;
        if (selector != null && selector._availableIndicator != null)
            selector._availableIndicator.SetActive(true);
        NativeClone.Strip(copy);
        NativeClone.Place(copy, builder.ContentList);

        TMP_Text text = label != null ? label : copy.GetComponentInChildren<TMP_Text>(true);
        var type = contract.Type == null ? "" : $"{ContractTemplate.TypeName(contract.Type)}, ";
        var difficulty = TextChips.Mark(HubRows.Toned(Difficulties.Label(contract.Difficulty), Difficulties.Tone(contract.Difficulty)));
        var hostility = Hostilities.Label(contract.Hostility) is { } word ? $" {TextChips.Mark(HubRows.Toned(word, Hostilities.Tone(contract.Hostility)))}" : "";
        var twist = contract.Twist?.Label is { } condition ? $" {TextChips.Mark(condition)}" : "";
        TextChips.Attach(text);
        text.margin += new Vector4(0f, 0f, RowMargin, 0f);
        text.text = $"{contract.Name}\n<size=75%>{difficulty} {type}{contract.EmployerName}, {MercText.Scrip(contract.Pay)}{twist}{hostility}</size>";
        if (background != null)
            background.color = color;

        var layout = NativeWidgets.Layout(copy.transform);
        var height = layout.preferredHeight > 0f ? layout.preferredHeight : ((RectTransform)builder.ListItemPrefab.transform).rect.height;

        var button = copy.GetComponentInChildren<Button>(true);
        if (button != null)
            button.onClick.AddListener(() => Select(contract.Id));
        copy.AddComponent<ContractRow>().Initialize(contract.Id, text, layout, height);
        return new Row(contract, background, color);
    }

    // The popup's Accept button left of its Close button, both half the panel wide, and the refusal line under them;
    // added once per popup.
    private static TMP_Text? Controls(MissionPanelHandler popup, Transform list)
    {
        var panel = popup._content == null ? null : ChildOn(list, popup._content.transform);
        if (panel == null)
            return null;

        var existing = panel.Find(RefusalName);
        if (existing != null)
            return existing.GetComponent<TMP_Text>();

        Retitle(panel, list);
        var close = panel.Cast<Transform>().Select(t => t.GetComponent<Button>()).FirstOrDefault(b => b != null);
        if (close == null)
        {
            ContractBoardMap.Logger.Warn("The region popup has no Close button; it gets no Accept button");
            return null;
        }

        var panelRect = (RectTransform)panel;
        var closeRect = (RectTransform)close.transform;
        var area = RectIn(panelRect, closeRect);
        var width = (panelRect.rect.width - Gap) / 2f;
        SetRect(panelRect, closeRect, new Rect(area.xMax - width, area.yMin, width, area.height));

        var accept = NativeClone.Instantiate(close.gameObject, panel, AcceptName);
        SetRect(panelRect, (RectTransform)accept.transform, new Rect(area.xMax - 2f * width - Gap, area.yMin, width, area.height));
        var acceptLabel = accept.GetComponentInChildren<TMP_Text>(true);
        if (acceptLabel != null)
            acceptLabel.text = AcceptLabel;
        accept.GetComponent<Button>().onClick.AddListener(Accept);

        var closeLabel = close.GetComponentInChildren<TMP_Text>(true);
        if (closeLabel == null)
            return null;
        var refusal = NativeClone.Instantiate(closeLabel.gameObject, panel, RefusalName).GetComponent<TMP_Text>();
        SetRect(panelRect, refusal.rectTransform, new Rect(panelRect.rect.xMin + Gap, area.yMin - Gap - RefusalHeight, panelRect.rect.width - Gap, RefusalHeight));
        refusal.text = "";
        refusal.color = NativeWidgets.RefusalColor;
        refusal.fontSize = RefusalSize;
        refusal.alignment = TextAlignmentOptions.TopLeft;
        refusal.textWrappingMode = TextWrappingModes.Normal;
        refusal.margin = Vector4.zero;
        refusal.raycastTarget = false;
        return refusal;
    }

    // The panel's title is the text outside its list and buttons; localisation would set it back.
    private static void Retitle(Transform panel, Transform list)
    {
        var title = panel.Cast<Transform>()
            .Where(child => !list.IsChildOf(child) && child.GetComponentInChildren<Button>(true) == null)
            .Select(child => child.GetComponentInChildren<TMP_Text>(true))
            .FirstOrDefault(text => text != null);
        if (title != null)
            NativeWidgets.Relabel(title, Title);
    }

    // The child of root that holds descendant.
    private static Transform? ChildOn(Transform descendant, Transform root)
    {
        for (var t = descendant; t != null; t = t.parent)
            if (t.parent == root)
                return t;
        return null;
    }

    // The rect of child in parent's local space.
    private static Rect RectIn(RectTransform parent, RectTransform child)
    {
        child.GetWorldCorners(Corners);
        Vector2 min = parent.InverseTransformPoint(Corners[0]);
        Vector2 max = parent.InverseTransformPoint(Corners[2]);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static void SetRect(RectTransform parent, RectTransform child, Rect area)
    {
        child.anchorMin = child.anchorMax = child.pivot = Vector2.zero;
        child.anchoredPosition = area.min - parent.rect.min;
        child.sizeDelta = area.size;
    }

    private sealed class Row(Contract contract, Image? background, Color color)
    {
        public Contract Contract { get; } = contract;

        public Image? Background { get; } = background;

        public Color Color { get; } = color;
    }
}
