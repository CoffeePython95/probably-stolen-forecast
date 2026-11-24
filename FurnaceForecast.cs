using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// Forecast for the furnace: how many ingots it will produce overnight, at what
/// purity, and the quality/efficiency breakpoints. Also darkens the input items
/// that will be consumed by the next smelt.
/// </summary>
internal static class FurnaceForecast
{
    // Body-storage indices of MachineFurnace.CreateMachineInventoryWindow:
    // 0 battery, 1 module, 2 input, 3 output, 4 note.
    private const int ModuleIndex = 1;
    private const int InputIndex = 2;

    private const string PurityVeryLow = "INGOT_PURITY_VERY_LOW";
    private const string PurityLow = "INGOT_PURITY_LOW";

    private static bool IsFurnace(GameItem item)
    {
        return item != null && string.Equals(item.identifier, "furnace", StringComparison.Ordinal);
    }

    internal static void Render(RichTextBuilder builder, GameItem furnace)
    {
        if (!IsFurnace(furnace))
        {
            return;
        }

        GameInventory input = MachineHelper.GetSlot(furnace, InputIndex);
        GameInventory module = MachineHelper.GetSlot(furnace, ModuleIndex);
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

    // -----------------------------------------------------------------------
    // Darkening of the input items that will be consumed by the next smelt.
    // -----------------------------------------------------------------------

    /// <summary>Called from a Harmony postfix every time a furnace is created.</summary>
    internal static void Attach(GameItem furnace)
    {
        // The furnace factory is invoked while the item's identifier has not been
        // assigned yet (DirectoryMaster sets it after the factory returns), so we
        // must not read furnace.identifier here.
        if (furnace == null)
        {
            return;
        }

        try
        {
            GameInventory input = MachineHelper.GetSlot(furnace, InputIndex);
            GameInventory module = MachineHelper.GetSlot(furnace, ModuleIndex);
            Hook(input, furnace);
            Hook(module, furnace);
        }
        catch (Exception ex)
        {
            ModEntry.Log.Warning("Could not hook furnace slots: " + ex);
        }
    }

    private static void Hook(GameInventory inventory, GameItem furnace)
    {
        if (inventory == null)
        {
            return;
        }

        inventory.onSlotAddItemEndFunc = (Action<GameItem, GameInventory, SlotMarker>)Delegate.Combine(
            inventory.onSlotAddItemEndFunc,
            (Action<GameItem, GameInventory, SlotMarker>)((GameItem item, GameInventory inv, SlotMarker slot) => RefreshConsumption(furnace)));

        inventory.onSlotRemoveItemEndFunc = (Action<GameItem, GameInventory, SlotMarker>)Delegate.Combine(
            inventory.onSlotRemoveItemEndFunc,
            (Action<GameItem, GameInventory, SlotMarker>)((GameItem item, GameInventory inv, SlotMarker slot) =>
            {
                if (IsConsumableInput(item))
                {
                    ClearDark(item);
                }

                RefreshConsumption(furnace);
            }));
    }

    /// <summary>Recomputes which input items will be consumed and darkens them.</summary>
    internal static void RefreshConsumption(GameItem furnace)
    {
        if (!IsFurnace(furnace))
        {
            return;
        }

        try
        {
            GameInventory input = MachineHelper.GetSlot(furnace, InputIndex);
            GameInventory module = MachineHelper.GetSlot(furnace, ModuleIndex);
            if (input == null)
            {
                return;
            }

            HashSet<GameItem> consumed = new HashSet<GameItem>(ComputeConsumed(furnace, input, module) ?? new List<GameItem>());
            List<GameItem> all = GraphUtils.FindAllChildrenType<GameItem>(input, IsConsumableInput);

            foreach (GameItem item in all)
            {
                if (consumed.Contains(item))
                {
                    Darken(item);
                }
                else
                {
                    ClearDark(item);
                }
            }
        }
        catch (Exception ex)
        {
            ModEntry.Log.Warning("Furnace consumption highlight failed: " + ex);
        }
    }

    /// <summary>Reconciles every furnace after a load or the night cycle.</summary>
    internal static void RefreshAllFurnaces(List<GameItem> items)
    {
        if (items == null)
        {
            return;
        }

        try
        {
            foreach (GameItem item in items)
            {
                if (IsFurnace(item))
                {
                    RefreshConsumption(item);
                }
            }
        }
        catch (Exception ex)
        {
            ModEntry.Log.Warning("Furnace reconcile failed: " + ex);
        }
    }

    private static bool IsConsumableInput(GameItem item)
    {
        return item != null
            && (item.identifier == "scrap_metal"
                || item.identifier == "common_ore"
                || item.identifier == "flux_agent"
                || item.identifier == "advanced_flux_agent");
    }

    private static List<GameItem> ComputeConsumed(GameItem furnace, GameInventory input, GameInventory module)
    {
        List<GameItem> scrap = GraphUtils.FindAllChildrenType<GameItem>(input, (GameItem i) => i.identifier == "scrap_metal");
        List<GameItem> ore = GraphUtils.FindAllChildrenType<GameItem>(input, (GameItem i) => i.identifier == "common_ore");
        GameItem flux = GraphUtils.FindChildType<GameItem>(input, (GameItem i) => i.identifier == "flux_agent");
        GameItem advancedFlux = GraphUtils.FindChildType<GameItem>(input, (GameItem i) => i.identifier == "advanced_flux_agent");
        bool hasBlast = GraphUtils.FindChildType<GameItem>(module, (GameItem i) => i.identifier == "furnace_module_blast") != null;

        int required = hasBlast ? 3 : 2;
        if (scrap.Count + ore.Count < required)
        {
            return null;
        }

        if (MachineHelper.GetBatterySlot(furnace)?.childItem == null)
        {
            return null;
        }

        List<GameItem> consumed = new List<GameItem>();
        int oreToConsume = Math.Min(ore.Count, required);
        int scrapToConsume = required - oreToConsume;
        for (int i = 0; i < oreToConsume; i++)
        {
            consumed.Add(ore[i]);
        }

        for (int i = 0; i < scrapToConsume; i++)
        {
            consumed.Add(scrap[i]);
        }

        // Flux is consumed only when it is actually used to raise the tier.
        int qualityBonus = MachineryHelper.GetCurrentQualityBonus(furnace);
        int fluxLevel = qualityBonus / 100;
        if (hasBlast)
        {
            fluxLevel--;
        }

        if (flux != null && advancedFlux == null && fluxLevel < 1)
        {
            consumed.Add(flux);
        }

        return consumed;
    }

    private static readonly UnityEngine.Color DarkColor = MetaHelper.HexToColor("000000", 0.4f);

    private static void Darken(GameItem item)
    {
        if (item == null)
        {
            return;
        }

        item.getItemSpriteModifierForItemFunc = DarkModifier;
        item.Validate();
    }

    private static List<ItemSpriteModifier> DarkModifier(GameItem self)
    {
        return new List<ItemSpriteModifier>
        {
            new ItemSpriteModifier(
                RenderHandler.LoadFromAtlas(self.spriteAtlasPath, self.spritePath),
                new Vector2(0f, 0f),
                0,
                isFlipped: false,
                0,
                haveMask: false,
                DarkColor)
        };
    }

    private static void ClearDark(GameItem item)
    {
        if (item == null)
        {
            return;
        }

        item.getItemSpriteModifierForItemFunc = null;
        item.Validate();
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
