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
    private const string MineralColor = "B8B8B8";
    private const string WaterColor = "67AAA5";
    private const string SensitivityColor = "D65A5A";
    private const string GrowthColor = "84BA51";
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
        public bool Harvests;
        public int Mineral;
        public int MineralAfter;
    }

    /// <summary>
    /// Detailed plant analyser window: extend the vanilla "Growth Score: X%"
    /// line with the projected value, and append the real contaminant threshold
    /// to the sensitivity line.
    /// </summary>
    internal static void Append(PlantAnalyserUIManager ui)
    {
        if (ui == null || ui.currentItem == null || !Settings.PlantForecast)
        {
            return;
        }

        GameItem seed = ui.currentItem;
        if (!seed.IsTag("SEED_ITEM_TAG") || HydroponicHelper.GetPlant(seed) == null)
        {
            return;
        }

        if (ui.contaminantSensitivityTMP != null)
        {
            ui.contaminantSensitivityTMP.text += ContaminantLimitText(seed);
        }

        if (ui.body2TMP == null)
        {
            return;
        }

        PlantState state = ReadState(seed);
        if (!seed.IsTag(HydroponicHelper.GROWING_TAG))
        {
            // The vanilla window keeps the previous plant's score in body2TMP
            // when it is opened on a non-growing seed. Replace it with the
            // first-night prediction when the seed actually sits in a machine.
            ui.body2TMP.text = state.InHydroponic
                ? "Growth Score Prediction: " + PredictionText(state)
                : "";
            return;
        }

        if (!state.InHydroponic)
        {
            return;
        }

        if (state.After != state.Health)
        {
            ui.body2TMP.text += " -> " + Percent(state.After / 100f);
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

        TmpIcons.Ensure();
        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Plant analysis", ignoreEmpty: true, RenderHandler.ColorPalette.EGreen, bold: true);

        int level = HydroponicHelper.GetNutrimentLevel(item);
        int range = HydroponicHelper.GetNutrimentRange(item);
        string rangeText = "Optimal Nutriment Range: "
            + Percent(Math.Max(0, level - range) / 100f) + "-"
            + Percent((level + range) / 100f) + " Minerals";
        if (state.HasWater)
        {
            rangeText += " (water: " + Percent(state.Mineral / 100f);
            if (state.MineralAfter != state.Mineral)
            {
                rangeText += " -> " + Percent(state.MineralAfter / 100f);
            }

            rangeText += ")";
        }

        AddLine(builder, TmpIcons.Mineral, MineralColor, rangeText);
        AddLine(builder, TmpIcons.Mineral, MineralColor, "Mineral Use: " + (HydroponicHelper.GetMineralUseRate(item) / 1000f).ToString("0.###") + "ml/Growth Stage");
        AddLine(builder, TmpIcons.Water, WaterColor, "Water Usage: " + HydroponicHelper.GetWaterUsePerCycle(item) + "ml/Day");
        AddLine(builder, TmpIcons.Sensitivity, SensitivityColor, "Contaminant Sensitivity: " + Sensitivity(item) + ContaminantLimitText(item));

        if (item.IsTag(HydroponicHelper.GROWING_TAG))
        {
            AddLine(builder, TmpIcons.Growth, GrowthColor, "Growth Score: " + GrowthText(state));
        }
        else if (state.InHydroponic)
        {
            AddLine(builder, TmpIcons.Growth, GrowthColor, "Growth Score Prediction: " + PredictionText(state));
        }
    }

    private static void AddLine(RichTextBuilder builder, string icon, string color, string text)
    {
        string marker = TmpIcons.Ready
            ? "<color=#" + color + "><sprite name=\"" + icon + "\" tint=1></color> "
            : "<color=#" + color + ">\u00b7</color> ";
        builder.AddLine(marker + text, ignoreEmpty: true, RenderHandler.ColorPalette.LightGreen);
    }

    private static string GrowthText(PlantState state)
    {
        string text = Percent(state.Health / 100f);
        if (!state.InHydroponic)
        {
            return text;
        }

        if (state.After != state.Health)
        {
            return text + " -> " + Percent(state.After / 100f) + (state.Harvests ? " at harvest" : " after one night");
        }

        return text + " (unchanged" + StopReason(state) + ")";
    }

    private static string PredictionText(PlantState state)
    {
        string text = Percent(state.After / 100f);
        if (!state.Grows)
        {
            text += " (not growing" + StopReason(state) + ")";
        }

        return text;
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
        bool growing = seed.IsTag(HydroponicHelper.GROWING_TAG);
        PlantState state = new PlantState
        {
            Health = growing
                ? seed.GetTagReadonly(HydroponicHelper.PLANT_HEALTH_INT).GetInt()
                : HydroponicHelper.GetStartingHealthPercent(seed) * 100
        };
        state.After = state.Health;

        GameItem hydroponic = growing
            ? HydroponicHelper.GetAssociatedHydroponic(seed)
            : HydroponicForecast.FindHydroponic(seed);
        if (hydroponic == null || MachineHydroponic.GetInputSlot(hydroponic)?.childItem != seed)
        {
            return state;
        }

        state.InHydroponic = true;
        int speed = hydroponic.GetTagReadonly(MachineProgressHelper.CURRENT_PROCESSING_SPEED_TAG).GetInt();
        int current = growing ? seed.GetTagReadonly(HydroponicHelper.GROWING_PROGRESS_INT).GetInt() : 0;
        int required = seed.GetTagReadonly(HydroponicHelper.REQUIRED_PROGRESS_INT).GetInt();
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
        state.Harvests = required > 0 && current + speed >= required;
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
            return "Very Sensitive";
        }

        if (value > 1.25)
        {
            return "Sensitive";
        }

        if (value > 1.0)
        {
            return "Slightly Sensitive";
        }

        if (value <= 0.5)
        {
            return "Very Resistant";
        }

        if (value < 0.75)
        {
            return "Resistant";
        }

        if (value < 1.0)
        {
            return "Slightly Resistant";
        }

        return "Unknown";
    }

    private static string ContaminantLimitText(GameItem seed)
    {
        if (HydroponicHelper.GetContaminantEffect(seed) <= 0.0)
        {
            return " (no contaminant damage)";
        }

        int maximum = MaxContaminantPercentage(seed);
        if (maximum >= 1000000)
        {
            return " (no contaminant damage)";
        }

        return " (max " + (maximum / 100.0).ToString("0.00") + "% contaminants)";
    }

    // The largest contaminant percentage whose tier still causes zero health
    // loss for this plant, in the game's 0.01% units. Mirrors
    // HydroponicHelper.ApplyContaminantEffect, including the (int) truncation
    // of tier * contaminantEffect.
    private static int MaxContaminantPercentage(GameItem seed)
    {
        double effect = HydroponicHelper.GetContaminantEffect(seed);
        if (effect <= 0.0)
        {
            return 1000000;
        }

        int maxScaled = -1;
        for (int i = 0; i < TierLoss.Length; i++)
        {
            if ((int)(TierLoss[i] * effect) != 0)
            {
                maxScaled = i == 0 ? -1 : TierCeiling[i - 1];
                break;
            }
        }

        if (maxScaled < 0 || maxScaled >= 1000000)
        {
            return 1000000;
        }

        double sensitivity = HydroponicHelper.GetContaminantSensitivity(seed);
        if (sensitivity <= 0.0)
        {
            return 1000000;
        }

        int candidate = (int)Math.Floor((maxScaled + 0.5) / sensitivity);
        candidate = Math.Clamp(candidate, 0, 1000000);
        while (candidate > 0 && Scaled(candidate, sensitivity) > maxScaled)
        {
            candidate--;
        }

        while (candidate < 1000000 && Scaled(candidate + 1, sensitivity) <= maxScaled)
        {
            candidate++;
        }

        return candidate;
    }

    private static int Scaled(int percentage, double sensitivity)
    {
        return (int)Math.Min(1000000.0, Math.Round(percentage * sensitivity));
    }

    private static string Percent(float value)
    {
        return value.ToString("0.##") + "%";
    }

    private static readonly int[] TierLoss = { 0, 15, 20, 30, 40, 60, 80, 160, 320, 640 };
    private static readonly int[] TierCeiling = { 10, 15, 20, 25, 30, 40, 60, 100, 200, 1000000 };

    // Mirrors the tier table inside HydroponicHelper.ApplyContaminantEffect.
    private static int Tier(int value)
    {
        for (int i = 0; i < TierCeiling.Length; i++)
        {
            if (value <= TierCeiling[i])
            {
                return TierLoss[i];
            }
        }

        return TierLoss[TierLoss.Length - 1];
    }
}
