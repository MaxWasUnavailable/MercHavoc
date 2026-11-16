using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>
///     The hub's contracts: the board with an Accept button per contract, the accepted contract, standing per employer
///     and the latest settled contracts. Accepting goes through <see cref="OutfitContracts.Accept" />, as
///     <c>merc contract accept</c> does.
/// </summary>
[Feature(ContractRun.FeatureName)]
internal sealed class ContractsTab : IHubTab
{
    /// <summary>The tab's title.</summary>
    public const string TabTitle = "Contracts";

    private const int RecentContracts = 5;

    public string Title => TabTitle;

    public int Order => 10;

    public void Draw(HubContext context)
    {
        var style = context.Style;
        IReadOnlyList<Contract> board;
        ContractBook book;
        try
        {
            board = OutfitContracts.Board();
            book = OutfitContracts.Book();
        }
        catch (InvalidOperationException e)
        {
            GUILayout.Label(e.Message, style.Error);
            return;
        }

        if (book.Accepted is { } accepted)
        {
            GUILayout.Label("Accepted", style.Heading);
            GUILayout.Label($"{accepted.Name} for {accepted.EmployerName}{(ContractRun.Active ? ": mission running" : "")}", style.Label);
            GUILayout.Space(12);
        }

        DrawStanding(style, book);
        GUILayout.Space(12);
        DrawHistory(style, book);
        GUILayout.Space(12);

        GUILayout.Label("Contract board", style.Heading);
        if (board.Count == 0)
            GUILayout.Label("No contracts on offer.", style.Note);
        for (var i = 0; i < board.Count; i++)
            DrawContract(context, board[i], i, book);
    }

    private static void DrawContract(HubContext context, Contract c, int index, ContractBook book)
    {
        var style = context.Style;
        GUILayout.BeginVertical(style.Panel);
        GUILayout.BeginHorizontal();
        GUILayout.Label($"{c.Name}: {c.EmployerName} vs {c.TargetName}", style.Heading);
        if (book.Accepted == null && MenuButton.Draw("Accept", style.Button, GUILayout.Width(140)))
            context.Run(() => OutfitContracts.Accept(index));
        GUILayout.EndHorizontal();

        GUILayout.Label($"{c.Region}: {c.Map}, difficulty {c.Difficulty}, {c.Days} day{(c.Days == 1 ? "" : "s")}", style.Label);
        foreach (var objective in MissionTemplates.ObjectiveLines(c))
            GUILayout.Label($"  {(objective.Required ? "Objective" : "Bonus")}: {objective.Text}", style.Label);
        GUILayout.Label(c.TimeLimitSeconds is { } seconds ? $"Time limit: {seconds / 60} min" : "No time limit", style.Label);
        GUILayout.Label($"Fails on: {string.Join(", ", c.FailureConditions().Select(Describe))}", style.Label);
        GUILayout.Label($"Pay {HubText.Scrip(c.Pay)}, +{HubText.Scrip(c.BonusPerObjective)} per bonus objective, " +
                        $"salvage share {c.SalvageSharePercent}%", style.Label);
        GUILayout.Label($"Standing with {c.EmployerName}: {book.StandingWith(c.EmployerId):+0;-0;0} " +
                        $"(+{c.StandingGain} on completion, -{c.StandingLoss} on failure)", style.Note);
        GUILayout.EndVertical();
    }

    private static void DrawStanding(MenuStyle style, ContractBook book)
    {
        GUILayout.Label("Standing", style.Heading);
        if (book.Standing.Count == 0)
        {
            GUILayout.Label("No standing with any employer yet.", style.Note);
            return;
        }

        var names = EmployerNames(book);
        foreach (var (id, standing) in book.Standing.OrderBy(s => names.TryGetValue(s.Key, out var n) ? n : s.Key))
            GUILayout.Label($"{(names.TryGetValue(id, out var name) ? name : id)}: {standing:+0;-0;0}", style.Label);
    }

    private static void DrawHistory(MenuStyle style, ContractBook book)
    {
        GUILayout.Label("Recently settled", style.Heading);
        if (book.History.Count == 0)
        {
            GUILayout.Label("No contracts settled yet.", style.Note);
            return;
        }

        foreach (var r in book.History.Reverse().Take(RecentContracts))
            GUILayout.Label($"Day {r.Date.Day}: {r.Name} for {r.EmployerName}, {Describe(r.Ending)}, " +
                            $"{HubText.Scrip(r.Pay)}, standing {r.StandingChange:+0;-0;0}", style.Label);
    }

    private static Dictionary<string, string> EmployerNames(ContractBook book)
    {
        var names = new Dictionary<string, string>();
        foreach (var c in book.Board)
            names[c.EmployerId] = c.EmployerName;
        if (book.Accepted != null)
            names[book.Accepted.EmployerId] = book.Accepted.EmployerName;
        foreach (var r in book.History)
            names[r.EmployerId] = r.EmployerName;
        return names;
    }

    /// <summary>"completed", "time ran out", "unit lost" and so on.</summary>
    internal static string Describe(ContractEnding ending) => ending switch
    {
        ContractEnding.Completed => "completed",
        ContractEnding.TimeLimitExpired => "time ran out",
        ContractEnding.ObjectiveFailed => "objective failed",
        ContractEnding.UnitLost => "unit lost",
        ContractEnding.Withdrawn => "withdrawn",
        _ => ending.ToString()
    };
}
