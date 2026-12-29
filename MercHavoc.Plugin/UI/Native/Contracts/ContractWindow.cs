using System;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Deployment;
using MercHavoc.Plugin.Worlds;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.UI.Extensions;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The window over the whole strategic map with one contract of the board (<see cref="ContractDetails" />) over a
///     refusal line, Accept and Close. It fills the content of the game's region popup, whose own parts are off, so the game
///     closes it with Escape and Back; closed, it leaves the map. Accept opens the squad selection for the contract
///     (<see cref="SquadSelection.Begin" />), whose Deploy accepts it and launches its mission. While the window shows, the
///     map under it takes no input. Left open under another tab, it shows its contract anew with the map, or closes when that
///     is no longer on the board. The gamepad's navigation stick and the arrow keys move between its buttons.
/// </summary>
internal sealed class ContractWindow : MonoBehaviour
{
    private const int Padding = 16;
    private const float Spacing = 16f;
    private const float ButtonWidth = 260f;
    private const float ButtonHeight = 44f;
    private const float ButtonTextSize = 20f;

    private RectTransform _contract = null!;
    private TMP_Text _refusal = null!;
    private Button _accept = null!;
    private Button _close = null!;
    private UIGridRenderer? _grid;
    private UiEscapeMenuManager? _escapeMenu;
    private string? _contractId;
    private bool _stale;

    /// <summary>Whether the window shows.</summary>
    public bool IsOpen => isActiveAndEnabled;

    /// <summary>
    ///     Adds the window to <paramref name="content" />, the region popup's part that opens and closes, in place of what it
    ///     holds; it shows with it. The satellite images take their grid from <paramref name="grid" />.
    /// </summary>
    public static ContractWindow Create(RectTransform content, UIGridRenderer? grid)
    {
        foreach (Transform part in content)
            part.gameObject.SetActive(false);
        var rect = (RectTransform)new GameObject("MercHavoc.ContractWindow", typeof(RectTransform)).transform;
        try
        {
            rect.SetParent(content, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var window = rect.gameObject.AddComponent<ContractWindow>();
            window._grid = grid;
            window._escapeMenu = FindAnyObjectByType<UiEscapeMenuManager>(FindObjectsInactive.Include);
            window.Build();
            return window;
        }
        catch
        {
            DestroyImmediate(rect.gameObject);
            throw;
        }
    }

    /// <summary>Opens the window with the contract with the id <paramref name="contractId" />.</summary>
    public void Open(string contractId)
    {
        if (OutfitContracts.Board().All(c => c.Id != contractId))
            throw new InvalidOperationException("The contract is no longer on the board.");
        _contractId = contractId;
        transform.parent.gameObject.SetActive(true);
        Show();
        Focus();
    }

    /// <summary>Shows <paramref name="message" /> beside the buttons, or nothing for null.</summary>
    public void Refuse(string? message) => _refusal.text = message ?? "";

    private void Close() => transform.parent.gameObject.SetActive(false);

    private void Show()
    {
        _stale = false;
        NativeWidgets.Clear(_contract);
        Refuse(null);
        var contract = OutfitContracts.Board().FirstOrDefault(c => c.Id == _contractId);
        if (contract == null)
        {
            Close();
            return;
        }

        ContractDetails.Build(_contract, contract, OutfitContracts.Book().Reputation, ActiveOutfit.Company!.SquadLimit, OutfitContracts.Intel(contract),
            OutfitWar.WinOf(contract), OutfitWorld.DaysTo(contract.Map, contract.Layout) ?? 0, _grid);
        Refuse(Notices.Take());
    }

    private void Accept()
    {
        Refuse(null);
        Refuse(MenuAction.Run(() =>
        {
            var index = OutfitContracts.Board().ToList().FindIndex(c => c.Id == _contractId);
            if (index < 0)
                throw new InvalidOperationException("The contract is no longer on the board.");
            SquadSelection.Begin(index);
        }, ContractBoardMap.Logger));
    }

    private void Focus()
    {
        if (EventSystem.current != null && !Covered)
            EventSystem.current.SetSelectedGameObject(_accept.gameObject);
    }

    private bool Covered => MenuTabs.Blocked || (_escapeMenu != null && _escapeMenu.PanelOpen);

    private void Update()
    {
        if (_stale)
            ShowAgain();
        if (EventSystem.current == null || Covered)
            return;
        if (EventSystem.current.currentSelectedGameObject == null)
            Focus();
        else
            NavigationKeys.Drive(transform, Focus);
    }

    private void ShowAgain()
    {
        try
        {
            Show();
        }
        catch (Exception e)
        {
            _stale = false;
            ContractBoardMap.Logger.Error("Failed to show the contract again", e);
        }
    }

    private void OnEnable()
    {
        _stale = _contractId != null;
        ContractBoardMap.SetInteractable(false);
        UiAnimation.FadeIn(this);
    }

    private void OnDisable() => ContractBoardMap.OnWindowClosed();

    private void Build()
    {
        var frame = NativeWidgets.Column(NativeWidgets.Backdrop(transform), Spacing);
        frame.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding, Padding);
        _contract = NativeWidgets.Column(frame, Spacing);
        NativeWidgets.Layout(_contract).flexibleHeight = 1f;

        var footer = NativeWidgets.Row(frame, Spacing, false);
        footer.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        _refusal = NativeWidgets.Label(footer, "", NativeWidgets.RefusalColor);
        var refusal = NativeWidgets.Layout(_refusal);
        refusal.preferredWidth = 0f;
        refusal.flexibleWidth = 1f;
        _accept = FooterButton(footer, "Accept", Accept);
        _close = FooterButton(footer, "Close", Close);
        NavigationKeys.Link(_accept, right: _close);
        NavigationKeys.Link(_close, left: _accept);
    }

    private static Button FooterButton(Transform footer, string label, Action onClick)
    {
        var button = NativeWidgets.Button(footer, label, onClick);
        button.GetComponentInChildren<TMP_Text>(true).fontSize = ButtonTextSize;
        var layout = NativeWidgets.Layout(button);
        layout.minWidth = layout.preferredWidth = ButtonWidth;
        layout.minHeight = layout.preferredHeight = ButtonHeight;
        return button;
    }
}
