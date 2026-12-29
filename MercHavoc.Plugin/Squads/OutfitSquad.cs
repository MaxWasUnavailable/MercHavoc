using System;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.GameMode;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     The squad remembered for the outfit being played, kept in the slot's <see cref="SquadDocument.FileName" /> for the
///     next squad selection to start from: the squad last deployed, with the usual main unit, the units and pilots of the
///     slots its contract didn't have, and those that can't deploy (<see cref="Squad.AfterDeploying" />). Units that left
///     the roster (sold or lost) are left out when it is read. A squad document that can't be read counts as no squad and is
///     replaced on the next deployment.
/// </summary>
internal static class OutfitSquad
{
    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static Squad _remembered = Squad.Empty;
    private static Company? _rememberedCompany;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        DebugState.Register("outfit-squad", Describe);
    }

    /// <summary>The remembered squad, read from the slot once per session, without units and pilots that left the outfit; empty without an outfit.</summary>
    public static Squad Remembered
    {
        get
        {
            var company = ActiveOutfit.Company;
            if (company == null)
                return Squad.Empty;
            if (_rememberedCompany != company)
                Load(company);
            return _remembered.OnRoster(company);
        }
    }

    /// <summary>Remembers <paramref name="squad" /> and saves it.</summary>
    /// <exception cref="InvalidOperationException">No outfit is being played.</exception>
    public static void Remember(Squad squad)
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        _remembered = squad;
        _rememberedCompany = company;
        _store.WriteDocument(ActiveOutfit.SlotId!, SquadDocument.FileName, SquadDocument.From(squad));
    }

    /// <summary>Why a unit can't deploy, for the player.</summary>
    public static string Describe(DeployRefusal refusal) => refusal switch
    {
        DeployRefusal.NoSuchUnit => "no such unit",
        DeployRefusal.InWork => "in work",
        DeployRefusal.Wrecked => "wreck",
        _ => refusal.ToString()
    };

    private static void Load(Company company)
    {
        var read = SquadDocument.Read(_store.ReadDocument(ActiveOutfit.SlotId!, SquadDocument.FileName));
        _rememberedCompany = company;
        _remembered = read.Squad ?? Squad.Empty;
        if (read.Failure is not (SquadReadFailure.None or SquadReadFailure.Missing))
            _logger.Warn($"{SquadDocument.FileName} of outfit '{ActiveOutfit.Name}' can't be read: {read.Detail}; the squad selection starts empty");
    }

    private static string Describe()
    {
        var squad = Remembered;
        return ActiveOutfit.Company == null ? "none"
            : $"main {(squad.Main is { } main ? $"#{main}" : "none")}{(squad.StandIn is { } standIn ? $" (stand-in #{standIn})" : "")}, squadmates [{string.Join(", ", squad.Slots.Select(slot => slot is { } id ? $"#{id}" : "-"))}]";
    }
}
