using System;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.GameMode;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     The squad of the outfit being played, kept in the slot's <see cref="SquadDocument.FileName" /> and saved on every
///     change. Units that left the roster (sold or lost) leave the squad when it is next read. A squad document that
///     can't be read leaves the outfit without squadmates and is never overwritten.
/// </summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class OutfitSquad
{
    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static Squad _squad = new();
    private static Company? _squadCompany;
    private static string? _unreadable;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        DebugState.Register("outfit-squad", Describe);
    }

    /// <summary>The outfit's squad, read from its slot once per session, without units that left the roster.</summary>
    public static Squad Squad
    {
        get
        {
            var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
            if (_squadCompany != company)
                Load(company);
            if (_unreadable == null && _squad.Prune(company) is { Count: > 0 } gone)
            {
                _logger.Info($"Left the roster and the squad: {string.Join(", ", gone.Select(id => $"#{id}"))}");
                Save();
            }

            return _squad;
        }
    }

    /// <summary>Adds the unit <paramref name="unitId" /> to the squad as a squadmate.</summary>
    public static void Add(int unitId)
    {
        var squad = WritableSquad();
        if (squad.Add(ActiveOutfit.Company!, unitId) is var refusal and not SquadmateRefusal.None)
            throw new InvalidOperationException($"Unit #{unitId} can't join the squad: {Describe(refusal)}.");
        Save();
    }

    /// <summary>Takes the unit <paramref name="unitId" /> out of the squad, e.g. when it was lost; false if it wasn't in it.</summary>
    public static bool Remove(int unitId)
    {
        var removed = WritableSquad().Remove(unitId);
        if (removed)
            Save();
        return removed;
    }

    /// <summary>Why a unit can't join or deploy with the squad, for the player.</summary>
    public static string Describe(SquadmateRefusal refusal) => refusal switch
    {
        SquadmateRefusal.NoSuchUnit => "the outfit has no such unit",
        SquadmateRefusal.SelectedUnit => "it is the main unit",
        SquadmateRefusal.InWork => "it is in work",
        SquadmateRefusal.Wrecked => "it is a wreck waiting for repair",
        SquadmateRefusal.AlreadyInSquad => "it is already in the squad",
        SquadmateRefusal.SquadFull => $"the squad has {Squad.MaxSquadmates} squadmates",
        _ => refusal.ToString()
    };

    private static Squad WritableSquad()
    {
        var squad = Squad;
        if (_unreadable != null)
            throw new InvalidOperationException(_unreadable);
        return squad;
    }

    private static void Load(Company company)
    {
        var read = SquadDocument.Read(_store.ReadDocument(ActiveOutfit.SlotId!, SquadDocument.FileName));
        _squadCompany = company;
        _unreadable = null;
        _squad = read.Squad ?? new Squad();
        if (read.Failure is SquadReadFailure.None or SquadReadFailure.Missing)
            return;

        _logger.Error($"{SquadDocument.FileName} of outfit '{ActiveOutfit.Name}' can't be read: {read.Detail}; no squadmates deploy");
        _unreadable = read.Failure == SquadReadFailure.UnsupportedVersion
            ? "The outfit's squad was saved by another version of MercHavoc."
            : "The outfit's squad record is damaged; see the log.";
    }

    private static void Save() => _store.WriteDocument(ActiveOutfit.SlotId!, SquadDocument.FileName, SquadDocument.From(_squad));

    private static string Describe()
    {
        if (ActiveOutfit.Company == null)
            return "none";
        var squadmates = $"[{string.Join(", ", Squad.Squadmates.Select(id => $"#{id}"))}]";
        return _unreadable == null ? squadmates : $"{squadmates} (unreadable: {_unreadable})";
    }
}
