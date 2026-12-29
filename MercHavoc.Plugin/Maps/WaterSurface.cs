using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FunkyCode;
using MercHavoc.Common.Units;
using MercHavoc.Core.Maps;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Maps;

/// <summary>
///     Makes stretches of water (<see cref="MapWater" />): solid for units alone (<see cref="MapLayers.Water" />), without a
///     shadow, and drawn as dark water whose waves glint where light falls on it.
/// </summary>
/// <remarks>
///     The glints are three patterns of waves that drift against each other, multiplied on the screen, and then multiplied by
///     the scene's light twice. The game multiplies everything on the ground by its light once more, so lamps, headlights and
///     fire break up on the waves and the night leaves next to nothing. The colour of the water is added after that.
/// </remarks>
internal sealed class WaterSurface
{
    // Above everything painted on the ground, under what stands on it.
    private const int Order = 1000;

    // The gusts' pattern is stretched, so what repeats of it and of the waves never falls together.
    private const float GustWidth = 150f;

    // How bright the crests are before the light dims them.
    private static readonly Color Crest = new(3.4f, 3.8f, 3.9f);
    private static readonly Color Deep = new Color32(25, 57, 72, 255);

    private static Texture2D? _ripples;
    private static Texture2D? _swell;
    private static Texture2D? _gusts;
    private static Texture2D? _deep;

    private readonly Shader _plain = Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
    private readonly Shader _multiply = Find("Light2D/Internal/Multiply");
    private readonly Shader _add = Find("Legacy Shaders/Particles/Additive");

    public WaterSurface()
    {
        if (_ripples != null && _swell != null && _gusts != null && _deep != null)
            return;
        WaveField ripples = new(1, 150, 0.7f, 2.4f, 88, 17), swell = new(2, 110, 1, 4.2f, 100, 22), gusts = new(3, 26, 16, 64, 75, 40), body = new(6, 80, 1.6f, 7, 92, 16);
        _ripples = Pattern("Water ripples", FilterMode.Point, (x, y) => Color.white * Mathf.Lerp(0.02f, 1, WaterShore.Smooth(0, 2.9f, ripples[x, y])));
        _swell = Pattern("Water swell", FilterMode.Bilinear, (x, y) => Color.white * Mathf.Lerp(0.03f, 1, WaterShore.Smooth(-0.5f, 2.4f, swell[x, y])));
        _gusts = Pattern("Water gusts", FilterMode.Bilinear, (x, y) => Color.white * Mathf.Lerp(0.22f, 1, WaterShore.Smooth(-1.1f, 1.5f, gusts[x, y])));
        _deep = Pattern("Water", FilterMode.Point, (x, y) => Deep * (1 + 0.12f * Mathf.Clamp(gusts[x, y], -2, 2) + 0.12f * body[x, y] + 0.05f * Grain(x, y)));
    }

    /// <summary>Makes <paramref name="water" /> on a map of the size, under <paramref name="map" />.</summary>
    public void Build(MapWater water, Transform map, int width, int height)
    {
        var host = new GameObject(water.Id) { layer = MapLayers.Water };
        host.transform.SetParent(map, false);
        var body = host.AddComponent<PolygonCollider2D>();
        body.pathCount = 1;
        body.SetPath(0, water.Points.Select(p => (Vector2)host.transform.InverseTransformPoint(new Vector3(p.X, p.Y))).ToArray());
        var shape = body.CreateMesh(false, false);
        if (shape == null)
            throw new InvalidOperationException($"The outline of water '{water.Id}' can't be filled.");

        var motion = host.AddComponent<Motion>();
        motion.Drift(Layer(host, "Ripples", shape, _plain, _ripples, Order, Crest), WaveField.Width, new Vector2(0.4f, 0.28f));
        motion.Drift(Layer(host, "Swell", shape, _multiply, _swell, Order + 1, Color.white), WaveField.Width, new Vector2(-0.3f, 0.2f));
        motion.Drift(Layer(host, "Gusts", shape, _multiply, _gusts, Order + 2, Color.white), GustWidth, new Vector2(0.5f, -0.3f));
        motion.Light(Layer(host, "Light", shape, _multiply, null, Order + 3, Color.white));
        motion.Light(Layer(host, "Light", shape, _multiply, null, Order + 4, Color.white));
        motion.Drift(Layer(host, "Deep", shape, _add, _deep, Order + 5, Color.white), WaveField.Width, new Vector2(0.05f, 0.1f));
        Object.Destroy(shape);

        var shore = new WaterShore(water);
        var tiles = shore.Tiles(width, height).ToArray();
        var pixels = new byte[tiles.Length][];
        Parallel.For(0, tiles.Length, i => pixels[i] = shore.Paint(tiles[i].Column, tiles[i].Row));
        for (var i = 0; i < tiles.Length; i++)
        {
            var texture = new Texture2D(WaterShore.TilePixels, WaterShore.TilePixels, TextureFormat.RGBA32, true) { name = "Shore", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            texture.SetPixelData(pixels[i], 0);
            texture.Apply(true, true);
            motion.Own(texture);
            var low = new Vector3(tiles[i].Column, tiles[i].Row) * WaterShore.TileWidth;
            Vector3 across = Vector3.right * WaterShore.TileWidth, up = Vector3.up * WaterShore.TileWidth;
            var quad = new Mesh { vertices = [low, low + across, low + across + up, low + up], uv = [Vector2.zero, Vector2.right, Vector2.one, Vector2.up], triangles = [0, 2, 1, 0, 3, 2] };
            motion.Own(Layer(host, "Shore", quad, _plain, texture, Order + 6, Color.white));
            Object.Destroy(quad);
        }
    }

    private static Shader Find(string name)
    {
        var shader = Shader.Find(name);
        return shader != null ? shader : throw new InvalidOperationException($"The game has no shader '{name}' for water.");
    }

    // A layer of its own mesh and material, coloured by its corners.
    private static MeshRenderer Layer(GameObject host, string name, Mesh shape, Shader shader, Texture? texture, int order, Color colour)
    {
        var layer = new GameObject(name);
        layer.transform.SetParent(host.transform, false);
        var mesh = Object.Instantiate(shape);
        mesh.colors = Enumerable.Repeat(colour, mesh.vertexCount).ToArray();
        layer.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = layer.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = new Material(shader) { mainTexture = texture };
        renderer.sortingLayerName = "Ground";
        renderer.sortingOrder = order;
        return renderer;
    }

    private static Texture2D Pattern(string name, FilterMode filter, Func<int, int, Color> paint)
    {
        var pixels = new Color32[WaveField.Size * WaveField.Size];
        Parallel.For(0, WaveField.Size, y =>
        {
            for (var x = 0; x < WaveField.Size; x++)
            {
                var colour = paint(x, y);
                colour.a = 1;
                pixels[y * WaveField.Size + x] = colour;
            }
        });
        var texture = new Texture2D(WaveField.Size, WaveField.Size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = filter, hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    // A value between -1 and 1 that differs from pixel to pixel.
    private static float Grain(int x, int y)
    {
        var hash = (uint)(x * 374761393 + y * 668265263);
        hash = (hash ^ (hash >> 13)) * 1274126177;
        return ((hash ^ (hash >> 16)) & 0xFFFF) / 32767.5f - 1;
    }

    /// <summary>Moves the patterns of a stretch of water, lays the scene's light on it, and clears away what was made for it.</summary>
    private sealed class Motion : MonoBehaviour
    {
        private readonly List<(Mesh Mesh, Vector3[] Points, Vector2[] Uv, float Width, Vector2 Speed)> _drifting = [];
        private readonly List<(Mesh Mesh, Vector3[] Points, Vector2[] Uv, Material Material)> _lit = [];
        private readonly List<Object> _made = [];

        public void Drift(MeshRenderer layer, float width, Vector2 speed)
        {
            var mesh = Own(layer);
            _drifting.Add((mesh, mesh.vertices, new Vector2[mesh.vertexCount], width, speed));
        }

        public void Light(MeshRenderer layer)
        {
            var mesh = Own(layer);
            layer.sharedMaterial.mainTexture = Texture2D.blackTexture;
            _lit.Add((mesh, mesh.vertices, new Vector2[mesh.vertexCount], layer.sharedMaterial));
        }

        public Mesh Own(MeshRenderer layer)
        {
            var mesh = layer.GetComponent<MeshFilter>().sharedMesh;
            _made.Add(mesh);
            _made.Add(layer.sharedMaterial);
            return mesh;
        }

        public void Own(Texture2D texture) => _made.Add(texture);

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += LayLight;

        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= LayLight;

        private void OnDestroy() => _made.ForEach(Destroy);

        private void LateUpdate()
        {
            foreach (var (mesh, points, uv, width, speed) in _drifting)
            {
                var way = speed * Time.time;
                for (var i = 0; i < points.Length; i++)
                    uv[i] = ((Vector2)points[i] + way) / width;
                mesh.uv = uv;
            }
        }

        // The game draws its light into a picture of what the camera sees.
        private void LayLight(ScriptableRenderContext context, Camera view)
        {
            LightMainBuffer2D? light = null;
            foreach (var buffer in LightMainBuffer2D.List)
                if (!buffer.sceneView && buffer.cameraSettings.GetCamera() == view)
                    light = buffer;
            if (light?.renderTexture == null)
                return;
            foreach (var (mesh, points, uv, material) in _lit)
            {
                material.mainTexture = light.renderTexture.renderTexture;
                for (var i = 0; i < points.Length; i++)
                    uv[i] = view.WorldToViewportPoint(transform.TransformPoint(points[i]));
                mesh.uv = uv;
            }
        }
    }
}
