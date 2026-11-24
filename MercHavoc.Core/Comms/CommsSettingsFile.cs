using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Core.Comms;

/// <summary>
///     The comms settings file: JSON with a <c>schemaVersion</c>, the <c>limits</c> (<c>gapSeconds</c> and
///     <c>staleSeconds</c>), the <c>speakers</c> and <c>contacts</c> (each a <c>name</c> and a <c>color</c>) and every one of the
///     <c>events</c> (<c>chance</c>, <c>wait</c>, <c>always</c>, <c>staleSeconds</c> and the event's threshold). An event's
///     <c>staleSeconds</c> is the limits' when left out, or none if it is <c>always</c> said. Comments are allowed and unknown
///     fields are errors.
/// </summary>
internal static class CommsSettingsFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    private const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };
    private static readonly Regex Color = new(@"^#[0-9A-Fa-f]{6}\z");

    /// <summary>The settings in <paramref name="json" /> for <paramref name="contracts" />; null, with <paramref name="errors" />, if they have problems.</summary>
    public static CommsSettings? Parse(string json, ContractContent contracts, List<string> errors)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json.TrimStart('\uFEFF'), Settings);
        }
        catch (JsonException e)
        {
            errors.Add($"Invalid comms settings: {e.Message}");
            return null;
        }

        if (file == null)
        {
            errors.Add("Invalid comms settings: the file is empty");
            return null;
        }

        if (file.SchemaVersion != CurrentSchemaVersion)
        {
            errors.Add($"Unsupported comms settings schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
            return null;
        }

        if (file.Limits is not { GapSeconds: >= 0, StaleSeconds: >= 0 } limits)
        {
            errors.Add("limits: gapSeconds and staleSeconds are required and can't be negative");
            limits = new LimitsDto();
        }

        var speakers = ToSpeakers("speaker", file.Speakers, errors);
        errors.AddRange(speakers.Keys.Where(id => !ContentId.IsValid(id)).Select(id => $"speaker '{id}': {ContentId.Rule}"));
        if (!speakers.ContainsKey(CommsSettings.Client))
            errors.Add($"there is no speaker '{CommsSettings.Client}'");
        var contacts = ToSpeakers("contact", file.Contacts, errors);
        errors.AddRange(contacts.Keys.Where(id => contracts.Employer(id) == null).Select(id => $"contact '{id}': no such employer"));
        var events = ToRules(file.Events ?? [], limits.StaleSeconds ?? 0, errors);
        return errors.Count > 0 ? null : new CommsSettings(limits.GapSeconds ?? 0, speakers, contacts, events);
    }

    private static Dictionary<string, CommsSpeaker> ToSpeakers(string kind, Dictionary<string, SpeakerDto?>? speakers, List<string> errors)
    {
        var result = new Dictionary<string, CommsSpeaker>();
        foreach (var (id, dto) in speakers ?? [])
        {
            var speaker = new CommsSpeaker(dto?.Name ?? "", dto?.Color ?? "");
            if (string.IsNullOrWhiteSpace(speaker.Name))
                errors.Add($"{kind} '{id}': the name is missing");
            errors.AddRange(BriefingText.Problems(speaker.Name, CommsText.Placeholders).Select(p => $"{kind} '{id}': {p}"));
            if (!Color.IsMatch(speaker.Color))
                errors.Add($"{kind} '{id}': the color must be #RRGGBB");
            result[id] = speaker;
        }

        return result;
    }

    private static Dictionary<string, CommsEventRules> ToRules(Dictionary<string, EventDto?> events, double staleSeconds, List<string> errors)
    {
        errors.AddRange(events.Keys.Where(name => CommsEvent.Find(name) == null).Select(name => $"unknown event '{name}'"));
        var rules = new Dictionary<string, CommsEventRules>();
        foreach (var @event in CommsEvent.All)
        {
            var where = $"event '{@event.Name}'";
            if (!events.TryGetValue(@event.Name, out var dto) || dto == null)
            {
                errors.Add($"{where} is missing");
                continue;
            }

            if (dto.Chance is not (>= 0 and <= 1))
                errors.Add($"{where}: chance must be from 0 to 1");
            if (dto.Wait < 0)
                errors.Add($"{where}: wait can't be negative");
            if (dto.StaleSeconds < 0)
                errors.Add($"{where}: staleSeconds can't be negative");
            var thresholds = dto.Thresholds();
            errors.AddRange(thresholds.Where(t => t.Value != null && t.Key != @event.Threshold).Select(t => $"{where}: it takes no {t.Key}"));
            var threshold = @event.Threshold == null ? null : thresholds[@event.Threshold];
            if (@event.Threshold != null && !(threshold > 0))
                errors.Add($"{where}: {@event.Threshold} must be above 0");
            double? stale = dto.StaleSeconds ?? (dto.Always ? null : staleSeconds);
            rules[@event.Name] = new CommsEventRules(dto.Chance, dto.Wait, dto.Always, stale, threshold);
        }

        return rules;
    }

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public LimitsDto? Limits { get; set; }
        public Dictionary<string, SpeakerDto?>? Speakers { get; set; }
        public Dictionary<string, SpeakerDto?>? Contacts { get; set; }
        public Dictionary<string, EventDto?>? Events { get; set; }
    }

    private sealed class LimitsDto
    {
        public double? GapSeconds { get; set; }
        public double? StaleSeconds { get; set; }
    }

    private sealed class SpeakerDto
    {
        public string? Name { get; set; }
        public string? Color { get; set; }
    }

    private sealed class EventDto
    {
        public double Chance { get; set; } = 1;
        public double Wait { get; set; }
        public bool Always { get; set; }
        public double? StaleSeconds { get; set; }
        public double? AfterSeconds { get; set; }
        public double? Distance { get; set; }
        public double? Below { get; set; }
        public double? Seconds { get; set; }

        public IReadOnlyDictionary<string, double?> Thresholds() => new Dictionary<string, double?>
        {
            ["afterSeconds"] = AfterSeconds, ["distance"] = Distance, ["below"] = Below, ["seconds"] = Seconds
        };
    }
}
