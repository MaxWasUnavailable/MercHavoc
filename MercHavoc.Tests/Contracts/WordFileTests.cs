using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class WordFileTests
{
    [Test]
    public void Parse_ReadsTheLists()
    {
        var file = WordFile.Parse("""{ "schemaVersion": 1, "lists": { "clerks": ["Ruis", "Old Temme"], "goods": ["fuel drums"] } }""");

        file.Errors.Should().BeEmpty();
        file.Lists.Keys.Should().BeEquivalentTo("clerks", "goods");
        file.Lists["clerks"].Should().Equal("Ruis", "Old Temme");
    }

    [TestCase("""{ "schemaVersion": 1, "lists": { "clerks": [] } }""", "'clerks'")]
    [TestCase("""{ "schemaVersion": 1, "lists": { "clerks": null } }""", "'clerks'")]
    [TestCase("""{ "schemaVersion": 1, "lists": { "clerks": ["Ruis", "{map}"] } }""", "'clerks'")]
    [TestCase("""{ "schemaVersion": 1, "lists": { "clerks": ["@goods"] } }""", "'clerks'")]
    [TestCase("""{ "schemaVersion": 1, "clerks": ["Ruis"] }""", "clerks")]
    [TestCase("""{ "schemaVersion": 2, "lists": {} }""", "schemaVersion")]
    [TestCase("{ nope", "Invalid")]
    public void Parse_ReportsProblemsAndReadsNoLists(string json, string problem)
    {
        var file = WordFile.Parse(json);

        file.Lists.Should().BeEmpty();
        file.Errors.Should().ContainSingle().Which.Should().Contain(problem);
    }
}
