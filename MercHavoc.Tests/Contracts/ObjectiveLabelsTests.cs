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
        ContractObjective[] objectives = [new("sam", "SAM site", true, null), new("cargo", "Destroy Cargo", false, null)];

        ObjectiveLabels.AsOnTheHud(objectives, HudName).Select(o => o.Label).Should().Equal("Destroy SAM", "Destroy Cargo");
    }

    [Test]
    public void AsOnTheHud_KeepsTheContentLabelsThatTellApartObjectivesTheHudNamesAlike()
    {
        ContractObjective[] objectives =
            [new("interceptor", "Destroy Interceptor", true, null), new("warden", "Destroy Warden", true, null), new("sam", "Destroy SAM", false, null)];

        ObjectiveLabels.AsOnTheHud(objectives, HudName).Select(o => o.Label).Should().Equal("Destroy Interceptor", "Destroy Warden", "Destroy SAM");
    }

    [Test]
    public void AsOnTheHud_UsesTheHudNameForObjectivesTheContentLabelsAlike()
    {
        ContractObjective[] objectives = [new("jammer1", "Destroy Jammer", true, null), new("jammer2", "Destroy Jammer", true, null)];

        ObjectiveLabels.AsOnTheHud(objectives, HudName).Select(o => o.Label).Should().Equal("Destroy Target", "Destroy Target");
    }

    [Test]
    public void Numbered_NumbersTheLabelsThatRepeat()
    {
        ContractObjective[] objectives =
            [new("a", "Elimination", true, null), new("b", "Destroy SAM", true, null), new("c", "Elimination", false, null), new("d", "Elimination", false, null)];

        ObjectiveLabels.Numbered(objectives).Select(o => o.Label)
            .Should().Equal("Elimination 1", "Destroy SAM", "Elimination 2", "Elimination 3");
    }
}
