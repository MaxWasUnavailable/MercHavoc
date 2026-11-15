using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Reflection;

namespace MercHavoc.Common.Commands;

/// <summary>
///     Process-wide registry of debug commands. Any plugin registers its commands here; the DevTools plugin runs them
///     when its command channel is enabled.
/// </summary>
public static class CommandRegistry
{
    private static readonly Dictionary<string, ICommand> CommandsByName = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registered commands, ordered by name.</summary>
    public static IEnumerable<ICommand> Commands => CommandsByName.Values.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers a command and returns false if its name is already taken, keeping the first one.</summary>
    public static bool Register(ICommand command)
    {
        if (CommandsByName.ContainsKey(command.Name))
            return false;

        CommandsByName.Add(command.Name, command);
        return true;
    }

    /// <summary>
    ///     Instantiates and registers every concrete <see cref="ICommand" /> in <paramref name="assembly" /> and returns
    ///     the number that failed.
    /// </summary>
    public static int RegisterAll(Assembly assembly, ILogger logger)
    {
        var failures = 0;

        foreach (var type in AssemblyTypes.Loadable(assembly, logger, ref failures).Where(IsCommandClass))
            try
            {
                var command = (ICommand)Activator.CreateInstance(type);
                if (Register(command))
                {
                    logger.Debug($"Registered command '{command.Name}' from {type.FullName}");
                }
                else
                {
                    failures++;
                    logger.Error($"Command '{command.Name}' from {type.FullName} is already registered");
                }
            }
            catch (Exception e)
            {
                failures++;
                logger.Error($"Failed to register command {type.FullName}", e);
            }

        return failures;
    }

    /// <summary>
    ///     Runs one command line: the command name followed by whitespace-separated arguments. Unknown commands and
    ///     exceptions are returned as failures, never thrown.
    /// </summary>
    public static CommandResult Execute(string line)
    {
        var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return CommandResult.Failure("Empty command");

        if (!CommandsByName.TryGetValue(parts[0], out var command))
            return CommandResult.Failure($"Unknown command '{parts[0]}'; 'help' lists the commands");

        try
        {
            return CommandResult.Success(command.Execute(parts.Skip(1).ToArray()));
        }
        catch (CommandException e)
        {
            return CommandResult.Failure(e.Message);
        }
        catch (Exception e)
        {
            return CommandResult.Failure($"'{command.Name}' threw {e.GetType().Name}: {e.Message}", e);
        }
    }

    private static bool IsCommandClass(Type type) =>
        typeof(ICommand).IsAssignableFrom(type) && type is { IsClass: true, IsAbstract: false } && type.GetConstructor(Type.EmptyTypes) != null;
}
