using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class SectionMapFileTests
{
    private const string Badger = "badger-guid";

    private static string File(string sections) => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "chassis": [
            { "chassis": "{{Badger}}", "sections": [ {{sections}} ] }
          ]
        }
        """;

    private const string LeftArm = """{ "name": "arm-left", "root": "Torso/Arms/ArmMount_Left", "structure": 0.25, "armor": 0.2 }""";
    private const string RightArm = """{ "name": "arm-right", "root": "Torso/Arms/ArmMount_Right", "structure": 0.25, "armor": 0.2 }""";

    [Test]
    public void Parse_ReadsTheSectionsPerChassis()
    {
        var file = SectionMapFile.Parse(File($"{LeftArm}, {RightArm}"));

        file.Errors.Should().BeEmpty();
        file.Map.For(Badger).Should().Equal(
            new SectionDefinition("arm-left", "Torso/Arms/ArmMount_Left", 0.25, 0.2),
            new SectionDefinition("arm-right", "Torso/Arms/ArmMount_Right", 0.25, 0.2));
        file.Map.For("other").Should().BeNull();
    }

    [Test]
    public void Parse_LeavesOutAChassisWithInvalidSections()
    {
        var file = SectionMapFile.Parse(File($$"""{{LeftArm}}, { "name": "arm-left", "root": "", "structure": 0, "armor": 2 }"""));

        file.Map.For(Badger).Should().BeNull();
        file.Errors.Should().Contain(e => e.Contains("arm-left") && e.Contains("more than once"))
            .And.Contain(e => e.Contains("root"))
            .And.Contain(e => e.Contains("share"));
    }

    [Test]
    public void Parse_ReadsHullShareSections()
    {
        var file = SectionMapFile.Parse(File($$"""{{LeftArm}}, { "name": "turret", "root": "Torso/Turret", "structure": 0.3, "armor": 0.3, "hullShare": 0.4 }"""));

        file.Errors.Should().BeEmpty();
        file.Map.For(Badger).Should().Equal(
            new SectionDefinition("arm-left", "Torso/Arms/ArmMount_Left", 0.25, 0.2),
            new SectionDefinition("turret", "Torso/Turret", 0.3, 0.3, HullShare: 0.4));
    }

    [Test]
    public void Parse_LeavesOutAChassisWithInvalidHullShares()
    {
        SectionMapFile.Parse(File("""{ "name": "turret", "root": "Turret", "structure": 0.3, "armor": 0.3, "hullShare": 1.5 }""")).Errors
            .Should().ContainSingle(e => e.Contains("turret") && e.Contains("hull share"));
        SectionMapFile.Parse(File("""
            { "name": "turret", "root": "Turret", "structure": 0.3, "armor": 0.3, "hullShare": 0.6 },
            { "name": "cupola", "root": "Cupola", "structure": 0.1, "armor": 0.1, "hullShare": 0.5 }
            """)).Errors.Should().ContainSingle(e => e.Contains("hull shares") && e.Contains("at most 1"));
    }

    [Test]
    public void Parse_ReadsThePassThroughDefaultAndOverrides()
    {
        var file = SectionMapFile.Parse(File($$"""{{LeftArm}}, { "name": "arm-right", "root": "Torso/Arms/ArmMount_Right", "structure": 0.25, "armor": 0.2, "passThrough": 0.3 }""")
            .Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"passThrough\": 0.2,"));

        file.Errors.Should().BeEmpty();
        file.Map.PassThrough.Should().Be(0.2);
        file.Map.For(Badger)!.Select(s => s.PassThrough).Should().Equal(0.2, 0.3);
        SectionMapFile.Parse(File(LeftArm)).Map.For(Badger)!.Single().PassThrough.Should().Be(SectionDefinition.DefaultPassThrough);
        SectionMapFile.Parse(File("""{ "name": "arm-left", "root": "Arm", "structure": 0.2, "armor": 0.2, "passThrough": 0 }""")).Errors
            .Should().BeEmpty("a pass-through of 0 puts the whole hit on the section");
    }

    [Test]
    public void Parse_RejectsInvalidPassThroughs()
    {
        SectionMapFile.Parse(File(LeftArm).Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"passThrough\": 1,")).Errors
            .Should().ContainSingle(e => e.Contains("pass-through"));
        SectionMapFile.Parse(File("""{ "name": "arm-left", "root": "Arm", "structure": 0.2, "armor": 0.2, "passThrough": -0.1 }""")).Errors
            .Should().ContainSingle(e => e.Contains("arm-left") && e.Contains("pass-through"));
        SectionMapFile.Parse(File("""{ "name": "turret", "root": "Turret", "structure": 0.3, "armor": 0.3, "hullShare": 0.4, "passThrough": 0.2 }""")).Errors
            .Should().ContainSingle(e => e.Contains("turret") && e.Contains("pass-through"));
    }

    [Test]
    public void Parse_ReportsUnknownFieldsAndVersions()
    {
        SectionMapFile.Parse(File("""{ "name": "arm-left", "root": "Arm", "structure": 0.2, "armour": 0.2 }""")).Errors.Should().NotBeEmpty();
        SectionMapFile.Parse("""{ "schemaVersion": 2, "chassis": [] }""").Errors.Should().ContainSingle(e => e.Contains("schemaVersion"));
    }

    [Test]
    public void ShippedContentFile_Parses()
    {
        var file = SectionMapFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "sections.json")));

        file.Errors.Should().BeEmpty();
        file.Map.PassThrough.Should().Be(0.1, "a hit on an arm passes a tenth through to the hull");
        file.Map.For("e1eff2a9-093f-4713-b939-5b78e2527cb5").Should().NotBeNullOrEmpty("the starting scenario's Badger is mapped");
        file.Map.For("1d7fa90c-8c16-48f5-a1dc-03b65ea8be24").Should().Contain(s => s.SharesHullHits, "the Scout Car's turret shares hull hits");
    }
}
