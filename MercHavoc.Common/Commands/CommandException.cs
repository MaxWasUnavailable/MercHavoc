using System;

namespace MercHavoc.Common.Commands;

/// <summary>Invalid command input, reported to the caller without a stack trace.</summary>
public sealed class CommandException(string message) : Exception(message);
