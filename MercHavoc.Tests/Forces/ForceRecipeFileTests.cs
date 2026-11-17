using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Tests.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Tests.Contracts;

namespace MercHavoc.Tests.Forces;

public class ForceRecipeFileTests
{
    [Test]
    public void Parse_ReadsBudgetBandsPatternsAndRecipes()
    {
        var file = ForceRecipeFixtures.Parse();

        file.Errors.Should().BeEmpty();
        var content = file.Content!;
        content.Budget.At(1).Should().Be(70);
        content.Budget.At(10).Should().Be(250);
        content.Band(4).Should().BeEquivalentTo(new { Max = 6, Ceiling = 3 });
        content.Pattern("patrol")!.Slots[2].Should().BeEquivalentTo(new SquadSlot(["scout", "swarm"], SlotTier.Drawn, true));
        content.Pattern("boss")!.Slots[0].Tier.Should().Be(new SlotTier(SlotTierKind.Exact, 4));
        var garrison = content.Recipe("garrison")!;
        garrison.Start[0].Should().BeEquivalentTo(new { Patterns = new[] { "patrol" }, Share = 0.6, Target = true, Order = ForceOrder.Defend });
        garrison.Reinforcements[0].Should().BeEquivalentTo(new
        {
            Spawn = new { Patterns = new[] { "heavy" }, Entry = ForceEntry.Pod, MinDifficulty = 4, Chance = 0.5, Target = false },
            Times = new IntRange(1, 1), Notice = "Heavy unit inbound."
        });
        content.Recipe("endless-waves")!.Reinforcements[0].Times.Should().BeNull();
        content.Recipe("duel")!.Start[0].SquadTag.Should().Be("duel-2");
    }

    [Test]
    public void Parse_ReportsBadPatternsAndRecipes()
    {
        var json = ForceRecipeFixtures.Json
            .Replace("{ \"max\": 10, \"ceiling\": 4", "{ \"max\": 9, \"ceiling\": 4")
            .Replace("\"role\": \"boss\"", "\"role\": \"captain\"")
            .Replace("[\"firebase\", \"patrol\"], \"share\": 0.4", "[\"firebase\", \"ambush\"], \"share\": 0.5")
            .Replace("\"objectiveCompleted\": \"required\"", "\"objectiveCompleted\": \"Obj_Radar\"")
            .Replace("{ \"squadTag\": \"duel-2\",", "{ \"squadTag\": \"duel-2\", \"pattern\": \"heavy\", \"at\": \"nearObjective:Obj_Radar\",");
        var contracts = ContractFixtures.Json.Replace("\"type\": \"strike\",", "\"type\": \"strike\", \"recipe\": \"siege\",");

        var file = ForceRecipeFixtures.Parse(json, contracts);

        file.Content.Should().BeNull();
        file.Errors.Should().HaveCount(9)
            .And.Contain(e => e.Contains("difficulty 10"))
            .And.Contain(e => e.Contains("'boss'") && e.Contains("captain"))
            .And.Contain(e => e.Contains("'garrison'") && e.Contains("'ambush'"))
            .And.Contain(e => e.Contains("'garrison'") && e.Contains("more than 1"))
            .And.Contain(e => e.Contains("'garrison'") && e.Contains("\"required\""))
            .And.Contain(e => e.Contains("'duel'") && e.Contains("squadTag"))
            .And.Contain(e => e.Contains("'duel'") && e.Contains("named objective"))
            .And.Contain(e => e.Contains("gateway-raid") && e.Contains("siege"))
            .And.Contain(e => e.Contains("town-sweep") && e.Contains("siege"));
    }

    [Test]
    public void Parse_LeavesTheColumnOrdersToHandWrittenForcesAndTakesAssault()
    {
        var convoy = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace("\"order\": \"hunt\" }", "\"order\": \"convoy\" }"));
        var assault = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace("\"order\": \"hunt\" }", "\"order\": \"assault\" }"));

        convoy.Errors.Should().ContainSingle().Which.Should().Contain("'duel'").And.Contain("convoy");
        assault.Errors.Should().BeEmpty();
        assault.Content!.Recipe("duel")!.Start[0].Order.Should().Be(ForceOrder.Assault);
    }

    [Test]
    public void ShippedFile_ParsesAgainstTheShippedContracts()
    {
        var file = ForceRecipeFixtures.Shipped(ContractFixtures.Shipped().Content!);

        file.Errors.Should().BeEmpty();
        file.Content!.Recipes.Select(r => r.Id).Should().Contain(["garrison", "waves", "endless-waves", "ambush"]);
        file.Content.Difficulty.Should().HaveCount(10);
        var generator = new ForceGenerator(file.Content);
        foreach (var faction in FactionFile.Parse(FactionFixtures.ShippedFiles()).Factions!.Where(f => f.Units.Count > 0))
        foreach (var recipe in new[] { "garrison", "waves" }.Select(file.Content.Recipe))
            Enumerable.Range(1, 10).Should().OnlyContain(d => generator.CanField(recipe!, faction, d), $"{faction.Id} fields {recipe!.Id}");
    }

    [Test]
    public void Parse_NeedsForcesOrARecipeForATypeWithoutADefaultRecipe()
    {
        var contracts = ContractFixtures.Json.Replace("\"map\": \"Small Town\", \"type\": \"strike\",", "\"map\": \"Small Town\", \"type\": \"convoy\",");

        var file = ForceRecipeFixtures.Parse(contracts: contracts);

        file.Errors.Should().ContainSingle().Which.Should().Contain("town-sweep").And.Contain("'convoy'");
        ForceRecipeFixtures.Parse(contracts: contracts.Replace("\"type\": \"convoy\",", "\"type\": \"convoy\", \"recipe\": \"none\",")).Errors.Should().BeEmpty();
    }
}
