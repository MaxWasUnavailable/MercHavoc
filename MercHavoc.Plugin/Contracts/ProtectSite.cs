using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using Pathfinding;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     A site a protect objective builds: an object on the player's side (layer 6) with a <c>HealthHandler</c>, a
///     <c>HitHandler</c> that routes hits to it but takes no collision damage from units ramming it, and a box collider
///     of the size of what is drawn, which units path round (<see cref="MapLayers.PathingObstacle" />). It is drawn with the
///     game's industrial crate sprite where a scene has it loaded (the crates of "Destroy Cargo" objectives,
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
        Fit(site.AddComponent<BoxCollider2D>(), renderer.sprite);
        AddObstacle(site, renderer.sprite);
        var healthHandler = site.AddComponent<HealthHandler>();
        site.AddComponent<HitHandler>()._canTakeCollisionDamage = false;
        site.SetActive(true);
        healthHandler.SetHealth(health, health);
        return site;
    }

    // Has the A* grids keep clear of the site while it stands: DynamicObstacle updates them there as it comes and goes.
    private static void AddObstacle(GameObject site, Sprite sprite)
    {
        var obstacle = new GameObject("Obstacle") { layer = MapLayers.PathingObstacle };
        obstacle.transform.SetParent(site.transform, false);
        Fit(obstacle.AddComponent<BoxCollider2D>(), sprite);
        obstacle.AddComponent<DynamicObstacle>();
    }

    // Sizes the box to the sprite's mesh, which leaves out the transparent margin its bounds take in.
    private static void Fit(BoxCollider2D box, Sprite sprite)
    {
        var drawn = new Bounds(sprite.vertices[0], Vector3.zero);
        foreach (var vertex in sprite.vertices)
            drawn.Encapsulate(vertex);
        box.offset = drawn.center;
        box.size = drawn.size;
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
