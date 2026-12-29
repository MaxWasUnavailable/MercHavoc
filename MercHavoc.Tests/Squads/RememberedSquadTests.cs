using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Pilots;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Squads;

/// <summary>What is remembered of a squad over contracts of different sizes, as the next squad selection opens with it.</summary>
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
        // Units 1 to 6, all of which can deploy, each with a gun, so a refit to an empty loadout is a job.
        var spec = new UnitSpec("Unit", "mech-guid", 1, [new WeaponFit(0, "gun-guid")], []);
        _company = Company.Found(new StartingScenario("s", "S", "", 10000, [spec, spec, spec, spec, spec, spec], []),
            BaseFixtures.Of(squad: Full, berths: 5));
        for (var pilot = Ann; pilot <= Cal; pilot++)
            _company.AddPilot(PilotSkills.Lowest, PilotFixtures.Book);
        _remembered = new Squad(1, [2, 3, 4], new Dictionary<int, int> { [2] = Ann, [3] = Ben, [4] = Cal });
    }

    // Opens the selection of a contract with this many slots, and deploys what the player makes of it.
    private void Deploy(int slots, System.Action<SquadSlots>? choose = null)
    {
        var selection = Open(slots);
        choose?.Invoke(selection);
        _remembered = _remembered.AfterDeploying(selection.ToSquad(), selection.Count);
    }

    private SquadSlots Open(int slots) => SquadSlots.Prefill(_company, slots, _remembered.OnRoster(_company));

    private void ShouldOpen(int slots, int?[] units, int?[] pilots)
    {
        var selection = Open(slots);
        selection.Units.Should().Equal(units);
        Enumerable.Range(0, slots).Select(slot => selection.PilotAt(slot)?.Id).Should().Equal(pilots);
    }

    [TestCase(Duel)]
    [TestCase(OneSquadmate)]
    public void AContractThatTakesFewer_KeepsTheWholeSquadAndItsPilots(int slots)
    {
        Deploy(slots);

        ShouldOpen(Full, [1, 2, 3, 4], [null, Ann, Ben, Cal]);
    }

    [Test]
    public void AContractThatTakesFewer_ReplacesTheSlotsItHas()
    {
        Deploy(OneSquadmate, slots =>
        {
            slots.Place(5, 0);
            slots.Place(6, 1);
            slots.EmptySeat(1);
        });

        ShouldOpen(Full, [5, 6, 3, 4], [null, null, Ben, Cal]);
    }

    [Test]
    public void ASquadmateThatDuels_SwapsWithTheMainUnit_AndItsPilotTakesThatOne()
    {
        Deploy(Duel, slots => slots.Place(3, 0));

        ShouldOpen(Full, [3, 2, 1, 4], [null, Ann, Ben, Cal]);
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
        const int dropped = 2;

        Deploy(dropped);

        ShouldOpen(dropped, [1, 2], [null, Ann]);
        ShouldOpen(Full, [1, 2, 3, 4], [null, Ann, Ben, Cal]);
    }

    [Test]
    public void ASquadLimitThatRose_OpensWithTheNewSlotEmpty()
    {
        ShouldOpen(5, [1, 2, 3, 4, null], [null, Ann, Ben, Cal, null]);

        Deploy(5, slots => slots.Fill(5));

        ShouldOpen(5, [1, 2, 3, 4, 5], [null, Ann, Ben, Cal, null]);
    }

    [Test]
    public void AUnitInWork_IsLeftOutThatDay_AndKeptByAContractThatTakesFewer()
    {
        _company.Refit(2, UnitLoadout.Empty, new RefitRates(5, 0));
        ShouldOpen(OneSquadmate, [1, 3], [null, Ben]);

        Deploy(OneSquadmate);

        ShouldOpen(Full, [1, 3, 4, null], [null, Ben, Cal, null]);
        _remembered.Squadmates.Should().Equal(3, 2, 4);
        _remembered.Pilots.Should().Equal(new Dictionary<int, int> { [3] = Ben, [2] = Ann, [4] = Cal });
    }

    [Test]
    public void AUnitInWork_IsForgottenByAFullContractWithoutIt()
    {
        _company.Refit(2, UnitLoadout.Empty, new RefitRates(5, 0));

        Deploy(Full);

        _remembered.Units.Should().Equal(1, 3, 4);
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
    public void TheKeptSlots_SurviveTheDocument()
    {
        Deploy(OneSquadmate, slots => slots.Empty(1));

        _remembered = SquadDocument.Read(JsonConvert.SerializeObject(SquadDocument.From(_remembered))).Squad!;

        ShouldOpen(Full, [1, null, 3, 4], [null, null, Ben, Cal]);
    }
}
