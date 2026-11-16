using System;
using System.IO;
using FluentAssertions;
using MercHavoc.Core.Saves;

namespace MercHavoc.Tests.Saves;

public class MercModeStateTests
{
    private const string PersistentDataPath = "data";

    [Test]
    public void Enter_ActivatesTheSlotRootUnderTheModSaveFolder()
    {
        var state = new MercModeState();

        state.Enter(Slot("slot-1"), PersistentDataPath);

        state.IsActive.Should().BeTrue();
        state.Slot!.Value.Should().Be("slot-1");
        state.SaveRoot.Should().Be(Path.Combine(PersistentDataPath, "Saves", "MercHavoc", "slot-1"));
    }

    [Test]
    public void Exit_RestoresTheInactiveState()
    {
        var state = new MercModeState();
        state.Enter(Slot("slot-1"), PersistentDataPath);

        state.Exit();

        state.IsActive.Should().BeFalse();
        state.Slot.Should().BeNull();
        state.SaveRoot.Should().BeNull();
    }

    [Test]
    public void RequireSaveRoot_IsTheActiveSlotsRoot()
    {
        var state = new MercModeState();
        state.Enter(Slot("slot-1"), PersistentDataPath);

        state.RequireSaveRoot().Should().Be(state.SaveRoot);
    }

    [Test]
    public void RequireSaveRoot_WithoutAnActiveSlot_Refuses()
    {
        var require = () => new MercModeState().RequireSaveRoot();

        require.Should().Throw<InvalidOperationException>();
    }

    private static SlotId Slot(string value)
    {
        SlotId.TryParse(value, out var slot).Should().BeTrue();
        return slot!;
    }
}
