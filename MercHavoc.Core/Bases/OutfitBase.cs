using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Bases;

/// <summary>
///     An outfit's base: the entry fitted in each section, by id, the modules bought, the installations in work, and what
///     the fitted entries' effects add up to. A section without a fitted entry, or with one the content doesn't know,
///     counts as at its start. Ids the content doesn't know are kept and do nothing; an installation of one never
///     completes and doesn't keep its section from other work.
/// </summary>
public sealed class OutfitBase
{
    private readonly BaseCatalog _catalog;
    private readonly Dictionary<string, string> _fitted;
    private readonly List<BaseModule> _bought;
    private readonly List<BaseInstallation> _installations;

    /// <summary>
    ///     A base of the sections in <paramref name="catalog" /> with the entry ids <paramref name="fitted" /> by section id
    ///     (a section left out has its start), the modules <paramref name="bought" /> and the
    ///     <paramref name="installations" /> in work.
    /// </summary>
    public OutfitBase(BaseCatalog catalog, IEnumerable<KeyValuePair<string, string>>? fitted = null, IEnumerable<BaseModule>? bought = null,
        IEnumerable<BaseInstallation>? installations = null)
    {
        _catalog = catalog;
        _fitted = catalog.Sections.Where(section => section.Start != null).ToDictionary(section => section.Id, section => section.Start!.Id);
        foreach (var entry in fitted ?? [])
            _fitted[entry.Key] = entry.Value;
        _bought = (bought ?? []).ToList();
        _installations = (installations ?? []).ToList();
    }

    /// <summary>The sections and what they can be fitted with.</summary>
    public IReadOnlyList<BaseSection> Sections => _catalog.Sections;

    /// <summary>The fitted entry ids by section id, ordered by section id.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Fitted => _fitted.OrderBy(entry => entry.Key, StringComparer.Ordinal).ToList();

    /// <summary>The modules bought, oldest first.</summary>
    public IReadOnlyList<BaseModule> Bought => _bought;

    /// <summary>The installations in work, in completion order; those done on one day keep the order they were started in.</summary>
    public IReadOnlyList<BaseInstallation> Installations => _installations.OrderBy(installation => installation.Completes.Day).ToList();

    /// <summary>The most units the outfit fields in one squad, the main unit included; at least 1.</summary>
    public int SquadLimit => Highest<SquadEffect>(effect => effect.Units);

    /// <summary>The most units in work at once; at least 1.</summary>
    public int Berths => Highest<BerthsEffect>(effect => effect.Units);

    /// <summary>The general offers added to each of the market's restocks, by kind.</summary>
    public IReadOnlyDictionary<ListingKind, int> AddedOffers =>
        Enum.GetValues(typeof(ListingKind)).Cast<ListingKind>().ToDictionary(kind => kind, kind => Effects<MarketOffersEffect>().Sum(effect => effect.Of(kind)));

    /// <summary>The days between the market's restocks for an outfit whose own interval is <paramref name="days" />, rounded; at least 1.</summary>
    public int RestockDays(int days) =>
        Math.Max(1, (int)Math.Round(days * (100 - Effects<MarketRestockEffect>().Sum(effect => effect.Percent)) / 100m, MidpointRounding.AwayFromZero));

    /// <summary>The level of what contracts tell of their force (<see cref="Contracts.ForceIntel" />); 0 for nothing.</summary>
    public int Intel => Highest<IntelEffect>(effect => effect.Level, 0);

    /// <summary>The completion of each installation in work, in the order they complete.</summary>
    internal IReadOnlyList<InstallationDone> Upcoming =>
        Installations.Select(Done).OfType<InstallationDone>().ToList();

    /// <summary>The entry in effect in the section <paramref name="sectionId" />, or null if it is empty or there is no such section.</summary>
    public BaseEntry? EntryIn(string sectionId) => _catalog.Section(sectionId) is { } section ? EntryIn(section) : null;

    /// <summary>The installation in work in the section <paramref name="sectionId" />, or null.</summary>
    public BaseInstallation? InstallationIn(string sectionId) =>
        _installations.FirstOrDefault(installation => installation.SectionId == sectionId && Done(installation) != null);

    /// <summary>The effects of kind <typeparamref name="T" /> of the entries in effect, in the sections' order.</summary>
    public IEnumerable<T> Effects<T>() where T : BaseEffect => _catalog.Sections.SelectMany(section => EntryIn(section)?.Effects ?? []).OfType<T>();

    /// <summary>What the base adds to the monthly upkeep on <paramref name="date" />, once the installations done by then are fitted.</summary>
    public int UpkeepOn(CalendarDate date)
    {
        var done = Upcoming.Where(installation => installation.Date.Day <= date.Day).ToList();
        return _catalog.Sections.Sum(section => (done.LastOrDefault(installation => installation.Section == section)?.Entry ?? EntryIn(section))?.Upkeep ?? 0);
    }

    /// <summary>What installing <paramref name="entry" /> in <paramref name="section" /> costs: nothing for a module the outfit has, else its price.</summary>
    public int PriceOf(BaseSection section, BaseEntry entry) =>
        section.Kind == BaseSectionKind.Modules && (entry == section.Start || _bought.Contains(new BaseModule(section.Id, entry.Id))) ? 0 : entry.Price;

    /// <summary>Taking <paramref name="section" /> down a level, or its module out, as it would go now.</summary>
    public TakeDown TakeDownOf(BaseSection section)
    {
        var taken = EntryIn(section);
        var refusal = taken == null || !section.IsAboveStart(taken) ? TakeDownRefusal.AtStart
            : InstallationIn(section.Id) != null ? TakeDownRefusal.SectionInWork
            : TakeDownRefusal.None;
        var left = refusal == TakeDownRefusal.None ? section.Below(taken!) : taken;
        var limit = Highest(_catalog.Sections.SelectMany(other => (other == section ? left : EntryIn(other))?.Effects ?? []).OfType<SquadEffect>(), effect => effect.Units);
        return new TakeDown(section, taken, left, limit, refusal);
    }

    /// <summary>
    ///     Fits the entry <paramref name="entryId" /> in the section <paramref name="sectionId" /> at once, whatever is fitted
    ///     there, and ends the section's work. A module is the outfit's from then on.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such section or entry.</exception>
    internal void Fit(string sectionId, string entryId)
    {
        var (section, entry) = Find(sectionId, entryId);
        Own(section, entry);
        _installations.RemoveAll(installation => installation.SectionId == section.Id);
        _fitted[section.Id] = entry.Id;
    }

    /// <summary>Takes <paramref name="section" /> down (<see cref="TakeDownOf" />). A module taken out stays the outfit's.</summary>
    internal void TakeDown(BaseSection section)
    {
        if (TakeDownOf(section).Left is { } left)
            _fitted[section.Id] = left.Id;
        else
            _fitted.Remove(section.Id);
    }

    /// <summary>The section <paramref name="sectionId" />.</summary>
    /// <exception cref="ArgumentException">There is no such section.</exception>
    internal BaseSection Find(string sectionId) =>
        _catalog.Section(sectionId) ?? throw new ArgumentException($"The base has no section '{sectionId}'", nameof(sectionId));

    /// <summary>The section <paramref name="sectionId" /> and its entry <paramref name="entryId" />.</summary>
    /// <exception cref="ArgumentException">There is no such section or entry.</exception>
    internal (BaseSection Section, BaseEntry Entry) Find(string sectionId, string entryId)
    {
        var section = Find(sectionId);
        return (section, section.Entry(entryId) ?? throw new ArgumentException($"The section '{sectionId}' has no entry '{entryId}'", nameof(entryId)));
    }

    /// <summary>Why <paramref name="entry" /> can't be installed in <paramref name="section" /> now, the price aside.</summary>
    internal InstallRefusal Refusal(BaseSection section, BaseEntry entry)
    {
        var fitted = EntryIn(section);
        return entry == fitted ? InstallRefusal.AlreadyFitted
            : InstallationIn(section.Id) != null ? InstallRefusal.SectionInWork
            : section.Kind == BaseSectionKind.Levels && entry != section.LevelAfter(fitted) ? InstallRefusal.NotTheNextLevel
            : InstallRefusal.None;
    }

    /// <summary>
    ///     Starts installing <paramref name="entry" /> in <paramref name="section" /> on <paramref name="today" />. Returns the
    ///     work, or null for an entry that takes no days, which is fitted at once.
    /// </summary>
    internal BaseInstallation? Install(BaseSection section, BaseEntry entry, CalendarDate today)
    {
        if (entry.InstallDays == 0)
        {
            Fit(section.Id, entry.Id);
            return null;
        }

        Own(section, entry);
        _installations.RemoveAll(installation => installation.SectionId == section.Id);
        var started = new BaseInstallation(section.Id, entry.Id, today, today.AddDays(entry.InstallDays));
        _installations.Add(started);
        return started;
    }

    /// <summary>Fits what is installed on or before <paramref name="date" /> and returns it, in completion order.</summary>
    internal IReadOnlyList<InstallationDone> CompleteDue(CalendarDate date)
    {
        var due = Upcoming.Where(installation => installation.Date.Day <= date.Day).ToList();
        foreach (var done in due)
            Fit(done.Section.Id, done.Entry.Id);
        return due;
    }

    // The completion of an installation, or null if the content doesn't have what it installs.
    private InstallationDone? Done(BaseInstallation installation) =>
        _catalog.Section(installation.SectionId) is { } section && section.Entry(installation.EntryId) is { } entry
            ? new InstallationDone(installation, section, entry)
            : null;

    private void Own(BaseSection section, BaseEntry entry)
    {
        var module = new BaseModule(section.Id, entry.Id);
        if (section.Kind == BaseSectionKind.Modules && !_bought.Contains(module))
            _bought.Add(module);
    }

    private BaseEntry? EntryIn(BaseSection section) => (_fitted.TryGetValue(section.Id, out var id) ? section.Entry(id) : null) ?? section.Start;

    private int Highest<T>(Func<T, int> value, int without = 1) where T : BaseEffect => Highest(Effects<T>(), value, without);

    private static int Highest<T>(IEnumerable<T> effects, Func<T, int> value, int without = 1) => effects.Select(value).DefaultIfEmpty(without).Max();
}
