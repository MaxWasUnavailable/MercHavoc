using System;
using MercHavoc.Core.Bases;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The end of the fitted entry's block on the Base page: "Fitted" and, for what can be taken out, a secondary button that
///     asks first. The question names the entry over the upkeep it saves, that there is no refund and a posted duel
///     larger than the squad would be, with the button that answers it; the secondary one then cancels.
/// </summary>
internal static class BaseTakeDown
{
    private const float StateHeight = 34f;

    /// <summary>
    ///     Adds the end of the block of <paramref name="takeDown" />'s section to <paramref name="column" />, with the
    ///     question if it is <paramref name="asked" />; <paramref name="onAsked" /> hears when it is asked or dropped.
    /// </summary>
    public static void Build(Transform column, PageContext context, TakeDown takeDown, bool asked, Action<bool> onAsked)
    {
        var state = State(column, "Fitted", HubRows.IncomeColor);
        if (takeDown.Refusal is TakeDownRefusal.AtStart or TakeDownRefusal.SectionDamaged)
            return;

        var levels = takeDown.Section.Kind == BaseSectionKind.Levels;
        var verb = levels ? "Take Down" : "Remove";
        var question = NativeWidgets.Column(column);
        // Always there, so the confirming button is never where the asking one was pressed.
        var table = StatTable.Create(question);
        NativeWidgets.PropertyRow(table, takeDown.UpkeepChange > 0 ? "Upkeep Added" : "Upkeep Saved", MercText.Scrip(Math.Abs(takeDown.UpkeepChange)));
        NativeWidgets.PropertyRow(table, "Refund", "None");
        if (takeDown.SquadLimit < context.Company.SquadLimit && OutfitContracts.Book().LargestDuelOver(takeDown.SquadLimit) is var duel and > 0)
            NativeWidgets.PropertyRow(table, "Posted Duel", $"{duel} against {takeDown.SquadLimit}", NativeWidgets.RefusalColor);
        NativeWidgets.Button(question, verb, () => context.Run(() => BaseUpgrades.TakeDown(takeDown.Section.Id)));

        Button ask = null!;
        ask = NativeWidgets.SecondaryButton(column, verb, () => context.Change(() =>
        {
            asked = !asked;
            onAsked(asked);
            Show();
        }), takeDown.Succeeded && !context.Company.HasEnded);
        Show();

        void Show()
        {
            state.text = asked ? Question() : "Fitted";
            state.color = asked ? NativeWidgets.SelectedColor : HubRows.IncomeColor;
            question.gameObject.SetActive(asked);
            NativeWidgets.SetLabel(ask, asked ? "Cancel" : verb);
        }

        // A level's name reads as part of the question, a module's as its own name.
        string Question()
        {
            var name = takeDown.Taken!.Label;
            return levels ? $"Take down {char.ToLowerInvariant(name[0])}{name.Substring(1)}?" : $"Remove {name}?";
        }
    }

    /// <summary>Adds the state of an entry that can't be installed to its block, in place of the Install button.</summary>
    public static TMP_Text State(Transform column, string text, Color color)
    {
        var label = NativeWidgets.Label(column, text, color);
        label.alignment = TextAlignmentOptions.Center;
        var layout = NativeWidgets.Layout(label);
        layout.minHeight = layout.preferredHeight = StateHeight;
        return label;
    }
}
