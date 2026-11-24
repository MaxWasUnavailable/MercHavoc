using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Comms;

/// <summary>A message of a comms line, as written.</summary>
/// <param name="Speaker">The speaker's id.</param>
/// <param name="Text">The text with placeholders (<see cref="CommsText" />).</param>
public sealed record CommsMessage(string Speaker, string Text);

/// <summary>A comms line: one message, or an exchange of several.</summary>
/// <param name="Event">The event it is said on.</param>
/// <param name="When">When it applies.</param>
/// <param name="Messages">Its messages in order.</param>
/// <param name="Source">The file and row of its first message (<c>fight.md:12</c>).</param>
public sealed record CommsLine(CommsEvent Event, CommsCondition When, IReadOnlyList<CommsMessage> Messages, string Source)
{
    /// <summary>Its weight in the draw: each condition key makes it count once more.</summary>
    public int Weight => 1 + When.Count;

    /// <summary>Its text as written, which no other line has.</summary>
    public string Text { get; } = string.Join("\n", Messages.Select(m => m.Text));
}

/// <summary>A message as it is said.</summary>
/// <param name="Name">The speaker's name for the player.</param>
/// <param name="Color">The speaker's tint as <c>#RRGGBB</c>.</param>
/// <param name="Text">The text.</param>
public sealed record SpokenMessage(string Name, string Color, string Text);

/// <summary>A line as it is said in a situation.</summary>
/// <param name="Line">The line.</param>
/// <param name="Messages">Its messages in order.</param>
public sealed record CommsSpoken(CommsLine Line, IReadOnlyList<SpokenMessage> Messages);

/// <summary>The comms content: the lines, and who speaks them how often.</summary>
public sealed class CommsContent(CommsSettings settings, IReadOnlyList<CommsLine> lines)
{
    /// <summary>The settings.</summary>
    public CommsSettings Settings { get; } = settings;

    /// <summary>All lines, in file order.</summary>
    public IReadOnlyList<CommsLine> Lines { get; } = lines;

    /// <summary>
    ///     The lines of <paramref name="event" /> in the draw in <paramref name="situation" />, filled: those that apply and
    ///     whose placeholders all have a value.
    /// </summary>
    public IReadOnlyList<CommsSpoken> Candidates(CommsEvent @event, CommsSituation situation) =>
        Lines.Where(l => l.Event == @event && l.When.Matches(situation)).Select(l => Fill(l, situation)).Where(s => s != null).Select(s => s!).ToList();

    /// <summary><paramref name="line" /> as said in <paramref name="situation" />, or null if a placeholder has no value.</summary>
    public CommsSpoken? Fill(CommsLine line, CommsSituation situation)
    {
        var values = CommsText.Values(situation);
        var plural = BriefingText.Plural(situation.Contract, situation.Contracts);
        var messages = new List<SpokenMessage>();
        foreach (var message in line.Messages)
        {
            var speaker = Settings.Speaker(message.Speaker, situation.Contract.EmployerId);
            if (CommsText.Fill(speaker.Name, values, plural) is not { } name || CommsText.Fill(message.Text, values, plural) is not { } text)
                return null;
            messages.Add(new SpokenMessage(name, speaker.Color, text));
        }

        return new CommsSpoken(line, messages);
    }
}
