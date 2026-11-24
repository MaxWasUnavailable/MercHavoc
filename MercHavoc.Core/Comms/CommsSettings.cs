using System.Collections.Generic;

namespace MercHavoc.Core.Comms;

/// <summary>Who speaks a line.</summary>
/// <param name="Name">The name for the player, with placeholders (<see cref="CommsText" />).</param>
/// <param name="Color">The tint as <c>#RRGGBB</c>.</param>
public sealed record CommsSpeaker(string Name, string Color);

/// <summary>How an event is spoken on.</summary>
/// <param name="Chance">The chance that it says anything.</param>
/// <param name="Wait">Seconds before its line is said.</param>
/// <param name="Always">True when the gap between lines doesn't hold it back.</param>
/// <param name="StaleSeconds">The most seconds its line waits for the gap and the box before it is dropped; null for no limit.</param>
/// <param name="Threshold">The value of its <see cref="CommsEvent.Threshold" />; null if it has none.</param>
public sealed record CommsEventRules(double Chance, double Wait, bool Always, double? StaleSeconds, double? Threshold);

/// <summary>Who speaks in missions, and how often.</summary>
/// <param name="GapSeconds">The least seconds between two lines.</param>
/// <param name="Speakers">The speakers by id; <see cref="Client" /> speaks for an employer without a contact.</param>
/// <param name="Contacts">Who <see cref="Client" /> is, by the employer's id.</param>
/// <param name="Events">The rules of every event, by its name.</param>
public sealed record CommsSettings(
    double GapSeconds,
    IReadOnlyDictionary<string, CommsSpeaker> Speakers,
    IReadOnlyDictionary<string, CommsSpeaker> Contacts,
    IReadOnlyDictionary<string, CommsEventRules> Events)
{
    /// <summary>The speaker id of the contract's employer.</summary>
    public const string Client = "client";

    /// <summary>The rules of <paramref name="event" />.</summary>
    public CommsEventRules Rules(CommsEvent @event) => Events[@event.Name];

    /// <summary>The speaker <paramref name="id" /> in a contract of <paramref name="employer" />.</summary>
    public CommsSpeaker Speaker(string id, string employer) =>
        id == Client && Contacts.TryGetValue(employer, out var contact) ? contact : Speakers[id];
}
