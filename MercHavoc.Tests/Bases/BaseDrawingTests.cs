using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Bases;

namespace MercHavoc.Tests.Bases;

public class BaseDrawingTests
{
    private static readonly string ContentFolder = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content");

    private static readonly BaseDrawing Drawing = new(512, 270, ["hull", "patches", "engineering", "artillery", "catapults"]);

    [Test]
    public void Pictures_ShowWhatIsFitted()
    {
        var outfitBase = new OutfitBase(BaseFixtures.Catalog);
        outfitBase.Fit("catapults", "three");

        Drawing.Pictures(outfitBase, _ => true).Should().Equal(
            new LayerPicture("hull", "hull", null),
            new LayerPicture("engineering", "engineering-one", null),
            new LayerPicture("artillery", "artillery-empty", null),
            new LayerPicture("catapults", "catapults-wide", null));
    }

    [Test]
    public void Pictures_ShowDamagedSections_AndThePatchesWhileThereAreAny()
    {
        Drawing.Pictures(new OutfitBase(BaseFixtures.Catalog, damaged: ["artillery", "catapults"]), _ => true).Select(layer => layer.Picture)
            .Should().Equal("hull", "patches", "engineering-one", "artillery-damaged", "catapults-damaged");
        Drawing.Pictures(new OutfitBase(BaseFixtures.Catalog, damaged: ["sensors"]), _ => true).Select(layer => layer.Layer)
            .Should().NotContain("patches", "the content has no sensors");
    }

    [TestCase("catapults-wide catapults-three catapults-empty", "catapults-wide", "catapults-damaged")]
    [TestCase("catapults-three catapults-empty", "catapults-three", "catapults-damaged")]
    [TestCase("catapults-empty", "catapults-empty", "catapults-damaged")]
    [TestCase("", null, "catapults-damaged")]
    public void Pictures_FallBackToTheEntrysThenToEmpty(string existing, string? shown, string missing)
    {
        var outfitBase = new OutfitBase(BaseFixtures.Catalog, damaged: ["catapults"]);
        outfitBase.Fit("catapults", "three");

        Drawing.Pictures(outfitBase, existing.Split(' ').Contains).Last()
            .Should().Be(new LayerPicture("catapults", shown, missing));
    }

    [Test]
    public void Pictures_OfAnEmptySectionAndThePatches_AreOptional()
    {
        Drawing.Pictures(new OutfitBase(BaseFixtures.Catalog, damaged: ["catapults"]), _ => false).Where(layer => layer.Missing == null).Select(layer => layer.Layer)
            .Should().Equal("patches", "artillery");
    }

    [TestCase(1180f, 690f, 1f, 2)]
    [TestCase(1180f, 690f, 4f / 3f, 3)]
    [TestCase(1180f, 690f, 2f, 4)]
    [TestCase(1640f, 690f, 4f / 3f, 3)]
    [TestCase(300f, 200f, 1f, 1)]
    public void PixelSize_IsTheLargestThatFits(float width, float height, float scale, int expected) =>
        Drawing.PixelSize(width, height, scale).Should().Be(expected);

    [Test]
    public void Compose_HidesWhatIsBehindAMaskAndCutsToTheRest()
    {
        var drawing = new BaseDrawing(4, 2, ["back", "middle", "front"]);
        var back = new LayerPixels([255, 0, 255, 255, 0, 0, 0, 0], [255, 255, 255, 255, 0, 0, 0, 0]);
        var middle = new LayerPixels([0, 0, 0, 255, 0, 0, 0, 0], [0, 0, 0, 255, 0, 0, 0, 0]);
        var front = new LayerPixels([0, 0, 0, 255, 0, 0, 0, 255], [0, 0, 255, 255, 0, 0, 255, 255]);

        var visible = drawing.Compose([back, middle, front]);

        visible[0].Should().BeEquivalentTo(new VisibleLayer(0, 0, 2, 1, [255, 0], [255, 255]));
        visible[1].Should().BeNull();
        visible[2].Should().BeEquivalentTo(new VisibleLayer(2, 0, 2, 2, [0, 255, 0, 255], [255, 255, 255, 255]));
    }

    [Test]
    public void ShippedDrawing_HasAPictureAndAMaskOfEveryEntry()
    {
        var file = BaseDrawingFile.Parse(File.ReadAllText(Path.Combine(ContentFolder, "base", "layers.json")));
        var catalog = BaseFile.Parse(File.ReadAllText(Path.Combine(ContentFolder, "base.json"))).Catalog!;

        file.Errors.Should().BeEmpty();
        foreach (var section in catalog.Sections)
        foreach (var entry in section.Entries)
        {
            OutfitBase whole = new(catalog), damaged = new(catalog, damaged: [section.Id]);
            whole.Fit(section.Id, entry.Id);
            file.Drawing!.Pictures(whole, Exists).Should().OnlyContain(layer => layer.Missing == null);
            file.Drawing.Pictures(damaged, Exists).Should().OnlyContain(layer => layer.Missing == null);
        }

        static bool Exists(string picture) =>
            File.Exists(Path.Combine(ContentFolder, "base", $"{picture}.png")) && File.Exists(Path.Combine(ContentFolder, "base", $"{picture}-mask.png"));
    }

    [TestCase("\"schemaVersion\": 1", "\"schemaVersion\": 2", "Unsupported layer file schemaVersion 2; expected 1")]
    [TestCase("\"width\": 512", "\"width\": 0", "width and height must be at least 1")]
    [TestCase("\"width\"", "\"widht\"", "Invalid layer file: Could not find member 'widht'")]
    [TestCase("\"hull\"", "\"../hull\"", "layer '../hull': the id must be lowercase")]
    [TestCase("\"hull\"", "\"hold\"", "layer 'hold' is listed twice")]
    [TestCase("\"hull\", \"hold\"", "", "there are no layers")]
    public void Parse_ReportsProblems(string from, string to, string error)
    {
        const string json = """{ "schemaVersion": 1, "width": 512, "height": 270, "layers": [ "hull", "hold" ] }""";

        var file = BaseDrawingFile.Parse(json.Replace(from, to));

        file.Drawing.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().StartWith(error);
    }
}
