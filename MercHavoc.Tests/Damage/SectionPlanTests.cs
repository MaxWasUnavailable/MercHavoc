using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class SectionPlanTests
{
    private static readonly SectionDefinition LeftArm = new("arm-left", "Arms/Left", 0.25, 0.5);
    private static readonly SectionDefinition RightArm = new("arm-right", "Arms/Right", 0.25, 0.5);

    [Test]
    public void Build_SizesSectionsFromTheChassisTotals()
    {
        var plan = SectionPlan.Build([LeftArm, RightArm], 400, 60, []);

        plan.Sections.Should().HaveCount(2);
        plan.Sections[0].Should().BeEquivalentTo(new { Definition = LeftArm, MaxStructure = 100.0, MaxArmor = 30.0, Structure = 100.0, Armor = 30.0, Destroyed = false });
        plan.Unmatched.Should().BeEmpty();
    }

    [Test]
    public void Build_RestoresStateBySectionName()
    {
        var plan = SectionPlan.Build([LeftArm, RightArm], 400, 60, [
            new SectionState("arm-right", 0, 0, ["gun"], [1]),
            new SectionState("arm-left", 0.4, 0.5, [], []),
            new SectionState("turret", 0.5, 1, [], [])
        ]);

        plan.Sections[0].Should().BeEquivalentTo(new { Structure = 40.0, Armor = 15.0, Destroyed = false });
        plan.Sections[1].Should().BeEquivalentTo(new { Structure = 0.0, Destroyed = true, Items = new[] { "gun" }, Mounts = new[] { 1 } });
        plan.Unmatched.Should().ContainSingle(s => s.Section == "turret");
    }
}
