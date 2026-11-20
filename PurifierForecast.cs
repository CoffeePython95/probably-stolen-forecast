using System;

namespace ProductionForecast;

/// <summary>
/// Adds the water purifier's per-night purification capacity to its tooltip:
/// how much water (contaminant volume converted to water) it can purify at full
/// power, i.e. with maximally dirty water and the current module bonuses.
/// </summary>
internal static class PurifierForecast
{
    internal static void Render(RichTextBuilder builder, GameItem purifier)
    {
        if (purifier == null || !string.Equals(purifier.identifier, "water_purifier", StringComparison.Ordinal))
        {
            return;
        }

        if (purifier.IsTag("BROKEN_MACHINE_TAG"))
        {
            return;
        }

        // Mirrors MachinePurifier.PurifyContainer's budget at max dirtiness and
        // the 10 L volume cap.
        int perf = MachineryHelper.GetCurrentPerformanceBonus(purifier);
        double dirtBonus = MachinePurifier.GetDirtBonus(0);
        dirtBonus += (double)perf / 100.0;
        dirtBonus *= 1.25;

        long budgetUl = (long)((10000000L * 3L / 1000L + 25000L) * dirtBonus);
        string capacity = WaterScannerUIManager.FormatAmount((int)budgetUl);

        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Purifies up to " + capacity + " of water per night", ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
    }
}
