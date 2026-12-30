using FluentAssertions;
using MercHavoc.Core.Comms;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Tests.Comms;

public class CommsNamesTests
{
    private static readonly Variant Nicknamed = new("t1-door", "Conqueror HBT T-1", "Doorknocker", "chassis", UnitLoadout.Empty, [VariantAvailability.Market]);
    private static readonly Variant Plain = new("badger-3", "Badger R-3", null, "chassis", UnitLoadout.Empty, [VariantAvailability.Market]);
    private static readonly VariantBook Book = new([Nicknamed, Plain]);

    private static UnitInstance Unit(string name, string? variant) => new(1, name, "chassis", 1, UnitLoadout.Empty, variant: variant);

    [Test]
    public void ShortName_IsTheNicknameOrElseTheDesignation()
    {
        Nicknamed.ShortName.Should().Be("Doorknocker");
        Plain.ShortName.Should().Be("Badger R-3");
    }

    [Test]
    public void Unit_UnrenamedUnitOfAVariantGoesByItsShortName()
    {
        CommsNames.Unit(Unit(Nicknamed.Name, Nicknamed.Id), Book).Should().Be("Doorknocker");
        CommsNames.Unit(Unit(Plain.Name, Plain.Id), Book).Should().Be("Badger R-3");
    }

    [Test]
    public void Unit_KeepsAGivenNameAndTheNameOfAUnitWithoutAVariant()
    {
        CommsNames.Unit(Unit("Old Faithful", Nicknamed.Id), Book).Should().Be("Old Faithful");
        CommsNames.Unit(Unit("Tortoise", null), Book).Should().Be("Tortoise");
        CommsNames.Unit(Unit(Nicknamed.Name, "gone"), Book).Should().Be(Nicknamed.Name);
    }

    [Test]
    public void Unit_RenamedUnitOfAVariantGoesByItsNickname()
    {
        var unit = Unit(Nicknamed.Name, Nicknamed.Id);
        unit.Rename("Rust Bucket");
        CommsNames.Unit(unit, Book).Should().Be("Rust Bucket");
    }

    [Test]
    public void Speaker_IsThePilotsCallsignOrTheUnitForTheBaseCrew()
    {
        var unit = Unit("Old Faithful", Nicknamed.Id);
        var pilot = new Pilot(1, new PilotProfile("Ines", "Okafor", 5, "gets-out", PilotSkills.Lowest), CalendarDate.First, "Dusty");
        CommsNames.Speaker(unit, pilot, Book).Should().Be("Dusty");
        CommsNames.Speaker(unit, null, Book).Should().Be("Old Faithful");
    }

    [Test]
    public void Kill_EnemyVehicleOfAVariantGoesByItsShortName()
    {
        var wreck = new VehicleWreck("chassis", UnitLoadout.Empty, [], Nicknamed.Id);
        CommsNames.Kill(new VehicleKill(Nicknamed.Name, wreck), Book).Should().Be("Doorknocker");
    }

    [Test]
    public void Kill_KeepsTheNameOfOtherEnemies()
    {
        CommsNames.Kill(new CoreKill("CR-RK-34 Scavenger-RK"), Book).Should().Be("CR-RK-34 Scavenger-RK");
        CommsNames.Kill(new VehicleKill("Tortoise", new VehicleWreck("chassis", UnitLoadout.Empty, [])), Book).Should().Be("Tortoise");
        CommsNames.Kill(new VehicleKill("Tortoise", null), Book).Should().Be("Tortoise");
    }
}
