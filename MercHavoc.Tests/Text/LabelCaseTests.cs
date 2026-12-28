using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Text;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Text;

public class LabelCaseTests
{
    // The content files' fields that hold labels.
    private static readonly HashSet<string> LabelFields = ["name", "label", "deliverLabel", "prompt", "map", "designation", "nickname"];

    [TestCase("recharge delay", "Recharge Delay")]
    [TestCase("Pair on the ice", "Pair on the Ice")]
    [TestCase("the last mile", "The Last Mile")]
    [TestCase("Bring all three out", "Bring All Three Out")]
    [TestCase("long-range radar", "Long-Range Radar")]
    [TestCase("Destroy the {chief}'s crew", "Destroy the {chief}'s Crew")]
    [TestCase("MG7", "MG7")]
    [TestCase("", "")]
    public void Of_CapitalisesEveryWordButTheSmallOnes(string text, string expected) => LabelCase.Of(text).Should().Be(expected);

    [TestCase("contracts")]
    [TestCase("factions")]
    [TestCase("item-variants")]
    [TestCase("pilots")]
    [TestCase("traits")]
    [TestCase("variants")]
    [TestCase("base.json")]
    [TestCase("keywords.json")]
    [TestCase("reputation.json")]
    [TestCase("scenarios.json")]
    [TestCase("settings.json")]
    [TestCase("twists.json")]
    [TestCase("world.json")]
    public void ShippedLabels_HaveTheirCapitals(string content)
    {
        var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", content);
        var files = Directory.Exists(path) ? Directory.GetFiles(path, "*.json") : [path];
        var labels = files.SelectMany(file => JObject.Parse(File.ReadAllText(file)).Descendants().OfType<JProperty>())
            .Where(field => LabelFields.Contains(field.Name) && field.Value.Type == JTokenType.String && !IsPoint(field))
            .Select(field => (string)field.Value!)
            .ToList();

        labels.Should().NotBeEmpty();
        labels.Where(label => label != LabelCase.Of(label)).Should().BeEmpty();
    }

    // The name of one of a contract's points, which only the content refers to.
    private static bool IsPoint(JProperty field) => field.Ancestors().OfType<JProperty>().FirstOrDefault()?.Name == "points";
}
