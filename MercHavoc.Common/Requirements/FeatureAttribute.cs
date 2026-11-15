using System;

namespace MercHavoc.Common.Requirements;

/// <summary>
///     Assigns a class (a patch class or a service) to a named feature. The startup self-check enables or disables a
///     feature as a whole: if any requirement of any of its classes is missing, none of its patch classes are applied.
///     A checked class without this attribute forms a feature of its own, named after the class.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class FeatureAttribute(string name) : Attribute
{
    /// <summary>The feature's name, as shown in the self-check report.</summary>
    public string Name { get; } = name;
}
