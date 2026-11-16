using UnityEngine.EventSystems;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     Suspends the game's UGUI input while an IMGUI panel covers it, so clicks on the panel don't reach the vanilla UI
///     behind it.
/// </summary>
internal sealed class UguiInputBlock
{
    private EventSystem? _suspended;

    /// <summary>Disables the current event system, if one is enabled and none is suspended already.</summary>
    public void Suspend()
    {
        if (_suspended != null)
            return;

        var eventSystem = EventSystem.current;
        if (eventSystem != null && eventSystem.enabled)
        {
            eventSystem.enabled = false;
            _suspended = eventSystem;
        }
    }

    /// <summary>Re-enables the suspended event system, unless it was destroyed meanwhile.</summary>
    public void Resume()
    {
        if (_suspended != null)
            _suspended.enabled = true;
        _suspended = null;
    }
}
