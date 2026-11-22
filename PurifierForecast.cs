using System;

namespace ProductionForecast;

/// <summary>
/// Adds the water purifier's per-night purification capacity to its tooltip:
/// the maximum volume of current tap water it can fully purify in one night,
/// given the current module bonuses and purity ceiling.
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

        long maxVolumeUl = ComputeMaxVolumeUl(purifier);
        string capacity = WaterScannerUIManager.FormatAmount((int)maxVolumeUl);
        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Purifies up to " + capacity + " of tapwater per night", ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
    }

    /// <summary>
    /// The maximum volume (µL) of current tap water the purifier can fully purify
    /// in one night, given its module bonuses and purity ceiling.
    /// </summary>
    internal static long ComputeMaxVolumeUl(GameItem purifier)
    {
        int perf = MachineryHelper.GetCurrentPerformanceBonus(purifier);
        int quality = MachineryHelper.GetCurrentQualityBonus(purifier);
        int purity = GetCurrentTapPurity();
        int cap = MachinePurifier.GetMaxPurityCap(quality);

        // Mirrors MachinePurifier.PurifyContainer:
        //   budget(V) = (min(V,10L)*0.003 + 25mL) * dirtBonus
        //   excess(V) = V * (cap - purity)/10000   (contaminants to strip)
        // Max purifiable volume is where budget(V) == excess(V).
        double dirtBonus = (MachinePurifier.GetDirtBonus(purity) + (double)perf / 100.0) * 1.25;
        double fractionToRemove = (cap - purity) / 10000.0;

        double maxVolumeUl;
        if (fractionToRemove <= 0.0)
        {
            // Already at or above the ceiling: nothing to remove.
            maxVolumeUl = 10000000.0;
        }
        else
        {
            double slope = 0.003 * dirtBonus;
            if (fractionToRemove <= slope)
            {
                // The budget grows faster than the contaminants; the 10 L cap applies.
                maxVolumeUl = 10000000.0;
            }
            else
            {
                maxVolumeUl = 25000.0 * dirtBonus / (fractionToRemove - slope);
                if (maxVolumeUl > 10000000.0)
                {
                    maxVolumeUl = 10000000.0;
                }
            }
        }

        return (long)maxVolumeUl;
    }

    internal static int GetCurrentTapPurity()
    {
        if (StoreStation.Instance == null || PlayerStore.Instance == null)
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
