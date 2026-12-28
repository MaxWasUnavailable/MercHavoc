using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Comms;

/// <summary>
///     The parsed comms content: Markdown files of lines and a settings file. An event is a heading (<c># deployed</c>),
///     conditions are a heading under it (<c>## employer: militia | uee; difficulty: 6+</c>, or <c>## any</c> for none), a line
///     is a list item (<c>- speaker: text</c>) and an answer to it an indented <c>speaker: text</c>; other rows are notes,
///     except bullets and indented rows under a line. A problem is reported as <c>comms/file.md:row: problem</c> and leaves out
///     its line, or the lines under its heading, conditions up to the next heading and an event up to the next event; the rest
///     load. A problem in the settings leaves no content.
/// </summary>
public sealed class CommsFile
{
    /// <summary>The name of the content folder.</summary>
    public const string FolderName = "comms";

    /// <summary>The name of the settings file in it.</summary>
    public const string SettingsFileName = "comms.json";

    private CommsFile(CommsContent? content, IReadOnlyList<string> errors)
    {
        Content = content;
        Errors = errors;
    }

    /// <summary>The content, or null if the settings have problems.</summary>
    public CommsContent? Content { get; }

    /// <summary>Problems found in the files, each naming its place.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses the Markdown files <paramref name="files" />, as (name, text) pairs in the order given, and the settings
    ///     <paramref name="settings" />; a file whose name starts with <c>_</c> isn't read. Lines refer to
    ///     <paramref name="vocabulary" />. Problems are reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static CommsFile Parse(IEnumerable<(string Name, string Text)> files, string settings, CommsVocabulary vocabulary)
    {
        var errors = new List<string>();
        if (CommsSettingsFile.Parse(settings, vocabulary.Contracts, errors) is not { } parsed)
            return new CommsFile(null, errors.Select(e => $"{FolderName}/{SettingsFileName}: {e}").ToList());

        var reader = new Reader(parsed, vocabulary, errors);
        foreach (var (name, text) in files.Where(f => !f.Name.StartsWith("_", StringComparison.Ordinal)))
            reader.Read(name, text);
        return new CommsFile(new CommsContent(parsed, reader.Lines), errors);
    }

    private sealed class Reader(CommsSettings settings, CommsVocabulary vocabulary, List<string> errors)
    {
        private static readonly Regex Heading = new(@"^(#{1,2})\s+(\S.*)\z");
        private static readonly Regex Item = new(@"^-\s+([A-Za-z0-9_-]+):\s*(.*)\z");
        private static readonly Regex Answer = new(@"^\s+([A-Za-z0-9_-]+):\s*(.*)\z");

        // A row that reads as a list item, with or without the space; a rule ("---") doesn't.
        private static readonly Regex Bullet = new(@"^\s*(?:-(?!-)|[*+]\s|[*+][A-Za-z0-9_-]+:)");

        private readonly List<CommsLine> _lines = [];

        // The place of each text of the lines kept, and of the line being read.
        private readonly Dictionary<string, string> _places = [];
        private readonly Dictionary<string, string> _ownPlaces = [];
        private string _file = "";
        private int _row;

        // The headings above the row: the event, null before the first and under a bad heading or an unknown event, the
        // conditions, and whether a problem in them leaves out the lines under them.
        private CommsEvent? _event;
        private CommsCondition _when = CommsCondition.Any;
        private bool _started;
        private bool _leftOut;

        // The line the row can answer, null outside of one, and whether a problem in it leaves it out.
        private List<CommsMessage>? _messages;
        private string _source = "";
        private bool _bad;

        public IReadOnlyList<CommsLine> Lines => _lines;

        public void Read(string file, string text)
        {
            (_file, _row, _event, _when, _started, _leftOut) = (file, 0, null, CommsCondition.Any, false, false);
            foreach (var row in text.TrimStart('﻿').Split('\n'))
            {
                _row++;
                ReadRow(row.TrimEnd());
            }

            EndLine();
        }

        private void ReadRow(string row)
        {
            if (row == "")
                return;

            if (char.IsWhiteSpace(row[0]))
            {
                if (Answer.Match(row) is { Success: true } answer)
                    AddAnswer(answer);
                else if (_messages != null || Bullet.IsMatch(row))
                    BadLine();
                return;
            }

            EndLine();
            if (row[0] == '#')
                ReadHeading(row);
            else if (Item.Match(row) is { Success: true } item)
                StartLine(item);
            else if (Bullet.IsMatch(row))
                BadLine();
        }

        private void StartLine(Match item)
        {
            (_messages, _source, _bad) = ([], $"{_file}:{_row}", false);
            if (_started)
                AddMessage(item);
            else
            {
                Problem("a line before the first event");
                _bad = true;
            }
        }

        private void AddAnswer(Match answer)
        {
            if (_messages == null)
                Problem("an answer without a line above it");
            else
                AddMessage(answer);
        }

        private void AddMessage(Match match)
        {
            if (_event == null)
                return;
            var message = new CommsMessage(match.Groups[1].Value, match.Groups[2].Value);
            var problems = Problems(message, _event);
            problems.ForEach(Problem);
            _bad |= problems.Count > 0;
            _messages!.Add(message);
        }

        private void BadLine()
        {
            Problem("a line is '- speaker: text', an answer under it is indented without the '-'");
            _bad = true;
        }

        private void EndLine()
        {
            if (_messages != null && _event != null && !_bad && !_leftOut)
            {
                _lines.Add(new CommsLine(_event, _when, _messages, _source));
                foreach (var (text, place) in _ownPlaces)
                    _places.Add(text, place);
            }

            _messages = null;
            _ownPlaces.Clear();
        }

        private void ReadHeading(string row)
        {
            if (Heading.Match(row) is not { Success: true } heading)
            {
                Problem("a heading is '# event' or '## conditions'");
                (_event, _started) = (null, true);
                return;
            }

            var text = heading.Groups[2].Value;
            if (heading.Groups[1].Length == 1)
                StartEvent(text);
            else if (!_started)
            {
                Problem("conditions before the first event");
                _started = true;
            }
            else if (_event != null)
                (_when, _leftOut) = ReadConditions(text, _event) is { } when ? (when, false) : (CommsCondition.Any, true);
        }

        private void StartEvent(string name)
        {
            (_event, _when, _started, _leftOut) = (CommsEvent.Find(name), CommsCondition.Any, true, false);
            if (_event == null)
                Problem($"unknown event '{name}'");
        }

        private CommsCondition? ReadConditions(string text, CommsEvent @event)
        {
            if (text == "any")
                return CommsCondition.Any;

            var words = new Dictionary<string, IReadOnlyList<string>>();
            var numbers = new Dictionary<string, IReadOnlyList<CommsRange>>();
            var problems = new List<string>();
            foreach (var part in text.Split(';'))
            {
                var colon = part.IndexOf(':');
                if (colon < 0)
                {
                    problems.Add("a condition is 'key: value'");
                    continue;
                }

                var key = part.Substring(0, colon).Trim();
                var values = part.Substring(colon + 1).Split('|').Select(v => v.Trim()).ToList();
                if (words.ContainsKey(key) || numbers.ContainsKey(key))
                    problems.Add($"condition '{key}' is given twice");
                else if (CommsCondition.NumberKeys.Contains(key))
                {
                    var ranges = values.Select(CommsRange.Parse).ToList();
                    if (ranges.Contains(null))
                        problems.Add($"condition '{key}' takes 5, 6+, -4 or 1-4");
                    numbers[key] = ranges.Where(r => r != null).Select(r => r!).ToList();
                }
                else if (!vocabulary.Known.TryGetValue(key, out var known))
                    problems.Add($"unknown condition '{key}'");
                else if (CommsEvent.All.Any(e => e.Conditions.Contains(key)) && !@event.Conditions.Contains(key))
                    problems.Add($"condition '{key}' doesn't go with {@event.Name}");
                else
                {
                    problems.AddRange(values.Where(v => known?.Contains(v) == false).Select(v => $"condition '{key}': no contract has '{v}'"));
                    words[key] = values;
                }
            }

            problems.ForEach(Problem);
            return problems.Count > 0 ? null : new CommsCondition(new BriefingCondition(words, null), numbers);
        }

        private List<string> Problems(CommsMessage message, CommsEvent @event)
        {
            var problems = new List<string>();
            var placeholders = CommsText.Placeholders.Concat(@event.Placeholders).ToList();
            if (!settings.Speakers.TryGetValue(message.Speaker, out var speaker))
                problems.Add($"unknown speaker '{message.Speaker}'");
            else if (BriefingText.Problems(speaker.Name, placeholders).Any())
                problems.Add($"speaker '{message.Speaker}' doesn't go with {@event.Name}");
            if (message.Text == "")
                problems.Add("the text is missing");
            if (message.Text.Any(c => c is < ' ' or > '~' or '<'))
                problems.Add("plain ASCII without '<' only");

            var inBraces = BriefingText.Problems(message.Text, placeholders);
            problems.AddRange(inBraces.Select(p => p.StartsWith("unknown", StringComparison.Ordinal) ? $"{p} under {@event.Name}" : p));
            if (vocabulary.MaxLength(message.Text) is var length && length > @event.MaxLength)
                problems.Add($"{length} characters with the longest values, at most {@event.MaxLength}");

            if (problems.Count > 0)
                return problems;
            if (_places.TryGetValue(message.Text, out var place) || _ownPlaces.TryGetValue(message.Text, out place))
                problems.Add($"same text as {FolderName}/{place}");
            else
                _ownPlaces.Add(message.Text, $"{_file}:{_row}");
            return problems;
        }

        private void Problem(string problem) => errors.Add($"{FolderName}/{_file}:{_row}: {problem}");
    }
}
