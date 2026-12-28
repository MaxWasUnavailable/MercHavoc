using FluentAssertions;
using MercHavoc.ModMenu.Model;

namespace MercHavoc.Tests.ModMenu;

public class SpacedNameTests
{
    [TestCase("UseModdedUnits", "Use Modded Units")]
    [TestCase("useModdedUnits", "Use Modded Units")]
    [TestCase("UseHTTPServer", "Use HTTP Server")]
    [TestCase("MaxFPS", "Max FPS")]
    [TestCase("ShowIDs", "Show IDs")]
    [TestCase("Slot1Key", "Slot1 Key")]
    [TestCase("3DModels", "3D Models")]
    public void PutsSpacesBetweenTheWordsOfAKey(string key, string expected) => SpacedName.Of(key).Should().Be(expected);

    [TestCase("Offline")]
    [TestCase("Show the FPSCounter")]
    [TestCase("max_units")]
    [TestCase("")]
    public void LeavesOtherKeysAsTheyAre(string key) => SpacedName.Of(key).Should().Be(key);
}
