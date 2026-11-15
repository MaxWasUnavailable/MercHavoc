using System.Collections.Generic;
using System.Linq;
using DataManager;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     The game's document-backed data managers. The <c>PlayerManagerLoaderScreen</c> scenes create them on one
///     <c>DontDestroyOnLoad</c> root, and they read their documents from the save root once, in Awake and Start.
///     Tearing them down and running the loader again is how the game reloads them from another save root.
/// </summary>
[Feature(MercMode.FeatureName)]
[RequiresMember(typeof(UnlockDataManager), nameof(UnlockDataManager.SerializeUnlocks))]
[RequiresMember(typeof(PlayerInventoryDataManager), nameof(PlayerInventoryDataManager.SerializeInventory))]
[RequiresMember(typeof(ItemDataManager), nameof(ItemDataManager.SerializeFavorites))]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager.SerializeInventory))]
internal static class DataManagers
{
    /// <summary>True while any document-backed manager is active, i.e. bound to the save root it loaded from.</summary>
    public static bool AnyActive => Active().Any();

    /// <summary>Writes the managers' documents through the game's own serializers, as entering a mission does.</summary>
    public static void SaveDocuments()
    {
        var unlocks = Object.FindAnyObjectByType<UnlockDataManager>();
        if (unlocks != null)
            unlocks.SerializeUnlocks();

        var inventory = Object.FindAnyObjectByType<PlayerInventoryDataManager>();
        if (inventory != null)
            inventory.SerializeInventory();

        var items = Object.FindAnyObjectByType<ItemDataManager>();
        if (items != null)
            items.SerializeFavorites();

        var loadouts = Object.FindAnyObjectByType<PlayerLoadoutManager>();
        if (loadouts != null)
            loadouts.SerializeInventory();
    }

    /// <summary>
    ///     Deactivates and destroys the roots that hold the managers. Deactivation is immediate, so the managers stop
    ///     handling the game's save events before this returns; destruction follows at the end of the frame.
    /// </summary>
    public static int TearDown()
    {
        var roots = Active().Select(manager => manager.transform.root.gameObject).Distinct().ToList();
        foreach (var root in roots)
        {
            root.SetActive(false);
            Object.Destroy(root);
        }

        return roots.Count;
    }

    private static IEnumerable<MonoBehaviour> Active() =>
        new MonoBehaviour[]
        {
            Object.FindAnyObjectByType<UnlockDataManager>(),
            Object.FindAnyObjectByType<PlayerInventoryDataManager>(),
            Object.FindAnyObjectByType<ItemDataManager>(),
            Object.FindAnyObjectByType<PlayerLoadoutManager>()
        }.Where(manager => manager != null);
}
