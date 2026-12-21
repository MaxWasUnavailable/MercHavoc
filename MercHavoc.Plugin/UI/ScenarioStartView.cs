using MercHavoc.Common.Gui;
using MercHavoc.Core.Scenarios;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     An outfit's start in the options panel's parts, as New Game and Outfit Founded show it: its funds; its units, each
///     with its chassis picture tinted by its condition, its name over what it is built as, and its condition (a random
///     unit with a question mark, "Random mech" and the like, and the range of conditions it can have); its stock with
///     counts. What a pick drew is tagged "Drawn".
/// </summary>
internal static class ScenarioStartView
{
    private const float Spacing = 8f;
    private const float RowSpacing = 12f;
    private const float FundsWidth = 240f;
    private const float PictureSize = 64f;
    private const float TagWidth = 96f;
    private const float ValueWidth = 110f;
    private const float NameSize = 20f;
    private const float DetailSize = 15f;
    private const string DrawnTag = "Drawn";
    private static readonly Color PictureBack = new(0f, 0f, 0f, 0.35f);
    private static readonly Color TagText = new(0.1f, 0.1f, 0.1f);

    /// <summary>Shows <paramref name="start" /> and <paramref name="funds" /> under <paramref name="parent" />.</summary>
    public static void Build(OptionsParts parts, Transform parent, int funds, ScenarioStart start)
    {
        var items = GameItems.Load();
        var fundsRow = OptionsParts.Row(parent, Spacing);
        OptionsParts.Widen(parts.Text(fundsRow, "Funds", color: OptionsParts.MutedColor));
        Value(parts, fundsRow, MercText.Scrip(funds), null, FundsWidth);

        parts.Section(parent, "Units");
        foreach (var unit in start.Units)
            Unit(parts, parent, items, unit);

        if (start.Gear.Count == 0)
            return;
        parts.Section(parent, "Stock");
        foreach (var gear in start.Gear)
        {
            var row = OptionsParts.Row(parent, RowSpacing);
            OptionsParts.Widen(parts.Text(row, gear.IsRandom ? ScenarioStart.RandomItem : items.Name(gear.Item!)));
            Tag(parts, row, gear.Drawn);
            Value(parts, row, $"x{gear.Count}", null);
        }
    }

    private static void Unit(OptionsParts parts, Transform parent, GameItems items, StartUnit unit)
    {
        var row = OptionsParts.Row(parent, RowSpacing);
        row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        if (unit.Unit is { } known)
            SectionPicture.Small(row, items.Find(known.Chassis), new UnitDamage(known.Chassis, known.Condition, []));
        else
            Unknown(parts, row);

        var names = OptionsParts.Column(row, 2f);
        OptionsParts.Widen(names);
        parts.Text(names, unit.Label, NameSize);
        if (unit.Unit is { } built && StartingScenarios.BuildName(built) is var build && build != unit.Label)
            parts.Text(names, build, DetailSize, OptionsParts.MutedColor);

        Tag(parts, row, unit.Drawn);
        var condition = unit.MinCondition == unit.MaxCondition
            ? Percentages.Whole(unit.MinCondition)
            : $"{Percentages.WholeOf(unit.MinCondition)}-{Percentages.Whole(unit.MaxCondition)}";
        Value(parts, row, condition, unit.IsRandom ? null : SectionHud.ColorOf(DamageShades.Of(unit.MinCondition)));
    }

    // The picture's box with a question mark in it.
    private static void Unknown(OptionsParts parts, Transform row)
    {
        var box = OptionsParts.Slot(row, PictureSize);
        OptionsParts.Size(box, PictureSize, PictureSize);
        var back = box.gameObject.AddComponent<Image>();
        back.color = PictureBack;
        back.raycastTarget = false;
        var mark = parts.Text(box, "?", NameSize);
        mark.alignment = TextAlignmentOptions.Center;
        Fill(mark.rectTransform);
    }

    private static void Tag(OptionsParts parts, Transform row, bool drawn)
    {
        if (!drawn)
            return;
        var slot = OptionsParts.Slot(row, TagWidth);
        var fill = slot.gameObject.AddComponent<Image>();
        fill.color = OptionsParts.SelectedColor;
        fill.raycastTarget = false;
        var text = parts.Text(slot, DrawnTag, DetailSize, TagText);
        text.alignment = TextAlignmentOptions.Center;
        Fill(text.rectTransform);
    }

    // A value right-aligned at the row's end, so the values of all rows line up.
    private static void Value(OptionsParts parts, Transform row, string value, Color? color, float width = ValueWidth)
    {
        var text = parts.Text(row, value, color: color);
        text.alignment = TextAlignmentOptions.MidlineRight;
        OptionsParts.Size(text, width, OptionsParts.LineHeight);
    }

    private static void Fill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
