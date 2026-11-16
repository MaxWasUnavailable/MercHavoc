using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Branding;

/// <summary>
///     The mod's version on a line of its own under the game's version text (<see cref="VersionTextHandler" />), as a
///     copy of that text so it has the same font, size, colour and alignment.
/// </summary>
internal static class VersionLine
{
    private const string Name = "MercHavoc.VersionText";

    public static string Text => $"{MyPluginInfo.PLUGIN_NAME} - Version: {MyPluginInfo.PLUGIN_VERSION}";

    /// <summary>
    ///     Adds the line under each of the game's version texts in <paramref name="scene" />, active or not; false if
    ///     there is none.
    /// </summary>
    public static bool TryAdd(Scene scene)
    {
        var sources = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<VersionTextHandler>(true))
            .Select(handler => handler._text)
            .Where(text => text != null)
            .ToList();
        foreach (var source in sources.Where(source => source.transform.parent.Find(Name) == null))
            AddUnder(source);
        return sources.Count > 0;
    }

    private static void AddUnder(TMP_Text source)
    {
        // Cloned under an inactive holder so the copy's version handler is removed before it runs.
        var holder = new GameObject("MercHavoc.CloneHolder");
        holder.SetActive(false);
        var copy = Object.Instantiate(source.gameObject, holder.transform);
        copy.name = Name;
        foreach (var component in copy.GetComponentsInChildren<Component>(true)
                     .Where(c => c is VersionTextHandler || c != null && c.GetType().Namespace?.StartsWith("UnityEngine.Localization") == true))
            Object.DestroyImmediate(component);

        var text = copy.GetComponent<TMP_Text>();
        text.text = Text;
        text.raycastTarget = false;
        ((RectTransform)copy.transform).anchoredPosition -= new Vector2(0, source.GetPreferredValues(Text).y);

        copy.transform.SetParent(source.transform.parent, false);
        copy.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);
        Object.Destroy(holder);
    }
}
