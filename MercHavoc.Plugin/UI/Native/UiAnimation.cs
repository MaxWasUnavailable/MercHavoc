using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     A short change of a widget's look, on unscaled time. It never holds up input: what it changes takes the pointer all
///     along, and <see cref="Finish" /> skips to the end. It ends at its final look when the time is up or the widget is
///     disabled or destroyed, and is gone then, so a widget at rest costs nothing. Play one only for what the player
///     changed; a page rebuilt in place is built in its final look.
/// </summary>
internal sealed class UiAnimation : MonoBehaviour
{
    /// <summary>How long a page takes to fade in.</summary>
    public const float FadeSeconds = 0.15f;

    // The most a frame moves the animation on, so the slow frame that built a page doesn't skip it.
    private const float MaxStep = 1f / 30f;

    private Action<float>? _show;
    private float _seconds;
    private float _elapsed;
    private bool _skipOnClick;

    /// <summary>
    ///     Plays an animation of <paramref name="host" /> over <paramref name="seconds" />: <paramref name="show" /> shows
    ///     its look at a point from 0 (the start, shown at once) to 1 (the end), eased out. One still playing on
    ///     <paramref name="host" /> is finished first.
    /// </summary>
    public static UiAnimation Play(GameObject host, float seconds, Action<float> show)
    {
        foreach (var playing in host.GetComponents<UiAnimation>())
            playing.Finish();
        var animation = host.AddComponent<UiAnimation>();
        animation._show = show;
        animation._seconds = seconds;
        show(0f);
        return animation;
    }

    /// <summary>Fades <paramref name="widget" /> and what it holds in over <see cref="FadeSeconds" />.</summary>
    public static UiAnimation FadeIn(Component widget)
    {
        var group = widget.GetComponent<CanvasGroup>();
        if (group == null)
            group = widget.gameObject.AddComponent<CanvasGroup>();
        return Play(widget.gameObject, FadeSeconds, shown => group.alpha = shown);
    }

    /// <summary>Has the next press of the pointer, wherever it is, skip to the end; the press still does what it is on.</summary>
    public void SkipOnClick() => _skipOnClick = true;

    /// <summary>Shows the end now; does nothing once it has ended.</summary>
    public void Finish()
    {
        if (_show is not { } show)
            return;
        _show = null;
        Destroy(this);
        show(1f);
    }

    private void Update()
    {
        _elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        if (_elapsed >= _seconds || (_skipOnClick && Mouse.current is { leftButton.wasPressedThisFrame: true }))
        {
            Finish();
            return;
        }

        var left = 1f - _elapsed / _seconds;
        _show?.Invoke(1f - left * left);
    }

    private void OnDisable() => Finish();
}
