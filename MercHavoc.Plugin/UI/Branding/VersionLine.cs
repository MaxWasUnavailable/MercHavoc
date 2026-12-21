using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Branding;

/// <summary>
///     The mod's version on a line of its own under the game's version text (<see cref="VersionTextHandler" />), as a
///     copy of that text so it has the same font, size, colour and alignment. Given a click action, the line is a UGUI
///     button over its letters that tints on hover and passes the action its root canvas; otherwise it is a plain label.
/// </summary>
internal static class VersionLine
{
    private const string Name = "MercHavoc.VersionText";

    private static readonly Color HoverTint = new(1f, 0.8f, 0.45f);

    public static string Text => $"{MyPluginInfo.PLUGIN_NAME} - Version: {MyPluginInfo.PLUGIN_VERSION}";

    /// <summary>
    ///     Adds the line under each of the game's version texts in <paramref name="scene" />, active or not; false if
    ///     there is none. A text whose handler is disabled stays empty and gets no line. <paramref name="onClick" />, if given, runs when the line is clicked.
    /// </summary>
    public static bool TryAdd(Scene scene, Action<Canvas>? onClick)
    {
        var sources = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<VersionTextHandler>(true))
            .Where(handler => handler.enabled)
            .Select(handler => handler._text)
            .Where(text => text != null)
            .ToList();
        foreach (var source in sources.Where(source => source.transform.parent.Find(Name) == null))
            AddUnder(source, onClick);
        return sources.Count > 0;
    }

    private static void AddUnder(TMP_Text source, Action<Canvas>? onClick)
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
        text.raycastTarget = onClick != null;
        ((RectTransform)copy.transform).anchoredPosition -= new Vector2(0, source.GetPreferredValues(Text).y);
        if (onClick != null)
            MakeButton(copy, text, onClick);

        copy.transform.SetParent(source.transform.parent, false);
        copy.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);
        Object.Destroy(holder);
    }

    private static void MakeButton(GameObject copy, TMP_Text text, Action<Canvas> onClick)
    {
        var button = copy.AddComponent<Button>();
        button.targetGraphic = text;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.colors = ColorBlock.defaultColorBlock with
        {
            highlightedColor = HoverTint,
            selectedColor = Color.white,
            pressedColor = new Color(0.8f, 0.64f, 0.36f)
        };
        button.onClick.AddListener(() => onClick(copy.GetComponentInParent<Canvas>(true).rootCanvas));
        copy.AddComponent<TextHitArea>();
    }

    /// <summary>
    ///     Limits the line's pointer hits to its letters: the copied rect is much wider than the text and overlaps the
    ///     game's version line above it.
    /// </summary>
    private sealed class TextHitArea : MonoBehaviour, ICanvasRaycastFilter
    {
        private TMP_Text _text = null!;

        private void Awake() => _text = GetComponent<TMP_Text>();

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_text.rectTransform, screenPoint, eventCamera, out var local) &&
            _text.textBounds.Contains(new Vector3(local.x, local.y, _text.textBounds.center.z));
    }
}
