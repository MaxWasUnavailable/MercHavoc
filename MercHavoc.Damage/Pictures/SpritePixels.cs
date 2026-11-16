using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Damage.Pictures;

/// <summary>
///     Reads a sprite's pixels and makes sprites from pixels. The game's sprite textures are not readable from the CPU, so
///     the texture is drawn into a render texture and read back from there.
/// </summary>
internal static class SpritePixels
{
    /// <summary>
    ///     The RGBA32 pixels of <paramref name="sprite" />'s rect, row by row from the bottom, or null for a sprite packed
    ///     in a way that can't be read back (tightly or rotated in an atlas).
    /// </summary>
    public static byte[]? Read(Sprite sprite)
    {
        Rect textureRect;
        try
        {
            if (sprite.packed && (sprite.packingMode == SpritePackingMode.Tight || sprite.packingRotation != SpritePackingRotation.None))
                return null;
            textureRect = sprite.textureRect;
        }
        catch (Exception)
        {
            return null;
        }

        int width = (int)sprite.rect.width, height = (int)sprite.rect.height;
        var texture = sprite.texture;
        var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
        var previous = RenderTexture.active;
        var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            // A sprite trimmed in its atlas keeps its transparent margin out of the texture: the rest of the rect stays clear.
            copy.SetPixels32(new Color32[width * height]);
            var offset = sprite.textureRectOffset;
            copy.ReadPixels(textureRect, Mathf.RoundToInt(offset.x), Mathf.RoundToInt(offset.y));
            copy.Apply();
            return copy.GetRawTextureData();
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(copy);
        }
    }

    /// <summary>A sprite of <paramref name="pixels" /> (as <see cref="Read" /> gives them) shaped like <paramref name="original" />.</summary>
    public static Sprite Create(Sprite original, byte[] pixels, string name)
    {
        var rect = original.rect;
        var texture = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = original.texture.filterMode,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.LoadRawTextureData(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, rect.width, rect.height), original.pivot / rect.size, original.pixelsPerUnit, 0,
            SpriteMeshType.FullRect, original.border);
        sprite.name = name;
        return sprite;
    }

    /// <summary>A PNG of <paramref name="pixels" /> (as <see cref="Read" /> gives them), <paramref name="width" /> by <paramref name="height" />.</summary>
    public static byte[] Png(byte[] pixels, int width, int height)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            texture.LoadRawTextureData(pixels);
            texture.Apply();
            return texture.EncodeToPNG();
        }
        finally
        {
            Object.Destroy(texture);
        }
    }
}
