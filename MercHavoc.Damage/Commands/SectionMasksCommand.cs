using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using MercHavoc.Common.Commands;
using MercHavoc.Damage.Pictures;

namespace MercHavoc.Damage.Commands;

/// <summary>Shows a chassis's section masks over its pictures, or writes every chassis's pictures to files for drawing masks.</summary>
internal sealed class SectionMasksCommand : ICommand
{
    private static readonly string DumpDirectory = Path.Combine(Paths.ConfigPath, "MercHavoc", "dumps", "section-pictures");

    public string Name => "section-masks";

    public string Usage => "[<chassis>|next|off|dump]";

    public string Description =>
        "Shows the section masks of a chassis (its identifier or name) over its tile icon and builder drawing, with a tinted sample beside " +
        "each; 'next' shows the next loaded vehicle, 'off' hides the panel, 'dump' writes every vehicle's pictures as PNG files to " +
        "dumps/section-pictures/. Without arguments, lists how the masks fit each loaded vehicle.";

    public string Execute(IReadOnlyList<string> args)
    {
        var vehicles = MaskOverlay.Vehicles();
        if (vehicles.Count == 0)
            throw new CommandException("No vehicle items are loaded in this scene");

        var arg = args.Count == 0 ? "" : string.Join(" ", args);
        switch (arg.ToLowerInvariant())
        {
            case "":
                return string.Join("\n", vehicles.Select(v => $"{v.UnlockGuid} {v.ItemName}: {string.Join("; ", MaskOverlay.Describe(v))}"));
            case "off":
                MaskOverlay.Shown = null;
                return "Section mask panel hidden";
            case "dump":
                return Dump(vehicles);
            case "next":
                var index = MaskOverlay.Shown == null ? -1 : vehicles.FindIndex(v => v.UnlockGuid == MaskOverlay.Shown.UnlockGuid);
                return Show(vehicles[(index + 1) % vehicles.Count]);
        }

        var vehicle = vehicles.Find(v => string.Equals(v.UnlockGuid, arg, StringComparison.OrdinalIgnoreCase));
        if (vehicle == null)
            vehicle = vehicles.Find(v => string.Equals(v.ItemName, arg, StringComparison.OrdinalIgnoreCase));
        if (vehicle == null)
            throw new CommandException($"No loaded vehicle '{arg}'; 'section-masks' lists them");
        return Show(vehicle);
    }

    private static string Show(VehicleItemData vehicle)
    {
        MaskOverlay.Shown = vehicle;
        return $"Showing {vehicle.ItemName} ({vehicle.UnlockGuid}): {string.Join("; ", MaskOverlay.Describe(vehicle))}";
    }

    private static string Dump(List<VehicleItemData> vehicles)
    {
        Directory.CreateDirectory(DumpDirectory);
        var lines = new List<string>();
        foreach (var vehicle in vehicles)
        foreach (var (kind, picture) in MaskOverlay.Kinds(vehicle))
        {
            var pixels = picture == null ? null : SectionPictures.PixelsOf(picture);
            if (pixels == null)
            {
                lines.Add($"{vehicle.UnlockGuid}\t{vehicle.ItemName}\t{kind}\tunreadable");
                continue;
            }

            int width = (int)picture!.rect.width, height = (int)picture.rect.height;
            var file = $"{vehicle.UnlockGuid.Replace(':', '_')}-{kind.ToString().ToLowerInvariant()}.png";
            File.WriteAllBytes(Path.Combine(DumpDirectory, file), SpritePixels.Png(pixels, width, height));
            lines.Add($"{vehicle.UnlockGuid}\t{vehicle.ItemName}\t{kind}\t{width}x{height}\t{file}");
        }

        File.WriteAllLines(Path.Combine(DumpDirectory, "index.tsv"), lines);
        return $"Wrote the pictures of {vehicles.Count} vehicles to {DumpDirectory}";
    }
}
