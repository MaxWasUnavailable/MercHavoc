using System;
using System.Collections.Generic;
using System.Linq;
using ManagerData;
using MercHavoc.Common.Items;
using MercHavoc.Plugin.Items;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.SceneManagement;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     The game's loaded items by <see cref="UnlockableData.UnlockGuid" /> and the item variants' copies by their keys
///     (<see cref="ItemVariants" />), without other runtime copies (<see cref="ItemCopies" />) and the Mods panel's preview
///     copies of modded vehicles (modded items that aren't in <see cref="ItemsData.Items" />).
///     The items are loaded from the title screen on. <see cref="Load" /> keeps the lookup until the loaded scenes change,
///     the installed mods change (<see cref="ModRefresh" />) or one of its items is destroyed.
/// </summary>
internal sealed class GameItems
{
    private static GameItems? _current;

    private readonly Dictionary<string, ItemData> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly int[] _scenes = LoadedScenes();

    static GameItems() => ModRefresh.Refreshed += () => _current = null;

    private GameItems()
    {
        var listed = Resources.FindObjectsOfTypeAll<ItemsData>()
            .Where(list => list != null && list.Items != null)
            .SelectMany(list => list.Items)
            .Where(item => item != null)
            .ToHashSet();
        foreach (var item in ItemCopies.Loaded<ItemData>().Where(i => !string.IsNullOrEmpty(i.UnlockGuid)))
            if (!item.IsModded || listed.Count == 0 || listed.Contains(item))
                _items.TryAdd(item.UnlockGuid, item);

        foreach (var copy in ItemVariants.Build(_items.Values.Where(listed.Contains).ToList()))
            _items.TryAdd(copy.UnlockGuid, copy);
    }

    /// <summary>Every item, one per identifier.</summary>
    public IEnumerable<ItemData> All => _items.Values.Where(item => item != null);

    /// <summary>Looks up every loaded item.</summary>
    public static GameItems Load()
    {
        ModRefresh.Poll();
        if (_current == null || !_current.SameScenes() || _current._items.Values.Any(item => item == null))
            _current = new GameItems();
        return _current;
    }

    /// <summary>The item <paramref name="guid" />, or null when it isn't loaded.</summary>
    public ItemData? Find(string guid) => _items.TryGetValue(guid, out var item) && item != null ? item : null;

    /// <summary>The item's display name (see <see cref="DisplayName" />), or the identifier itself for an item that isn't loaded.</summary>
    public string Name(string guid)
    {
        var item = Find(guid);
        return item != null ? DisplayName(item) : guid;
    }

    /// <summary>
    ///     The name the game's own screens show for <paramref name="item" />, such as the vehicle builder: its localized
    ///     name (<see cref="ItemData.LocalizedNameString" />) when it has one, else its <see cref="ItemData.ItemName" />.
    /// </summary>
    public static string DisplayName(ItemData item) => Localized(item.LocalizedNameString, item.ItemName);

    /// <summary>A game text as its screens show it: <paramref name="localized" /> when it is set and resolves, else <paramref name="fallback" />, else empty.</summary>
    public static string Localized(LocalizedString? localized, string? fallback)
    {
        try
        {
            if (localized is { IsEmpty: false } && localized.GetLocalizedString() is { Length: > 0 } shown)
                return shown;
        }
        catch (Exception)
        {
            // An unresolved localisation leaves the fallback.
        }

        return fallback ?? "";
    }

    // Whether the scenes loaded now are the ones loaded when the lookup was made.
    private bool SameScenes()
    {
        var loaded = 0;
        for (var i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i) is { isLoaded: true } scene && (loaded >= _scenes.Length || _scenes[loaded++] != scene.handle))
                return false;
        return loaded == _scenes.Length;
    }

    // The handles of the loaded scenes, which a scene that finishes loading or unloads changes.
    private static int[] LoadedScenes()
    {
        var scenes = new List<int>(SceneManager.sceneCount);
        for (var i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i) is { isLoaded: true } scene)
                scenes.Add(scene.handle);
        return scenes.ToArray();
    }
}
