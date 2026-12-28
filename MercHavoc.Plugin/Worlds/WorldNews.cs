using System.Collections.Generic;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Plugin.Worlds;

/// <summary>What the news panel of the strategic map shows; it is hidden while there is none.</summary>
internal static class WorldNews
{
    /// <summary>What happened and on which day, newest first.</summary>
    public static IReadOnlyList<(CalendarDate Day, string Text)> Lines => [];
}
