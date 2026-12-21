using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MercHavoc.Common.Gui;

/// <summary>
///     A modal screen over a root canvas, built from <see cref="OptionsParts" />: a dimmed layer with a canvas of its own
///     sorted above the menu's panels, which takes every press. The canvas's other controls take no input meanwhile, the game
///     stays paused as an escape menu left it, and a mission's HUD is covered (<see cref="HudCover" />). Modals stack: the
///     one opened last takes the input and the one under it waits. Escape and the gamepad's Back reach the top modal only,
///     innermost first: what <see cref="TakeEscape" /> takes, else a text field, else an open list, else the modal
///     (<see cref="OnEscape" />). A modal is in the block list of every <see cref="PanelNavigation" />, for some frames longer
///     than it shows, so no press reaches the menu under it too. A plugin that uses it declares
///     <c>PanelNavigation._blockList</c> on its own feature.
/// </summary>
public abstract class OptionsModal : MonoBehaviour
{
    /// <summary>The dim of a screen.</summary>
    public static readonly Color ScreenDim = new(0f, 0f, 0f, 0.75f);

    private const int SortingOrder = 100;
    private const int StackedOrder = 10;
    private const int HeldFrames = 3;

    private static readonly List<OptionsModal> Open = [];
    private static int _escapeFrame = -1;

    private readonly List<PanelNavigation> _navigation = [];
    private Canvas _canvas = null!;
    private OptionsParts? _parts;
    private CanvasGroup _group = null!;
    private OptionsModal? _below;
    private CanvasGroup? _cover;
    private bool _ownCover;
    private List<HudHider> _hudHiders = [];
    private bool _released;
    private bool _frozen;
    private int _busyFrame = -HeldFrames;
    private int _closedFrame = -1;

    /// <summary>The widgets of the canvas the modal is over, copied from its options panel on first use.</summary>
    protected OptionsParts Parts => _released ? throw new InvalidOperationException("The modal is closed.") : _parts ??= new OptionsParts(_canvas);

    /// <summary>The root canvas the modal is over.</summary>
    protected Canvas RootCanvas => _canvas;

    /// <summary>True while a modal of type <typeparamref name="T" /> shows.</summary>
    public static bool Showing<T>() where T : OptionsModal => Open.OfType<T>().Any();

    /// <summary>
    ///     Opens a modal of type <typeparamref name="T" /> named <paramref name="name" /> over the root canvas
    ///     <paramref name="canvas" />, dimmed with <paramref name="dim" />: <paramref name="setup" /> gives it what it shows,
    ///     then it is built. A modal that fails to build is removed and the exception thrown on.
    /// </summary>
    protected static T Show<T>(Canvas canvas, string name, Color dim, Action<T> setup) where T : OptionsModal
    {
        var host = new GameObject(name, typeof(RectTransform));
        host.SetActive(false);
        var modal = host.AddComponent<T>();
        modal._canvas = canvas;
        try
        {
            var rect = (RectTransform)host.transform;
            rect.SetParent(canvas.transform, false);
            OptionsParts.Span(rect, Vector2.zero, Vector2.one);
            host.AddComponent<Image>().color = dim;
            modal._group = host.AddComponent<CanvasGroup>();
            modal._group.ignoreParentGroups = true;
            var layer = host.AddComponent<Canvas>();
            host.AddComponent<GraphicRaycaster>();
            setup(modal);
            host.SetActive(true);
            // Set on an active canvas; drawn and hit-tested above the menu's panels, some of which sort above their canvas,
            // and above the top modal.
            layer.overrideSorting = true;
            layer.sortingLayerID = canvas.sortingLayerID;
            var top = Open.LastOrDefault();
            layer.sortingOrder = top != null ? top.GetComponent<Canvas>().sortingOrder + StackedOrder : canvas.sortingOrder + SortingOrder;
            modal.Build();
            modal.TakeOver();
            return modal;
        }
        catch
        {
            modal.Release();
            Destroy(host);
            throw;
        }
    }

    /// <summary>Closes the modal and gives the input back to what is under it; it goes some frames later.</summary>
    public void Close()
    {
        if (_closedFrame >= 0)
            return;
        Release();
        _closedFrame = Time.frameCount;
        GetComponent<Canvas>().enabled = false;
        GetComponent<GraphicRaycaster>().enabled = false;
        for (var i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
    }

    /// <summary>
    ///     Makes the modal take no more input, its controls and Escape alike, while it stays shown: for a modal whose action
    ///     loads the scene that replaces it.
    /// </summary>
    protected void Freeze()
    {
        _frozen = true;
        _group.interactable = false;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    /// <summary>Builds what the modal shows, under its dimmed layer.</summary>
    protected abstract void Build();

    /// <summary>What is selected once the modal shows, for the keyboard and the gamepad; nothing by default.</summary>
    protected virtual GameObject? FirstSelected => null;

    /// <summary>True while the modal itself takes the keys, such as a key capture.</summary>
    protected virtual bool Busy => false;

    /// <summary>Takes an Escape or Back before the text fields and lists do; returns true if it did.</summary>
    protected virtual bool TakeEscape() => false;

    /// <summary>What Escape or Back does once no field or list takes it: closes the modal by default.</summary>
    protected virtual void OnEscape() => Close();

    /// <summary>Runs each frame the modal shows, after Escape; <paramref name="escaped" /> if the modal took one.</summary>
    protected virtual void Tick(bool escaped)
    {
    }

    /// <summary>Runs once as the modal closes or is destroyed.</summary>
    protected virtual void OnReleased()
    {
    }

    private void Update()
    {
        if (_closedFrame >= 0)
        {
            if (Time.frameCount > _closedFrame + HeldFrames)
                Destroy(gameObject);
            return;
        }

        var escaped = !_frozen && Open.LastOrDefault() == this && _escapeFrame != Time.frameCount && EscapePressed();
        if (escaped)
        {
            _escapeFrame = Time.frameCount;
            Escape();
            if (_closedFrame >= 0)
                return;
        }

        Tick(escaped);
    }

    private void LateUpdate()
    {
        if (_closedFrame < 0 && (Busy || FocusedField() != null || OpenList() != null))
            _busyFrame = Time.frameCount;
    }

    private static bool EscapePressed() =>
        Keyboard.current?.escapeKey.wasPressedThisFrame == true || Gamepad.current?.buttonEast.wasPressedThisFrame == true;

    private void Escape()
    {
        if (TakeEscape())
            return;
        if (FocusedField() is { } field && field != null)
            OptionsParts.Cancel(field);
        else if (OpenList() is { } list && list != null)
            list.Hide();
        else if (Time.frameCount > _busyFrame + HeldFrames)
            OnEscape();
        // A field or a list took the press itself; a field left selected would take the focus back on the next one.
        else if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private TMP_InputField? FocusedField() => GetComponentsInChildren<TMP_InputField>().FirstOrDefault(field => field.isFocused);

    private TMP_Dropdown? OpenList() => GetComponentsInChildren<TMP_Dropdown>().FirstOrDefault(dropdown => dropdown.IsExpanded);

    // Takes the input of the modal or menu under it; the bottom modal also covers a mission's HUD, whose Home key would
    // hide the canvas.
    private void TakeOver()
    {
        foreach (var navigation in FindObjectsByType<PanelNavigation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            navigation._blockList.Add(gameObject);
            _navigation.Add(navigation);
        }

        _below = Open.LastOrDefault();
        if (_below != null)
            _below._group.interactable = false;
        else
        {
            _cover = _canvas.GetComponent<CanvasGroup>();
            _ownCover = _cover == null;
            if (_ownCover)
                _cover = _canvas.gameObject.AddComponent<CanvasGroup>();
            _cover!.interactable = false;
            _hudHiders = FindObjectsByType<HudHider>(FindObjectsSortMode.None).Where(hider => hider.enabled).ToList();
            foreach (var hider in _hudHiders)
                hider.enabled = false;
            HudCover.Active = true;
        }

        Open.Add(this);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(FirstSelected);
    }

    private void Release()
    {
        if (_released)
            return;
        _released = true;
        var index = Open.IndexOf(this);
        Open.Remove(this);
        // A modal closing under another hands it what it covered.
        if (index >= 0 && index < Open.Count)
        {
            var above = Open[index];
            above._below = _below;
            above._cover = _cover;
            above._ownCover = _ownCover;
            above._hudHiders = _hudHiders;
        }
        else if (_below != null)
        {
            _below._group.interactable = true;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_below.FirstSelected);
        }
        else if (_cover != null || _hudHiders.Count > 0)
        {
            HudCover.Active = false;
            foreach (var hider in _hudHiders.Where(hider => hider != null))
                hider.enabled = true;
            if (_cover != null)
            {
                _cover.interactable = true;
                if (_ownCover)
                    Destroy(_cover);
            }
        }

        _below = null;
        _hudHiders = [];
        _cover = null;
        _parts?.Dispose();
        _parts = null;
        OnReleased();
    }

    private void OnDestroy()
    {
        Release();
        foreach (var navigation in _navigation.Where(navigation => navigation != null))
            navigation._blockList.Remove(gameObject);
    }
}
