using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.DevTools.Commands;

internal sealed class InvulnerableCommand : ICommand
{
    public string Name => "invulnerable";

    public string Usage => "[off | player]";

    public string Description =>
        "Makes the player's side take no health damage, or health damage again: every health handler whose vehicle's body is on the player's unit layer, or with player those of the player's unit alone. Sections still take damage.";

    public string Execute(IReadOnlyList<string> args)
    {
        var mode = args.Count == 0 ? "" : args[0].ToLowerInvariant();
        if (mode is not ("" or "off" or "player"))
            throw new CommandException($"Usage: {Name} {Usage}");

        var on = mode != "off";
        var handlers = Object.FindObjectsByType<HealthHandler>(FindObjectsSortMode.None)
            .Where(mode == "player" ? OfPlayerUnit : OnPlayerSide).ToList();
        foreach (var handler in handlers)
            handler.ToggleInvulnerable(on);
        return $"{(on ? "Invulnerable" : "Vulnerable")}: {handlers.Count} health handler(s){(mode == "player" ? " of the player's unit" : "")}";
    }

    private static bool OfPlayerUnit(HealthHandler handler)
    {
        var body = PlayerUnit.Body();
        return body != null && (handler.GetComponentInParent<Rigidbody2D>() == body || handler.GetComponentInChildren<Rigidbody2D>() == body);
    }

    private static bool OnPlayerSide(HealthHandler handler)
    {
        var body = handler.GetComponentInParent<Rigidbody2D>();
        if (body == null)
            body = handler.GetComponentInChildren<Rigidbody2D>();
        return body != null && body.gameObject.layer == UnitSides.PlayerLayer;
    }
}
