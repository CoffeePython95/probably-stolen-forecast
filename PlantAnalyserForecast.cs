using System;

namespace ProductionForecast;

/// <summary>
/// Adds an overnight forecast to the plant analyser: how far the tracked plant
/// will grow and how its health will change after one night in the hydroponic.
/// Mirrors HydroponicHelper.ContinueGrowing / HandleNutriment / HandleContaminant.
/// </summary>
internal static class PlantAnalyserForecast
{
    private static readonly string[] Contaminants = { "heavy_metal", "chemical_contaminant", "microbe", "organic_waste", "acid", "base" };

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

        GameItem hydroponic = HydroponicHelper.GetAssociatedHydroponic(seed);
        if (hydroponic == null || MachineHydroponic.GetInputSlot(hydroponic)?.childItem != seed)
        {
            return;
        }

        int speed = hydroponic.GetTagReadonly(MachineProgressHelper.CURRENT_PROCESSING_SPEED_TAG).GetInt();
        int current = seed.GetTagReadonly(HydroponicHelper.GROWING_PROGRESS_INT).GetInt();
        int required = seed.GetTagReadonly(HydroponicHelper.REQUIRED_PROGRESS_INT).GetInt();
        int health = seed.GetTagReadonly(HydroponicHelper.PLANT_HEALTH_INT).GetInt();

        GameItem water = MachineHydroponic.GetWaterSlotItem(hydroponic);
        bool powered = MachineHelper.CanPower(hydroponic);
        bool watered = water != null && WaterHelper.GetCurrentCapacityML(water) >= HydroponicHelper.GetWaterUsePerCycle(seed);
        bool grows = powered && watered && speed > 0;

        int after = grows ? Math.Min(current + speed, required) : current;
        int healthAfter = grows ? SimulateHealth(seed, water, health, speed) : health;

        string text = "\nForecast: growth " + current + "/" + required + " -> " + after + "/" + required;
        if (!powered)
        {
            text += " (no power)";
        }
        else if (!watered)
        {
            text += " (no water)";
        }
        else if (after >= required)
        {
            text += " (harvest overnight)";
        }
        else if (speed > 0)
        {
            int nights = (required - after + speed - 1) / speed;
            text += " (harvest in " + nights + " night" + (nights == 1 ? "" : "s") + ")";
        }

        text += "\n          health " + (health / 100) + "% -> " + (healthAfter / 100) + "%";
        ui.body2TMP.text += text;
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
