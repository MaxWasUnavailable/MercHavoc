using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Pilots;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Squads;

/// <summary>What is remembered of a squad over contracts of different sizes and repairs, as the next squad selection opens with it.</summary>
public class RememberedSquadTests
{
    private const int Ann = 1;
    private const int Ben = 2;
    private const int Cal = 3;
    private const int Duel = 1;
    private const int OneSquadmate = 2;
    private const int Full = 4;

    private Company _company = null!;
    private Squad _remembered = null!;

    [SetUp]
    public void SetUp()
    {
        Found(Full);
        _remembered = new Squad(1, [2, 3, 4], new Dictionary<int, int> { [2] = Ann, [3] = Ben, [4] = Cal });
    }

    // An outfit with this squad limit, the units 1 to 6, all of which can deploy, each with a gun, and three pilots.
    private void Found(int squadLimit)
    {
        var spec = new UnitSpec("Unit", "mech-guid", 1, [new WeaponFit(0, "gun-guid")], []);
        _company = Company.Found(new StartingScenario("s", "S", "", 10000, [spec, spec, spec, spec, spec, spec], []),
            BaseFixtures.Of(squad: squadLimit, berths: 5));
        for (var pilot = Ann; pilot <= Cal; pilot++)
            _company.AddPilot(PilotSkills.Lowest, PilotFixtures.Book);
    }

    // Takes a unit's gun off, which has it in work for a number of days.
    private void PutInWork(int unit, int days = 5) =>
        _company.Refit(unit, UnitLoadout.Empty, new RefitRates(days, 0)).Succeeded.Should().BeTrue();

    private void Pass(int days = 5) => _company.Advance(days, ContractFixtures.NoUpkeep);

    // Opens the selection of a contract with this many slots, and deploys what the player makes of it.
    private void Deploy(int slots, System.Action<SquadSlots>? choose = null)
    {
        var selection = Open(slots);
        choose?.Invoke(selection);
        selection.CanDeploy.Should().BeTrue();
        _remembered = _remembered.OnRoster(_company).AfterDeploying(selection.ToSquad(), selection.Count, _company);
    }

    private SquadSlots Open(int slots) => SquadSlots.Prefill(_company, slots, _remembered.OnRoster(_company));

    private void ShouldOpen(int slots, int?[] units, int?[] pilots)
    {
        var selection = Open(slots);
        selection.Units.Should().Equal(units);
        Enumerable.Range(0, slots).Select(slot => selection.PilotAt(slot)?.Id).Should().Equal(pilots);
    }

    private void ShouldOpenWithTheUsualSquad() => ShouldOpen(Full, [1, 2, 3, 4], [null, Ann, Ben, Cal]);

    [TestCase(Duel)]
    [TestCase(OneSquadmate)]
    public void AContractThatTakesFewer_KeepsTheWholeSquadAndItsPilots(int slots)
    {
        Deploy(slots);

        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void AContractThatTakesFewer_ReplacesTheSquadmatesOfTheSlotsItHas()
    {
        Deploy(OneSquadmate, slots =>
        {
            slots.Place(6, 1);
            slots.EmptySeat(1);
        });

        ShouldOpen(Full, [1, 6, 3, 4], [null, null, Ben, Cal]);
    }

    [TestCase(Duel, 3)]
    [TestCase(Duel, 5)]
    [TestCase(OneSquadmate, 2)]
    [TestCase(OneSquadmate, 3)]
    [TestCase(OneSquadmate, 5)]
    public void AContractThatTakesFewer_KeepsTheUsualMainUnit(int slots, int main)
    {
        Deploy(slots, selection => selection.Place(main, 0));

        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void TheUsualMainUnitAsASquadmate_IsTheMainUnitAgain_AndTheOtherTakesItsSlot()
    {
        Deploy(OneSquadmate, slots =>
        {
            slots.Place(5, 0);
            slots.Place(1, 1);
        });

        ShouldOpen(Full, [1, 5, 3, 4], [null, Ann, Ben, Cal]);
    }

    [Test]
    public void AContractWithEverySlot_SetsTheUsualMainUnit()
    {
        Deploy(Full, slots => slots.Place(3, 0));
        ShouldOpen(Full, [3, 2, 1, 4], [null, Ann, Ben, Cal]);

        Deploy(Duel, slots => slots.Place(1, 0));
        ShouldOpen(Full, [3, 2, 1, 4], [null, Ann, Ben, Cal]);
    }

    [Test]
    public void AUsualMainUnitLostAfterTheDuel_LeavesItsSlotEmpty()
    {
        Deploy(Duel, slots => slots.Place(3, 0));

        _company.RemoveUnit(1);

        ShouldOpen(Full, [null, 2, 3, 4], [null, Ann, Ben, Cal]);
    }

    [Test]
    public void WithoutAUsualMainUnit_TheOneDeployedBecomesIt()
    {
        _company.RemoveUnit(1);

        Deploy(Duel, slots => slots.Place(3, 0));

        ShouldOpen(Full, [3, 2, 4, null], [null, Ann, Cal, null]);
    }

    [Test]
    public void AUsualMainUnitInWorkAfterTheDuel_IsBackOnceItIsDone()
    {
        Deploy(Duel, slots => slots.Place(3, 0));

        PutInWork(1);
        ShouldOpen(Full, [null, 2, 3, 4], [null, Ann, Ben, Cal]);

        Pass();
        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void AReserveUnit_StandsInForTheMainUnitInWork()
    {
        PutInWork(1);

        Deploy(Full, slots => slots.Fill(5));
        ShouldOpen(Full, [5, 2, 3, 4], [null, Ann, Ben, Cal]);

        Pass();
        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void ASquadmate_StandsInForTheMainUnitInWork_AndGoesBackToItsSlot()
    {
        PutInWork(1);

        Deploy(Full, slots =>
        {
            slots.Place(3, 0);
            slots.Fill(5);
        });
        ShouldOpen(Full, [3, 2, 4, 5], [null, Ann, Cal, null]);
        Deploy(Full);
        ShouldOpen(Full, [3, 2, 4, 5], [null, Ann, Cal, null]);

        Pass();
        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void AStandInForTheMainUnit_StaysWhenThatOneIsSold()
    {
        PutInWork(1, 2);
        Deploy(Full, slots => slots.Fill(5));
        Pass(2);

        _company.RemoveUnit(1);

        ShouldOpen(Full, [5, 2, 3, 4], [null, Ann, Ben, Cal]);
    }

    [Test]
    public void ASquadmateInWork_IsBackInItsSlotOnceItIsDone()
    {
        PutInWork(2);
        ShouldOpen(Full, [1, 3, 4, null], [null, Ben, Cal, null]);

        Deploy(Full);
        Deploy(OneSquadmate);
        ShouldOpen(Full, [1, 3, 4, null], [null, Ben, Cal, null]);

        Pass();
        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void AWreck_IsBackInItsSlotOnceItIsRepaired()
    {
        _company.Wreck(2, 0.1);
        Deploy(Full);

        _company.Unit(2).Wrecked = false;

        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void AUnitThatStandsInForASquadmate_GoesOnceThatOneIsBack_AndSoDoesItsPilot()
    {
        PutInWork(2);

        Deploy(Full, slots =>
        {
            slots.Fill(5);
            slots.FillSeat(Ann);
        });
        ShouldOpen(Full, [1, 3, 4, 5], [null, Ben, Cal, Ann]);

        Pass();
        ShouldOpenWithTheUsualSquad();
        Deploy(Full);
        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void ThePilotOfAUnitInWork_WhoReplacedAnother_StaysThere_AndTheOtherTakesTheirSeat()
    {
        PutInWork(2);

        Deploy(Full, slots => slots.Seat(Ann, 1));
        ShouldOpen(Full, [1, 3, 4, null], [null, Ann, Cal, null]);

        Pass();
        ShouldOpen(Full, [1, 2, 3, 4], [null, Ben, Ann, Cal]);
    }

    [Test]
    public void AUnitInWorkWhosePilotWasLost_IsBackWithTheBaseCrew()
    {
        PutInWork(2);
        Deploy(Full);
        _company.LosePilot(Ann, "#2 Unit");

        Pass();

        ShouldOpen(Full, [1, 2, 3, 4], [null, null, Ben, Cal]);
    }

    [Test]
    public void AUnitSoldWhileInItsStandInsPlace_LeavesTheSlotToTheStandIn()
    {
        PutInWork(2);
        Deploy(Full, slots => slots.Fill(5));
        Pass();

        _company.RemoveUnit(2);

        ShouldOpen(Full, [1, 3, 4, 5], [null, Ben, Cal, null]);
    }

    [Test]
    public void SeveralUnitsInWork_AreEachBackOnceTheyAreDone()
    {
        PutInWork(1, 5);
        PutInWork(2, 2);
        Deploy(Full, slots =>
        {
            slots.Fill(5);
            slots.Fill(6);
        });
        ShouldOpen(Full, [5, 3, 4, 6], [null, Ben, Cal, null]);

        Pass(2);
        ShouldOpen(Full, [5, 2, 3, 4], [null, Ann, Ben, Cal]);

        Pass(3);
        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void ASquadmateMovedUp_SwapsWithTheOneItReplaces()
    {
        Deploy(OneSquadmate, slots =>
        {
            slots.Empty(1);
            slots.Fill(4);
        });

        ShouldOpen(Full, [1, 4, 3, 2], [null, Cal, Ben, Ann]);
    }

    [Test]
    public void APilotMovedUp_SwapsWithTheOneTheyReplace()
    {
        Deploy(OneSquadmate, slots => slots.Seat(Cal, 1));

        ShouldOpen(Full, [1, 2, 3, 4], [null, Cal, Ben, Ann]);
    }

    [Test]
    public void ASlotLeftEmpty_StaysEmpty()
    {
        Deploy(Full, slots => slots.Empty(3));
        ShouldOpen(Full, [1, 2, 3, null], [null, Ann, Ben, null]);

        Deploy(OneSquadmate, slots => slots.Empty(1));
        ShouldOpen(OneSquadmate, [1, null], [null, null]);
        ShouldOpen(Full, [1, null, 3, null], [null, null, Ben, null]);
    }

    [Test]
    public void TheSlotOfASquadmateMovedIntoAnEmptyOne_ClosesUp()
    {
        Deploy(OneSquadmate, slots => slots.Empty(1));

        Deploy(OneSquadmate, slots => slots.Fill(3));

        ShouldOpen(Full, [1, 3, 4, null], [null, Ben, Cal, null]);
    }

    [Test]
    public void ASquadLimitThatDropped_KeepsTheSlotsForWhenItRises()
    {
        Found(2);
        PutInWork(2);
        ShouldOpen(2, [1, 3], [null, Ben]);

        Deploy(2);
        Pass();

        ShouldOpen(2, [1, 2], [null, Ann]);
        Found(Full);
        ShouldOpenWithTheUsualSquad();
    }

    [Test]
    public void ASquadLimitThatDropped_MakesTheSmallerSquadTheWholeOne()
    {
        Found(2);

        Deploy(2, slots => slots.Place(3, 0));

        ShouldOpen(2, [3, 2], [null, Ann]);
    }

    [Test]
    public void ASquadLimitThatRose_OpensWithTheNewSlotEmpty()
    {
        Found(5);
        ShouldOpen(5, [1, 2, 3, 4, null], [null, Ann, Ben, Cal, null]);

        Deploy(5, slots => slots.Fill(5));

        ShouldOpen(5, [1, 2, 3, 4, 5], [null, Ann, Ben, Cal, null]);
    }

    [Test]
    public void UnitsAndPilotsThatLeft_AreLeftOutOfTheKeptSlots()
    {
        Deploy(Duel);
        _company.RemoveUnit(3);
        _company.Dismiss(Cal);
        _company.LosePilot(Ann, "#2 Unit");

        ShouldOpen(Full, [1, 2, 4, null], [null, null, null, null]);
    }

    [Test]
    public void UnitOf_IsTheUnitThePilotFliesNow()
    {
        PutInWork(2);
        _remembered.UnitOf(Ann, _company).Should().Be(2);

        Deploy(Full, slots =>
        {
            slots.Fill(5);
            slots.FillSeat(Ann);
        });
        _remembered.UnitOf(Ann, _company).Should().Be(5);

        Pass();
        _remembered.UnitOf(Ann, _company).Should().Be(2);
        _remembered.UnitOf(9, _company).Should().BeNull();
    }

    [Test]
    public void TheKeptSlotsAndTheStandIns_SurviveTheDocument()
    {
        Deploy(OneSquadmate, slots => slots.Empty(1));
        PutInWork(1);
        Deploy(Full, slots =>
        {
            slots.Fill(5);
            slots.Fill(6);
        });

        _remembered = SquadDocument.Read(JsonConvert.SerializeObject(SquadDocument.From(_remembered))).Squad!;

        ShouldOpen(Full, [5, 6, 3, 4], [null, null, Ben, Cal]);
        Pass();
        ShouldOpen(Full, [1, 6, 3, 4], [null, null, Ben, Cal]);
    }

    [Test]
    public void ADocumentWithoutAStandIn_IsRead()
    {
        _remembered = SquadDocument.Read("""{ "SchemaVersion": 3, "Main": 1, "Squadmates": [2, 3, 4], "Pilots": { "2": 1, "3": 2, "4": 3 } }""").Squad!;

        ShouldOpenWithTheUsualSquad();
    }
}
