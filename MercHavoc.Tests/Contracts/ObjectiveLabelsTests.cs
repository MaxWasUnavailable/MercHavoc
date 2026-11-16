using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ObjectiveLabelsTests
{
    private static readonly Dictionary<string, string> HudNames = new()
    {
        ["sam"] = "Destroy SAM",
        ["interceptor"] = "Destroy Target",
        ["warden"] = "Destroy Target",
        ["jammer1"] = "Destroy Target",
        ["jammer2"] = "Destroy Target"
    };

    private static string? HudName(string id) => HudNames.TryGetValue(id, out var name) ? name : null;

    [Test]
    public void AsOnTheHud_UsesTheHudNameElseTheContentLabel()
    {
        ContractObjective[] objectives = [new("sam", "SAM site", true), new("cargo", "Destroy Cargo", false)];

        ObjectiveLabels.AsOnTheHud(objectives, HudName).Select(o => o.Label).Should().Equal("Destroy SAM", "Destroy Cargo");
    }

    [Test]
    public void AsOnTheHud_KeepsTheContentLabelsThatTellApartObjectivesTheHudNamesAlike()
    {
        ContractObjective[] objectives =
            [new("interceptor", "Destroy Interceptor", true), new("warden", "Destroy Warden", true), new("sam", "Destroy SAM", false)];

        ObjectiveLabels.AsOnTheHud(objectives, HudName).Select(o => o.Label).Should().Equal("Destroy Interceptor", "Destroy Warden", "Destroy SAM");
    }

    [Test]
    public void AsOnTheHud_UsesTheHudNameForObjectivesTheContentLabelsAlike()
    {
        ContractObjective[] objectives = [new("jammer1", "Destroy Jammer", true), new("jammer2", "Destroy Jammer", true)];

        ObjectiveLabels.AsOnTheHud(objectives, HudName).Select(o => o.Label).Should().Equal("Destroy Target", "Destroy Target");
    }

    [Test]
    public void Numbered_NumbersTheLabelsThatRepeat()
    {
        ContractObjective[] objectives =
            [new("a", "Elimination", true), new("b", "Destroy SAM", true), new("c", "Elimination", false), new("d", "Elimination", false)];

        ObjectiveLabels.Numbered(objectives).Select(o => o.Label)
            .Should().Equal("Elimination 1", "Destroy SAM", "Elimination 2", "Elimination 3");
    }
}
