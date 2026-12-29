using System;
using System.Collections.Generic;
using System.Linq;
using FunkyCode;
using ManagerData;
using MercHavoc.Core.Maps;
using UnityEngine;

namespace MercHavoc.Plugin.Maps;

/// <summary>
///     Builds the lamps of layouts (<see cref="MapLamp" />) as the game's own <c>FloorLight - Industrial</c>: a point light that a
///     <see cref="DistanceDisabler" /> puts out far from the camera, and a glowing bulb. It has no collider and no health, so
///     nothing hits it.
/// </summary>
internal static class GroundLamps
{
    private const string BulbSprite = "Circle";
    private const string GlowShader = "Shader Graphs/LitGlowShaderGraph";

    // The game's values, but for size and colour. The glow is that of its LitGlowMaterial, which the city scenes don't load.
    private const int LightLayer = 2;
    private const float Strength = 0.5f;
    private const float Brightness = 0.55f;
    private const float ShadowAngle = 5f;
    private const float Glow = 15f;
    private const float BulbScale = 0.2f;
    private const int BulbOrder = 21;

    // The bulb of an amber lamp; the game's lamps of other colours have a bulb in the colour of their light.
    private static readonly Color AmberBulb = new(0.753f, 0.584f, 0.216f, Brightness);

    private static readonly int Emission = Shader.PropertyToID("_EmissionMultiplier");

    private static Sprite? _bulb;
    private static Material? _glowing;
    private static GameData? _data;

    /// <summary>What the layout's lamps need that the game hasn't loaded.</summary>
    public static IEnumerable<string> Missing(MapLayout layout)
    {
        if (layout.Lamps.Count == 0)
            yield break;
        if (Bulb() == null)
            yield return $"sprite '{BulbSprite}' of a lamp";
        if (Glowing() == null)
            yield return $"shader '{GlowShader}' of a lamp";
    }

    /// <summary>Builds <paramref name="lamp" /> under <paramref name="parent" />.</summary>
    public static GameObject Build(MapLamp lamp, Transform parent)
    {
        var body = new GameObject(lamp.Id);
        body.SetActive(false);
        body.transform.SetParent(parent);
        body.transform.position = new Vector3(lamp.X, lamp.Y);
        ColorUtility.TryParseHtmlString(lamp.Colour, out var colour);
        colour.a = Brightness;

        var light = Child("Light 2D", body).AddComponent<Light2D>();
        (light.lightType, light.lightLayer, light.size, light.color) = (Light2D.LightType.Point, LightLayer, lamp.Size, colour);
        (light.lightStrength, light.outerAngle) = (Strength, ShadowAngle);
        light.meshMode.enable = false;

        var bulb = Child("Light Sprite", body).AddComponent<SpriteRenderer>();
        bulb.transform.localScale = Vector3.one * BulbScale;
        (bulb.sprite, bulb.sharedMaterial) = (Bulb(), Glowing());
        bulb.color = lamp.Colour.Equals(MapLamp.Amber, StringComparison.OrdinalIgnoreCase) ? AmberBulb : colour;
        (bulb.sortingLayerName, bulb.sortingOrder) = ("Ground", BulbOrder);

        var distance = body.AddComponent<DistanceDisabler>();
        (distance._gameData, distance._gameObjects) = (Data(), [light.gameObject]);
        body.SetActive(true);
        return body;
    }

    private static GameObject Child(string name, GameObject body)
    {
        var child = new GameObject(name);
        child.transform.SetParent(body.transform, false);
        return child;
    }

    // The game's own asset holds the camera's place. Vehicles under AI control have data of their own, without a name.
    private static GameData Data() => _data == null ? _data = Resources.FindObjectsOfTypeAll<GameData>().First(d => d.name.Length > 0) : _data;

    private static Sprite? Bulb() => _bulb == null ? _bulb = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s.name == BulbSprite) : _bulb;

    private static Material? Glowing()
    {
        if (_glowing == null && Shader.Find(GlowShader) is { } shader && shader != null)
        {
            _glowing = new Material(shader);
            _glowing.SetFloat(Emission, Glow);
        }

        return _glowing;
    }
}
