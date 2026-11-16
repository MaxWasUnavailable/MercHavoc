using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>The hub's ledger: the balance, today's date, the next upkeep charge and the latest ledger entries.</summary>
internal sealed class LedgerTab : IHubTab
{
    private const int RecentEntries = 30;

    public string Title => "Ledger";

    public int Order => 100;

    public void Draw(HubContext context)
    {
        var company = context.Company;
        var style = context.Style;

        GUILayout.Label($"Balance: {HubText.Scrip(company.Funds)}", style.Heading);
        GUILayout.Label($"Today: {HubText.Date(company.Date)}", style.Label);
        DrawUpkeep(context);

        GUILayout.Space(12);
        GUILayout.Label("Recent entries", style.Heading);
        DrawEntries(style, company, RecentEntries);
    }

    /// <summary>Draws the latest <paramref name="count" /> ledger entries, newest first, with their day and amount.</summary>
    internal static void DrawEntries(MenuStyle style, Company company, int count)
    {
        foreach (var entry in company.Ledger.Recent(count))
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Day {entry.Date.Day}", style.Note, GUILayout.Width(90));
            GUILayout.Label(HubText.Signed(entry.Amount), entry.Amount < 0 ? style.Expense : style.Income, GUILayout.Width(120));
            GUILayout.Space(16);
            GUILayout.Label(entry.Description, style.Label);
            GUILayout.EndHorizontal();
        }
    }

    private static void DrawUpkeep(HubContext context)
    {
        var rates = EconomyRates.Upkeep;
        if (rates == null)
        {
            GUILayout.Label("Upkeep due: unknown, the economy rates are unavailable; see the log.", context.Style.Error);
            return;
        }

        var company = context.Company;
        var upkeep = company.NextUpkeep(rates);
        var days = upkeep.Due.Day - company.Date.Day;
        GUILayout.Label($"Upkeep due {HubText.Date(upkeep.Due)}, in {days} day{(days == 1 ? "" : "s")}: " +
                        $"{HubText.Scrip(upkeep.Amount)} ({upkeep.Breakdown})", context.Style.Label);
        if (upkeep.WouldBankrupt)
            GUILayout.Label($"The funds don't cover it: the outfit goes bankrupt unless it earns {HubText.Scrip(-upkeep.FundsAfter)} first.",
                context.Style.Error);
    }
}
