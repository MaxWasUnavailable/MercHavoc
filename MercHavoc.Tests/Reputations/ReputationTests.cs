using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Tests.Contracts;

namespace MercHavoc.Tests.Reputations;

public class ReputationTests
{
    private static Contract Contract(int difficulty = 3, string target = "industrial") =>
        ContractFixtures.Contract() with { Difficulty = difficulty, TargetId = target, TargetName = "The target", Stakes = ContractStakes.None };

    private static Contract Posted(Reputation reputation, int difficulty = 3, string target = "industrial", bool easy = false)
    {
        var contract = Contract(difficulty, target);
        return contract with { Stakes = reputation.StakesOf(contract, easy) };
    }

    [TestCase(0, 2)]
    [TestCase(5, 2)]
    [TestCase(6, 3)]
    [TestCase(19, 3)]
    [TestCase(20, 5)]
    [TestCase(30, 5)]
    public void Ceiling_FollowsNotoriety(int notoriety, int ceiling) => ReputationFixtures.Reputation(notoriety).Ceiling.Should().Be(ceiling);

    [TestCase(7, 4, 3, Description = "above the ceiling")]
    [TestCase(5, 4, 3, Description = "at the ceiling")]
    [TestCase(4, 3, 4)]
    [TestCase(3, 2, 5)]
    [TestCase(1, 2, 5)]
    public void Settle_ChangesNotorietyByTheDifficultyBelowTheCeiling(int difficulty, int gain, int loss)
    {
        foreach (var (completed, change) in new[] { (true, gain), (false, -loss) })
        {
            var reputation = ReputationFixtures.Reputation(22);

            reputation.Settle(Posted(reputation, difficulty), completed).Notoriety.Should().Be(change);

            reputation.Notoriety.Should().Be(22 + change);
        }
    }

    [Test]
    public void StakesOf_TheEasyContract_HasItsOwnNotorietyAndACappedStandingGain() =>
        ReputationFixtures.Reputation(22).StakesOf(Contract(1, "raiders"), true).Should().Be(new ContractStakes(1, 1, 1, 6, 5, 1));

    [TestCase("militia", null, 3)]
    [TestCase("militia", "strike", 3, Description = "a type without a factor")]
    [TestCase("militia", "defence", 5, Description = "4.5, rounded up")]
    [TestCase("militia", "duel", 2)]
    [TestCase("broker", "strike", 1)]
    [TestCase("broker", "defence", 2)]
    [TestCase("broker", "duel", 1)]
    [TestCase("nobody", "defence", 0, Description = "no employer")]
    public void StakesOf_StandingLoss_IsTheGainByTheMissionTypesFactor(string employer, string? type, int loss) =>
        ReputationFixtures.Reputation().StakesOf(Contract() with { EmployerId = employer, Type = type }).StandingLoss.Should().Be(loss);

    [Test]
    public void StakesOf_TheEasyContract_LosesByItsCappedGain() =>
        ReputationFixtures.Reputation(22).StakesOf(Contract(1) with { Type = "defence" }, true).StandingLoss.Should().Be(2);

    [Test]
    public void StakesOf_StandingLoss_IsAtLeast1()
    {
        var rules = ReputationFixtures.Parse(ReputationFixtures.Json.Replace("\"duel\": 0.5", "\"duel\": 0.1")).Rules!;

        Reputation.New(rules).StakesOf(Contract() with { Type = "duel" }).StandingLoss.Should().Be(1);
    }

    [Test]
    public void Settle_KeepsToTheStakesItWasPostedWith()
    {
        var reputation = ReputationFixtures.Reputation(20);
        var contract = Posted(reputation, 5);
        reputation.SetNotoriety(0);

        reputation.Settle(contract, false);

        contract.Stakes.Should().Be(new ContractStakes(3, 3, 4, 3, 0, 0));
        reputation.Notoriety.Should().Be(0);
    }

    [Test]
    public void Settle_StopsAtTheLimitsAndReturnsWhatChanged()
    {
        var reputation = ReputationFixtures.Reputation(28, 1, ("militia", 9), ("raiders", -7));

        var completed = reputation.Settle(Posted(reputation, 5, "raiders"), true);

        completed.Should().Be(new ReputationChange(1, 2, new OppositionChange("raiders", "The target", -3)));
        reputation.Should().BeEquivalentTo(new { Notoriety = 30, Standings = new Dictionary<string, int> { ["militia"] = 10, ["raiders"] = -10 } });
        reputation.Settle(Posted(reputation, 5, "raiders"), true).Should().Be(new ReputationChange(0, 0, null));
    }

    [Test]
    public void Preview_IsWhatSettlingChanges_WithoutChangingIt()
    {
        var reputation = ReputationFixtures.Reputation(2, 1, ("militia", -9));
        var contract = Posted(reputation, 2, "raiders");

        var preview = reputation.Preview(contract, false);

        preview.Should().Be(new ReputationChange(-1, -2, new OppositionChange("raiders", "The target", -1)));
        reputation.Should().BeEquivalentTo(new { Notoriety = 2, Standings = new Dictionary<string, int> { ["militia"] = -9 } });
        reputation.Settle(contract, false).Should().Be(preview);
    }

    [TestCase("militia", "strike", 3)]
    [TestCase("militia", "escort", 5)]
    [TestCase("holdouts", "defence", 6)]
    [TestCase("holdouts", "duel", 2)]
    [TestCase("uee", "escort", 3)]
    [TestCase("hive-broker", "duel", 1)]
    public void Shipped_StakesOf_LosesByTheGainAndTheMissionType(string employer, string type, int loss) =>
        Reputation.New(ReputationFixtures.Shipped().Rules!).StakesOf(Contract() with { EmployerId = employer, Type = type }).StandingLoss.Should().Be(loss);

    [TestCase("hive-industrial")]
    [TestCase("hive-haven")]
    [TestCase("raiders")]
    public void Shipped_Settle_CostsStandingWithTheTarget_WhetherCompletedOrFailed(string target)
    {
        foreach (var (completed, change) in new[] { (true, -5), (false, -2) })
        {
            var reputation = Reputation.New(ReputationFixtures.Shipped().Rules!);

            reputation.Settle(Posted(reputation, target: target), completed).Opposition.Should().Be(new OppositionChange(target, "The target", change));

            reputation.StandingWith(target).Should().Be(change);
        }
    }

    [Test]
    public void Shipped_Recover_LetsHiveStandingRiseOnceAWeek()
    {
        var reputation = Reputation.New(ReputationFixtures.Shipped().Rules!);
        reputation.SetStanding("hive-haven", -40);

        reputation.Recover(new CalendarDate(141));

        reputation.StandingWith("hive-haven").Should().Be(-20);
    }

    [Test]
    public void Settle_AgainstAFactionWithoutOpposition_KeepsNoStandingWithIt()
    {
        var reputation = ReputationFixtures.Reputation();

        reputation.Settle(Posted(reputation), true).Opposition.Should().BeNull();

        reputation.Standings.Should().Equal(new Dictionary<string, int> { ["militia"] = 3 });
    }

    [TestCase(-10, "Hunted", Hostility.KillSquad, false, false)]
    [TestCase(-8, "Hunted", Hostility.KillSquad, false, false)]
    [TestCase(-7, "Hostile", Hostility.Reinforcements, false, false)]
    [TestCase(-5, "Hostile", Hostility.Reinforcements, false, false)]
    [TestCase(-4, "Neutral", Hostility.None, false, false)]
    [TestCase(5, "Neutral", Hostility.None, true, false)]
    [TestCase(7, "Neutral", Hostility.None, true, false)]
    [TestCase(8, "Neutral", Hostility.None, true, true)]
    public void Queries_FollowStanding(int standing, string band, Hostility hostility, bool shown, bool market)
    {
        var reputation = ReputationFixtures.Reputation(0, 1, ("raiders", standing), ("broker", standing));

        reputation.BandWith("raiders").Name.Should().Be(band);
        reputation.HostilityOf("raiders").Should().Be(hostility);
        reputation.SeesMarketStock("raiders").Should().Be(shown);
        reputation.HasMarketAccess("raiders").Should().Be(market);
        reputation.HostilityOf("broker").Should().Be(Hostility.None, "the broker keeps no standing as an opposing force");
    }

    [TestCase(1, 10, -5, Description = "no interval ends")]
    [TestCase(1, 11, -4)]
    [TestCase(5, 31, -2)]
    [TestCase(11, 20, -5)]
    [TestCase(1, 301, 0, Description = "up to 0")]
    [TestCase(40, 11, -5, Description = "a day before the one recovered up to")]
    public void Recover_RaisesStandingBelow0EveryRecoveryDays(int from, int today, int standing)
    {
        var reputation = ReputationFixtures.Reputation(0, from, ("raiders", -5), ("militia", -5));

        reputation.Recover(new CalendarDate(today)).Should().Be(standing != -5);
        reputation.Recover(new CalendarDate(today)).Should().BeFalse();

        reputation.Standings.Should().Equal(new Dictionary<string, int> { ["raiders"] = standing, ["militia"] = -5 });
    }

    [Test]
    public void Recover_LeavesStandingFrom0UpAlone()
    {
        var reputation = ReputationFixtures.Reputation(0, 1, ("raiders", 0));

        reputation.Recover(new CalendarDate(100)).Should().BeFalse();

        reputation.Recovered.Should().Be(new CalendarDate(100));
        reputation.StandingWith("raiders").Should().Be(0);
    }

    [Test]
    public void Of_ListsEveryEmployerAndOppositionByName_WithTheirBandAndTone() =>
        FactionStanding.Of(ReputationFixtures.Reputation(0, 1, ("raiders", -5), ("industrial", 3), ("gone", 1))).Should().Equal(
            new FactionStanding("broker", "HIVE broker", 0, "Neutral", StatusTone.Normal),
            new FactionStanding("militia", "Planetary Militia", 0, "Neutral", StatusTone.Normal),
            new FactionStanding("raiders", "Scrap raiders", -5, "Hostile", StatusTone.Alert));

    [Test]
    public void Opposing_IsTheStandingWithATargetThatKeepsOne()
    {
        var reputation = ReputationFixtures.Reputation(0, 1, ("raiders", -5));

        FactionStanding.Opposing(reputation, "raiders").Should().Be(FactionStanding.With(reputation, "raiders"));
        FactionStanding.Opposing(reputation, "industrial").Should().BeNull();
        FactionStanding.Opposing(reputation, "broker").Should().BeNull();
    }

    [Test]
    public void Shipped_OfListsEveryEmployerAndOpposition() =>
        FactionStanding.Of(Reputation.New(ReputationFixtures.Shipped().Rules!)).Select(s => s.FactionId).Should().BeEquivalentTo(
            "coalition", "haulers", "hive-broker", "hive-haven", "hive-industrial", "holdouts", "militia", "raiders", "uee");

    [TestCase(-50, StatusTone.Alert)]
    [TestCase(-20, StatusTone.Alert)]
    [TestCase(-19, StatusTone.Warning)]
    [TestCase(-5, StatusTone.Warning)]
    [TestCase(-4, StatusTone.Normal)]
    [TestCase(4, StatusTone.Normal)]
    [TestCase(5, StatusTone.Good)]
    [TestCase(50, StatusTone.Good)]
    public void Shipped_ToneAt_FollowsTheBand(int standing, StatusTone tone) =>
        ReputationFixtures.Shipped().Rules!.Standing.ToneAt(standing).Should().Be(tone);

    [TestCase(0, 6, 3)]
    [TestCase(6, 20, 5)]
    [TestCase(20, null, null)]
    public void NextCeiling_IsTheStepAboveTheNotoriety(int notoriety, int? from, int? difficulty) =>
        ReputationFixtures.Rules.Notoriety.NextCeiling(notoriety).Should().Be(from is { } f ? new CeilingStep(f, difficulty!.Value) : null);

    [Test]
    public void Shipped_EveryQueryAnswersForEveryFactionAtEveryStanding()
    {
        var rules = ReputationFixtures.Shipped().Rules!;
        foreach (var faction in rules.Factions)
            foreach (var standing in Enumerable.Range(-rules.Standing.Cap, 2 * rules.Standing.Cap + 1))
            {
                var reputation = Reputation.New(rules);
                reputation.SetStanding(faction.Id, standing);

                reputation.BandWith(faction.Id).Name.Should().NotBeEmpty();
                reputation.HostilityOf(faction.Id).Should().Be(faction.Opposition == null || standing > -20 ? Hostility.None
                    : standing > -40 ? Hostility.Reinforcements : Hostility.KillSquad);
                reputation.SeesMarketStock(faction.Id).Should().Be(standing >= 20);
                reputation.HasMarketAccess(faction.Id).Should().Be(standing >= 40);
            }
    }
}
