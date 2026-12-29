using System;
using System.Linq;
using MercHavoc.Core.Pilots;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The profile beside a list of the Pilots page: the framed face, beside it the name, a line of facts and the habit with
///     what it does, and under them a block per skill with what its level does, a square per level and, with a skill point to
///     spend, the button that raises it.
/// </summary>
internal static class PilotCard
{
    /// <summary>The size of the name.</summary>
    public const float NameSize = 32f;

    private const float FaceBox = 214f;
    private const float FaceSpacing = 40f;
    private const float TextSize = 20f;
    private const float HeadSize = 24f;
    private const float FactsSpacing = 28f;
    private const float SkillsSpacing = 40f;
    private const float SkillHeight = 64f;
    private const float SkillSpacing = 24f;
    private const float SquareSize = 26f;
    private const float SquareSpacing = 7f;
    private const float RaiseSpacing = 32f;
    private const float RaiseWidth = 188f;
    private const float FrameWidth = 2f;

    private static readonly Color UnlitColor = new(1f, 1f, 1f, 0.35f);

    /// <summary>
    ///     Adds the profile of <paramref name="who" /> to <paramref name="column" />: <paramref name="name" /> adds the name to
    ///     the column it is given and <paramref name="raise" /> is what a skill's button runs, or null for a skill without one.
    /// </summary>
    public static void Build(Transform column, PilotBook book, PilotProfile who, Action<Transform> name, string facts, Func<PilotSkill, Action?> raise)
    {
        var top = NativeWidgets.Row(column, FaceSpacing, false);
        var frame = PilotPicture.Create(top, book.Faces, who.Face, new Vector2(FaceBox, FaceBox));
        _ = new EdgeFrame(frame, Color.white, FrameWidth);
        var texts = NativeWidgets.Column(top, 0f);
        var width = NativeWidgets.Layout(texts);
        width.preferredWidth = 0f;
        width.flexibleWidth = 1f;
        name(texts);
        Line(texts, facts, TextSize, NativeWidgets.MutedColor);
        if (book.Habits.Find(who.Habit) is { } habit)
        {
            NativeWidgets.Spacer(texts, FactsSpacing);
            Line(texts, habit.Name, HeadSize, Color.white);
            Line(texts, habit.Text, TextSize, NativeWidgets.MutedColor);
        }

        NativeWidgets.Spacer(column, SkillsSpacing);
        var skills = NativeWidgets.Column(column, SkillSpacing);
        foreach (var skill in PilotRow.Skills)
            Skill(skills, book.Rules, skill, who.Skills[skill], raise(skill));
    }

    /// <summary>Adds the name <paramref name="text" />, which shrinks before it is cut off.</summary>
    public static void Name(Transform parent, string text, float size = NameSize)
    {
        var name = Line(parent, text, size, Color.white);
        name.enableAutoSizing = true;
        name.fontSizeMin = size * NativeFields.SmallestName;
        name.fontSizeMax = size;
    }

    /// <summary>Adds a line of <paramref name="text" /> that is cut off where it doesn't fit.</summary>
    public static TMP_Text Line(Transform parent, string text, float size, Color color)
    {
        var line = NativeWidgets.Label(parent, text, color);
        line.fontSize = size;
        line.alignment = TextAlignmentOptions.Left;
        line.textWrappingMode = TextWrappingModes.NoWrap;
        line.overflowMode = TextOverflowModes.Ellipsis;
        return line;
    }

    private static void Skill(Transform parent, PilotRules rules, PilotSkill skill, int level, Action? raise)
    {
        var row = NativeWidgets.Row(parent, 0f, false);
        row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        var height = NativeWidgets.Layout(row);
        height.minHeight = height.preferredHeight = SkillHeight;
        var texts = NativeWidgets.Column(row, 0f);
        var width = NativeWidgets.Layout(texts);
        width.preferredWidth = 0f;
        width.flexibleWidth = 1f;
        Line(texts, skill.ToString(), HeadSize, Color.white);
        Line(texts, rules.TextOf(skill, level), TextSize, NativeWidgets.MutedColor);

        var squares = NativeWidgets.Row(row, SquareSpacing, false);
        NativeWidgets.Layout(squares).flexibleWidth = 0f;
        foreach (var square in Enumerable.Range(PilotSkills.MinLevel, PilotSkills.MaxLevel))
            Square(squares, square <= level, raise != null && square == level + 1);

        // Its room stays without a button, so the squares are in the same place for every pilot.
        var button = NativeWidgets.Row(row, 0f);
        button.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset((int)RaiseSpacing, 0, 0, 0);
        var room = NativeWidgets.Layout(button);
        room.minWidth = room.preferredWidth = RaiseSpacing + RaiseWidth;
        room.flexibleWidth = 0f;
        if (raise != null)
            NativeWidgets.Button(button, $"{skill} {level + 1}", raise);
    }

    private static void Square(Transform row, bool reached, bool next)
    {
        var square = NativeWidgets.Fill(row, "MercHavoc.Level", reached ? NativeWidgets.SelectedColor : Color.clear);
        var layout = NativeWidgets.Layout(square);
        layout.minWidth = layout.preferredWidth = layout.minHeight = layout.preferredHeight = SquareSize;
        if (!reached)
            _ = new EdgeFrame(square, next ? NativeWidgets.SelectedColor : UnlitColor, FrameWidth);
    }
}
