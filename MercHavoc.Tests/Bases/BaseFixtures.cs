using MercHavoc.Core.Bases;

namespace MercHavoc.Tests.Bases;

/// <summary>Bases for tests.</summary>
internal static class BaseFixtures
{
    /// <summary>
    ///     A base file with levels, the fourth catapult taking no days, a start for each of the two sections an outfit needs,
    ///     and modules.
    /// </summary>
    public const string File = """
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "sections": [
            { "id": "catapults", "label": "Catapults", "start": "two", "repairPrice": 60, "repairDays": 3, "levels": [
              { "id": "two", "label": "Two catapults", "effects": [ { "kind": "squad", "units": 2 } ] },
              { "id": "three", "label": "Three catapults", "price": 300, "installDays": 6, "upkeep": 30, "picture": "wide", "effects": [ { "kind": "squad", "units": 3 } ] },
              { "id": "four", "label": "Four catapults", "price": 400, "effects": [ { "kind": "squad", "units": 4 } ] } ] },
            { "id": "engineering", "label": "Engineering", "start": "one", "levels": [
              { "id": "one", "label": "One berth", "effects": [ { "kind": "berths", "units": 1 } ] },
              { "id": "two", "label": "Two berths", "price": 200, "installDays": 4, "upkeep": 20, "effects": [ { "kind": "berths", "units": 2 } ] } ] },
            { "id": "artillery", "label": "Artillery", "modules": [
              { "id": "crane", "label": "Crane", "price": 100, "installDays": 2, "upkeep": 10, "effects": [ { "kind": "berths", "units": 3 }, { "kind": "squad", "units": 1 } ] },
              { "id": "winch", "label": "Winch", "price": 150, "installDays": 3, "upkeep": 5 } ] }
          ]
        }
        """;

    /// <summary>The content of <see cref="File" />.</summary>
    public static BaseCatalog Catalog { get; } = BaseFile.Parse(File).Catalog!;

    /// <summary>Content whose start gives a squad of <paramref name="squad" /> and <paramref name="berths" /> berths, and nothing else.</summary>
    public static BaseCatalog Of(int squad = 4, int berths = 1)
    {
        var start = new BaseEntry("start", "Start", 0, 0, 0, [new SquadEffect(squad), new BerthsEffect(berths)], "start");
        return new BaseCatalog([new BaseSection("catapults", "Catapults", BaseSectionKind.Levels, start, [start])]);
    }
}
