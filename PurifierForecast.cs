using System;

namespace ProductionForecast;

/// <summary>
/// Adds the water purifier's per-night purification capacity to its tooltip,
/// assuming the quality of the player's current tap water and the current module
/// bonuses.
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

        // Mirrors MachinePurifier.PurifyContainer's budget, using the current tap
        // water purity as the dirtiness reference and the 10 L volume cap.
        int perf = MachineryHelper.GetCurrentPerformanceBonus(purifier);
        double dirtBonus = MachinePurifier.GetDirtBonus(GetCurrentTapPurity());
        dirtBonus += (double)perf / 100.0;
        dirtBonus *= 1.25;

        long budgetUl = (long)((10000000L * 3L / 1000L + 25000L) * dirtBonus);
        string capacity = WaterScannerUIManager.FormatAmount((int)budgetUl);

        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Purifies up to " + capacity + " of tapwater per night", ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
    }

    private static int GetCurrentTapPurity()
    {
        if (StoreStation.Instance == null)
        {
            return 8000;
        }

        if (NetworkUpgrade.IsUnlocked("RUSTWATER_TAP"))
        {
            return StoreStation.Instance.todayRustwaterPurity;
        }

        return StoreStation.Instance.todayGutterflowPurity;
    }
}
