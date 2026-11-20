using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// Forecast for the furnace: how many ingots it will produce overnight, at what
/// purity, and the quality/efficiency breakpoints for the next improvement.
/// </summary>
internal static class FurnaceForecast
{
    // Body-storage indices of MachineFurnace.CreateMachineInventoryWindow:
    // 0 battery, 1 module, 2 input, 3 output, 4 note.
    private const int BatteryIndex = 0;
    private const int ModuleIndex = 1;
    private const int InputIndex = 2;
    private const int OutputIndex = 3;

    private const string PurityVeryLow = "INGOT_PURITY_VERY_LOW";
    private const string PurityLow = "INGOT_PURITY_LOW";

    internal static void Render(RichTextBuilder builder, GameItem furnace)
    {
        if (furnace == null || !furnace.identifier.Equals("furnace"))
        {
            return;
        }

        GameInventory input = MachineHelper.GetSlot(furnace, InputIndex);
        GameInventory module = MachineHelper.GetSlot(furnace, ModuleIndex);
        GameInventory output = MachineHelper.GetSlot(furnace, OutputIndex);
        GameSlotInventory battery = MachineHelper.GetBatterySlot(furnace);

        List<GameItem> scrap = GraphUtils.FindAllChildrenType<GameItem>(input, (GameItem i) => i.identifier == "scrap_metal");
        List<GameItem> ore = GraphUtils.FindAllChildrenType<GameItem>(input, (GameItem i) => i.identifier == "common_ore");
        bool hasFlux = GraphUtils.FindChildType<GameItem>(input, (GameItem i) => i.identifier == "flux_agent") != null;
        bool hasAdvancedFlux = GraphUtils.FindChildType<GameItem>(input, (GameItem i) => i.identifier == "advanced_flux_agent") != null;
        bool hasBlast = GraphUtils.FindChildType<GameItem>(module, (GameItem i) => i.identifier == "furnace_module_blast") != null;

        int required = hasBlast ? 3 : 2;
        int total = scrap.Count + ore.Count;
        int qualityBonus = MachineryHelper.GetCurrentQualityBonus(furnace);
        int powerUsage = MachineryHelper.GetMachinePowerUsage(furnace);

        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine("Forecast", ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan, bold: true);

        if (battery == null || battery.childItem == null)
        {
            builder.AddLine("- Insert a battery to start smelting.", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
            return;
        }

        if (total < required)
        {
            builder.AddLine("- Needs " + (required - total) + " more ore/scrap to smelt.", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
            return;
        }

        if (!PowerHelper.CanDrawPowerSource(battery.childItem, powerUsage))
        {
            builder.AddLine("- Not enough power to smelt overnight.", ignoreEmpty: true, RenderHandler.ColorPalette.LightRed);
            return;
        }

        if (output != null)
        {
            GameItem probe = null;
            try
            {
                probe = DirectoryMaster.Item("metal_ingot");
                if (!GraphUtils.CanAccept(output, probe))
                {
                    builder.AddLine("- Output is full.", ignoreEmpty: true, RenderHandler.ColorPalette.LightOrange);
                    return;
                }
            }
            finally
            {
                probe?.Destroy();
            }
        }

        // Purity formula mirrors MachineFurnace.onCycleEndSlotItemFunc +
        // IngotPurityHelper.SetPurityFromInput / GetPurityConst.
        int oreCount = Math.Min(ore.Count, required);
        int oreRatio = 2 * oreCount / required;
        int fluxLevel = qualityBonus / 100;
        if (hasBlast)
        {
            fluxLevel--;
        }

        if (hasAdvancedFlux || hasFlux)
        {
            if (fluxLevel < 1)
            {
                fluxLevel = 1;
            }
        }

        int level = Mathf.Clamp(6 + oreRatio + fluxLevel, 5, 10);
        string purityTag = PurityTagForLevel(level);
        IngotPurityHelper.IngotPurity purity = IngotPurityHelper.ingotPurities[purityTag];
        int count = hasBlast ? 2 : 1;

        builder.AddLine(
            "Produces " + count + "× Metal Ingot: " + purity.PurityDisplay + " (" + Signed(purity.ValueMod) + "%)",
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightGreen);

        // Quality breakpoint: each +100% quality bonus raises the ingot one tier.
        int currentTier = qualityBonus / 100;
        int nextTierAt = (currentTier + 1) * 100;
        builder.AddLine(
            "Quality +" + qualityBonus + "% → +" + currentTier + " tier" + (currentTier == 1 ? "" : "s") + "; next tier at +" + nextTierAt + "%",
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightCyan);

        // Efficiency breakpoint: efficiency lowers power draw.
        int basePower = furnace.GetTagReadonly("MACHINERY_DRAWN_POWER_BASE").GetInt();
        int nextPowerAt = Mathf.CeilToInt(100f / Mathf.Max(1, basePower));
        builder.AddLine(
            "Power " + powerUsage + " (base " + basePower + "; -1 power at +" + nextPowerAt + "% efficiency)",
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightCyan);
    }

    private static string PurityTagForLevel(int level)
    {
        foreach (KeyValuePair<string, IngotPurityHelper.IngotPurity> pair in IngotPurityHelper.ingotPurities)
        {
            if (pair.Value.PurityLevel == level)
            {
                return pair.Key;
            }
        }

        return level <= 6 ? PurityVeryLow : PurityLow;
    }

    private static string Signed(int value)
    {
        return value >= 0 ? "+" + value : value.ToString();
    }
}
