using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Variants;

public class VariantFileTests
{
    private static string File(string variants = "") => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "chassis": "{{Mech}}",
          "variants": [
            {
              "id": "mech-g2",
              "designation": "Mech G-2",
              "nickname": "Rattler",
              "availability": [ "market", "Scenarios" ],
              "price": 30000,
              "weapons": [ { "mount": 0, "item": "{{Rocket}}" }, { "mount": 1, "item": "{{Cannon}}" } ],
              "modules": [ { "mount": 0, "slot": 0, "item": "{{Plate}}" } ]
            },
            { "id": "mech-bare", "designation": "Mech B-0", "availability": [ "scenarios" ] }{{variants}}
          ]
        }
        """;

    private static VariantBook Book(params string[] files) => VariantBook.Parse(files.Select((json, i) => ($"file{i + 1}.json", json)));

    [Test]
    public void Parse_ReadsAValidFile()
    {
        var file = VariantFile.Parse(File(), "mech.json");

        file.Errors.Should().BeEmpty();
        file.Variants.Should().HaveCount(2);
        file.Variants[0].Should().BeEquivalentTo(new Variant("mech-g2", "Mech G-2", "Rattler", Mech,
            new UnitLoadout([new WeaponFit(0, Rocket), new WeaponFit(1, Cannon)], [new ModuleFit(0, 0, Plate)], []),
            [VariantAvailability.Market, VariantAvailability.Scenarios], 30000));
        file.Variants[0].Name.Should().Be("Mech G-2 \"Rattler\"");
        file.Variants[1].Should().BeEquivalentTo(new { Name = "Mech B-0", Chassis = Mech, Loadout = UnitLoadout.Empty, Availability = new[] { VariantAvailability.Scenarios }, Price = (int?)null });
    }

    [Test]
    public void Parse_LeavesOutMalformedVariants()
    {
        var file = VariantFile.Parse(File("""
            ,
            { "id": "Bad Id", "designation": "Mech X", "availability": [ "market" ] },
            { "id": "mech-x", "availability": [ "everywhere" ], "weapons": [ { "mount": 0, "item": "a" }, { "mount": 0, "item": "b" } ] },
            { "id": "mech-hidden", "designation": "Mech H-1", "availability": [] },
            { "id": "mech-g2", "designation": "Mech G-2 again", "availability": [ "market" ] }
            """), "mech.json");

        file.Variants.Select(v => v.Id).Should().Equal("mech-g2", "mech-bare");
        file.Errors.Should().BeEquivalentTo(
            "mech.json, variant 'Bad Id': the id must be lowercase letters and digits separated by single '-'",
            "mech.json, variant 'mech-x': the designation is missing",
            "mech.json, variant 'mech-x': availability 'everywhere' isn't a place; expected market or scenarios",
            "mech.json, variant 'mech-x': weapon mount 0 is used more than once",
            "mech.json, variant 'mech-hidden': the availability is missing; list market, scenarios or both",
            "mech.json, variant 'mech-g2': the id is used more than once");
    }

    [Test]
    public void Parse_ReportsAMalformedFileInsteadOfThrowing()
    {
        VariantFile.Parse("""{ "schemaVersion": 1, "chassis": """, "mech.json").Errors.Should().ContainSingle()
            .Which.Should().StartWith("mech.json: invalid variant file:");
        VariantFile.Parse("""{ "schemaVersion": 1, "variants": [] }""", "mech.json").Errors.Should().Equal("mech.json: the chassis is missing");
    }

    [Test]
    public void Book_KeepsTheFirstOfTwoVariantsWithOneIdAcrossFiles()
    {
        var book = Book(File(), $$"""{ "schemaVersion": 1, "chassis": "{{Scout}}", "variants": [ { "id": "mech-g2", "designation": "Scout G-2", "availability": [ "market" ] } ] }""");

        book.All.Select(v => v.Id).Should().Equal("mech-g2", "mech-bare");
        book.Find("mech-g2")!.Chassis.Should().Be(Mech);
        book.Errors.Should().Equal("Variant 'mech-g2': the id is used by another variant");
    }

    [Test]
    public void WithoutVariants_ListsTheChassisNoVariantIsBuiltOn()
    {
        var book = Book(File());

        book.WithoutVariants([Scout, Mech.ToUpperInvariant(), "other-chassis"]).Should().Equal(Scout, "other-chassis");
    }

    [Test]
    public void Stock_IsTheChassissFirstVariantWithoutTraitsLocksOrMountChanges()
    {
        var book = Book(File(), $$"""
            { "schemaVersion": 1, "chassis": "{{Scout}}", "variants": [
              { "id": "scout-t1", "designation": "Scout T-1", "availability": [ "market" ], "traits": [ "tuned" ] },
              { "id": "scout-s1", "designation": "Scout S-1", "availability": [ "market" ] }
            ] }
            """);

        book.Stock(Mech.ToUpperInvariant())!.Id.Should().Be("mech-g2");
        book.Stock(Scout)!.Id.Should().Be("scout-s1");
        book.Stock("other-chassis").Should().BeNull();
    }

    [Test]
    public void SameAsStock_ListsTheVariantsWithTheStockItemTypesAndNoTraitsLocksOrMountChanges()
    {
        var items = $$"""
            "weapons": [ { "mount": 0, "item": "{{Cannon}}" }, { "mount": 1, "item": "{{Rocket}}" } ], "modules": [ { "mount": 0, "slot": 0, "item": "{{Plate}}" } ]
            """;
        var book = Book(File($$"""
            ,
            { "id": "mech-g3", "designation": "Mech G-3", "availability": [ "market" ], {{items}} },
            { "id": "mech-t3", "designation": "Mech T-3", "availability": [ "market" ], "traits": [ "tuned" ], {{items}} },
            { "id": "mech-l3", "designation": "Mech L-3", "availability": [ "market" ],
              "weapons": [ { "mount": 0, "item": "{{Cannon}}", "locked": true }, { "mount": 1, "item": "{{Rocket}}" } ], "modules": [ { "mount": 0, "slot": 0, "item": "{{Plate}}" } ] },
            { "id": "mech-m3", "designation": "Mech M-3", "availability": [ "market" ], {{items}}, "mounts": { "modules": [ { "mount": 0, "slots": 2 } ] } },
            { "id": "mech-w3", "designation": "Mech W-3", "availability": [ "market" ], {{items}}, "mounts": { "weapons": [ { "mount": 2, "removed": true } ] } },
            { "id": "mech-r3", "designation": "Mech R-3", "availability": [ "market" ], "weapons": [ { "mount": 0, "item": "{{Rocket}}" } ] }
            """));

        book.SameAsStock().Select(v => v.Id).Should().Equal("mech-g3");
    }

    [Test]
    public void Checked_LeavesOutVariantsWhoseLoadoutDoesntFitTheChassis()
    {
        var book = Book(File($$"""
            ,
            { "id": "mech-misfit", "designation": "Mech M-1", "availability": [ "market" ], "weapons": [ { "mount": 1, "item": "{{Rocket}}" } ] },
            { "id": "ghost", "designation": "Ghost", "availability": [ "market" ] }
            """), """{ "schemaVersion": 1, "chassis": "no-such-chassis", "variants": [ { "id": "ghost-1", "designation": "Ghost", "availability": [ "market" ] } ] }""");

        var checkedBook = book.Checked(Catalog);

        checkedBook.All.Select(v => v.Id).Should().Equal("mech-g2", "mech-bare", "ghost");
        checkedBook.Errors.Should().BeEquivalentTo(
            "Variant 'mech-misfit': weapon mount 1 takes Ballistic items, not 'rocket-guid' (Rocket)",
            "Variant 'ghost-1': unknown chassis 'no-such-chassis'");
    }

    [Test]
    public void ShippedVariants_Parse()
    {
        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "variants");
        var files = Directory.GetFiles(folder, "*.json").OrderBy(path => path).Select(path => (Path.GetFileName(path), System.IO.File.ReadAllText(path))).ToList();

        var book = VariantBook.Parse(files);

        files.Should().NotBeEmpty();
        book.Errors.Should().BeEmpty();
        files.Should().OnlyContain(file => VariantFile.Parse(file.Item2, file.Item1).Variants.Count > 0, "every file holds at least one variant");
        book.In(VariantAvailability.Market).Should().NotBeEmpty();
    }

    [Test]
    public void ShippedVariants_DifferFromTheirChassissStockBuild()
    {
        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "variants");
        var book = VariantBook.Parse(Directory.GetFiles(folder, "*.json").OrderBy(path => path).Select(path => (Path.GetFileName(path), System.IO.File.ReadAllText(path))));

        foreach (var chassis in book.All.GroupBy(variant => variant.Chassis))
        {
            book.Stock(chassis.Key).Should().NotBeNull($"chassis {chassis.Key} has a stock variant");
            chassis.Count().Should().BeInRange(3, 5, $"chassis {chassis.Key} has two to four variants besides its stock build");
        }

        book.SameAsStock().Select(variant => variant.Id).Should().BeEmpty("every other variant differs from its chassis's stock build");
    }

    [Test]
    public void ShippedVariants_HaveUniqueNicknames()
    {
        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "variants");
        var book = VariantBook.Parse(Directory.GetFiles(folder, "*.json").OrderBy(path => path).Select(path => (Path.GetFileName(path), System.IO.File.ReadAllText(path))));

        var duplicates = book.All.Where(variant => variant.Nickname != null)
            .GroupBy(variant => variant.Nickname!, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key}: {string.Join(", ", group.Select(variant => variant.Id))}");

        duplicates.Should().BeEmpty("a nickname names one variant");
    }
}
