using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Outfits;

public class OutfitSettingsTests
{
    private const string File = """
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "settings": [
            { "id": "market.restockDays", "label": "Market restock", "kind": "number", "min": 1, "max": 30, "unit": "days", "default": 7 },
            { "id": "test.toggle", "label": "Toggle", "kind": "toggle", "default": false },
            { "id": "test.choice", "label": "Choice", "kind": "choice", "default": "normal",
              "choices": [ { "id": "normal", "label": "Normal" }, { "id": "hard", "label": "Hard" } ] }
          ]
        }
        """;

    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 5000, [], []);

    [Test]
    public void Parse_ReadsTheSettings_AndTheShippedFileHasTheRestockInterval()
    {
        var file = SettingsFile.Parse(File);
        var shipped = SettingsFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "settings.json")));

        file.Errors.Should().BeEmpty();
        file.Catalog!.Definitions.Should().BeEquivalentTo(SettingFixtures.Catalog.Definitions, options => options.WithStrictOrdering());
        shipped.Errors.Should().BeEmpty();
        shipped.Catalog!.Find(Market.RestockDaysSetting).Should().BeEquivalentTo(SettingFixtures.RestockDays);
    }

    [TestCase("\"default\": 7", "\"default\": 31", "default")]
    [TestCase("\"kind\": \"toggle\"", "\"kind\": \"slider\"", "kind")]
    [TestCase("\"id\": \"test.toggle\"", "\"id\": \"market.restockDays\"", "more than once")]
    [TestCase("\"default\": \"normal\"", "\"default\": \"easy\"", "default")]
    public void Parse_RejectsBadSettings(string from, string to, string error)
    {
        var file = SettingsFile.Parse(File.Replace(from, to));

        file.Catalog.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [TestCase(Market.RestockDaysSetting, " 14 ", "14")]
    [TestCase(SettingFixtures.Toggle, "true", "on")]
    [TestCase(SettingFixtures.Choice, "HARD", "hard")]
    public void Set_StoresAValueOfTheSetting(string id, string text, string stored)
    {
        var settings = SettingFixtures.Catalog.Defaults();

        SettingFixtures.Catalog.Set(settings, id, text).Should().BeNull();

        settings.Text(id).Should().Be(stored);
    }

    [TestCase(Market.RestockDaysSetting, "0", "1 to 30")]
    [TestCase(Market.RestockDaysSetting, "2.5", "1 to 30")]
    [TestCase(Market.RestockDaysSetting, "soon", "Not a number")]
    [TestCase(SettingFixtures.Choice, "easy", "normal, hard")]
    [TestCase("market.unknown", "1", "No setting")]
    public void Set_RefusesAValueTheSettingDoesntTake_AndKeepsTheValue(string id, string text, string problem)
    {
        var settings = SettingFixtures.Catalog.Defaults();

        SettingFixtures.Catalog.Set(settings, id, text).Should().Contain(problem);

        settings.Values.Should().BeEquivalentTo(SettingFixtures.Catalog.Defaults().Values);
    }

    [Test]
    public void TheRulesRead_TheOutfitsValues()
    {
        var settings = SettingFixtures.Catalog.Defaults();
        SettingFixtures.Catalog.Set(settings, SettingFixtures.Toggle, "on");

        settings.Whole(Market.RestockDaysSetting).Should().Be(7);
        settings.IsOn(SettingFixtures.Toggle).Should().BeTrue();
        settings.Choice(SettingFixtures.Choice).Should().Be("normal");
        settings.Invoking(s => s.Number("market.unknown")).Should().Throw<System.InvalidOperationException>();
    }

    [Test]
    public void ACompany_KeepsTheSettingsItWasFoundedWith_AndReadingCompletesThem()
    {
        var settings = SettingFixtures.Catalog.Defaults();
        SettingFixtures.Catalog.Set(settings, Market.RestockDaysSetting, "3");
        var json = JsonConvert.SerializeObject(CompanyDocument.From(Company.Found(Scenario, BaseFixtures.Catalog, 1, settings)))
            .Replace("\"test.toggle\":\"off\"", "\"test.toggle\":\"maybe\"")
            .Replace(",\"test.choice\":\"normal\"", "");

        var read = CompanyDocument.Read(json, BaseFixtures.Catalog, SettingFixtures.Catalog).Company!;

        read.Settings.Values.Should().Equal(new Dictionary<string, string>
        {
            [Market.RestockDaysSetting] = "3", [SettingFixtures.Choice] = "normal", [SettingFixtures.Toggle] = "off"
        });
    }

    [Test]
    public void Describe_AndNext_ShowAndStepAValue()
    {
        SettingFixtures.RestockDays.Describe("7").Should().Be("7 days");
        SettingFixtures.RestockDays.Next("30").Should().Be("30");
        SettingFixtures.RestockDays.Next("7", -1).Should().Be("6");
        SettingFixtures.Catalog.Find(SettingFixtures.Choice)!.Next("hard").Should().Be("normal");
    }
}
