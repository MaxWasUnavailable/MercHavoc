using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Squads;
using MercHavoc.Tests.Pilots;

namespace MercHavoc.Tests.Squads;

public class SquadSeatsTests
{
    private const int Ann = 1;
    private const int Ben = 2;
    private Company _company = null!;

    [SetUp]
    public void SetUp()
    {
        // Units 1 to 3 can deploy (SquadTests.Outfit).
        _company = SquadTests.Outfit();
        _company.AddPilot(PilotFixtures.Founding, PilotFixtures.Book);
        _company.AddPilot(PilotSkills.Lowest, PilotFixtures.Book);
    }

    // The main unit 1 with the squadmates 2 and 3 in the slots 1 and 2.
    private SquadSlots Slots(IReadOnlyDictionary<int, int>? pilots = null) => SquadSlots.Prefill(_company, 4, new Squad(1, [2, 3], pilots));

    private static IEnumerable<int?> Seats(SquadSlots slots) => Enumerable.Range(0, slots.Count).Select(slot => slots.PilotAt(slot)?.Id);

    [Test]
    public void FillSeat_PutsPilotsWithTheFirstSquadmatesWithoutOne()
    {
        var slots = Slots();

        slots.FillSeat(Ben).Should().Be(SeatRefusal.None);
        slots.FillSeat(Ann).Should().Be(SeatRefusal.None);

        Seats(slots).Should().Equal(null, Ben, Ann, null);
        slots.SeatOf(Ann).Should().Be(2);
        slots.ToSquad().Pilots.Should().Equal(new Dictionary<int, int> { [2] = Ben, [3] = Ann });
    }

    [Test]
    public void FillSeat_RefusesAPilotWhoHasASeatOrFindsNone()
    {
        var slots = Slots();
        slots.Empty(2);
        slots.FillSeat(Ann);

        slots.FillSeat(Ann).Should().Be(SeatRefusal.AlreadySeated);
        slots.FillSeat(Ben).Should().Be(SeatRefusal.NoFreeSeat);
        slots.FillSeat(9).Should().Be(SeatRefusal.NoSuchPilot);
    }

    [Test]
    public void Seat_ReplacesTheSeatsPilotOrSwapsWithThePilotsOwnSeat()
    {
        var slots = Slots();

        slots.Seat(Ann, 1).Should().Be(SeatRefusal.None);
        slots.Seat(Ben, 1).Should().Be(SeatRefusal.None);
        Seats(slots).Should().Equal(null, Ben, null, null);

        slots.Seat(Ann, 2);
        slots.Seat(Ann, 1).Should().Be(SeatRefusal.None);
        Seats(slots).Should().Equal(null, Ann, Ben, null);

        slots.EmptySeat(2);
        slots.Seat(Ann, 2);
        Seats(slots).Should().Equal([null, null, Ann, null], "the seat left behind goes to the base crew");
    }

    [TestCase(0, SeatRefusal.MainUnit)]
    [TestCase(3, SeatRefusal.NoUnit)]
    [TestCase(4, SeatRefusal.NoSuchSlot)]
    public void Seat_TakesPilotsOnlyBesideASquadmatesUnit(int slot, SeatRefusal refusal)
    {
        var slots = Slots();

        slots.Seat(Ann, slot).Should().Be(refusal);

        slots.SeatOf(Ann).Should().BeNull();
    }

    [Test]
    public void Squadmates_KeepTheirPilotsWhenTheySwapSlots()
    {
        var slots = Slots(new Dictionary<int, int> { [2] = Ann });

        slots.Swap(1, 2);
        slots.Swap(2, 3);

        Seats(slots).Should().Equal(null, null, null, Ann);
        slots.Units.Should().Equal(1, 3, null, 2);
    }

    [Test]
    public void APilot_TakesTheUnitThatReplacesTheirs()
    {
        var slots = Slots(new Dictionary<int, int> { [2] = Ann });

        slots.Swap(0, 1);
        slots.ToSquad().Pilots.Should().Equal(new Dictionary<int, int> { [1] = Ann });

        slots.Empty(2);
        slots.Place(3, 1);
        slots.ToSquad().Pilots.Should().Equal(new Dictionary<int, int> { [3] = Ann });
    }

    [Test]
    public void AUnit_ComesBackWithThePilotItLastHad_IfTheyAreFree()
    {
        var slots = Slots(new Dictionary<int, int> { [2] = Ann, [3] = Ben });

        slots.Empty(1);
        slots.SeatOf(Ann).Should().BeNull();
        slots.Fill(2);
        Seats(slots).Should().Equal(null, Ann, Ben, null);

        slots.Empty(1);
        slots.Seat(Ann, 2);
        slots.Fill(2);
        Seats(slots).Should().Equal([null, null, Ann, null], "their pilot sits elsewhere");

        slots.Empty(2);
        slots.Empty(1);
        slots.Fill(2);
        slots.PilotAt(1)!.Id.Should().Be(Ann, "the unit still remembers them");
    }

    [Test]
    public void AUnit_WhosePilotWasTakenOut_ComesBackWithTheBaseCrew()
    {
        var slots = Slots(new Dictionary<int, int> { [2] = Ann });

        slots.EmptySeat(1).Should().Be(SeatRefusal.None);
        slots.Empty(1);
        slots.Fill(2);

        slots.PilotAt(1).Should().BeNull();
    }

    [Test]
    public void Prefill_SeatsTheLastSquadsPilots_WithoutThoseWhoLeft()
    {
        var last = new Dictionary<int, int> { [2] = Ann, [3] = Ben };
        _company.Dismiss(Ann);

        Seats(Slots(last)).Should().Equal(null, null, Ben, null);
    }

    [Test]
    public void Crew_IsTheSeatsPilotOrTheBaseCrew()
    {
        var rules = PilotFixtures.Book.Rules;
        var squad = Slots(new Dictionary<int, int> { [2] = Ann }).ToSquad();
        _company.RenamePilot(Ann, "Dusty");
        var ann = _company.Pilots.Get(Ann);

        squad.CrewOf(2, _company, rules).Should().Be(new Crew(ann, "Dusty", PilotFixtures.Founding, ann.Profile.Habit));
        squad.CrewOf(3, _company, rules).Should().Be(new Crew(null, "Base Crew", PilotSkills.Lowest, null));
    }
}
