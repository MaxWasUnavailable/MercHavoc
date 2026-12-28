using System;
using System.Collections.Generic;
using System.Linq;
using FunkyCode;
using MercHavoc.Common.Units;
using MercHavoc.Core.Maps;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace MercHavoc.Plugin.Maps;

/// <summary>
///     Makes stretches of water (<see cref="MapWater" />) out of copies of the shell's rock: solid for units alone
///     (<see cref="MapLayers.Water" />), without a shadow, and drawn with ripples that glint, a shallow and a line along its edge.
/// </summary>
internal sealed class WaterSurface
{
    // A texture's pixels a unit and its width, which covers 64 units before it repeats.
    private const int PixelsPerUnit = 8;
    private const int TextureSize = 512;

    // Above everything painted on the ground, under what stands on it.
    private const int Order = 1000;

    private const float EdgeWidth = 0.5f;
    private const float ShallowWidth = 3f;

    private static readonly Color32 Deep = new(27, 58, 82, 255);
    private static readonly Color32 Ripple = new(38, 76, 102, 255);
    private static readonly Color32 Glint = new(120, 176, 196, 255);
    private static readonly Color32 Shallow = new(70, 124, 140, 90);
    private static readonly Color32 Edge = new(150, 186, 190, 255);

    private static SpriteShape? _surface;
    private static readonly List<SpriteShape> Glints = [];

    private readonly Material _material = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.name == "Sprite-Lit-Default") ??
                                          throw new InvalidOperationException("The scene has no material for water.");

    /// <summary>Makes <paramref name="water" />, whose outline <paramref name="draw" /> draws as a copy of the shell's rock.</summary>
    public void Build(MapWater water, Func<SpriteShapeController> draw)
    {
        var surface = Paint(draw(), _surface = _surface != null ? _surface : Profile("Water", 1, Deep, Ripple, 900, 5, 26), Order);
        var body = surface.GetComponent<PolygonCollider2D>();
        body.pathCount = 1;
        body.SetPath(0, Local(water.Points, surface.transform));
        surface.gameObject.layer = MapLayers.Water;

        while (Glints.Count < 2 || Glints.Any(g => g == null))
        {
            Glints.RemoveAll(g => g == null);
            Glints.Add(Profile("Water glints", 2 + Glints.Count, new Color32(Glint.r, Glint.g, Glint.b, 0), Glint, 150, 2, 9));
        }

        var glints = Glints.Select((profile, i) => Paint(draw(), profile, Order + 1 + i)).ToList();
        foreach (var glint in glints)
        {
            Object.DestroyImmediate(glint.GetComponent<PolygonCollider2D>());
            glint.transform.SetParent(surface.transform, true);
        }

        surface.gameObject.AddComponent<Shimmer>().Renderers = glints.Select(g => g.spriteShapeRenderer).ToArray();
        Border(surface.transform, water, ShallowWidth, Shallow, Order + 3);
        Border(surface.transform, water, EdgeWidth, Edge, Order + 4);
    }

    private SpriteShapeController Paint(SpriteShapeController shape, SpriteShape profile, int order)
    {
        if (shape.TryGetComponent<LightCollider2D>(out var occluder))
            Object.DestroyImmediate(occluder);
        shape.spriteShape = profile;
        shape.fillPixelsPerUnit = PixelsPerUnit;
        shape.worldSpaceUVs = true;
        var renderer = shape.spriteShapeRenderer;
        renderer.sharedMaterials = [_material, _material];
        renderer.color = Color.white;
        renderer.sortingLayerName = "Ground";
        renderer.sortingOrder = order;
        shape.RefreshSpriteShape();
        shape.BakeMesh().Complete();
        return shape;
    }

    // A line on the water's side of its edge.
    private void Border(Transform surface, MapWater water, float width, Color32 colour, int order)
    {
        var line = new GameObject("Edge").AddComponent<LineRenderer>();
        line.transform.SetParent(surface, false);
        line.useWorldSpace = false;
        line.alignment = LineAlignment.TransformZ;
        line.loop = true;
        line.widthMultiplier = width;
        line.sharedMaterial = _material;
        line.startColor = line.endColor = colour;
        line.sortingLayerName = "Ground";
        line.sortingOrder = order;
        var points = Local(water.Inset(width / 2), surface);
        line.positionCount = points.Length;
        line.SetPositions(points.Select(p => (Vector3)p).ToArray());
    }

    private static Vector2[] Local(IEnumerable<System.Numerics.Vector2> points, Transform surface) =>
        points.Select(p => (Vector2)surface.InverseTransformPoint(new Vector3(p.X, p.Y))).ToArray();

    // A fill of short dashes, the same each time, that repeats without a seam.
    private static SpriteShape Profile(string name, int seed, Color32 ground, Color32 dash, int dashes, int shortest, int longest)
    {
        var random = new Random(seed);
        var pixels = Enumerable.Repeat(ground, TextureSize * TextureSize).ToArray();
        for (var i = 0; i < dashes; i++)
        {
            int x = random.Next(TextureSize), y = random.Next(TextureSize), length = random.Next(shortest, longest + 1);
            for (var step = 0; step < length; step++)
                pixels[y * TextureSize + (x + step) % TextureSize] = dash;
        }

        var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var profile = ScriptableObject.CreateInstance<SpriteShape>();
        profile.name = name;
        profile.fillTexture = texture;
        return profile;
    }

    /// <summary>Fades the glints in and out by turns.</summary>
    private sealed class Shimmer : MonoBehaviour
    {
        private const float Period = 5f;

        public SpriteShapeRenderer[] Renderers = [];

        private void Update()
        {
            for (var i = 0; i < Renderers.Length; i++)
                Renderers[i].color = new Color(1, 1, 1, 0.5f + 0.5f * Mathf.Sin((Time.time / Period + (float)i / Renderers.Length) * 2 * Mathf.PI));
        }
    }
}
