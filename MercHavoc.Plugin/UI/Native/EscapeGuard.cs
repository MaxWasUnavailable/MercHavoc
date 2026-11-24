using System;
using System.Collections.Generic;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Keeps Escape and Back for a control while it is busy (a focused text field, an open dropdown): either releases
///     the control, and the menu's <see cref="PanelNavigation" /> neither closes a panel nor opens the escape menu, as a
///     child of the control is in its block list. The block outlasts the control by a few frames, as the press that
///     released it may reach the menu after it.
/// </summary>
[Feature(MenuTabs.FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnEscape))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnBackAction))]
internal sealed class EscapeGuard : MonoBehaviour
{
    private const int HeldFrames = 3;

    private static int _held;

    private readonly List<PanelNavigation> _navigation = [];
    private Func<bool> _busy = null!;
    private Action _release = null!;
    private GameObject? _block;
    private int _heldUntil;

    /// <summary>True while Escape and Back are a control's.</summary>
    public static bool Holding => _held > 0;

    /// <summary>Guards <paramref name="control" /> while <paramref name="busy" />; Escape and Back call <paramref name="release" />.</summary>
    public static void Attach(Component control, Func<bool> busy, Action release)
    {
        var guard = control.gameObject.AddComponent<EscapeGuard>();
        guard._busy = busy;
        guard._release = release;
    }

    private void OnEnable()
    {
        PlayerInputController.OnEscape += OnEscape;
        PlayerInputController.OnBackAction += OnEscape;
    }

    private void OnDisable()
    {
        PlayerInputController.OnEscape -= OnEscape;
        PlayerInputController.OnBackAction -= OnEscape;
        Free();
    }

    private void LateUpdate()
    {
        if (_busy())
        {
            _heldUntil = Time.frameCount + HeldFrames;
            if (_block == null)
                Hold();
        }
        else if (_block != null && Time.frameCount > _heldUntil)
            Free();
    }

    private void OnEscape()
    {
        if (_block != null)
            _release();
    }

    private void Hold()
    {
        _block = new GameObject("MercHavoc.EscapeGuard", typeof(RectTransform));
        _block.transform.SetParent(transform, false);
        _held++;
        foreach (var navigation in FindObjectsByType<PanelNavigation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            navigation._blockList.Add(_block);
            _navigation.Add(navigation);
        }
    }

    private void Free()
    {
        if (_block == null)
            return;
        foreach (var navigation in _navigation)
            if (navigation != null)
                navigation._blockList.Remove(_block);
        _navigation.Clear();
        _held--;
        Destroy(_block);
        _block = null;
    }
}
