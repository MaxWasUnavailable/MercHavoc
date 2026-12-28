using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Reputations;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Deployment;
using MercHavoc.Plugin.UI.Native.Hub;
using MercHavoc.Plugin.Worlds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The strategic map's region popup (<see cref="MissionPanelHandler" />) as the region's contract board: a window over
///     the map (<see cref="ContractWindow" />) in place of the game's list of missions, with a row per contract on the
///     region's missions, copied from that list's mission button. It opens with a contract selected. Hovering a row shows
///     its contract, clicking it selects it, and leaving it shows the selected one again. Accept opens the squad selection
///     for the selected contract (<see cref="SquadSelection.Begin" />), whose Deploy accepts it and launches its mission; a
///     refusal shows in red beside the buttons. Close and Escape close the popup, which leaves the map. A window left open
///     under another tab lists the board anew when the map shows again.
/// </summary>
[Feature(ContractBoardMap.FeatureName)]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector._targetImage))]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector._missionNameText))]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector._availableIndicator))]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector._availableColor))]
[RequiresMember(typeof(MissionPanelHandler), nameof(MissionPanelHandler._content))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._gridRenderer))]
[RequiresMember(typeof(MissionListBuilder), nameof(MissionListBuilder._scrollRect))]
[RequiresMember(typeof(MissionListBuilder), nameof(MissionListBuilder._scrollCoroutine))]
internal static class ContractPopup
{
    private const string ModPrefix = "MercHavoc.";
    private const string Title = "Contracts";
    private const float NameSize = 24f;
    private const float TermsSize = 20f;

    // How much of the selected colour the row of a contract shown but not selected takes.
    private const float ShownTint = 0.35f;

    // Keeps a chip at a line's end inside the row.
    private const float RowMargin = 8f;

    private static readonly List<Row> Rows = [];
    private static ContractWindow? _window;
    private static List<MissionData> _missions = [];
    private static GameObject? _rowTemplate;
    private static string? _preselected;

    /// <summary>The id of the contract selected in the popup, or null.</summary>
    public static string? SelectedId { get; private set; }

    /// <summary>The contracts of the popup's rows, in order.</summary>
    public static IEnumerable<Contract> Contracts => Rows.Select(r => r.Contract);

    /// <summary>Forgets the popup of the scene that was left.</summary>
    internal static void Reset()
    {
        Rows.Clear();
        _window = null;
        _missions = [];
        _rowTemplate = null;
        _preselected = null;
        SelectedId = null;
    }

    /// <summary>Makes the contract with id <paramref name="contractId" /> the selected one when the popup is next built with it.</summary>
    internal static void Preselect(string contractId) => _preselected = contractId;

    /// <summary>
    ///     Shows the contracts on <paramref name="missions" />, which <paramref name="builder" /> just listed, in the
    ///     popup's window: a row each, the preselected contract or else the first one selected, and the waiting notice
    ///     (<see cref="Notices" />). A list of missions outside a region popup only loses its mission buttons.
    /// </summary>
    public static void Build(MissionListBuilder builder, List<MissionData> missions)
    {
        var popup = builder.GetComponentInParent<MissionPanelHandler>(true);
        if (popup == null || popup._content == null)
        {
            HideMissionButtons(builder);
            return;
        }

        if (_window == null)
            _window = Open(builder, (RectTransform)popup._content.transform);
        _missions = missions;
        _rowTemplate = builder.ListItemPrefab;
        _window.Region = ContractBoardMap.RegionName(missions) ?? Title;

        var preselected = _preselected;
        _preselected = null;
        Fill(preselected);
    }

    // The board as it is now in the window left open: the selected contract stays while it is on offer, and a region
    // without contracts closes the window.
    private static void Refresh()
    {
        if (_window == null || _rowTemplate == null)
            return;

        try
        {
            if (Fill(SelectedId) && Rows.Count == 0)
                _window.Close();
        }
        catch (Exception e)
        {
            ContractBoardMap.Logger.Error("Failed to list the region's contracts anew", e);
        }
    }

    // Lists the board's contracts on the popup's missions and selects one (ContractMap.Selection); false, with the
    // reason on the refusal line, when the board can't be read.
    private static bool Fill(string? preferred)
    {
        var window = _window!;
        window.Filled();
        Rows.Clear();
        SelectedId = null;
        foreach (Transform row in window.List)
        {
            row.gameObject.SetActive(false);
            Object.Destroy(row.gameObject);
        }

        window.Clear();
        Refuse(null);

        IReadOnlyList<Contract> board;
        try
        {
            board = OutfitContracts.Board();
        }
        catch (InvalidOperationException e)
        {
            Refuse(e.Message);
            return false;
        }

        var listed = ContractMap.Contracts(board, _missions.Where(m => m != null).Select(m => m.name)).Select(i => board[i]).ToList();
        Rows.AddRange(listed.Select(contract => AddRow(window.List, _rowTemplate!, contract)));
        window.ScrollToTop();
        if (ContractMap.Selection(listed, preferred) is { } selected)
        {
            Select(selected);
            window.Focus();
        }

        if (Rows.Count > 0 && Notices.Take() is { } notice)
            Refuse(notice);
        return true;
    }

    // The window over the popup, whose own panel goes with the list of missions in it. The list still builds its hidden
    // buttons; without its scroll view it doesn't start the coroutine that scrolls them, which needs it active.
    private static ContractWindow Open(MissionListBuilder builder, RectTransform content)
    {
        if (builder._scrollCoroutine != null)
        {
            builder.StopCoroutine(builder._scrollCoroutine);
            builder._scrollCoroutine = null;
        }

        builder._scrollRect = null;
        foreach (Transform part in content)
            if (builder.transform.IsChildOf(part))
                part.gameObject.SetActive(false);
        var information = builder.GetComponentInParent<MissionInformationPanel>(true);
        return ContractWindow.Create(content, information == null ? null : information._gridRenderer, Accept, Refresh);
    }

    /// <summary>Selects the row of the contract with id <paramref name="contractId" /> and shows it.</summary>
    public static void Select(string contractId)
    {
        SelectedId = contractId;
        Refuse(null);
        if (_window != null)
            _window.Link(Rows.Select(r => r.Button).ToList(), Rows.FindIndex(r => r.Contract.Id == contractId));
        Show(contractId);
    }

    /// <summary>Shows the contract with id <paramref name="contractId" /> while its row is hovered.</summary>
    public static void Hover(string contractId) => Show(contractId);

    /// <summary>Shows the selected contract again once a row is left.</summary>
    public static void Unhover()
    {
        if (SelectedId != null)
            Show(SelectedId);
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
        if (_window == null || !_window.isActiveAndEnabled)
            return false;
        Refuse(Notices.Take());
        return true;
    }

    private static void Show(string contractId)
    {
        var row = Rows.FirstOrDefault(r => r.Contract.Id == contractId);
        if (row == null || _window == null)
            return;

        try
        {
            Mark(row);
            _window.Show(row.Contract, OutfitContracts.Book().Reputation, ActiveOutfit.Company!.SquadLimit, OutfitContracts.Intel(row.Contract), OutfitWar.WinOf(row.Contract));
            ContractBoardMap.Point(MissionTemplates.Find(row.Contract.Mission));
        }
        catch (Exception e)
        {
            ContractBoardMap.Logger.Error($"Failed to show contract '{row.Contract.Name}'", e);
        }
    }

    // Fills the selected contract's row with the selected colour, and the one shown, if another, with some of it.
    private static void Mark(Row shown)
    {
        foreach (var row in Rows.Where(r => r.Background != null))
            row.Background!.color = row.Contract.Id == SelectedId ? NativeWidgets.SelectedColor
                : row == shown ? Color.Lerp(row.Color, NativeWidgets.SelectedColor, ShownTint)
                : row.Color;
    }

    /// <summary>Shows <paramref name="message" /> on the popup's refusal line, or clears it for null.</summary>
    internal static void Refuse(string? message)
    {
        if (_window != null)
            _window.Refusal = message ?? "";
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
            if (child.GetComponentInChildren<MissionSelector>(true) != null)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
    }

    // A copy of the game's mission button: the contract's name over its difficulty and mission type, its employer, and its
    // pay, condition and what its target sends on top of its force, in the available colour.
    private static Row AddRow(Transform list, GameObject missionButton, Contract contract)
    {
        var copy = NativeClone.Stage(missionButton, $"{ModPrefix}Contract {contract.Name}");
        var selector = copy.GetComponentInChildren<MissionSelector>(true);
        var background = selector == null ? null : selector._targetImage;
        var label = selector == null ? null : selector._missionNameText;
        var color = selector == null ? Color.white : selector._availableColor;
        if (selector != null && selector._availableIndicator != null)
            selector._availableIndicator.SetActive(true);
        NativeClone.Strip(copy);
        NativeClone.Place(copy, list);

        TMP_Text text = label != null ? label : copy.GetComponentInChildren<TMP_Text>(true);
        var type = contract.Type == null ? "" : $" {ContractTemplate.TypeName(contract.Type)}";
        var difficulty = TextChips.Mark(HubRows.Toned(Difficulties.Label(contract.Difficulty), Difficulties.Tone(contract.Difficulty)));
        var hostility = Hostilities.Label(contract.Hostility) is { } word ? $" {TextChips.Mark(HubRows.Toned(word, Hostilities.Tone(contract.Hostility)))}" : "";
        var twist = contract.Twist?.Label is { } condition ? $" {TextChips.Mark(condition)}" : "";
        TextChips.Attach(text);
        text.margin += new Vector4(0f, 0f, RowMargin, 0f);
        text.fontSize = NameSize;
        text.text = $"{contract.Name}\n<size={TermsSize}>{difficulty}{type}\n{contract.EmployerName}\n{MercText.Scrip(contract.Pay)}{twist}{hostility}</size>";
        if (background != null)
            background.color = color;

        var layout = NativeWidgets.Layout(copy.transform);
        var height = layout.preferredHeight > 0f ? layout.preferredHeight : ((RectTransform)missionButton.transform).rect.height;

        var button = copy.GetComponentInChildren<Button>(true);
        button.onClick.AddListener(() => Select(contract.Id));
        copy.AddComponent<ContractRow>().Initialize(contract.Id, text, layout, height);
        return new Row(contract, button, background, color);
    }

    private sealed class Row(Contract contract, Button button, Image? background, Color color)
    {
        public Contract Contract { get; } = contract;

        public Button Button { get; } = button;

        public Image? Background { get; } = background;

        public Color Color { get; } = color;
    }
}
