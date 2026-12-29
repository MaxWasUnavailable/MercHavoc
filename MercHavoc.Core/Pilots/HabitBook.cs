using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Pilots;

/// <summary>
///     What a habit does. Each kind is a record whose parameters are its fields in the content file, listed in
///     <see cref="Kinds" />, all of which content has to set; the rule it belongs to reads it from the pilot's <see cref="Habit" />.
/// </summary>
public abstract record HabitEffect
{
    /// <summary>The kinds content can use, by the name in an effect's <c>kind</c>.</summary>
    internal static readonly IReadOnlyDictionary<string, Type> Kinds = new Dictionary<string, Type>
    {
        ["followFire"] = typeof(FollowFireEffect),
        ["pickToughest"] = typeof(PickToughestEffect),
        ["fireOn"] = typeof(FireOnEffect),
        ["watchRear"] = typeof(WatchRearEffect),
        ["bailOut"] = typeof(BailOutEffect)
    };

    /// <summary>What is wrong with the fields content gave it, or null.</summary>
    internal virtual string? Problem => null;
}

/// <summary>The pilot shoots at what the player shoots at.</summary>
public sealed record FollowFireEffect : HabitEffect;

/// <summary>The pilot shoots at the toughest enemy in sight.</summary>
public sealed record PickToughestEffect : HabitEffect;

/// <summary>The pilot fires on for <paramref name="Seconds" /> at where a target went out of sight.</summary>
/// <param name="Seconds">For how long, above 0.</param>
public sealed record FireOnEffect(double Seconds) : HabitEffect
{
    /// <inheritdoc />
    internal override string? Problem => Seconds > 0 ? null : "needs seconds above 0";
}

/// <summary>The pilot aims behind the squad while there is no enemy.</summary>
public sealed record WatchRearEffect : HabitEffect;

/// <summary>The chance that the pilot is killed when their unit is destroyed is multiplied by <paramref name="Killed" />.</summary>
/// <param name="Killed">The factor, 0 to below 1.</param>
public sealed record BailOutEffect(double Killed) : HabitEffect
{
    /// <inheritdoc />
    internal override string? Problem => Killed is >= 0 and < 1 ? null : "needs killed from 0 to below 1";
}

/// <summary>Something a pilot does of their own accord. A pilot has one and keeps it.</summary>
/// <param name="Id">Stable identifier, kept with the pilot.</param>
/// <param name="Name">The name the player reads.</param>
/// <param name="Text">What it does, in a few words.</param>
/// <param name="Effect">What it does.</param>
/// <param name="Weight">A pilot is drawn with it in proportion to this.</param>
public sealed record Habit(string Id, string Name, string Text, HabitEffect Effect, int Weight = 1);

/// <summary>The habits pilots can have, as <c>habits.json</c> has them.</summary>
public sealed class HabitBook
{
    /// <summary>The <c>schemaVersion</c> <see cref="Parse" /> reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>A book of <paramref name="habits" />.</summary>
    public HabitBook(IReadOnlyList<Habit> habits) => Habits = habits;

    /// <summary>The habits, in file order.</summary>
    public IReadOnlyList<Habit> Habits { get; }

    /// <summary>The habit with id <paramref name="id" />, or null if there is none, as for a pilot whose habit content no longer has.</summary>
    public Habit? Find(string id) => Habits.FirstOrDefault(habit => habit.Id == id);

    /// <summary>Parses the habits; problems are returned with their lines, never thrown.</summary>
    public static (HabitBook? Habits, IReadOnlyList<string> Errors) Parse(string json) => ContentLines.Read<FileDto, HabitBook>(json, CurrentSchemaVersion, ToBook);

    private static HabitBook ToBook(FileDto file, ContentLines lines)
    {
        lines.Require(file.Habits is { Count: > 0 }, "habits", "needs at least one habit");
        var habits = new List<Habit>();
        foreach (var (entry, i) in (file.Habits ?? []).Select((entry, i) => (entry ?? new HabitDto(), i)))
        {
            var path = $"habits[{i}]";
            lines.Require(ContentId.IsValid(entry.Id ?? ""), $"{path}.id", $"is invalid: {ContentId.Rule}");
            lines.Require(habits.All(habit => habit.Id != entry.Id), $"{path}.id", $"'{entry.Id}' is used more than once");
            lines.Require(!string.IsNullOrWhiteSpace(entry.Name), $"{path}.name", "is missing");
            lines.Require(!string.IsNullOrWhiteSpace(entry.Text), $"{path}.text", "is missing");
            lines.Require(entry.Weight >= 1, $"{path}.weight", "must be at least 1");
            if (ToEffect(entry.Effect, $"{path}.effect", lines) is { } effect)
                habits.Add(new Habit(entry.Id ?? "", entry.Name ?? "", entry.Text ?? "", effect, entry.Weight));
        }

        return new HabitBook(habits);
    }

    private static HabitEffect? ToEffect(JObject? effect, string path, ContentLines lines)
    {
        var kind = effect?["kind"]?.ToString() ?? "";
        if (effect == null || !HabitEffect.Kinds.TryGetValue(kind, out var type))
        {
            lines.Report(path, $"has the unknown kind '{kind}'; expected one of {string.Join(", ", HabitEffect.Kinds.Keys)}");
            return null;
        }

        var fields = (JObject)effect.DeepClone();
        fields.Remove("kind");
        var missing = type.GetConstructors().Single().GetParameters()
            .Where(field => fields.GetValue(field.Name!, StringComparison.OrdinalIgnoreCase) is null or { Type: JTokenType.Null }).ToList();
        foreach (var field in missing)
            lines.Report(path, $"needs '{field.Name!.ToLowerInvariant()}'");
        if (missing.Count > 0)
            return null;
        if (lines.To(fields, type, path) is not HabitEffect read)
            return null;
        lines.Require(read.Problem == null, path, read.Problem ?? "");
        return read;
    }

    private sealed class FileDto : ContentDto
    {
        public List<HabitDto?>? Habits { get; set; }
    }

    private sealed class HabitDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Text { get; set; }
        public JObject? Effect { get; set; }
        public int Weight { get; set; } = 1;
    }
}
