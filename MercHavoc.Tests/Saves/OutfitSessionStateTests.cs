using System;
using System.IO;
using FluentAssertions;
using MercHavoc.Core.Saves;

namespace MercHavoc.Tests.Saves;

public class OutfitSessionStateTests
{
    private const string PersistentDataPath = "data";

    [Test]
    public void Start_UsesTheSlotRootUnderTheModSaveFolder()
    {
        var state = new OutfitSessionState();

        state.Start(Slot("slot-1"), PersistentDataPath);

        state.IsActive.Should().BeTrue();
        state.Slot!.Value.Should().Be("slot-1");
        state.SaveRoot.Should().Be(Path.Combine(PersistentDataPath, "Saves", "MercHavoc", "slot-1"));
    }

    [Test]
    public void End_LeavesNoSlotOrSaveRoot()
    {
        var state = new OutfitSessionState();
        state.Start(Slot("slot-1"), PersistentDataPath);

        state.End();

        state.IsActive.Should().BeFalse();
        state.Slot.Should().BeNull();
        state.SaveRoot.Should().BeNull();
    }

    [Test]
    public void RequireSaveRoot_IsTheLoadedSlotsRoot()
    {
        var state = new OutfitSessionState();
        state.Start(Slot("slot-1"), PersistentDataPath);

        state.RequireSaveRoot().Should().Be(state.SaveRoot);
    }

    [Test]
    public void RequireSaveRoot_WithoutASession_Refuses()
    {
        var require = () => new OutfitSessionState().RequireSaveRoot();

        require.Should().Throw<InvalidOperationException>();
    }

    private static SlotId Slot(string value)
    {
        SlotId.TryParse(value, out var slot).Should().BeTrue();
        return slot!;
    }
}
