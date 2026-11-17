using System;
using System.Linq;
using ManagerData;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     Notices when the installed JSON vehicle mods change (the game adds them after the title screen and reloads the
///     local ones on request), so what was worked out from them (checked variants, offered scenarios, the market) is
///     rebuilt. Caches call <see cref="Poll" /> before they answer.
/// </summary>
internal static class ModRefresh
{
    private const float PollSeconds = 1;

    private static string? _installed;
    private static float _next;
    private static ItemsData[] _lists = [];

    static ModRefresh()
    {
        SceneManager.sceneLoaded += (_, _) => _lists = [];
        SceneManager.sceneUnloaded += _ => _lists = [];
    }

    /// <summary>Raised when the installed mods changed.</summary>
    public static event Action? Refreshed;

    /// <summary>Raises <see cref="Refreshed" /> if the installed mods changed since the last poll; looks at most once a second.</summary>
    public static void Poll()
    {
        if (Time.realtimeSinceStartup < _next)
            return;
        _next = Time.realtimeSinceStartup + PollSeconds;

        if (_lists.Length == 0 || _lists.Any(list => list == null))
            _lists = Resources.FindObjectsOfTypeAll<ItemsData>().Where(list => list != null).ToArray();
        var installed = string.Join("|", _lists
            .Where(list => list.Items != null)
            .SelectMany(list => list.Items)
            .Where(item => item != null && item.IsModded)
            .Select(item => item.UnlockGuid)
            .OrderBy(guid => guid, StringComparer.OrdinalIgnoreCase));
        if (_installed == installed)
            return;
        _installed = installed;
        Refreshed?.Invoke();
    }
}
