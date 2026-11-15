using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;

namespace MercHavoc.DevTools.Commands;

internal sealed class HelpCommand : ICommand
{
    public string Name => "help";

    public string Usage => "";

    public string Description => "Lists the registered commands.";

    public string Execute(IReadOnlyList<string> args) =>
        string.Join("\n", CommandRegistry.Commands.Select(c => $"{$"{c.Name} {c.Usage}".TrimEnd(),-20} {c.Description}"));
}
