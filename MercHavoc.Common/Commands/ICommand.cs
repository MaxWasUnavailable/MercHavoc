using System.Collections.Generic;

namespace MercHavoc.Common.Commands;

/// <summary>
///     A debug command run by the DevTools command channel. Implementations need a public parameterless
///     constructor; <see cref="CommandRegistry.RegisterAll" /> discovers and registers them per assembly.
/// </summary>
public interface ICommand
{
    /// <summary>Name typed to run the command; matched case-insensitively.</summary>
    string Name { get; }

    /// <summary>Argument synopsis, e.g. <c>"&lt;scene&gt;"</c> or <c>"[name]"</c>; empty when there are none.</summary>
    string Usage { get; }

    /// <summary>One-line description shown by <c>help</c>.</summary>
    string Description { get; }

    /// <summary>
    ///     Runs the command on the Unity main thread and returns the result text. Throws
    ///     <see cref="CommandException" /> for invalid input.
    /// </summary>
    string Execute(IReadOnlyList<string> args);
}
