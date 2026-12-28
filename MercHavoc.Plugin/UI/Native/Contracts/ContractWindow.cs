using System;
using System.Collections.Generic;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.UI.Extensions;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The window of the strategic map's region popup, over the whole map: at the left the region's name over a list for
///     its contracts, a fifth of the width, and at the right a contract (<see cref="ContractDetails" />) over a refusal
///     line, Accept and Close. While it shows, the map under it takes no input. The gamepad's navigation stick and the
///     arrow keys, which the game's menus leave unbound, move along the list and between it and the buttons, as long as
///     neither a modal screen nor the escape menu is in front and nothing outside the window has the selection.
/// </summary>
internal sealed class ContractWindow : MonoBehaviour
{
    private const int Padding = 16;
    private const float Spacing = 16f;
    private const float ListShare = 1f;
    private const float ContractShare = 4f;
    private const float ButtonWidth = 260f;
    private const float ButtonHeight = 44f;
    private const float ButtonTextSize = 20f;

    private TMP_Text _region = null!;
    private RectTransform _contract = null!;
    private TMP_Text _refusal = null!;
    private Button _accept = null!;
    private Button _close = null!;
    private UIGridRenderer? _grid;
    private Button? _start;
    private UiEscapeMenuManager? _escapeMenu;
    private Action _refresh = null!;
    private bool _stale;
    private string? _shownId;

    /// <summary>The column that holds the list's rows.</summary>
    public RectTransform List { get; private set; } = null!;

    /// <summary>The name over the list.</summary>
    public string Region
    {
        set => _region.text = value;
    }

    /// <summary>The refusal shown beside the buttons, or empty.</summary>
    public string Refusal
    {
        set => _refusal.text = value;
    }

    /// <summary>
    ///     Adds the window over <paramref name="content" />, the popup's part that opens and closes with it. The satellite
    ///     images take their grid from <paramref name="grid" />. <paramref name="refresh" /> is called when the window shows
    ///     again without <see cref="Filled" /> having followed, as after a visit to another tab.
    /// </summary>
    public static ContractWindow Create(RectTransform content, UIGridRenderer? grid, Action accept, Action refresh)
    {
        var rect = (RectTransform)new GameObject("MercHavoc.ContractWindow", typeof(RectTransform)).transform;
        try
        {
            rect.SetParent(content, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var window = rect.gameObject.AddComponent<ContractWindow>();
            window._grid = grid;
            window._refresh = refresh;
            window._escapeMenu = FindAnyObjectByType<UiEscapeMenuManager>(FindObjectsInactive.Include);
            window.Build(accept, window.Close);
            return window;
        }
        catch
        {
            DestroyImmediate(rect.gameObject);
            throw;
        }
    }

    /// <summary>
    ///     Shows <paramref name="contract" />, with what the outfit's <paramref name="reputation" /> has to do with it, for a
    ///     squad of up to <paramref name="squadLimit" /> units, the rows its sensors tell of the force, <paramref name="intel" />,
    ///     and what completing it moves the front of its sector, <paramref name="front" />, or null.
    /// </summary>
    public void Show(Contract contract, Reputation reputation, int squadLimit, IReadOnlyList<SheetRow> intel, (Holder Side, int Segments)? front)
    {
        if (_shownId == contract.Id)
            return;
        Clear();
        ContractDetails.Build(_contract, contract, reputation, squadLimit, intel, front, _grid);
        _shownId = contract.Id;
    }

    /// <summary>Shows no contract.</summary>
    public void Clear()
    {
        _shownId = null;
        for (var i = _contract.childCount - 1; i >= 0; i--)
            DestroyImmediate(_contract.GetChild(i).gameObject);
    }

    /// <summary>Closes the popup the window is over, which leaves the map.</summary>
    public void Close() => transform.parent.gameObject.SetActive(false);

    /// <summary>Marks the list as the board's of now.</summary>
    public void Filled() => _stale = false;

    /// <summary>Shows the list from its first row.</summary>
    public void ScrollToTop() => List.GetComponentInParent<ScrollRect>(true).verticalNormalizedPosition = 1f;

    /// <summary>
    ///     Links the list's <paramref name="rows" /> and the buttons for navigation, which starts at the row
    ///     <paramref name="selected" /> and returns to it from the buttons.
    /// </summary>
    public void Link(IReadOnlyList<Button> rows, int selected)
    {
        for (var i = 0; i < rows.Count; i++)
            Link(rows[i], up: i > 0 ? rows[i - 1] : null, down: i < rows.Count - 1 ? rows[i + 1] : _accept, right: _accept);
        _start = rows[selected];
        Link(_accept, up: _start, left: _start, right: _close);
        Link(_close, up: _start, left: _accept);
    }

    /// <summary>Puts navigation at its start, the selected contract's row, unless something is in front of the window.</summary>
    public void Focus()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem != null && _start != null && !Covered)
            eventSystem.SetSelectedGameObject(_start.gameObject);
    }

    private bool Covered => MenuTabs.Blocked || (_escapeMenu != null && _escapeMenu.PanelOpen);

    private void Update()
    {
        if (_stale)
        {
            _stale = false;
            _refresh();
        }

        var eventSystem = EventSystem.current;
        if (eventSystem == null || Covered)
            return;

        var control = eventSystem.currentSelectedGameObject;
        if (control == null)
            Focus();
        else if (control.transform.IsChildOf(transform) && Pressed(Keyboard.current) is { } direction)
            ExecuteEvents.Execute(control, new AxisEventData(eventSystem) { moveDir = direction }, ExecuteEvents.moveHandler);
    }

    private static MoveDirection? Pressed(Keyboard? keyboard)
    {
        if (keyboard == null)
            return null;
        if (keyboard.upArrowKey.wasPressedThisFrame)
            return MoveDirection.Up;
        if (keyboard.downArrowKey.wasPressedThisFrame)
            return MoveDirection.Down;
        if (keyboard.leftArrowKey.wasPressedThisFrame)
            return MoveDirection.Left;
        return keyboard.rightArrowKey.wasPressedThisFrame ? MoveDirection.Right : null;
    }

    private void OnEnable()
    {
        _stale = true;
        ContractBoardMap.SetInteractable(false);
        UiAnimation.FadeIn(this);
    }

    private void OnDisable() => ContractBoardMap.SetInteractable(true);

    private void Build(Action accept, Action close)
    {
        var frame = NativeWidgets.Row(NativeWidgets.Backdrop(transform), Spacing);
        frame.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding, Padding);

        var side = HubRows.Pane(frame, ListShare, true);
        var list = ContractDetails.Section(side, "Contracts");
        NativeWidgets.Layout(list.parent).flexibleHeight = 1f;
        _region = list.parent.GetComponentInChildren<TMP_Text>(true);
        List = NativeWidgets.ScrollList(list);

        var main = HubRows.Pane(frame, ContractShare, true);
        main.GetComponent<VerticalLayoutGroup>().spacing = Spacing;
        _contract = NativeWidgets.Column(main, Spacing);
        NativeWidgets.Layout(_contract).flexibleHeight = 1f;

        var footer = NativeWidgets.Row(main, Spacing, false);
        footer.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        _refusal = NativeWidgets.Label(footer, "", NativeWidgets.RefusalColor);
        var refusal = NativeWidgets.Layout(_refusal);
        refusal.preferredWidth = 0f;
        refusal.flexibleWidth = 1f;
        _accept = FooterButton(footer, "Accept", accept);
        _close = FooterButton(footer, "Close", close);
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

    private static void Link(Selectable control, Selectable? up = null, Selectable? down = null, Selectable? left = null, Selectable? right = null) =>
        control.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
}
