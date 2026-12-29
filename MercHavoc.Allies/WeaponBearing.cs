namespace MercHavoc.Allies;

/// <summary>How a weapon of an AI vehicle stands to the vehicle's target, for the debug channel.</summary>
/// <param name="Weapon">The weapon's name.</param>
/// <param name="Shots">The shots it has fired.</param>
/// <param name="Reaches">True if the target is within its reach.</param>
/// <param name="Off">How far its aim is off the way it points, in degrees counter-clockwise.</param>
/// <param name="Kick">How fast its recoil turns the hull while it fires, in degrees a second counter-clockwise.</param>
/// <param name="Turrets">The turrets that carry it, from its own to the hull's, with how far each is turned, its limits and its speed; empty for a weapon fixed to the hull.</param>
public sealed record WeaponBearing(string Weapon, int Shots, bool Reaches, float Off, float Kick, string Turrets)
{
    /// <summary>The number of the weapon mount that holds it.</summary>
    public int Mount { get; init; }
}
