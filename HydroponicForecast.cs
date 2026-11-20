using System;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// Forecast for the hydroponic machine: growth progress after the night, water
/// amount/quality changes, the real mineral content of the water, and the
/// quality/performance/efficiency breakpoints.
/// </summary>
internal static class HydroponicForecast
{
    internal static void Render(RichTextBuilder builder, GameItem hydro)
    {
        if (hydro == null || !hydro.identifier.Equals("hydroponic"))
        {
            return;
        }

        GameItem seed = MachineHydroponic.GetInputSlot(hydro)?.childItem;
        GameItem water = MachineHydroponic.GetWaterSlotItem(hydro);

        int speed = hydro.GetTagReadonly("CURRENT_PROCESSING_SPEED_TAG").GetInt();
        int baseSpeed = hydro.GetTagReadonly("BASE_PROCESSING_SPEED_TAG").GetInt();
        int perf = MachineryHelper.GetCurrentPerformanceBonus(hydro);
        int quality = MachineryHelper.GetCurrentQualityBonus(hydro);
        int powerBonus = hydro.GetTagReadonly("TOTAL_PERCENTAGE_POWER_BONUS_INT").GetInt();
        int powerUsage = MachineryHelper.GetMachinePowerUsage(hydro);
        int basePower = hydro.GetTagReadonly("MACHINERY_DRAWN_POWER_BASE").GetInt();
        int qualityRatio = hydro.GetTagReadonly("MACHINE_QUALITY_RATIO_INT").GetInt();
        int perfRatio = hydro.GetTagReadonly("MACHINE_PERFORMANCE_RATIO_INT").GetInt();

        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Forecast", ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan, bold: true);

        if (seed == null)
        {
            builder.AddLine("- Awaiting seed.", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
            RenderThresholds(builder, quality, adjustedQuality(quality, qualityRatio), qualityRatio, perf, speed, perfRatio, baseSpeed, powerBonus, powerUsage, basePower);
            return;
        }

        int required = HydroponicHelper.GetRequiredProgress(seed);
        int current = seed.IsTag("GROWING_PROGRESS") ? seed.GetTagReadonly("GROWING_PROGRESS").GetInt() : 0;
        int waterUseMl = HydroponicHelper.GetWaterUsePerCycle(seed);

        bool hasPower = MachineHelper.CanPower(hydro);
        bool hasWater = water != null && WaterHelper.GetCurrentCapacityML(water) >= waterUseMl;

        if (!hasPower)
        {
            builder.AddLine("- No power: the plant will not grow tonight.", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
        }

        if (water == null)
        {
            builder.AddLine("- Insert water to grow.", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
        }
        else if (!hasWater)
        {
            builder.AddLine("- Not enough water (" + WaterHelper.GetCurrentCapacityML(water) + " ml, needs " + waterUseMl + " ml).", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
        }

        bool canGrow = hasPower && hasWater;

        // Growth progress after one night.
        if (canGrow)
        {
            int after = Mathf.Min(current + speed, required);
            int nightsLeft = required > after
                ? Mathf.CeilToInt((float)(required - current) / Mathf.Max(1, speed))
                : 0;

            builder.AddLine(
                "Progress: " + current + "/" + required + " → " + after + "/" + required + " (" + ProgressNote(after, required, nightsLeft) + ")",
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightGreen);
        }
        else
        {
            builder.AddLine(
                "Progress: " + current + "/" + required + " (stalled)",
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightGreen);
        }

        // Water amount, purity and real mineral content.
        if (water != null)
        {
            int waterParts = water.GetTagReadonly(Liquid.GetCurrentPartFromId("water")).GetInt();
            int mineralParts = water.GetTagReadonly(Liquid.GetCurrentPartFromId("mineral")).GetInt();
            int totalParts = WaterHelper.GetTotalVolume(water);

            int mineralUse = HydroponicHelper.GetMineralUseRate(seed);
            int removedMineral = canGrow ? Mathf.Min(mineralParts, mineralUse * speed) : 0;

            int waterMlNow = totalParts / 1000;
            int waterMlAfter = canGrow
                ? Mathf.Max(0, (totalParts - removedMineral - waterUseMl * 1000) / 1000)
                : waterMlNow;

            int purityNow = WaterHelper.GetWaterPurity(water);
            int purityAfter = canGrow && totalParts - removedMineral > 0
                ? (int)((long)waterParts * 10000L / (totalParts - removedMineral))
                : purityNow;

            int mineralNow = WaterHelper.GetContaminantPercentage(water, "mineral");
            int mineralAfter = canGrow && waterParts > 0
                ? (int)((long)(mineralParts - removedMineral) * 10000L / waterParts)
                : mineralNow;

            builder.AddLine(
                "Water: " + waterMlNow + " ml → " + waterMlAfter + " ml (uses " + waterUseMl + " ml/night)",
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightCyan);

            builder.AddLine(
                "Water purity: " + Percent(purityNow) + " → " + Percent(purityAfter),
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightCyan);

            if (Settings.WaterTesting && mineralParts > 0)
            {
                builder.AddLine(
                    "Mineral (of water only): " + Percent(mineralNow) + " → " + Percent(mineralAfter),
                    ignoreEmpty: true,
                    RenderHandler.ColorPalette.LightYellow);
            }
        }

        RenderThresholds(builder, quality, adjustedQuality(quality, qualityRatio), qualityRatio, perf, speed, perfRatio, baseSpeed, powerBonus, powerUsage, basePower);
    }

    private static void RenderThresholds(
        RichTextBuilder builder,
        int quality,
        int adjustedQuality,
        int qualityRatio,
        int perf,
        int speed,
        int perfRatio,
        int baseSpeed,
        int powerBonus,
        int powerUsage,
        int basePower)
    {
        builder.AddLine(
            "Quality +" + quality + "% → +" + adjustedQuality + "% harvest (next +1% at +" + ((adjustedQuality + 1) * qualityRatio) + "%)",
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightCyan);

        int nextSpeedAt = NextSpeedThreshold(baseSpeed, speed, perfRatio);
        builder.AddLine(
            "Performance +" + perf + "% → " + speed + "/night (next +1 at +" + nextSpeedAt + "%)",
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightCyan);

        int nextPowerAt = Mathf.CeilToInt(100f / Mathf.Max(1, basePower));
        builder.AddLine(
            "Efficiency +" + powerBonus + "% → " + powerUsage + " power (base " + basePower + "; -1 power at +" + nextPowerAt + "%)",
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightCyan);
    }

    private static int adjustedQuality(int quality, int qualityRatio)
    {
        return qualityRatio > 0 ? quality / qualityRatio : 0;
    }

    private static string ProgressNote(int after, int required, int nightsLeft)
    {
        if (after >= required)
        {
            return "harvest tonight";
        }

        return nightsLeft + " night" + (nightsLeft == 1 ? "" : "s") + " left";
    }

    private static int NextSpeedThreshold(int baseSpeed, int currentSpeed, int perfRatio)
    {
        if (perfRatio <= 0 || baseSpeed <= 0)
        {
            return 100;
        }

        // speed = base + base*perf/ratio/100  =>  perf = (speed+1-base)*ratio*100/base
        return Mathf.CeilToInt((float)(currentSpeed + 1 - baseSpeed) * perfRatio * 100f / baseSpeed);
    }

    private static string Percent(int basisPoints)
    {
        return (basisPoints / 100.0).ToString("F2") + "%";
    }
}
