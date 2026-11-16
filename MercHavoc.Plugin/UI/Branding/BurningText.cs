using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.UI.Branding;

/// <summary>
///     Animates a word as if it were burning. Each letter of the fire text runs from a hot yellow-orange at its base to
///     red at its top, flickers on its own noise and has its top edge licked sideways like heat haze; a soft orange glow
///     behind the letters pulses. The charred copy behind it is a black, soft-edged version of the word that darkens the
///     logo underneath. Square embers rise off the letters, drift, cool from yellow to red and fade. Uses unscaled time,
///     so it keeps burning while the game is paused.
/// </summary>
internal sealed class BurningText : MonoBehaviour
{
    private const int MaxEmbers = 40;
    private const float EmbersPerSecond = 18f;

    // The letters' size against the stamp's rect: nearly its width, and taller than it so they cover the word below.
    private const float WidthShare = 0.9f;
    private const float HeightShare = 1.35f;

    private static readonly Color32 HotBase = new(255, 238, 150, 255);
    private static readonly Color32 WarmBase = new(255, 156, 32, 255);
    private static readonly Color32 HotTop = new(226, 52, 12, 255);
    private static readonly Color32 CoolTop = new(120, 12, 4, 255);
    private static readonly Color Glow = new(1f, 0.33f, 0.04f, 1f);

    private readonly List<Ember> _embers = [];
    private TMP_Text _fire = null!;
    private TMP_Text _charred = null!;
    private RectTransform _emberArea = null!;
    private Material _fireMaterial = null!;
    private Material _charMaterial = null!;
    private float _spawnDebt;
    private Vector2 _fittedSize;

    public void Initialize(TMP_Text fire, TMP_Text charred, RectTransform emberArea)
    {
        _fire = fire;
        _charred = charred;
        _emberArea = emberArea;

        charred.color = new Color(0.06f, 0.03f, 0.02f, 0.95f);
        _charMaterial = charred.fontMaterial;
        _charMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.3f);
        _charMaterial.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        _charMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.03f, 0.01f, 0f, 0.85f));
        _charMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.8f);
        _charMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.5f);
        charred.UpdateMeshPadding();

        _fireMaterial = fire.fontMaterial;
        _fireMaterial.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        _fireMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
        _fireMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.6f);
        fire.UpdateMeshPadding();

        for (var i = 0; i < MaxEmbers; i++)
            _embers.Add(new Ember(emberArea));
    }

    private void LateUpdate()
    {
        try
        {
            var time = Time.unscaledTime;
            Fit();
            AnimateLetters(time);
            _fireMaterial.SetColor(ShaderUtilities.ID_UnderlayColor,
                Glow with { a = 0.3f + 0.35f * Mathf.PerlinNoise(time * 4f, 0.5f) });
            AnimateEmbers(Time.unscaledDeltaTime);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"{MenuBranding.FeatureName}: the burning stamp stopped animating", e);
            enabled = false;
        }
    }

    // The font materials are instances made for this stamp.
    private void OnDestroy()
    {
        if (_fireMaterial != null)
            Destroy(_fireMaterial);
        if (_charMaterial != null)
            Destroy(_charMaterial);
    }

    // Sizes the letters to fill the stamp's rect, which follows the logo's layout.
    private void Fit()
    {
        var size = _fire.rectTransform.rect.size;
        if (size.x <= 0f || size.y <= 0f || size == _fittedSize)
            return;

        _fittedSize = size;
        _fire.fontSize = 100f;
        _fire.ForceMeshUpdate();
        var letters = _fire.textBounds.size;
        _fire.fontSize = _charred.fontSize = 100f * Mathf.Min(size.x * WidthShare / letters.x, size.y * HeightShare / letters.y);
    }

    private void AnimateLetters(float time)
    {
        _fire.ForceMeshUpdate();
        var info = _fire.textInfo;
        for (var i = 0; i < info.characterCount; i++)
        {
            var character = info.characterInfo[i];
            if (!character.isVisible)
                continue;

            var mesh = info.meshInfo[character.materialReferenceIndex];
            var v = character.vertexIndex;
            var heat = Mathf.PerlinNoise(time * 7f + i * 3.7f, i * 1.3f);
            var baseColor = Color32.Lerp(WarmBase, HotBase, heat);
            var topColor = Color32.Lerp(CoolTop, HotTop, heat);
            // Quad vertices: 0 bottom left, 1 top left, 2 top right, 3 bottom right.
            mesh.colors32[v] = mesh.colors32[v + 3] = baseColor;
            mesh.colors32[v + 1] = mesh.colors32[v + 2] = topColor;

            var height = character.topRight.y - character.bottomLeft.y;
            var lick = new Vector3(
                (Mathf.PerlinNoise(time * 3f + i * 5.1f, 2.5f) - 0.5f) * height * 0.12f,
                (Mathf.PerlinNoise(time * 5f + i * 2.3f, 7.5f) - 0.5f) * height * 0.08f);
            mesh.vertices[v + 1] += lick;
            mesh.vertices[v + 2] += lick;
        }

        _fire.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32 | TMP_VertexDataUpdateFlags.Vertices);
    }

    private void AnimateEmbers(float deltaTime)
    {
        var bounds = _fire.textBounds;
        _spawnDebt += deltaTime * EmbersPerSecond;
        foreach (var ember in _embers)
        {
            if (ember.Alive)
                ember.Update(deltaTime);
            else if (_spawnDebt >= 1f && bounds.size.x > 0)
            {
                _spawnDebt -= 1f;
                ember.Spawn(SpawnPoint(bounds), bounds.size.y);
            }
        }

        _spawnDebt = Mathf.Min(_spawnDebt, 1f);
    }

    // A random point on the letters, in the ember area's space (the letters are tilted, the embers rise straight up).
    private Vector2 SpawnPoint(Bounds bounds)
    {
        var local = new Vector3(
            Random.Range(bounds.min.x, bounds.max.x),
            Random.Range(bounds.min.y, bounds.min.y + bounds.size.y * 0.8f));
        return _emberArea.InverseTransformPoint(_fire.transform.TransformPoint(local));
    }

    private sealed class Ember
    {
        private readonly Image _image;
        private Vector2 _position;
        private Vector2 _velocity;
        private float _age;
        private float _life;
        private float _size;
        private float _sway;

        public Ember(Transform parent)
        {
            var go = new GameObject("Ember", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            _image = go.AddComponent<Image>();
            _image.raycastTarget = false;
            go.SetActive(false);
        }

        public bool Alive => _age < _life;

        public void Spawn(Vector2 position, float wordHeight)
        {
            _position = position;
            _velocity = new Vector2(Random.Range(-0.15f, 0.15f), Random.Range(0.35f, 0.8f)) * wordHeight;
            _age = 0f;
            _life = Random.Range(0.9f, 2f);
            _size = Mathf.Max(2f, Mathf.Round(wordHeight * Random.Range(0.04f, 0.08f)));
            _sway = Random.Range(0f, 10f);
            _image.gameObject.SetActive(true);
            Update(0f);
        }

        public void Update(float deltaTime)
        {
            _age += deltaTime;
            if (!Alive)
            {
                _image.gameObject.SetActive(false);
                return;
            }

            var t = _age / _life;
            _velocity.x += Mathf.Sin(_sway + _age * 4f) * _velocity.y * 0.6f * deltaTime;
            _position += _velocity * deltaTime;

            var rect = _image.rectTransform;
            rect.anchoredPosition = new Vector2(Mathf.Round(_position.x), Mathf.Round(_position.y));
            var size = Mathf.Max(1f, Mathf.Round(_size * (1f - 0.6f * t)));
            rect.sizeDelta = new Vector2(size, size);
            var color = t < 0.4f
                ? Color.Lerp(HotBase, WarmBase, t / 0.4f)
                : Color.Lerp(WarmBase, CoolTop, (t - 0.4f) / 0.6f);
            color.a = 1f - t * t;
            _image.color = color;
        }
    }
}
