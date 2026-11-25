using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Factions;
using MercHavoc.Tests.Variants;

namespace MercHavoc.Tests.Factions;

public class UnitImportFileTests
{
    private const string Scavenger = """{ "id": "scavenger-2arms", "scene": "M_ColdCircle", "unit": "Unit_Scavenger" }""";

    [Test]
    public void Parse_ReadsTheImports()
    {
        var file = UnitImportFile.Parse($$"""{ "schemaVersion": 1, "imports": [ {{Scavenger}} ] }""");

        file.Errors.Should().BeEmpty();
        file.Imports.Should().Equal(new UnitImport("scavenger-2arms", "M_ColdCircle", "Unit_Scavenger"));
    }

    [TestCase("""{ "id": "Bad Id", "scene": "M_Mill", "unit": "Unit" }""", "'Bad Id'")]
    [TestCase("""{ "id": "no-scene", "unit": "Unit" }""", "'no-scene': the scene is missing")]
    [TestCase("""{ "id": "no-unit", "scene": "M_Mill", "unit": " " }""", "'no-unit': the unit is missing")]
    [TestCase("""{ "id": "scavenger-2arms", "scene": "M_Mill", "unit": "Unit" }""", "'scavenger-2arms' is used twice")]
    [TestCase("null", "empty")]
    public void Parse_LeavesABadEntryOut(string entry, string problem)
    {
        var file = UnitImportFile.Parse($$"""{ "schemaVersion": 1, "imports": [ {{Scavenger}}, {{entry}} ] }""");

        file.Errors.Should().ContainSingle().Which.Should().Contain(problem);
        file.Imports.Select(i => i.Id).Should().Equal("scavenger-2arms");
    }

    [TestCase("{ nope", "Invalid")]
    [TestCase("", "empty")]
    [TestCase("""{ "schemaVersion": 2, "imports": [] }""", "schemaVersion")]
    [TestCase("""{ "schemaVersion": 1, "units": [] }""", "units")]
    public void Parse_ReportsAFileItCantRead(string json, string problem)
    {
        var file = UnitImportFile.Parse(json);

        file.Imports.Should().BeEmpty();
        file.Errors.Should().ContainSingle().Which.Should().Contain(problem);
    }

    [Test]
    public void ShippedFile_HoldsEveryImportTheCataloguesName()
    {
        var file = UnitImportFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "unit-imports.json")));
        var factions = FactionFile.Parse(FactionFixtures.ShippedFiles(), VariantFixtures.ShippedBook().All.Select(v => v.Id).ToList()).Factions!;

        file.Errors.Should().BeEmpty();
        factions.SelectMany(f => f.Units).Select(u => u.Import).Where(i => i != null).Should().BeEquivalentTo(file.Imports.Select(i => i.Id));
    }
}
