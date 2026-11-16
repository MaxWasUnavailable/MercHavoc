namespace MercHavoc.Common.Units;

/// <summary>The side a unit fights on.</summary>
public enum UnitSide
{
    /// <summary>The player's side: units on layer 6, their projectiles on layer 7.</summary>
    Player,

    /// <summary>The enemy side: units on layer 9, their projectiles on layer 10.</summary>
    Enemy
}

/// <summary>
///     The game's side layers. A unit's side is its object layer and the <c>LayerMask</c>s its components target, and a
///     projectile's side its own layer and masks; moving something to the other side swaps the unit layers 6 and 9 and the
///     projectile layers 7 and 10.
/// </summary>
public static class UnitSides
{
    /// <summary>The player side's unit layer.</summary>
    public const int PlayerLayer = 6;

    /// <summary>The player side's projectile layer.</summary>
    public const int PlayerProjectileLayer = 7;

    /// <summary>The enemy side's unit layer.</summary>
    public const int EnemyLayer = 9;

    /// <summary>The enemy side's projectile layer.</summary>
    public const int EnemyProjectileLayer = 10;

    private const int SideBits = (1 << PlayerLayer) | (1 << PlayerProjectileLayer) | (1 << EnemyLayer) | (1 << EnemyProjectileLayer);

    /// <summary>The layer <paramref name="side" />'s units are on.</summary>
    public static int Layer(this UnitSide side) => side == UnitSide.Player ? PlayerLayer : EnemyLayer;

    /// <summary>The layer of the units <paramref name="side" /> fights.</summary>
    public static int OpposingLayer(this UnitSide side) => side == UnitSide.Player ? EnemyLayer : PlayerLayer;

    /// <summary>The side whose units are on <paramref name="layer" />, or null for any other layer.</summary>
    public static UnitSide? OfLayer(int layer) => layer switch
    {
        PlayerLayer => UnitSide.Player,
        EnemyLayer => UnitSide.Enemy,
        _ => null
    };

    /// <summary>The layer on the other side of <paramref name="layer" />, or the layer itself if it has no side.</summary>
    public static int SwapLayer(int layer) => layer switch
    {
        PlayerLayer => EnemyLayer,
        EnemyLayer => PlayerLayer,
        PlayerProjectileLayer => EnemyProjectileLayer,
        EnemyProjectileLayer => PlayerProjectileLayer,
        _ => layer
    };

    /// <summary><paramref name="mask" /> with its side layers swapped.</summary>
    public static int SwapMask(int mask)
    {
        var result = mask & ~SideBits;
        for (var layer = 0; layer < 32; layer++)
            if ((SideBits & (1 << layer)) != 0 && (mask & (1 << layer)) != 0)
                result |= 1 << SwapLayer(layer);
        return result;
    }

    /// <summary>True if <paramref name="mask" /> includes a side layer.</summary>
    public static bool CarriesSide(int mask) => (mask & SideBits) != 0;
}
