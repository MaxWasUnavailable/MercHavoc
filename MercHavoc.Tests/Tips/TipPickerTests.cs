using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Tips;
using MercHavoc.Tests.Contracts;

namespace MercHavoc.Tests.Tips;

public class TipPickerTests
{
    private static readonly Contract Contract = ContractFixtures.Contract();

    [Test]
    public void Next_WithoutAContract_NeverDrawsATipWithConditions()
    {
        var picker = Picker(Tip("general"), Tip("other"), Tip("target", when: Contract.TargetId));

        Draw(picker, null).Should().BeEquivalentTo("general", "other");
    }

    [Test]
    public void Next_WithAContract_DrawsTheTipsItMeetsToo()
    {
        var picker = Picker(Tip("general"), Tip("target", when: Contract.TargetId), Tip("another target", when: "haven"));

        Draw(picker, Contract).Should().BeEquivalentTo("general", "target");
    }

    [Test]
    public void Next_NeverDrawsATipTwiceInARow_WhileAnotherFits()
    {
        var picker = Picker(Tip("common", weight: 50), Tip("rare"), Tip("target", when: Contract.TargetId));

        var drawn = Enumerable.Range(0, 50).Select(_ => picker.Next(null, ContractFixtures.Content())!.Text).ToList();

        drawn.Zip(drawn.Skip(1)).Should().OnlyContain(pair => pair.First != pair.Second);
    }

    [Test]
    public void Next_RepeatsTheOnlyTipThatFits_AndIsNullWithoutOne()
    {
        var picker = Picker(Tip("only"), Tip("target", when: Contract.TargetId));

        Draw(picker, null).Should().Equal("only");
        Picker(Tip("target", when: Contract.TargetId)).Next(null, ContractFixtures.Content()).Should().BeNull();
    }

    private static List<string?> Draw(TipPicker picker, Contract? contract) =>
        Enumerable.Range(0, 100).Select(_ => picker.Next(contract, ContractFixtures.Content())!.Text).Distinct().ToList();

    private static TipPicker Picker(params LoadingTip[] tips) => new(tips, new SeededRandom(1));

    private static LoadingTip Tip(string text, string? when = null, int weight = 1)
    {
        var values = new Dictionary<string, IReadOnlyList<string>>();
        if (when != null)
            values["target"] = [when];
        return new LoadingTip(text, null, new BriefingCondition(values, null), weight);
    }
}
