using System.IO;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Forces;
using MercHavoc.Tests.Forces;

namespace MercHavoc.Tests.Contracts;

/// <summary>Shared twists, one of each change, for <see cref="ContractFixtures" /> and <see cref="ForceRecipeFixtures" />.</summary>
internal static class TwistFixtures
{
    public const string Json = """
        {
          "schemaVersion": 1,
          "chance": 1,
          "twists": [
            { "id": "clock", "label": "Short clock", "weight": 2, "pay": 1.25, "timeLimitMinutes": { "min": 6, "max": 8 }, "when": { "type": "strike", "difficulty": { "min": 2 } } },
            { "id": "solo", "label": "No squad", "pay": 1.5, "maxSquadmates": 0 },
            { "id": "errand", "label": "Side job", "objective": { "id": "errand", "kind": "work", "label": "Tag the {map} pump", "place": "sectors", "seconds": 5 } },
            { "id": "alarm", "pay": 1.1,
              "reinforcement": { "pattern": "patrol", "share": 0.5, "maxCopies": 1, "when": { "contact": true }, "order": "hunt", "notice": "{target} {target:calls|call} it in." } },
            { "id": "order", "lastOrder": { "id": "order", "kind": "recover", "label": "Pick up the box", "deliverLabel": "Take it out", "place": "sectors", "notice": "{employer} {employer:wants|want} it." } }
          ]
        }
        """;

    public static TwistFile Parse(string json = Json) => TwistFile.Parse(json, ContractFixtures.Content(), ForceRecipeFixtures.Content());

    /// <summary>The twist <paramref name="id" /> alone, of every contract that can have it.</summary>
    public static TwistContent Only(string id)
    {
        var file = Parse();
        file.Errors.Should().BeEmpty();
        return new TwistContent(1, [file.Content!.Twist(id)!]);
    }

    /// <summary>The shipped twist file, read against the shipped <paramref name="contracts" /> and <paramref name="recipes" />.</summary>
    public static TwistFile Shipped(ContractContent contracts, ForceRecipes recipes) =>
        TwistFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "twists.json")), contracts, recipes);
}
