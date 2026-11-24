using System.Linq;
using FluentAssertions;
using MercHavoc.Common.Plugins;

namespace MercHavoc.Tests.Plugins;

public sealed class InstalledPluginsTests
{
    [Test]
    public void ListsLoadedPluginsThenTheOnesLeftOut()
    {
        var plugins = InstalledPlugins.From(
            [("a.one", "One", "1.0.0"), ("a.two", "Two", "2.1.0")],
            ["Could not load [Gone [Beta] Mod 0.3.0] because it has missing dependencies: a.three (v1.0 or newer)"]);

        plugins.Select(p => (p.Guid, p.Name, p.Version, p.Loaded)).Should().Equal(
            ("a.one", "One", "1.0.0", true),
            ("a.two", "Two", "2.1.0", true),
            (null, "Gone [Beta] Mod", "0.3.0", false));
        plugins[2].Problem.Should().Contain("a.three");
    }

    [Test]
    public void AMessageAboutALoadedPluginIsItsProblem()
    {
        var plugins = InstalledPlugins.From([("a.one", "One", "1.0.0")],
            ["Plugin [One 1.0.0] targets a wrong version of BepInEx (5.9.0.0) and might not work until you update"]);

        plugins.Should().ContainSingle().Which.Problem.Should().Contain("wrong version");
    }

    [Test]
    public void AMessageThatNamesNoPluginIsKept()
    {
        var plugins = InstalledPlugins.From([], ["Something else went wrong"]);

        plugins.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Name = "Unknown plugin", Loaded = false, Problem = "Something else went wrong" });
    }
}
