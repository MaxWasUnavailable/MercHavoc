using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Tips;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Pilots;

namespace MercHavoc.Tests.Tips;

public class TipNumbersTests
{
    [Test]
    public void Of_NamesTheRulesAsATipShowsThem()
    {
        var debrief = new DebriefRules(
            new LossRules(RecoveryChanceCompleted: 0.3, RecoveryChanceFailed: 0.1, WreckCondition: 0.15, ItemSurvival: 0.5, SectionItemSurvival: 0.6),
            new SalvageRules(3, new Dictionary<string, int>(), 0.25, [], 1),
            new LootTables(new Dictionary<string, IReadOnlyList<LootEntry>>()));

        var pilots = PilotFixtures.Book.Rules with { KilledInCompleted = 0.25, KilledInFailed = 0.5 };
        TipNumbers.Of(new RefitRates(2, 150), debrief, pilots, new BoardRules([new BoardRing(4)], 7)).Should().BeEquivalentTo(new Dictionary<string, string?>
        {
            ["renewDays"] = "7 days",
            ["refitDays"] = "2 days",
            ["piecesPerChassis"] = "3",
            ["sectionItemLoss"] = "40%",
            ["recoveryCompleted"] = "30%",
            ["recoveryFailed"] = "10%",
            ["killedCompleted"] = "25%",
            ["killedFailed"] = "50%"
        });
    }

    [Test]
    public void Of_LeavesOutRulesThatCouldNotBeLoaded() => TipNumbers.Of(null, null, null, null).Should().BeEmpty();
}
