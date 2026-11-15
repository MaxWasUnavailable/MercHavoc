using System;
using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Common.Commands;

namespace MercHavoc.Tests.Commands;

public class CommandRegistryTests
{
    [OneTimeSetUp]
    public void RegisterCommands()
    {
        CommandRegistry.Register(new EchoCommand());
        CommandRegistry.Register(new RejectingCommand());
        CommandRegistry.Register(new CrashingCommand());
    }

    [Test]
    public void Execute_RunsTheNamedCommandWithItsArguments()
    {
        var result = CommandRegistry.Execute("  ECHO-TEST  one   two ");

        result.Succeeded.Should().BeTrue();
        result.Message.Should().Be("one|two");
    }

    [Test]
    public void Execute_ReportsAnUnknownCommand()
    {
        var result = CommandRegistry.Execute("no-such-command");

        result.Succeeded.Should().BeFalse();
        result.Message.Should().Contain("Unknown command 'no-such-command'");
    }

    [Test]
    public void Execute_ReportsInvalidInputWithoutTheException()
    {
        var result = CommandRegistry.Execute("reject-test");

        result.Succeeded.Should().BeFalse();
        result.Message.Should().Be("bad input");
        result.Exception.Should().BeNull();
    }

    [Test]
    public void Execute_CatchesAndReportsAnUnexpectedException()
    {
        var result = CommandRegistry.Execute("crash-test");

        result.Succeeded.Should().BeFalse();
        result.Message.Should().Contain("InvalidOperationException").And.Contain("boom");
        result.Exception.Should().BeOfType<InvalidOperationException>();
    }

    private sealed class EchoCommand : TestCommand
    {
        public override string Name => "echo-test";

        public override string Execute(IReadOnlyList<string> args) => string.Join("|", args);
    }

    private sealed class RejectingCommand : TestCommand
    {
        public override string Name => "reject-test";

        public override string Execute(IReadOnlyList<string> args) => throw new CommandException("bad input");
    }

    private sealed class CrashingCommand : TestCommand
    {
        public override string Name => "crash-test";

        public override string Execute(IReadOnlyList<string> args) => throw new InvalidOperationException("boom");
    }

    private abstract class TestCommand : ICommand
    {
        public abstract string Name { get; }

        public string Usage => "";

        public string Description => "";

        public abstract string Execute(IReadOnlyList<string> args);
    }
}
