using FluentAssertions;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Units;

public class UnitLoadoutTests
{
    private static UnitLoadout Loadout(int mgMount = 0, bool salvo = false) =>
        new([new WeaponFit(mgMount, "mg"), new WeaponFit(2, "rpg")], [new ModuleFit(0, 1, "armor")], [new SupportFit(0, "drone")],
            [new WeaponGroup(salvo, [mgMount, 2])]);

    [Test]
    public void SameAs_ComparesTheFitsAndGroupsByValue()
    {
        Loadout().SameAs(Loadout()).Should().BeTrue();
        Loadout().SameAs(Loadout(mgMount: 1)).Should().BeFalse("a weapon moved to another mount is a different loadout");
        Loadout().SameAs(Loadout(salvo: true)).Should().BeFalse();
    }
}
