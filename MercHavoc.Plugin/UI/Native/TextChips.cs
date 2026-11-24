using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Dark chips behind the parts of a text marked with <see cref="Mark" />, so a part's own colour reads on any
///     background. A part must not wrap; <see cref="Mark" /> keeps it on one line.
/// </summary>
internal sealed class TextChips : MonoBehaviour
{
    private const float Padding = 4f;
    private static readonly Color ChipColor = new(0.1f, 0.1f, 0.1f, 0.85f);

    private readonly List<Image> _chips = [];
    private TMP_Text _text = null!;
    private bool _changed = true;

    /// <summary><paramref name="part" /> as a part of a text that gets a chip.</summary>
    public static string Mark(string part) => MercText.NoBreak($"<link=\"chip\">{part}</link>");

    /// <summary>Draws chips behind the marked parts of <paramref name="text" />.</summary>
    public static void Attach(TMP_Text text)
    {
        var chips = text.gameObject.AddComponent<TextChips>();
        chips._text = text;
        // The text's layout is known once its mesh is built, during the canvas rebuild, where chips can't be placed.
        text.OnPreRenderText += _ => chips._changed = true;
    }

    // Places the chips after the text's mesh was built: when it or its size changed.
    private void LateUpdate()
    {
        if (!_changed)
            return;
        _changed = false;

        var info = _text.textInfo;
        for (var i = 0; i < info.linkCount; i++)
        {
            if (i == _chips.Count)
                _chips.Add(NewChip());
            Place(_chips[i].rectTransform, info, info.linkInfo[i]);
        }

        for (var i = 0; i < _chips.Count; i++)
            _chips[i].enabled = i < info.linkCount;
    }

    // Beside the text under its parent, just before it, so it draws behind the text and over the parent's background.
    private Image NewChip()
    {
        var chip = new GameObject("MercHavoc.Chip", typeof(RectTransform)).AddComponent<Image>();
        chip.transform.SetParent(_text.transform.parent, false);
        chip.transform.SetSiblingIndex(_text.transform.GetSiblingIndex());
        NativeWidgets.Layout(chip).ignoreLayout = true;
        chip.color = ChipColor;
        chip.raycastTarget = false;
        chip.rectTransform.anchorMin = chip.rectTransform.anchorMax = chip.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        return chip;
    }

    private void Place(RectTransform chip, TMP_TextInfo info, TMP_LinkInfo link)
    {
        var first = info.characterInfo[link.linkTextfirstCharacterIndex];
        var last = info.characterInfo[link.linkTextfirstCharacterIndex + link.linkTextLength - 1];
        var min = new Vector3(first.origin - Padding, first.descender);
        var max = new Vector3(last.xAdvance + Padding, first.ascender);
        chip.position = _text.transform.TransformPoint((min + max) / 2f);
        chip.sizeDelta = max - min;
    }
}
