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
///     The window over the whole strategic map with one contract of the board, or the accepted one
///     (<see cref="ContractDetails" />), over a refusal line, Accept and Close. It fills the content of the game's region
///     popup, whose own parts are off, so the game closes it with Escape and Back; closed, it leaves the map. Accept sets out
///     for the contract. The accepted one has Go On in its place, or on arrival Deploy, which opens the squad selection
///     (<see cref="SquadSelection.Begin" />), and Give Up beside it. Giving up, and a trip on which the funds don't cover an
///     upkeep, are confirmed with a button of their own. While the window shows, the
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
    private Button _confirm = null!;
    private Button _giveUp = null!;
    private Button _accept = null!;
    private Button _close = null!;
    private Question _asked;
    private UIGridRenderer? _grid;
    private UiEscapeMenuManager? _escapeMenu;
    private string? _contractId;
    private bool _stale;

    // What the window asks to confirm: a trip on which the funds don't cover an upkeep, or giving the contract up.
    private enum Question
    {
        None,
        Bankruptcy,
        GiveUp
    }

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
            window._escapeMenu = EscapeMenus.Of(window);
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
        if (OutfitContracts.Find(contractId) == null)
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
        var contract = OutfitContracts.Find(_contractId);
        if (contract == null)
        {
            Close();
            return;
        }

        ContractDetails.Build(_contract, contract, OutfitContracts.Book().Reputation, ActiveOutfit.Company!.SquadLimit, OutfitContracts.Intel(contract),
            OutfitWar.WinOf(contract), OutfitWorld.DaysTo(contract), _grid);
        Ask(Question.None);
        Refuse(Notices.Take());
    }

    /// <summary>Asks about going on with the trip to the contract shown, on which the funds don't cover an upkeep.</summary>
    public void AskToGoOn() => Ask(Question.Bankruptcy);

    // The first button: accepts the contract, goes on with its trip or chooses the squad on arrival; "Cancel" while it asks.
    private void Proceed()
    {
        if (_asked == Question.Bankruptcy)
            Ask(Question.None);
        else if (HasArrived)
            Run(() => SquadSelection.Begin());
        else if (OutfitContracts.BankruptingUpkeep(_contractId!) != null)
            Ask(Question.Bankruptcy);
        else
            SetOut();
    }

    // A contract in the outfit's own sector has nothing to travel: the window stays, with Deploy.
    private void SetOut() => Run(() =>
    {
        if (!IsAccepted)
            OutfitContracts.Accept(_contractId!);
        ContractBoardMap.Halt();
        if (HasArrived)
        {
            Show();
            return;
        }

        ContractBoardMap.Travel();
        Close();
    });

    private void GiveUp() => Ask(_asked == Question.GiveUp ? Question.None : Question.GiveUp);

    private void Confirm()
    {
        if (_asked == Question.Bankruptcy)
            SetOut();
        else
            Run(() =>
            {
                OutfitContracts.GiveUp();
                ContractBoardMap.Halt();
                Close();
            });
    }

    private void Run(Action action)
    {
        Refuse(null);
        Refuse(MenuAction.Run(action, ContractBoardMap.Logger));
    }

    private bool IsAccepted => _contractId != null && OutfitContracts.Book().Accepted?.Id == _contractId;

    private bool HasArrived => IsAccepted && OutfitWorld.Journey?.HasArrived(ActiveOutfit.Company!.Date) != false;

    // Shows the buttons with the question asked. The one pressed turns to Cancel, and another confirms, so pressing one
    // twice never does.
    private void Ask(Question question)
    {
        _asked = question;
        var label = HasArrived ? "Deploy" : IsAccepted ? "Go On" : "Accept";
        NativeWidgets.SetLabel(_accept, question == Question.Bankruptcy ? "Cancel" : label);
        _accept.interactable = question != Question.GiveUp && (IsAccepted || OutfitContracts.Book().Accepted == null);
        NativeWidgets.SetLabel(_giveUp, question == Question.GiveUp ? "Cancel" : "Give Up");
        _giveUp.interactable = question != Question.Bankruptcy;
        _giveUp.gameObject.SetActive(IsAccepted);
        NativeWidgets.SetLabel(_confirm, question == Question.GiveUp ? "Give Up Contract" : $"{label} and Go Bankrupt");
        _confirm.gameObject.SetActive(question != Question.None);

        var shown = new[] { _confirm, _giveUp, _accept, _close }.Where(b => b.gameObject.activeSelf && b.interactable).ToList();
        for (var i = 0; i < shown.Count; i++)
            NavigationKeys.Link(shown[i], left: i > 0 ? shown[i - 1] : null, right: i < shown.Count - 1 ? shown[i + 1] : null);
    }

    private void Focus()
    {
        if (EventSystem.current != null && !Covered)
            EventSystem.current.SetSelectedGameObject((_accept.interactable ? _accept : _close).gameObject);
    }

    private bool Covered => MenuTabs.Blocked || (_escapeMenu != null && _escapeMenu.PanelOpen);

    private void Update()
    {
        if (_stale)
            ShowAgain();
        if (EventSystem.current == null)
            return;
        if (Covered)
            NavigationKeys.Release(transform);
        else if (EventSystem.current.currentSelectedGameObject == null)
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
        _confirm = FooterButton(footer, "", Confirm);
        _giveUp = FooterButton(footer, "Give Up", GiveUp);
        _accept = FooterButton(footer, "Accept", Proceed);
        _close = FooterButton(footer, "Close", Close);
    }

    /// <summary>A button of the row at a window's bottom.</summary>
    internal static Button FooterButton(Transform footer, string label, Action onClick)
    {
        var button = NativeWidgets.Button(footer, label, onClick);
        button.GetComponentInChildren<TMP_Text>(true).fontSize = ButtonTextSize;
        var layout = NativeWidgets.Layout(button);
        layout.minWidth = layout.preferredWidth = ButtonWidth;
        layout.minHeight = layout.preferredHeight = ButtonHeight;
        return button;
    }
}
