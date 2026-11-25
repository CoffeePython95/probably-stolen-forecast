using System;

namespace ProductionForecast;

/// <summary>
/// Adds the plant analyser readout to the tooltip of plant items while the
/// analyser is toggled on, and appends the overnight growth-score forecast to
/// the detailed plant analyser window. The health projection mirrors
/// HydroponicHelper.ContinueGrowing / HandleNutriment / HandleContaminant.
/// </summary>
internal static class PlantAnalyserForecast
{
    private const string Bullet = "<sprite name=\"info\" tint=1> ";
    private static readonly string[] Contaminants = { "heavy_metal", "chemical_contaminant", "microbe", "organic_waste", "acid", "base" };

    private sealed class PlantState
    {
        public int Health;
        public int After;
        public bool InHydroponic;
        public bool HasWater;
        public bool Powered;
        public bool Watered;
        public bool Grows;
        public int Mineral;
        public int MineralAfter;
    }

    /// <summary>
    /// Detailed plant analyser window: extend the vanilla "Growth score: X%"
    /// line with the projected value instead of adding a second health line.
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

        PlantState state = ReadState(seed);
        if (!state.InHydroponic)
        {
            return;
        }

        if (state.After != state.Health)
        {
            ui.body2TMP.text += " -> " + Percent(state.After / 100f) + "%";
        }
        else
        {
            ui.body2TMP.text += " (unchanged" + StopReason(state) + ")";
        }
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

        PlantState state = ReadState(item);

        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Plant analysis", ignoreEmpty: true, RenderHandler.ColorPalette.EGreen, bold: true);

        int level = HydroponicHelper.GetNutrimentLevel(item);
        int range = HydroponicHelper.GetNutrimentRange(item);
        string rangeText = "Optimal nutriment range: "
            + Percent(Math.Max(0, level - range) / 100f) + " - "
            + Percent((level + range) / 100f) + " minerals";
        if (state.HasWater)
        {
            rangeText += " (water: " + Percent(state.Mineral / 100f) + "%";
            if (state.MineralAfter != state.Mineral)
            {
                rangeText += " -> " + Percent(state.MineralAfter / 100f) + "%";
            }

            rangeText += ")";
        }

        AddLine(builder, rangeText);
        AddLine(builder, "Mineral use: " + (HydroponicHelper.GetMineralUseRate(item) / 1000f).ToString("0.###") + " mL / growth stage");
        AddLine(builder, "Water usage: " + HydroponicHelper.GetWaterUsePerCycle(item) + " mL / day");
        AddLine(builder, "Contaminant sensitivity: " + Sensitivity(item));

        if (item.IsTag(HydroponicHelper.GROWING_TAG))
        {
            AddLine(builder, "Growth score: " + GrowthText(state));
        }
    }

    private static void AddLine(RichTextBuilder builder, string text)
    {
        builder.AddLine(Bullet + text, ignoreEmpty: true, RenderHandler.ColorPalette.LightGreen);
    }

    private static string GrowthText(PlantState state)
    {
        string text = Percent(state.Health / 100f) + "%";
        if (!state.InHydroponic)
        {
            return text;
        }

        if (state.After != state.Health)
        {
            return text + " -> " + Percent(state.After / 100f) + "% after one night";
        }

        return text + " (unchanged" + StopReason(state) + ")";
    }

    private static string StopReason(PlantState state)
    {
        if (!state.Powered && !state.Watered)
        {
            return " - no power or water";
        }

        if (!state.Powered)
        {
            return " - no power";
        }

        if (!state.Watered)
        {
            return " - no water";
        }

        return "";
    }

    private static PlantState ReadState(GameItem seed)
    {
        PlantState state = new PlantState
        {
            Health = seed.GetTagReadonly(HydroponicHelper.PLANT_HEALTH_INT).GetInt()
        };
        state.After = state.Health;

        GameItem hydroponic = HydroponicHelper.GetAssociatedHydroponic(seed);
        if (hydroponic == null || MachineHydroponic.GetInputSlot(hydroponic)?.childItem != seed)
        {
            return state;
        }

        state.InHydroponic = true;
        int speed = hydroponic.GetTagReadonly(MachineProgressHelper.CURRENT_PROCESSING_SPEED_TAG).GetInt();
        GameItem water = MachineHydroponic.GetWaterSlotItem(hydroponic);
        state.HasWater = water != null;
        state.Powered = MachineHelper.CanPower(hydroponic);
        state.Watered = water != null && WaterHelper.GetCurrentCapacityML(water) >= HydroponicHelper.GetWaterUsePerCycle(seed);
        state.Grows = state.Powered && state.Watered && speed > 0;

        if (water == null)
        {
            return state;
        }

        state.Mineral = WaterHelper.GetContaminantPercentage(water, "mineral");
        state.MineralAfter = state.Mineral;
        if (!state.Grows)
        {
            return state;
        }

        int waterAmount = WaterHelper.GetContaminantAmount(water, "water");
        int mineral = WaterHelper.GetContaminantAmount(water, "mineral");
        int use = HydroponicHelper.GetMineralUseRate(seed);
        state.After = SimulateHealth(seed, water, state.Health, speed);
        state.MineralAfter = Percentage(Math.Max(0, mineral - use * speed), waterAmount);
        return state;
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
