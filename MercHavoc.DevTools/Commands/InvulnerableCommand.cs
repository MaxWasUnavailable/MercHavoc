using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.DevTools.Commands;

internal sealed class InvulnerableCommand : ICommand
{
    public string Name => "invulnerable";

    public string Usage => "[off]";

    public string Description =>
        "Makes the player's side take no health damage, or health damage again: every health handler whose vehicle's body is on the player's unit layer. Sections still take damage.";

    public string Execute(IReadOnlyList<string> args)
    {
        var on = args.Count == 0;
        if (!on && args[0].ToLowerInvariant() != "off")
            throw new CommandException($"Usage: {Name} {Usage}");

        var handlers = Object.FindObjectsByType<HealthHandler>(FindObjectsSortMode.None).Where(OnPlayerSide).ToList();
        foreach (var handler in handlers)
            handler.ToggleInvulnerable(on);
        return $"{(on ? "Invulnerable" : "Vulnerable")}: {handlers.Count} health handler(s)";
    }

    private static bool OnPlayerSide(HealthHandler handler)
    {
        var body = handler.GetComponentInParent<Rigidbody2D>();
        if (body == null)
            body = handler.GetComponentInChildren<Rigidbody2D>();
        return body != null && body.gameObject.layer == UnitSides.PlayerLayer;
    }
}
