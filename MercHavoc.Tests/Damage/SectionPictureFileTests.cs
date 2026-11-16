using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class SectionPictureFileTests
{
    private const string Badger = "badger-guid";

    private static string File(string pictures) => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "chassis": [
            { "chassis": "{{Badger}}", {{pictures}} }
          ]
        }
        """;

    private const string Tile = """
        "tile": { "size": [32, 32], "sections": { "arm-left": [[0, 0, 1, 0.4]], "arm-right": [[0, 0.6, 1, 1]] } }
        """;

    [Test]
    public void Parse_ReadsTheSectionAreasPerPicture()
    {
        var file = SectionPictureFile.Parse(File($$"""{{Tile}}, "drawing": { "size": [160, 96], "sections": {} }"""));

        file.Errors.Should().BeEmpty();
        var tile = file.Map.For(Badger, PictureKind.Tile)!;
        tile.Width.Should().Be(32);
        tile.Sections.Select(s => s.Section).Should().Equal("arm-left", "arm-right");
        tile.Sections[0].Areas.Should().Equal(new MaskRect(0, 0, 1, 0.4));
        file.Map.For(Badger, PictureKind.Drawing)!.Sections.Should().BeEmpty("a chassis without sections is all hull");
        file.Map.For("other", PictureKind.Tile).Should().BeNull();
    }

    [Test]
    public void Mask_FindsTheSectionUnderAPixelAndTheHullElsewhere()
    {
        var tile = SectionPictureFile.Parse(File(Tile)).Map.For(Badger, PictureKind.Tile)!;

        tile.SectionAt(5, 0).Should().Be("arm-left", "the top of a right-facing picture is its left side");
        tile.SectionAt(5, 16).Should().BeNull();
        tile.SectionAt(5, 31).Should().Be("arm-right");
    }

    [Test]
    public void Mask_FitsOnlyAPictureOfItsSize()
    {
        var tile = SectionPictureFile.Parse(File(Tile)).Map.For(Badger, PictureKind.Tile)!;

        tile.Fits(32, 32).Should().BeTrue();
        tile.Fits(64, 64).Should().BeFalse();
        tile.Fits(32, 48).Should().BeFalse("a picture of the same width but another height shows other art");
    }

    [Test]
    public void Parse_LeavesOutAChassisWithInvalidAreas()
    {
        var file = SectionPictureFile.Parse(File("""
            "tile": { "size": [0, 32], "sections": { "arm-left": [[0, 0, 1, 0.6]], "arm-right": [[0, 0.5, 1, 1.2]], "turret": [] } }
            """));

        file.Map.For(Badger, PictureKind.Tile).Should().BeNull();
        file.Errors.Should().Contain(e => e.Contains("size"))
            .And.Contain(e => e.Contains("arm-right") && e.Contains("between 0 and 1"))
            .And.Contain(e => e.Contains("turret") && e.Contains("no areas"))
            .And.Contain(e => e.Contains("arm-left") && e.Contains("overlap"));
    }

    [Test]
    public void Parse_LeavesOutAChassisWithMissingParts()
    {
        SectionPictureFile.Parse("""{ "schemaVersion": 1, "chassis": [ { "chassis": "x" } ] }""").Errors
            .Should().ContainSingle(e => e.Contains("no pictures"));
        SectionPictureFile.Parse(File("""
            "tile": { "size": [32, 32] }
            """)).Errors.Should().ContainSingle(e => e.Contains("sections are missing"));
        SectionPictureFile.Parse(File("""
            "tile": { "size": [32, 32], "sections": { " ": [[0, 0, 1, 1]] } }
            """)).Errors.Should().ContainSingle(e => e.Contains("name is missing"));
    }

    [Test]
    public void Parse_KeepsTheFirstOfADuplicateChassis()
    {
        var file = SectionPictureFile.Parse($$"""
            { "schemaVersion": 1, "chassis": [
              { "chassis": "{{Badger}}", {{Tile}} },
              { "chassis": "{{Badger}}", "tile": { "size": [16, 16], "sections": {} } }
            ] }
            """);

        file.Errors.Should().ContainSingle(e => e.Contains("more than once"));
        file.Map.For(Badger, PictureKind.Tile)!.Width.Should().Be(32);
    }

    [Test]
    public void Parse_ReportsUnknownFieldsAndVersions()
    {
        SectionPictureFile.Parse(File("""
            "tile": { "sizes": [32, 32], "sections": {} }
            """)).Errors.Should().ContainSingle(e => e.Contains("sizes"));
        SectionPictureFile.Parse("""{ "schemaVersion": 2, "chassis": [] }""").Errors.Should().ContainSingle(e => e.Contains("schemaVersion"));
    }

    [Test]
    public void ShippedContentFile_ParsesAndNamesOnlyMappedSections()
    {
        var content = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content");
        var pictures = SectionPictureFile.Parse(System.IO.File.ReadAllText(Path.Combine(content, "section-pictures.json")));
        var sections = SectionMapFile.Parse(System.IO.File.ReadAllText(Path.Combine(content, "sections.json"))).Map;

        pictures.Errors.Should().BeEmpty();
        pictures.Map.Chassis.Should().HaveCount(33, "every chassis the game ships has masks");
        foreach (var chassis in sections.Chassis)
        foreach (var kind in new[] { PictureKind.Tile, PictureKind.Drawing })
            pictures.Map.For(chassis, kind)!.Sections.Select(s => s.Section)
                .Should().BeSubsetOf(sections.For(chassis)!.Select(s => s.Name), $"chassis {chassis} names only its mapped sections");
    }
}
