using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Economy;

namespace MercHavoc.Core.Pilots;

/// <summary>How a level of gunnery shoots.</summary>
/// <param name="Wander">The degrees the aim is off by at most.</param>
/// <param name="Reaction">The seconds before the first shot at a new target.</param>
/// <param name="Lead">The share of the lead on a moving target taken with shots that fly, 0 to 1.</param>
public sealed record GunneryLevel(double Wander, double Reaction, double Lead);

/// <summary>Who flies a squadmate without a pilot.</summary>
/// <param name="Name">The name the player reads.</param>
/// <param name="Skills">The levels of the skills.</param>
public sealed record BaseCrew(string Name, PilotSkills Skills);

/// <summary>How candidates are drawn and what they ask.</summary>
/// <param name="Candidates">The candidates drawn per market restock.</param>
/// <param name="Fees">The fee in Scrip of a candidate with 1 point, 2 points and so on.</param>
/// <param name="PointWeights">The weight of each of these numbers of points, by contract ceiling.</param>
public sealed record HireRules(int Candidates, IReadOnlyList<int> Fees, IReadOnlyDictionary<int, IReadOnlyList<int>> PointWeights)
{
    /// <summary>The weights at the contract ceiling <paramref name="ceiling" />, or at the nearest ceiling with a row.</summary>
    public IReadOnlyList<int> PointWeightsAt(int ceiling) => StockRules.RowAt(PointWeights, ceiling);
}

/// <summary>The rules of pilots, as <c>pilots.json</c> has them.</summary>
/// <param name="Gunnery">The levels of gunnery, lowest first.</param>
/// <param name="LevelTexts">What the player reads of each level of a skill, lowest first.</param>
/// <param name="BaseCrew">Who flies a squadmate without a pilot.</param>
/// <param name="ContractsPerPoint">The completed contracts to the next skill point, per point the pilot has.</param>
/// <param name="KilledInCompleted">The chance that a pilot is killed when their unit is destroyed in a completed contract.</param>
/// <param name="KilledInFailed">The same in a contract that ended any other way.</param>
/// <param name="Hire">How candidates are drawn and what they ask.</param>
public sealed record PilotRules(
    IReadOnlyList<GunneryLevel> Gunnery,
    IReadOnlyDictionary<PilotSkill, IReadOnlyList<string>> LevelTexts,
    BaseCrew BaseCrew,
    double ContractsPerPoint,
    double KilledInCompleted,
    double KilledInFailed,
    HireRules Hire)
{
    /// <summary>The <c>schemaVersion</c> <see cref="Parse" /> reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>How the gunnery of <paramref name="skills" /> shoots.</summary>
    public GunneryLevel GunneryOf(PilotSkills skills) => Gunnery[skills.Gunnery - PilotSkills.MinLevel];

    /// <summary>What the player reads of <paramref name="level" /> of <paramref name="skill" />.</summary>
    public string TextOf(PilotSkill skill, int level) => LevelTexts[skill][level - PilotSkills.MinLevel];

    /// <summary>The completed contracts to the next skill point of a pilot with <paramref name="points" />; at least 1.</summary>
    public int ContractsFor(int points) => Math.Max(1, (int)Math.Ceiling(points * ContractsPerPoint));

    /// <summary>The fee in Scrip of a candidate with <paramref name="skills" />.</summary>
    public int FeeOf(PilotSkills skills) => Hire.Fees[Math.Min(skills.Points, Hire.Fees.Count) - 1];

    /// <summary>The chance that a pilot with <paramref name="habit" /> is killed when their unit is destroyed in a contract.</summary>
    public double KilledChance(bool completed, Habit? habit) => (completed ? KilledInCompleted : KilledInFailed) * ((habit?.Effect as BailOutEffect)?.Killed ?? 1);

    /// <summary>Parses the rules; problems are returned with their lines, never thrown.</summary>
    public static (PilotRules? Rules, IReadOnlyList<string> Errors) Parse(string json) => ContentLines.Read<FileDto, PilotRules>(json, CurrentSchemaVersion, ToRules);

    private static PilotRules ToRules(FileDto file, ContentLines lines)
    {
        var skills = file.Skills ?? new SkillsDto();
        var gunnery = Levels(skills.Gunnery, "skills.gunnery", lines);
        for (var i = 0; i < gunnery.Count; i++)
        {
            RequireRange(gunnery[i].Wander, 90, $"skills.gunnery[{i}].wander", lines);
            RequireRange(gunnery[i].Reaction, 10, $"skills.gunnery[{i}].reaction", lines);
            RequireRange(gunnery[i].Lead, 1, $"skills.gunnery[{i}].lead", lines);
        }

        var texts = new Dictionary<PilotSkill, IReadOnlyList<string>>
        {
            [PilotSkill.Gunnery] = Texts(gunnery),
            [PilotSkill.Piloting] = Texts(Levels(skills.Piloting, "skills.piloting", lines)),
            [PilotSkill.Tactics] = Texts(Levels(skills.Tactics, "skills.tactics", lines))
        };

        var killed = file.Killed ?? new KilledDto();
        RequireRange(killed.Completed, 1, "killed.completed", lines);
        RequireRange(killed.Failed, 1, "killed.failed", lines);
        lines.Require(file.ContractsPerPoint is > 0 and <= 100, "contractsPerPoint", "must be above 0 and at most 100");

        return new PilotRules(gunnery.Select(level => new GunneryLevel(level.Wander ?? 0, level.Reaction ?? 0, level.Lead ?? 0)).ToList(), texts,
            ToBaseCrew(file.BaseCrew ?? new BaseCrewDto(), lines), file.ContractsPerPoint, killed.Completed ?? 0, killed.Failed ?? 0,
            ToHire(file.Hire ?? new HireDto(), lines));
    }

    private static List<LevelDto> Levels(List<LevelDto?>? levels, string path, ContentLines lines)
    {
        const int count = PilotSkills.MaxLevel - PilotSkills.MinLevel + 1;
        lines.Require(levels?.Count == count, path, $"must have {count} levels");
        var read = (levels ?? []).Select(level => level ?? new LevelDto()).ToList();
        for (var i = 0; i < read.Count; i++)
        {
            lines.Require(!string.IsNullOrWhiteSpace(read[i].Text), $"{path}[{i}].text", "is missing");
            lines.Require(path == "skills.gunnery" || read[i] is { Wander: null, Reaction: null, Lead: null }, $"{path}[{i}]", "has fields of gunnery");
        }

        return read;
    }

    private static List<string> Texts(IEnumerable<LevelDto> levels) => levels.Select(level => level.Text ?? "").ToList();

    private static BaseCrew ToBaseCrew(BaseCrewDto crew, ContentLines lines)
    {
        lines.Require(!string.IsNullOrWhiteSpace(crew.Name), "baseCrew.name", "is missing");
        var levels = new[] { ("gunnery", crew.Gunnery), ("piloting", crew.Piloting), ("tactics", crew.Tactics) };
        foreach (var (name, level) in levels)
            lines.Require(PilotSkills.IsLevel(level), $"baseCrew.{name}", $"must be from {PilotSkills.MinLevel} to {PilotSkills.MaxLevel}");
        return new BaseCrew(crew.Name ?? "", levels.All(entry => PilotSkills.IsLevel(entry.Item2))
            ? new PilotSkills(crew.Gunnery, crew.Piloting, crew.Tactics)
            : PilotSkills.Lowest);
    }

    private static HireRules ToHire(HireDto hire, ContentLines lines)
    {
        var fees = hire.Fees ?? [];
        RequireRange(hire.Candidates, 10, "hire.candidates", lines);
        lines.Require(fees.Count is >= 1 and <= PilotSkills.MaxPoints, "hire.fees", $"must have 1 to {PilotSkills.MaxPoints} fees");
        for (var i = 0; i < fees.Count; i++)
            lines.Require(fees[i] >= 0, $"hire.fees[{i}]", "can't be negative");

        var weights = new Dictionary<int, IReadOnlyList<int>>();
        lines.Require(hire.PointWeights is { Count: > 0 }, "hire.pointWeights", "needs a row for at least one contract ceiling");
        foreach (var row in hire.PointWeights ?? [])
        {
            var path = $"hire.pointWeights{ContentLines.KeyPath(row.Key)}";
            var isCeiling = int.TryParse(row.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var ceiling);
            lines.Require(isCeiling, path, "isn't a contract ceiling");
            lines.Require(row.Value?.Count == fees.Count && row.Value.All(weight => weight >= 0) && row.Value.Any(weight => weight > 0), path,
                $"must have {fees.Count} weights of 0 or more, one per fee, not all 0");
            if (isCeiling)
                weights[ceiling] = row.Value ?? [];
        }

        return new HireRules(hire.Candidates ?? 0, fees, weights);
    }

    private static void RequireRange(double? value, int highest, string path, ContentLines lines)
    {
        lines.Require(value != null, path, "is missing");
        lines.Require(value is null || (value >= 0 && value <= highest), path, $"must be from 0 to {highest}");
    }

    private sealed class FileDto : ContentDto
    {
        public SkillsDto? Skills { get; set; }
        public BaseCrewDto? BaseCrew { get; set; }
        public double ContractsPerPoint { get; set; }
        public KilledDto? Killed { get; set; }
        public HireDto? Hire { get; set; }
    }

    private sealed class SkillsDto
    {
        public List<LevelDto?>? Gunnery { get; set; }
        public List<LevelDto?>? Piloting { get; set; }
        public List<LevelDto?>? Tactics { get; set; }
    }

    private sealed class LevelDto
    {
        public string? Text { get; set; }
        public double? Wander { get; set; }
        public double? Reaction { get; set; }
        public double? Lead { get; set; }
    }

    private sealed class BaseCrewDto
    {
        public string? Name { get; set; }
        public int Gunnery { get; set; } = PilotSkills.MinLevel;
        public int Piloting { get; set; } = PilotSkills.MinLevel;
        public int Tactics { get; set; } = PilotSkills.MinLevel;
    }

    private sealed class KilledDto
    {
        public double? Completed { get; set; }
        public double? Failed { get; set; }
    }

    private sealed class HireDto
    {
        public int? Candidates { get; set; }
        public List<int>? Fees { get; set; }
        public Dictionary<string, List<int>?>? PointWeights { get; set; }
    }
}
