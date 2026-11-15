using System;

namespace MercHavoc.Common.Requirements;

/// <summary>
///     Declares that the class uses a member of a game type, typically a publicized private one, so the startup
///     self-check verifies it exists before enabling the class's feature. Use <c>nameof</c> for the member name. The
///     targets of a patch class's <c>[HarmonyPatch]</c> attributes are checked without this attribute.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class RequiresMemberAttribute(Type type, string member) : Attribute
{
    /// <summary>The type that declares (or inherits) the member.</summary>
    public Type Type { get; } = type;

    /// <summary>The member's name.</summary>
    public string Member { get; } = member;
}
