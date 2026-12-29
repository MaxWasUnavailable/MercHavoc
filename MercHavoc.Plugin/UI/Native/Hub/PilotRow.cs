using System;
using System.Globalization;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     A row of a list of pilots, on the Pilots page and the squad selection: a framed button with the face, the name over a
///     line, the level of each skill in a column of its own and, for a candidate, the fee. <see cref="Header" /> names the
///     columns over the list.
/// </summary>
internal sealed class PilotRow
{
    private const float Height = 87f;
    private const float FaceWidth = 72f;
    private const float FaceTop = 5f;
    private const int FaceLeft = 14;
    private const int Right = 14;
    private const float Spacing = 20f;
    private const float FrameWidth = 2f;
    private const float SelectedFrameWidth = 4f;
    /// <summary>The size of the name in a row.</summary>
    public const float NameSize = 24f;


    private const float SmallestName = 17f;
    private const float LineSize = 18f;
    private const float LevelSize = 26f;
    private const float FeeSize = 22f;
    private const float HeaderSize = 16f;
    private const float ColumnWidth = 96f;
    private const float NarrowColumnWidth = 80f;
    private const float FeeWidth = 84f;

    /// <summary>The colour of the frame round a pilot who isn't selected.</summary>
    public static readonly Color FrameColor = new(1f, 1f, 1f, 0.4f);

    /// <summary>The skills in the order of their columns.</summary>
    public static readonly PilotSkill[] Skills = (PilotSkill[])Enum.GetValues(typeof(PilotSkill));

    private readonly EdgeFrame _frame;
    private readonly TMP_Text _line;

    private PilotRow(Button button, EdgeFrame frame, TMP_Text line)
    {
        Button = button;
        _frame = frame;
        _line = line;
    }

    /// <summary>The row's button.</summary>
    public Button Button { get; }

    /// <summary>
    ///     Adds the names of the columns to <paramref name="parent" />, for candidates with <paramref name="fees" />, over the
    ///     rows of <paramref name="list" />, whose width the line follows as its scrollbar comes and goes.
    /// </summary>
    public static void Header(Transform parent, RectTransform list, bool fees)
    {
        var row = NativeWidgets.Row(parent, 0f, false);
        var spacer = NativeWidgets.Spacer(row, 0f);
        spacer.flexibleWidth = 1f;
        foreach (var skill in Skills)
            HeaderCell(skill.ToString(), WidthOf(fees), TextAlignmentOptions.Center);
        if (fees)
            HeaderCell("Fee", FeeWidth, TextAlignmentOptions.Right);
        row.gameObject.AddComponent<ListInset>().Follow(list, Right);

        void HeaderCell(string text, float width, TextAlignmentOptions alignment) => Cell(row, text, HeaderSize, NativeWidgets.MutedColor, width, alignment);
    }

    /// <summary>
    ///     Adds a row to <paramref name="list" /> for whoever has the face drawn from <paramref name="face" /> (null for the
    ///     base crew's) and <paramref name="skills" />, shown as <paramref name="name" /> over <paramref name="line" />, with
    ///     the <paramref name="fee" /> of a candidate; pressing it runs <paramref name="onClick" />.
    /// </summary>
    public static PilotRow Create(Transform list, FaceBook faces, int? face, PilotSkills skills, string name, StatusLine line, (int Amount, bool Covered)? fee, Action onClick)
    {
        TMP_Text label = null!;
        var row = NativeWidgets.BareButton(list, name, onClick, (button, text) =>
        {
            label = text;
            var layout = NativeWidgets.Layout(button);
            layout.minHeight = layout.preferredHeight = Height;
            var group = button.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(FaceLeft, Right, 0, 0);
            group.childAlignment = TextAnchor.MiddleLeft;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = group.childForceExpandHeight = false;
            ButtonStyle.Card.Apply(button);
        });

        PilotPicture.Create(row.transform, faces, face, new Vector2(FaceWidth, Height - 2f * FaceTop + FrameWidth));
        var gap = NativeWidgets.Spacer(row.transform, 0f);
        gap.minWidth = gap.preferredWidth = Spacing;

        var texts = NativeWidgets.Column(row.transform, 0f);
        var width = NativeWidgets.Layout(texts);
        width.preferredWidth = 0f;
        width.flexibleWidth = 1f;
        label.transform.SetParent(texts, false);
        Style(label, NameSize, Color.white, TextAlignmentOptions.Left);
        label.enableAutoSizing = true;
        label.fontSizeMin = SmallestName;
        label.fontSizeMax = NameSize;
        var lineText = NativeWidgets.Label(texts, "");
        Style(lineText, LineSize, Color.white, TextAlignmentOptions.Left);

        foreach (var skill in Skills)
            Cell(row.transform, skills[skill].ToString(CultureInfo.InvariantCulture), LevelSize, Color.white, WidthOf(fee != null), TextAlignmentOptions.Center);
        if (fee is var (amount, covered))
            Cell(row.transform, Formats.Amount(amount), FeeSize, covered ? Color.white : NativeWidgets.RefusalColor, FeeWidth, TextAlignmentOptions.Right);

        var created = new PilotRow(row, new EdgeFrame(row.transform, FrameColor, FrameWidth), lineText);
        created.Say(line);
        return created;
    }

    /// <summary>Shows the row as selected or not.</summary>
    public void Mark(bool selected)
    {
        (selected ? ButtonStyle.SelectedCard : ButtonStyle.Card).Apply(Button);
        _frame.Show(selected ? NativeWidgets.SelectedColor : FrameColor, selected ? SelectedFrameWidth : FrameWidth);
    }

    /// <summary>Changes the line under the name.</summary>
    public void Say(StatusLine line)
    {
        _line.text = line.Text;
        _line.color = HubRows.ToneColor(line.Tone) ?? NativeWidgets.MutedColor;
    }

    private static float WidthOf(bool fees) => fees ? NarrowColumnWidth : ColumnWidth;

    private static void Cell(Transform row, string text, float size, Color color, float width, TextAlignmentOptions alignment)
    {
        var cell = NativeWidgets.Label(row, text);
        Style(cell, size, color, alignment);
        var layout = NativeWidgets.Layout(cell);
        layout.minWidth = layout.preferredWidth = width;
    }

    private static void Style(TMP_Text text, float size, Color color, TextAlignmentOptions alignment)
    {
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    // Keeps the right end of a line over a scroll list above the list's rows, which the scrollbar makes narrower.
    private sealed class ListInset : MonoBehaviour
    {
        private RectTransform _list = null!;
        private RectTransform _view = null!;
        private float _margin;
        private float _inset = -1f;

        public void Follow(RectTransform list, float margin)
        {
            _list = list;
            _view = (RectTransform)list.GetComponentInParent<ScrollRect>(true).transform;
            _margin = margin;
            LateUpdate();
        }

        private void LateUpdate()
        {
            var inset = _margin + Mathf.Max(0f, _view.rect.width - _list.rect.width);
            if (Mathf.Approximately(inset, _inset))
                return;
            _inset = inset;
            var group = GetComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(0, Mathf.RoundToInt(inset), 0, 0);
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }
    }
}
