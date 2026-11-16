using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Branding;

/// <summary>
///     A burning "Merc" stamped over the "MECH" of the game's title logo: a charred copy of the word behind a
///     flickering fire-coloured one, tilted like a correction, with embers rising off it (<see cref="BurningText" />).
///     Built at runtime from the game's own pixel font, as a child of the logo image so it follows its layout.
/// </summary>
internal static class LogoStamp
{
    private const string Name = "MercHavoc.LogoStamp";
    private const string Word = "Merc";
    private const float Tilt = -7f;

    // Where "MECH" sits in each known logo sprite, as a share of the image's rect (x min, y min, x max, y max).
    private static readonly Dictionary<string, Rect> MechAreas = new()
    {
        ["Logo_Refresh_Vertical"] = Rect.MinMaxRect(0.19f, 0.62f, 0.81f, 0.80f)
    };

    private static readonly string[] Fonts = ["8bitOperatorPlus-Bold SDF", "8bitOperatorPlus-Regular SDF"];

    /// <summary>Stamps the logos in <paramref name="scene" />; false if there is no logo with a known layout.</summary>
    public static bool TryAdd(Scene scene, ILogger logger)
    {
        var images = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Image>(true))
            .Where(image => image.sprite != null)
            .ToList();
        var logos = images.Where(image => MechAreas.ContainsKey(image.sprite.name)).ToList();
        if (logos.Count == 0)
        {
            var unknown = images.FirstOrDefault(image => image.sprite.name.StartsWith("Logo"));
            if (unknown != null)
                logger.Warn($"{MenuBranding.FeatureName}: the title logo '{unknown.sprite.name}' has an unknown layout; not stamped");
            return false;
        }

        foreach (var logo in logos.Where(logo => logo.transform.Find(Name) == null))
            Stamp(logo, MechAreas[logo.sprite.name]);
        return true;
    }

    private static void Stamp(Image logo, Rect area)
    {
        var stamp = new GameObject(Name, typeof(RectTransform), typeof(CanvasGroup));
        stamp.GetComponent<CanvasGroup>().blocksRaycasts = false;
        var rect = (RectTransform)stamp.transform;
        rect.SetParent(logo.transform, false);
        rect.anchorMin = area.min;
        rect.anchorMax = area.max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        var letters = Child("Letters", rect);
        letters.localRotation = Quaternion.Euler(0, 0, Tilt);
        var font = Font();
        var charred = Text("Charred", letters, font);
        var fire = Text("Fire", letters, font);
        var embers = Child("Embers", rect);

        stamp.AddComponent<BurningText>().Initialize(fire, charred, embers);
    }

    private static RectTransform Child(string name, Transform parent)
    {
        var child = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        child.SetParent(parent, false);
        child.anchorMin = Vector2.zero;
        child.anchorMax = Vector2.one;
        child.offsetMin = child.offsetMax = Vector2.zero;
        return child;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset? font)
    {
        var text = Child(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
            text.font = font;
        text.text = Word;
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    private static TMP_FontAsset? Font()
    {
        var loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        return Fonts.Select(name => loaded.FirstOrDefault(font => font.name == name)).FirstOrDefault(font => font != null);
    }
}
