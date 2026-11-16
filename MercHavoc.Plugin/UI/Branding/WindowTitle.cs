using System.Linq;
using TMPro;
using UnityEngine.SceneManagement;

namespace MercHavoc.Plugin.UI.Branding;

/// <summary>The menu window's title label, "MechHavoc.exe", rebranded as "MercHavoc.exe" with a red "Merc".</summary>
internal static class WindowTitle
{
    public const string VanillaText = "MechHavoc.exe";

    private const string BrandedText = "<color=#C8140A>Merc</color>Havoc.exe";

    /// <summary>Brands the window title labels in <paramref name="scene" />; false if there are none.</summary>
    public static bool TryBrand(Scene scene)
    {
        var labels = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true))
            .Where(text => text.text != null && text.text.Trim() is VanillaText or BrandedText)
            .ToList();
        foreach (var label in labels)
        {
            label.richText = true;
            label.text = BrandedText;
        }

        return labels.Count > 0;
    }
}
