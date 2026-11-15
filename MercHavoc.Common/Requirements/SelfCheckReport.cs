using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MercHavoc.Common.Requirements;

/// <summary>Outcome of the startup self-check for one plugin.</summary>
public sealed class SelfCheckReport
{
    private readonly Dictionary<string, FeatureCheck> _featuresByName;

    internal SelfCheckReport(IReadOnlyList<FeatureCheck> features)
    {
        Features = features;
        _featuresByName = features.ToDictionary(f => f.Name);
    }

    /// <summary>Checked features, ordered by name.</summary>
    public IReadOnlyList<FeatureCheck> Features { get; }

    /// <summary>True if every requirement of every feature is present.</summary>
    public bool AllPresent => Features.All(f => f.IsEnabled);

    /// <summary>False if the feature <paramref name="type" /> belongs to has a missing requirement.</summary>
    public bool IsEnabled(Type type) =>
        !_featuresByName.TryGetValue(SelfCheck.FeatureOf(type), out var feature) || feature.IsEnabled;

    /// <summary>A readable multi-line report: one summary line, then one line per feature.</summary>
    public string Format(string gameBuild)
    {
        var requirements = Features.Sum(f => f.Requirements.Count);
        var missing = Features.Sum(f => f.Requirements.Count(r => !r.IsMet));
        var report = new StringBuilder(
            $"Self-check on game build {gameBuild}: {requirements} requirement(s) in {Features.Count} feature(s), {missing} missing");

        foreach (var feature in Features)
            report.AppendLine().Append("  ").Append(Describe(feature));

        return report.ToString();
    }

    private static string Describe(FeatureCheck feature)
    {
        var present = string.Join(", ", feature.Requirements.Where(r => r.IsMet).Select(r => r.Member));
        if (feature.IsEnabled)
            return $"{feature.Name}: ok ({(present == "" ? "no requirements" : present)})";

        var missing = string.Join(", ", feature.Requirements.Where(r => !r.IsMet).Select(r => $"{r.Member} ({r.Problem})"));
        return $"{feature.Name}: DISABLED, missing {missing}" + (present == "" ? "" : $"; present: {present}");
    }
}

/// <summary>The requirements of one feature; the feature is enabled only if all are present.</summary>
public sealed class FeatureCheck
{
    private readonly List<RequirementCheck> _requirements = [];

    internal FeatureCheck(string name) => Name = name;

    public string Name { get; }

    public IReadOnlyList<RequirementCheck> Requirements => _requirements;

    public bool IsEnabled => _requirements.All(r => r.IsMet);

    internal void Add(RequirementCheck requirement)
    {
        if (_requirements.All(r => r.Member != requirement.Member))
            _requirements.Add(requirement);
    }
}

/// <summary>One required game member and, if it is missing, why.</summary>
public sealed class RequirementCheck
{
    internal RequirementCheck(string member, string? problem)
    {
        Member = member;
        Problem = problem;
    }

    /// <summary>The member as <c>Type.Member</c>.</summary>
    public string Member { get; }

    /// <summary>Why the member is unusable, or null if it is present.</summary>
    public string? Problem { get; }

    public bool IsMet => Problem == null;
}
