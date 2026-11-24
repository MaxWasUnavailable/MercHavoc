using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>Map images turned by 180 degrees, as copies beside the game's own; only the last one is kept.</summary>
internal sealed class TurnedImage
{
    private Vector2 _size;
    private Sprite? _source;
    private Sprite? _turned;

    /// <summary><paramref name="image" /> turned about its own centre.</summary>
    public Sprite Of(Sprite image) => Of(image, image.textureRect.size);

    /// <summary>
    ///     <paramref name="image" />, at a pixel a unit, turned about the centre of a map of <paramref name="size" /> whose
    ///     bottom left corner is the image's.
    /// </summary>
    public Sprite Of(Sprite image, Vector2 size)
    {
        if (_turned != null && _source == image && _size == size)
            return _turned;
        if (_turned != null)
        {
            Object.Destroy(_turned.texture);
            Object.Destroy(_turned);
        }

        _source = image;
        _size = size;
        return _turned = Create(image, size);
    }

    // Drawn by the GPU: the game's images can't be read.
    private static Sprite Create(Sprite image, Vector2 size)
    {
        var rect = image.textureRect;
        var source = image.texture;
        int width = Mathf.RoundToInt(rect.width), height = Mathf.RoundToInt(rect.height);
        var scale = new Vector2(-rect.width / source.width, -rect.height / source.height);
        var offset = new Vector2((rect.x + size.x) / source.width, (rect.y + size.y) / source.height);

        var target = RenderTexture.GetTemporary(width, height, 0);
        var active = RenderTexture.active;
        try
        {
            Graphics.Blit(source, target, scale, offset);
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = $"{image.name} turned", filterMode = source.filterMode, wrapMode = TextureWrapMode.Clamp
            };
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply(false, true);
            var turned = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), image.pixelsPerUnit);
            turned.name = texture.name;
            return turned;
        }
        finally
        {
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
        }
    }
}
