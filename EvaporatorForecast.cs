using System;
using System.Collections.Generic;
using System.Text;

namespace ProductionForecast;

/// <summary>
/// Forecast for the water evaporator: how much of the input liquid evaporates
/// overnight and how much is recovered into the distillate container. Mirrors
/// MachineEvaporator.onCycleEndSlotItemFunc (300 mL base, performance multiplier,
/// quality-based recovery, solvent-recovery module restricting output to alcohol).
/// </summary>
internal static class EvaporatorForecast
{
    // MachineEvaporator.CreateMachineInventoryWindow body-storage indices:
    // 0 battery, 1 module, 2 container, 3 distillate, 4 note.
    private const int ContainerIndex = 2;
    private const int DistillateIndex = 3;

    private const string SolventRecoveryModule = "evaporator_module_solvent_recovery";

    private const int BaseEvaporationUl = 300000;

    private sealed class LiquidChange
    {
        public string Name;
        public long Evaporated;
        public long Recovered;
    }

    private static bool IsEvaporator(GameItem item)
    {
        return item != null && string.Equals(item.identifier, "evaporator", StringComparison.Ordinal);
    }

    internal static void Render(RichTextBuilder builder, GameItem evaporator)
    {
        if (!IsEvaporator(evaporator) || evaporator.IsTag("BROKEN_MACHINE_TAG"))
        {
            return;
        }

        int perf = MachineryHelper.GetCurrentPerformanceBonus(evaporator);
        int quality = Math.Clamp(MachineryHelper.GetCurrentQualityBonus(evaporator), 0, 100);
        bool solventOnly = HasSolventRecovery(evaporator);

        long maxEvaporation = MaxEvaporation(perf);
        long maxRecovery = (long)Math.Round(maxEvaporation * (quality / 100.0));

        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Forecast", ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan, bold: true);
        builder.AddLine(
            "Max recovery: " + WaterScannerUIManager.FormatAmount((int)maxRecovery) + "/night" + (solventOnly ? " (alcohol only)" : ""),
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightGreen);
        builder.AddLine(
            (int)maxEvaporation == BaseEvaporationUl
                ? "At current modules: " + quality + "% quality"
                : "At current modules: " + WaterScannerUIManager.FormatAmount((int)maxEvaporation) + " evaporation, " + quality + "% quality",
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightCyan);

        GameSlotInventory battery = MachineHelper.GetBatterySlot(evaporator);
        if (battery == null || battery.childItem == null)
        {
            builder.AddLine("- Insert a battery to start evaporating.", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
            return;
        }

        if (!MachineHelper.CanPower(evaporator))
        {
            builder.AddLine("- Not enough power to evaporate overnight.", ignoreEmpty: true, RenderHandler.ColorPalette.LightRed);
            return;
        }

        GameItem container = (MachineHelper.GetBodyStorage(evaporator, ContainerIndex) as GameSlotInventory)?.childItem;
        GameItem distillate = (MachineHelper.GetBodyStorage(evaporator, DistillateIndex) as GameSlotInventory)?.childItem;
        if (container == null || !MachineEvaporator.CanEvaporateContainer(container))
        {
            builder.AddLine("- Insert a filled liquid container to evaporate.", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
            return;
        }

        List<LiquidChange> changes = Simulate(container, perf, quality, solventOnly, distillate != null);
        if (changes.Count == 0)
        {
            return;
        }

        long evaporated = 0;
        long recovered = 0;
        foreach (LiquidChange change in changes)
        {
            evaporated += change.Evaporated;
            recovered += change.Recovered;
        }

        builder.AddLine(
            "Evaporates " + WaterScannerUIManager.FormatAmount((int)evaporated) + " overnight" + Breakdown(changes, evaporated: true),
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightGreen);

        if (distillate == null)
        {
            builder.AddLine("No distillate container: nothing is recovered", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
            return;
        }

        if (recovered <= 0)
        {
            builder.AddLine("Recovers nothing overnight", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
        }
        else
        {
            builder.AddLine(
                "Recovers " + WaterScannerUIManager.FormatAmount((int)recovered) + " overnight" + Breakdown(changes, evaporated: false),
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightGreen);
        }

        if (solventOnly)
        {
            builder.AddLine("Solvent recovery module: only alcohol is recovered", ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
        }
    }

    private static long MaxEvaporation(int perf)
    {
        double multiplier = 1.0 + perf / 100.0;
        if (multiplier < 0.0)
        {
            multiplier = 0.0;
        }

        return (long)Math.Round(BaseEvaporationUl * multiplier);
    }

    private static bool HasSolventRecovery(GameItem evaporator)
    {
        foreach (GameItem module in MachineHelper.GetModules(evaporator))
        {
            if (module != null && string.Equals(module.identifier, SolventRecoveryModule, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Mirrors the per-liquid split from the cycle: evaporative liquids are
    /// removed proportionally to their share of the evaporative total, with the
    /// last one receiving the remainder; recovery is a percentage of the removed
    /// amount (quality), and only alcohol with a solvent-recovery module.
    /// </summary>
    private static List<LiquidChange> Simulate(GameItem container, int perf, int quality, bool solventOnly, bool hasDistillate)
    {
        List<LiquidChange> changes = new List<LiquidChange>();

        long evaporativeTotal = 0;
        int remainingCount = 0;
        foreach (Liquid liquid in Liquid.Liquids)
        {
            if (!liquid.isEvaporative)
            {
                continue;
            }

            long amount = container.GetTagReadonly(Liquid.GetCurrentPartFromId(liquid.identifier)).GetInt();
            evaporativeTotal += amount;
            if (amount > 0)
            {
                remainingCount++;
            }
        }

        if (evaporativeTotal <= 0)
        {
            return changes;
        }

        float multiplier = 1f + perf / 100f;
        if (multiplier < 0f)
        {
            multiplier = 0f;
        }

        long toEvaporate = (long)Math.Round(BaseEvaporationUl * (double)multiplier);
        if (toEvaporate > evaporativeTotal)
        {
            toEvaporate = evaporativeTotal;
        }

        long removedSoFar = 0;
        foreach (Liquid liquid in Liquid.Liquids)
        {
            if (!liquid.isEvaporative)
            {
                continue;
            }

            long available = container.GetTagReadonly(Liquid.GetCurrentPartFromId(liquid.identifier)).GetInt();
            if (available <= 0)
            {
                continue;
            }

            remainingCount--;
            long removed = remainingCount == 0
                ? toEvaporate - removedSoFar
                : toEvaporate * available / evaporativeTotal;
            removed = Math.Clamp(removed, 0L, available);
            removedSoFar += removed;

            long recovered = 0;
            if (hasDistillate)
            {
                recovered = (long)Math.Round(removed * (quality / 100.0));
                if (solventOnly && !liquid.IsLiquid("alcohol"))
                {
                    recovered = 0;
                }
            }

            if (removed > 0 || recovered > 0)
            {
                changes.Add(new LiquidChange { Name = liquid.displayName, Evaporated = removed, Recovered = recovered });
            }
        }

        return changes;
    }

    private static string Breakdown(List<LiquidChange> changes, bool evaporated)
    {
        int count = 0;
        foreach (LiquidChange change in changes)
        {
            if ((evaporated ? change.Evaporated : change.Recovered) > 0)
            {
                count++;
            }
        }

        if (count <= 1)
        {
            return "";
        }

        StringBuilder text = new StringBuilder();
        foreach (LiquidChange change in changes)
        {
            long value = evaporated ? change.Evaporated : change.Recovered;
            if (value <= 0)
            {
                continue;
            }

            if (text.Length > 0)
            {
                text.Append(", ");
            }

            text.Append(change.Name).Append(' ').Append(WaterScannerUIManager.FormatAmount((int)value));
        }

        return " (" + text + ")";
    }
}
