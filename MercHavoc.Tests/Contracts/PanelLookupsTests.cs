using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class PanelLookupsTests
{
    [Test]
    public void Due_AfterASceneLoad_EveryPanelThroughTheWindowThenTheShownOnesAtEveryTenth()
    {
        var lookups = new PanelLookups();

        var due = Enumerable.Range(0, 31).Select(_ => lookups.Due(1)).ToList();

        due.Take(PanelLookups.Window).Should().AllBeEquivalentTo(PanelSearch.All);
        due.Skip(PanelLookups.Window).Count(d => d == PanelSearch.Shown).Should().Be(3);
        due.Skip(PanelLookups.Window).Should().NotContain(PanelSearch.All);
    }

    [Test]
    public void Due_AnotherSceneLoad_OpensTheWindowAgain()
    {
        var lookups = new PanelLookups();
        for (var i = 0; i < PanelLookups.Window + 1; i++)
            lookups.Due(1);

        lookups.Due(1).Should().Be(PanelSearch.None);
        lookups.Due(2).Should().Be(PanelSearch.All);
        lookups.Due(2).Should().Be(PanelSearch.All);
    }
}
