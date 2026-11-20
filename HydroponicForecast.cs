using System;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// Forecast for the hydroponic machine: water usage and quality changes over
/// the night.
/// </summary>
internal static class HydroponicForecast
{
    internal static void Render(RichTextBuilder builder, GameItem hydro)
    {
        if (hydro == null || !string.Equals(hydro.identifier, "hydroponic", StringComparison.Ordinal))
        {
            return;
        }

        GameItem seed = MachineHydroponic.GetInputSlot(hydro)?.childItem;
        GameItem water = MachineHydroponic.GetWaterSlotItem(hydro);

        int speed = hydro.GetTagReadonly("CURRENT_PROCESSING_SPEED_TAG").GetInt();

        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Forecast", ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan, bold: true);

        if (seed == null)
        {
            builder.AddLine("- Awaiting seed.", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
            return;
        }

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

        // Water amount and quality changes over the night.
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

            builder.AddLine(
                "Water: " + waterMlNow + " mL -> " + waterMlAfter + " mL",
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightCyan);

            int nutrimentLevel = HydroponicHelper.GetNutrimentLevel(seed);
            int nutrimentRange = HydroponicHelper.GetNutrimentRange(seed);
            if (mineralNow < nutrimentLevel - nutrimentRange)
            {
                builder.AddLine(
                    "Water purity: " + Percent(purityNow) + " -> " + Percent(purityAfter),
                    ignoreEmpty: true,
                    RenderHandler.ColorPalette.LightCyan);
            }
        }
    }

    /// <summary>Finds the hydroponic machine an item sits in, if any.</summary>
    internal static GameItem FindHydroponic(GameItem item)
    {
        GameItem parent = item?.parentInventory?.GetParentItem();
        while (parent != null)
        {
            if (parent.IsTag("HYDROPONIC_MACHINE_TAG"))
            {
                return parent;
            }

            parent = parent.parentInventory?.GetParentItem();
        }

        return null;
    }

    private static string Percent(int basisPoints)
    {
        return (basisPoints / 100.0).ToString("F2") + "%";
    }
}
