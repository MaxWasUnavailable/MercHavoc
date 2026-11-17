using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;

namespace MercHavoc.Core.Saves;

/// <summary>An outfit slot as listed on the title screen, with its company as read when it was listed.</summary>
public sealed class Slot(SlotId id, SlotMetadata metadata, CompanyRead company)
{
    /// <summary>The slot's id, its folder name.</summary>
    public SlotId Id { get; } = id;

    /// <summary>The slot's <c>slot.json</c>.</summary>
    public SlotMetadata Metadata { get; } = metadata;

    /// <summary>The outfit's company, or why it couldn't be read.</summary>
    public CompanyRead Company { get; } = company;

    /// <summary>True if the outfit's company was read and the outfit hasn't ended.</summary>
    public bool CanContinue => Company.Company is { HasEnded: false };

    /// <summary>One line for the player on where the outfit stands, or why it can't be continued.</summary>
    public string Status => Company switch
    {
        { Company: { End: { } end } } => Describe(end),
        { Company: { } company } => $"{Formats.Date(company.Date)} | {Formats.Scrip(company.Funds)}",
        { Failure: CompanyReadFailure.Missing } => "No company record",
        { Failure: CompanyReadFailure.UnsupportedVersion } => "Saved by another version of MercHavoc",
        _ => "Damaged company record"
    };

    /// <summary>How an outfit ended, for the player.</summary>
    public static string Describe(OutfitEnd end) => $"{(end.Reason == OutfitEndReason.Bankrupt ? "Bankrupt" : "Retired")} on {Formats.Date(end.Date)}";

    /// <summary>The most recently played of <paramref name="slots" /> that can be continued, or null if none can.</summary>
    public static Slot? ToContinue(IEnumerable<Slot> slots) =>
        slots.Where(slot => slot.CanContinue).OrderByDescending(slot => slot.Metadata.LastPlayedUtc).FirstOrDefault();
}
