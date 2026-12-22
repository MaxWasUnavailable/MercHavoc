using MercHavoc.Plugin.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>Where the game's support rows are at the bottom left of the mission HUD, for the squad strip to stand above them.</summary>
internal sealed class SupportRows
{
    private const float ReadSeconds = 0.1f;
    private const float FindSeconds = 1f;

    private readonly HudPanels.Panel _list = new(() =>
    {
        var list = Object.FindAnyObjectByType<HudSupportListHandler>();
        return list == null ? null : list.transform;
    }, true);

    private float _read = float.MinValue;
    private float _found = float.MinValue;

    /// <summary>The top of the rows shown, in pixels of the reference screen, or the screen's bottom while none is.</summary>
    public double Top { get; private set; } = MenuStyle.ReferenceHeight;

    /// <summary>Reads the rows, at most every <see cref="ReadSeconds" />; there are none outside a contract with fire support.</summary>
    public void Read()
    {
        var now = Time.unscaledTime;
        if (now < _read + ReadSeconds)
            return;
        _read = now;
        if (!FireSupport.InSlots)
        {
            Top = MenuStyle.ReferenceHeight;
            return;
        }

        if (now >= _found + FindSeconds)
        {
            _found = now;
            _list.Find();
            _list.Refresh();
        }

        Top = _list.Box(Screen.height / MenuStyle.ReferenceHeight)?.Y ?? MenuStyle.ReferenceHeight;
    }
}
