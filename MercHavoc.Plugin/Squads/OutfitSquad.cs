using System;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.GameMode;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     The squad the outfit being played last deployed, kept in the slot's <see cref="SquadDocument.FileName" /> for the
///     next squad selection to start from. Units that left the roster (sold or lost) are left out when it is read. A squad
///     document that can't be read counts as no squad and is replaced on the next deployment.
/// </summary>
internal static class OutfitSquad
{
    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static Squad _last = Squad.Empty;
    private static Company? _lastCompany;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        DebugState.Register("outfit-squad", Describe);
    }

    /// <summary>The squad last deployed, read from the slot once per session, without units that left the roster; empty without an outfit.</summary>
    public static Squad Last
    {
        get
        {
            var company = ActiveOutfit.Company;
            if (company == null)
                return Squad.Empty;
            if (_lastCompany != company)
                Load(company);
            return _last.OnRoster(company);
        }
    }

    /// <summary>Keeps <paramref name="squad" /> as the squad last deployed and saves it.</summary>
    /// <exception cref="InvalidOperationException">No outfit is being played.</exception>
    public static void Record(Squad squad)
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        _last = squad;
        _lastCompany = company;
        _store.WriteDocument(ActiveOutfit.SlotId!, SquadDocument.FileName, SquadDocument.From(squad));
    }

    /// <summary>Why a unit can't deploy, for the player.</summary>
    public static string Describe(DeployRefusal refusal) => refusal switch
    {
        DeployRefusal.NoSuchUnit => "the outfit has no such unit",
        DeployRefusal.InWork => "it is in work",
        DeployRefusal.Wrecked => "it is a wreck waiting for repair",
        _ => refusal.ToString()
    };

    private static void Load(Company company)
    {
        var read = SquadDocument.Read(_store.ReadDocument(ActiveOutfit.SlotId!, SquadDocument.FileName));
        _lastCompany = company;
        _last = read.Squad ?? Squad.Empty;
        if (read.Failure is not (SquadReadFailure.None or SquadReadFailure.Missing))
            _logger.Warn($"{SquadDocument.FileName} of outfit '{ActiveOutfit.Name}' can't be read: {read.Detail}; the squad selection starts empty");
    }

    private static string Describe()
    {
        var last = Last;
        return ActiveOutfit.Company == null ? "none"
            : $"main {(last.Main is { } main ? $"#{main}" : "none")}, squadmates [{string.Join(", ", last.Squadmates.Select(id => $"#{id}"))}]";
    }
}
