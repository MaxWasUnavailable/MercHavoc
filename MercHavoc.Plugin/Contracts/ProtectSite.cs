using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     A site a protect objective builds: an object on the player's side (layer 6) with a <c>HealthHandler</c>, a
///     <c>HitHandler</c> that routes hits to it but takes no collision damage from units ramming it, and a box collider,
///     drawn with the game's industrial crate sprite where a scene has it loaded (the crates of "Destroy Cargo" objectives,
///     <c>Obj_Crate_Industrial_Medium</c>), else as a plain block. It is destroyed when its health runs out (<c>HealthHandler._deleteOnDeath</c>).
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._canTakeCollisionDamage))]
internal static class ProtectSite
{
    // The crate sprite and where the game draws it.
    private const string CrateSprite = "Crate_Industrial_Medium";
    private const string SortingLayer = "Objects";
    private const int SortingOrder = 550;

    // The size of the plain block, in world units, and its colour.
    private const float BlockSize = 6f;
    private static readonly Color BlockColour = new(0.55f, 0.6f, 0.5f);

    private static Sprite? _block;

    /// <summary>Builds a site named <paramref name="name" /> at <paramref name="position" /> with <paramref name="health" />.</summary>
    public static GameObject Build(string name, Vector3 position, float health)
    {
        var site = new GameObject(name) { layer = UnitSides.PlayerLayer };
        site.SetActive(false);
        site.transform.position = position;
        var renderer = site.AddComponent<SpriteRenderer>();
        var crate = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s.name == CrateSprite);
        renderer.sprite = crate != null ? crate : Block();
        if (crate == null)
            renderer.color = BlockColour;
        renderer.sortingLayerName = SortingLayer;
        renderer.sortingOrder = SortingOrder;
        site.AddComponent<BoxCollider2D>();
        var healthHandler = site.AddComponent<HealthHandler>();
        site.AddComponent<HitHandler>()._canTakeCollisionDamage = false;
        site.SetActive(true);
        healthHandler.SetHealth(health, health);
        return site;
    }

    // A white square BlockSize units wide.
    private static Sprite Block()
    {
        if (_block == null)
            _block = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(0.5f, 0.5f), Texture2D.whiteTexture.width / BlockSize);
        return _block;
    }
}
