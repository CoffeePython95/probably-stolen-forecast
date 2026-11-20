using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// When the water scanner (aquascan) is used on a water container that sits in a
/// hydroponic, appends an overnight forecast to the scanner readout: how each
/// substance's percentage will change, coloured green when improving (pollutants
/// decrease, water/mineral increase) and red when worsening.
/// </summary>
internal static class WaterScannerForecast
{
    private const string GreenHex = "6BE675";
    private const string RedHex = "FF5A5A";

    internal static void Append(WaterScannerUIManager ui)
    {
        if (ui == null || !Settings.AquascanForecast)
        {
            return;
        }

        GameItem water = ui.currentWaterContainer;
        if (water == null || ui.contaminantTMP == null || WaterHelper.IsEmpty(water))
        {
            return;
        }

        GameItem hydro = HydroponicForecast.FindHydroponic(water);
        if (hydro == null)
        {
            return;
        }

        GameItem seed = MachineHydroponic.GetInputSlot(hydro)?.childItem;
        if (seed == null)
        {
            return;
        }

        try
        {
            Dictionary<string, long> before = ReadParts(water);
            Dictionary<string, long> after = SimulateNight(water, seed, hydro);

            long beforeTotal = Total(before);
            long afterTotal = Total(after);

            ui.contaminantTMP.text += "\n<color=#" + GreenHex + ">Forecast (overnight)</color>\n";
            foreach (Liquid liquid in Liquid.Liquids)
            {
                long beforeAmount;
                long afterAmount;
                before.TryGetValue(liquid.identifier, out beforeAmount);
                after.TryGetValue(liquid.identifier, out afterAmount);

                if (beforeAmount <= 0 && afterAmount <= 0)
                {
                    continue;
                }

                double beforePct = beforeTotal > 0 ? (double)beforeAmount * 100.0 / beforeTotal : 0.0;
                double afterPct = afterTotal > 0 ? (double)afterAmount * 100.0 / afterTotal : 0.0;
                bool good = IsImprovement(liquid.identifier, beforePct, afterPct);
                string arrow = afterPct > beforePct + 0.005 ? "▲" : (afterPct < beforePct - 0.005 ? "▼" : "·");

                ui.contaminantTMP.text += "<color=#" + (good ? GreenHex : RedHex) + ">"
                    + liquid.displayName + ": " + beforePct.ToString("F2") + "% → " + afterPct.ToString("F2") + "% " + arrow
                    + "</color>\n";
            }
        }
        catch (Exception ex)
        {
            ModEntry.Log.Warning("Aquascan overnight forecast failed: " + ex);
        }
    }

    private static bool IsImprovement(string id, double before, double after)
    {
        if (id.Equals("water") || id.Equals("mineral"))
        {
            return after >= before;
        }

        // Pollutants: decreasing is good.
        return after <= before;
    }

    private static Dictionary<string, long> ReadParts(GameItem water)
    {
        Dictionary<string, long> parts = new Dictionary<string, long>();
        foreach (Liquid liquid in Liquid.Liquids)
        {
            parts[liquid.identifier] = water.GetTagReadonly(liquid.currentPart).GetInt();
        }

        return parts;
    }

    private static long Total(Dictionary<string, long> parts)
    {
        long total = 0;
        foreach (KeyValuePair<string, long> pair in parts)
        {
            total += pair.Value;
        }

        return total;
    }

    // Mirrors HydroponicHelper.ContinueGrowing for a single night: mineral
    // uptake (per processing tick), then water consumption, then the plant's
    // purifying/polluting grow-tick traits.
    private static Dictionary<string, long> SimulateNight(GameItem water, GameItem seed, GameItem hydro)
    {
        Dictionary<string, long> parts = ReadParts(water);
        int speed = hydro.GetTagReadonly("CURRENT_PROCESSING_SPEED_TAG").GetInt();
        int mineralUse = HydroponicHelper.GetMineralUseRate(seed);
        int waterUseMl = HydroponicHelper.GetWaterUsePerCycle(seed);

        // 1. Mineral uptake, once per processing tick.
        long mineral = parts["mineral"];
        parts["mineral"] = Math.Max(0L, mineral - (long)mineralUse * speed);

        // 2. Water consumption, removed proportionally from every liquid.
        long total = Total(parts);
        long remove = (long)waterUseMl * 1000L;
        if (total <= remove)
        {
            foreach (string key in new List<string>(parts.Keys))
            {
                parts[key] = 0L;
            }
        }
        else
        {
            foreach (string key in new List<string>(parts.Keys))
            {
                parts[key] = parts[key] * (total - remove) / total;
            }
        }

        // 3/4. Purifying / polluting traits run once per night.
        int purifyRank = PlantGeneticsHelper.GetTraitRank(seed, "purifying");
        int polluteRank = PlantGeneticsHelper.GetTraitRank(seed, "polluting");
        if (purifyRank > 0)
        {
            ApplyPurify(parts, purifyRank);
        }

        if (polluteRank > 0)
        {
            ApplyPollute(parts, polluteRank);
        }

        return parts;
    }

    private static void ApplyPurify(Dictionary<string, long> parts, int rank)
    {
        float share = Mathf.Min(0.95f, 0.1f * PlantGeneticsHelper.RankScale(rank));
        long water = parts["water"];
        long removedTotal = 0;

        foreach (Liquid liquid in Liquid.Liquids)
        {
            if (liquid.identifier.Equals("mineral") || !liquid.canBeRemovedByPurifier || liquid.basePurifierRemoveAmount <= 0)
            {
                continue;
            }

            long amount = parts[liquid.identifier];
            if (amount <= 0)
            {
                continue;
            }

            long toRemove = Math.Max(1000L, (long)Mathf.RoundToInt(amount * share));
            int minPercentage = liquid.baseMaxPurityFromMachine / Math.Max(1, rank);
            long floor = water * minPercentage / 10000L;
            long removed = amount <= floor ? 0L : Math.Min(toRemove, amount - floor);

            if (removed > 0)
            {
                parts[liquid.identifier] = amount - removed;
                removedTotal += removed;
            }
        }

        if (removedTotal > 0)
        {
            parts["water"] = water + removedTotal;
        }
    }

    private static void ApplyPollute(Dictionary<string, long> parts, int rank)
    {
        float share = 0.001f * PlantGeneticsHelper.RankScale(rank);
        long water = parts["water"];
        long num = (long)Mathf.RoundToInt(water * share);
        if (num <= 0)
        {
            return;
        }

        long moved = 0;
        long organic = Math.Min((long)(num * 0.5f), water - moved);
        moved += organic;
        long microbe = Math.Min((long)(num * 0.35f), water - moved);
        moved += microbe;
        long physical = Math.Min((long)(num * 0.15f), water - moved);
        moved += physical;

        if (moved <= 0)
        {
            return;
        }

        parts["water"] = water - moved;
        parts["organic_waste"] += organic;
        parts["microbe"] += microbe;
        parts["physical_contaminant"] += physical;
    }
}
