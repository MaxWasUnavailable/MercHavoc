using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.DevTools.Dumps;
using Newtonsoft.Json.Linq;

namespace MercHavoc.DevTools.Commands;

internal sealed class DumpItemsCommand : ICommand
{
    public string Name => "dump-items";

    public string Usage => "";

    public string Description => "Writes all loaded items (vehicles, equipment, modules) with their stats to dumps/items.json.";

    public string Execute(IReadOnlyList<string> args)
    {
        var catalog = new ItemCatalog();
        if (catalog.Items.Count == 0)
            throw new CommandException("No items are loaded in this scene");

        var items = DumpFile.ToArray(catalog.Items.Select(catalog.Describe));
        return DumpFile.Write("items", "items", items.Count, new JObject { ["items"] = items }) + catalog.ResearchNote;
    }
}
