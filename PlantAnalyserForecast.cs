using System;

namespace ProductionForecast;

/// <summary>
/// Adds the plant analyser readout to the tooltip of plant items while the
/// analyser is toggled on. The health projection mirrors
/// HydroponicHelper.ContinueGrowing / HandleNutriment / HandleContaminant.
/// </summary>
internal static class PlantAnalyserForecast
{
    private static readonly string[] Contaminants = { "heavy_metal", "chemical_contaminant", "microbe", "organic_waste", "acid", "base" };

    /// <summary>
    /// Legacy detailed-window readout, kept while the toggle/tooltip mode is
    /// being validated. Appends the same overnight health line to body2TMP.
    /// </summary>
    internal static void Append(PlantAnalyserUIManager ui)
    {
        if (ui == null || ui.body2TMP == null || ui.currentItem == null || !Settings.PlantForecast)
        {
            return;
        }

        GameItem seed = ui.currentItem;
        if (!seed.IsTag(HydroponicHelper.GROWING_TAG))
        {
            return;
        }

        ui.body2TMP.text += "\n" + HealthLine(seed);
    }

    internal static void Render(RichTextBuilder builder, GameItem item)
    {
        if (builder == null
            || item == null
            || !Settings.PlantForecast
            || !PlantAnalyserMode.IsOn
            || !item.IsTag("SEED_ITEM_TAG")
            || HydroponicHelper.GetPlant(item) == null)
        {
            return;
        }

        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Plant analysis", ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan, bold: true);

        int level = HydroponicHelper.GetNutrimentLevel(item);
        int range = HydroponicHelper.GetNutrimentRange(item);
        builder.AddLine(
            "- Nutrient range: " + Percent(Math.Max(0, level - range) / 100f) + " - " + Percent((level + range) / 100f),
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightCyan);
        builder.AddLine(
            "- Nutrient use: " + (HydroponicHelper.GetMineralUseRate(item) / 1000f).ToString("0.###") + " mL/night",
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightCyan);
        builder.AddLine(
            "- Contaminant sensitivity: " + Sensitivity(item),
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightCyan);

        if (item.IsTag(HydroponicHelper.GROWING_TAG))
        {
            builder.AddLine(
                "- " + HealthLine(item),
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightCyan);
        }
    }

    private static string HealthLine(GameItem seed)
    {
        int health = seed.GetTagReadonly(HydroponicHelper.PLANT_HEALTH_INT).GetInt();
        string text = "Health: " + Percent(health / 100f);

        GameItem hydroponic = HydroponicHelper.GetAssociatedHydroponic(seed);
        if (hydroponic == null || MachineHydroponic.GetInputSlot(hydroponic)?.childItem != seed)
        {
            return text;
        }

        int speed = hydroponic.GetTagReadonly(MachineProgressHelper.CURRENT_PROCESSING_SPEED_TAG).GetInt();
        GameItem water = MachineHydroponic.GetWaterSlotItem(hydroponic);
        bool powered = MachineHelper.CanPower(hydroponic);
        bool watered = water != null && WaterHelper.GetCurrentCapacityML(water) >= HydroponicHelper.GetWaterUsePerCycle(seed);
        bool grows = powered && watered && speed > 0;

        int after = grows ? SimulateHealth(seed, water, health, speed) : health;
        if (after != health)
        {
            return text + " -> " + Percent(after / 100f) + " after one night";
        }

        if (grows)
        {
            return text + " (unchanged)";
        }

        if (!powered && !watered)
        {
            return text + " (unchanged - no power or water)";
        }

        if (!powered)
        {
            return text + " (unchanged - no power)";
        }

        if (!watered)
        {
            return text + " (unchanged - no water)";
        }

        return text + " (unchanged)";
    }

    private static int SimulateHealth(GameItem seed, GameItem water, int health, int ticks)
    {
        if (water == null)
        {
            return health;
        }

        int level = HydroponicHelper.GetNutrimentLevel(seed);
        int range = HydroponicHelper.GetNutrimentRange(seed);
        int use = HydroponicHelper.GetMineralUseRate(seed);
        int mineral = WaterHelper.GetContaminantAmount(water, "mineral");
        int waterAmount = WaterHelper.GetContaminantAmount(water, "water");

        double effect = HydroponicHelper.GetContaminantEffect(seed);
        double sensitivity = HydroponicHelper.GetContaminantSensitivity(seed);
        int pollutantLoss = 0;
        foreach (string id in Contaminants)
        {
            int scaled = (int)Math.Min(1000000.0, Math.Round(WaterHelper.GetContaminantPercentage(water, id) * sensitivity));
            pollutantLoss += (int)(Tier(scaled) * effect);
        }

        // One night runs "speed" grow ticks. Water is only consumed once, after
        // all ticks, so the mineral percentage falls by the use rate each tick
        // while the water amount stays constant.
        for (int i = 0; i < ticks; i++)
        {
            int mineralPercentage = Percentage(mineral, waterAmount);
            if (mineralPercentage < level - range)
            {
                health -= 100;
            }
            else if (mineralPercentage > level + range)
            {
                health -= 50;
            }

            mineral = Math.Max(0, mineral - use);
            health -= pollutantLoss;
        }

        return health;
    }

    private static int Percentage(int amount, int water)
    {
        if (amount <= 0)
        {
            return 0;
        }

        if (water <= 0)
        {
            return 1000000;
        }

        return (int)Math.Min(1000000L, (long)amount * 10000L / water);
    }

    private static string Sensitivity(GameItem seed)
    {
        double value = HydroponicHelper.GetContaminantEffect(seed) * HydroponicHelper.GetContaminantSensitivity(seed);
        if (value == 0.0)
        {
            return "Immune";
        }

        if (value.Equals(1.0))
        {
            return "Average";
        }

        if (value >= 1.5)
        {
            return "Very sensitive";
        }

        if (value > 1.25)
        {
            return "Sensitive";
        }

        if (value > 1.0)
        {
            return "Slightly sensitive";
        }

        if (value <= 0.5)
        {
            return "Very resistant";
        }

        if (value < 0.75)
        {
            return "Resistant";
        }

        if (value < 1.0)
        {
            return "Slightly resistant";
        }

        return "Unknown";
    }

    private static string Percent(float value)
    {
        return value.ToString("0.##") + "%";
    }

    // Mirrors the tier table inside HydroponicHelper.ApplyContaminantEffect.
    private static int Tier(int value)
    {
        if (value <= 40)
        {
            if (value <= 25)
            {
                if (value <= 15)
                {
                    return value > 10 ? 15 : 0;
                }

                return value > 20 ? 30 : 20;
            }

            return value > 30 ? 60 : 40;
        }

        if (value <= 100)
        {
            return value > 60 ? 160 : 80;
        }

        return value > 200 ? 640 : 320;
    }
}
