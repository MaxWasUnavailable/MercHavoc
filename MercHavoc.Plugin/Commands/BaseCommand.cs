using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc base</c> subcommand: the sections of the active outfit's base with what they can be fitted with.
///     <c>install</c> installs an entry, <c>repair</c> repairs a damaged section and <c>down</c> takes a section down as the
///     player does; <c>complete</c> ends the installations and repairs in work, or that of one section, at once, and
///     <c>fit</c> fits any entry at once and for free, both as development aids.
/// </summary>
internal static class BaseCommand
{
    public const string Usage = "base [install <section> <entry> | repair <section> | down <section> | complete [<section>] | fit <section> <entry>]";

    /// <summary>Lists the base, after changing it if asked.</summary>
    public static string Execute(IReadOnlyList<string> args)
    {
        var company = ActiveOutfit.Company ?? throw new CommandException("No outfit is being played");
        switch (args.Count > 1 ? args[1].ToLowerInvariant() : "")
        {
            case "" when args.Count == 1:
                return Describe(company);
            case "install" when args.Count == 4:
                BaseUpgrades.Install(args[2], args[3]);
                break;
            case "repair" when args.Count == 3:
                BaseUpgrades.Repair(args[2]);
                break;
            case "down" when args.Count == 3:
                BaseUpgrades.TakeDown(args[2]);
                break;
            case "complete" when args.Count <= 3:
                Complete(company, args.Count == 3 ? args[2] : null);
                break;
            case "fit" when args.Count == 4:
                BaseUpgrades.Fit(args[2], args[3]);
                break;
            default:
                throw new CommandException($"Usage: merc {Usage}");
        }

        MenuTabs.Refresh();
        return Describe(company);
    }

    private static void Complete(Company company, string? sectionId)
    {
        var works = company.Base.Sections
            .Where(section => sectionId == null || section.Id == sectionId)
            .Select(section => company.Base.InstallationIn(section.Id))
            .OfType<BaseInstallation>()
            .ToList();
        if (works.Count == 0)
            throw new CommandException(sectionId == null ? "Nothing is in work" : $"Nothing is in work in '{sectionId}'");
        foreach (var work in works)
            BaseUpgrades.Complete(work.SectionId);
    }

    // A line for the base, one for each section, and one for each of its entries, the fitted one marked with *.
    private static string Describe(Company company)
    {
        var outfitBase = company.Base;
        var lines = new List<string> { $"{company.Date} | {company.Funds} Scrip | upkeep {outfitBase.UpkeepOn(company.Date)} | squad limit {outfitBase.SquadLimit} | berths {outfitBase.Berths}" };
        foreach (var section in outfitBase.Sections)
        {
            var work = outfitBase.InstallationIn(section.Id);
            var fitted = outfitBase.EntryIn(section.Id);
            lines.Add($"{section.Id} | {section.Label} | {section.Kind.ToString().ToLowerInvariant()}{(fitted == null ? " | empty" : "")}" +
                      (outfitBase.IsDamaged(section.Id) ? $" | damaged, repair {section.RepairPrice} Scrip, {section.RepairDays} days" : "") +
                      (work is { EntryId: null } ? $" | in repair until day {work.Completes.Day}" : ""));
            lines.AddRange(section.Entries.Select(entry =>
                $"{(entry == fitted ? "*" : " ")} {entry.Id} | {entry.Label} | {string.Join(", ", entry.Effects.Select(effect => effect.Describe()))} | " +
                $"{entry.Price} Scrip | {entry.InstallDays} days | upkeep {entry.Upkeep}" +
                (work?.EntryId == entry.Id ? $" | in work until day {work.Completes.Day}" : "")));
        }

        return string.Join("\n", lines);
    }
}
