using System;
using FluentAssertions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Saves;

public class SlotTests
{
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 7000, [], []);

    [Test]
    public void ToContinue_IsTheMostRecentlyPlayedOutfitThatCanBeContinued()
    {
        var retired = Founded();
        retired.Retire();
        var slots = new[]
        {
            Listed("old", 1, CompanyOf(Founded())),
            Listed("retired", 3, CompanyOf(retired)),
            Listed("damaged", 4, new CompanyRead(null, CompanyReadFailure.Malformed, "broken")),
            Listed("recent", 2, CompanyOf(Founded()))
        };

        Slot.ToContinue(slots)!.Id.Value.Should().Be("recent");
    }

    [Test]
    public void ToContinue_WithoutAnOutfitThatCanBeContinued_IsNull()
    {
        var missing = new CompanyRead(null, CompanyReadFailure.Missing, "");

        Slot.ToContinue([Listed("missing", 1, missing)]).Should().BeNull();
        Slot.ToContinue([]).Should().BeNull();
    }

    [Test]
    public void Status_OfAnOutfitSavedByAnotherVersion_SaysSo()
    {
        var company = new CompanyRead(null, CompanyReadFailure.UnsupportedVersion, "schema version 3");

        Listed("old", 1, company).Status.Should().Be("Saved by another version of MercHavoc");
    }

    [Test]
    public void SlotMetadata_RoundTripsAndRefusesAnotherSchemaVersion()
    {
        var metadata = new SlotMetadata { Name = "Test", ScenarioId = "broke", CreatedUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        var json = JsonConvert.SerializeObject(metadata);

        SlotMetadata.Read(json).Should().BeEquivalentTo(metadata);
        SlotMetadata.Read(json.Replace($"\"SchemaVersion\":{SlotMetadata.CurrentSchemaVersion}", "\"SchemaVersion\":99")).Should().BeNull();
        SlotMetadata.Read("{}").Should().BeNull();
        new Action(() => SlotMetadata.Read("[]")).Should().Throw<JsonException>();
    }

    private static Company Founded() => Company.Found(Scenario, BaseFixtures.Catalog);

    private static CompanyRead CompanyOf(Company company) => new(company, CompanyReadFailure.None, "");

    private static Slot Listed(string id, int day, CompanyRead company)
    {
        SlotId.TryParse(id, out var slotId).Should().BeTrue();
        return new Slot(slotId!, new SlotMetadata { Name = id, LastPlayedUtc = new DateTime(2026, 1, day, 0, 0, 0, DateTimeKind.Utc) }, company);
    }
}
