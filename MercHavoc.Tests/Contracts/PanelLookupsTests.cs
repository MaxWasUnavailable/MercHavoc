using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class PanelLookupsTests
{
    [Test]
    public void Due_AfterASceneLoad_AtEachRefreshOfTheWindowThenAtEveryTenth()
    {
        var lookups = new PanelLookups();

        var due = Enumerable.Range(0, 31).Where(_ => lookups.Due(1)).Count();

        due.Should().Be(PanelLookups.Window + 3);
    }

    [Test]
    public void Due_AnotherSceneLoad_OpensTheWindowAgain()
    {
        var lookups = new PanelLookups();
        for (var i = 0; i < PanelLookups.Window + 1; i++)
            lookups.Due(1);

        lookups.Due(1).Should().BeFalse();
        lookups.Due(2).Should().BeTrue();
        lookups.Due(2).Should().BeTrue();
    }
}
