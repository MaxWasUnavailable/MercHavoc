using MercHavoc.Common.Logging;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     Turns vanilla progression off in merc mode: no unlock gating, no vanilla resources and no research or
///     resource UI. The reward side lives in the reward and inventory patches.
/// </summary>
internal static class VanillaProgression
{
    internal static void Initialize(ILogger logger)
    {
        VanillaUnlocks.Initialize(logger);
        VanillaProgressionUi.Initialize(logger);
    }
}
