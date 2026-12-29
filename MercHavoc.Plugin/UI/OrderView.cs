using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>Where the mission's world is on the reference screen of the HUD (<see cref="MenuStyle.Begin" />).</summary>
internal interface IOrderView
{
    /// <summary>The point of the reference screen at <paramref name="world" />.</summary>
    Vector2 Of(Vector2 world);

    /// <summary>The point of the world at <paramref name="point" /> of the reference screen.</summary>
    Vector2 World(Vector2 point);

    /// <summary><paramref name="distance" /> of the world on the reference screen.</summary>
    float Length(float distance);
}

/// <summary>The world as the <paramref name="camera" /> shows it.</summary>
internal sealed class HudView(Camera camera) : IOrderView
{
    private readonly float _scale = Screen.height / MenuStyle.ReferenceHeight;

    /// <inheritdoc />
    public Vector2 Of(Vector2 world)
    {
        var screen = camera.WorldToScreenPoint(world);
        return new Vector2(screen.x / _scale, (Screen.height - screen.y) / _scale);
    }

    /// <inheritdoc />
    public Vector2 World(Vector2 point) => camera.ScreenToWorldPoint(new Vector3(point.x * _scale, Screen.height - point.y * _scale));

    /// <inheritdoc />
    public float Length(float distance) => distance * MenuStyle.ReferenceHeight / (2 * camera.orthographicSize);
}

/// <summary>The world as the open tac map shows it: its picture has the world's origin at the bottom left.</summary>
/// <param name="map">The map's picture on the reference screen.</param>
/// <param name="width">The width of the world on it.</param>
/// <param name="legend">The map's legend.</param>
internal sealed class MapView(ScreenBox map, float width, ScreenBox legend) : IOrderView
{
    // How far beside a mark the pointer may be, on the reference screen.
    private const float Slack = 8f;

    private readonly float _scale = (float)map.Width / width;

    /// <summary>The legend on the reference screen.</summary>
    public ScreenBox Legend => legend;

    /// <summary>How far beside a mark a spot may be, in the world.</summary>
    public float Reach => Slack / _scale;

    /// <summary>True if <paramref name="point" /> of the reference screen is on the map's picture.</summary>
    public bool IsOnMap(Vector2 point) => map.Contains(point.x, point.y);

    /// <summary>True if <paramref name="point" /> of the reference screen is on the map's window, its header and legend included.</summary>
    public bool Covers(Vector2 point) =>
        legend.Contains(point.x, point.y) || new ScreenBox(map.X, map.Y - TacMapLayout.HeaderHeight, map.Width, map.Height + TacMapLayout.HeaderHeight).Contains(point.x, point.y);

    /// <summary>The point of the reference screen at <paramref name="world" />, on the map's edge for one beyond it.</summary>
    public Vector2 Of(Vector2 world) => new(
        Mathf.Clamp((float)map.X + world.x * _scale, (float)map.X, (float)map.Right),
        Mathf.Clamp((float)map.Bottom - world.y * _scale, (float)map.Y, (float)map.Bottom));

    /// <inheritdoc />
    public Vector2 World(Vector2 point) => new((point.x - (float)map.X) / _scale, ((float)map.Bottom - point.y) / _scale);

    /// <inheritdoc />
    public float Length(float distance) => distance * _scale;

    /// <inheritdoc />
    public override string ToString() => $"map {map.X:0},{map.Y:0} {map.Width:0}x{map.Height:0} at {_scale:0.##} px a unit, legend {legend.X:0},{legend.Y:0} {legend.Width:0}x{legend.Height:0}";
}
