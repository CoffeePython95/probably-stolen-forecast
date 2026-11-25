using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// Harmony patches applied automatically by the game's loader.
/// </summary>

// Whenever a fridge is created (purchase, crafting, loading a save, ...) we hook
// its chill/freeze zones so items get a [forecast] tag on insert and lose it on
// removal.
[HarmonyPatch(typeof(MachineFridge), "Fridge", new Type[] { })]
internal static class FridgeCreatedPatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem __result)
    {
        PatchGuard.Safe("fridge attach", () => FridgeForecast.Attach(__result));
    }
}

// Add performance/quality breakpoint info to the hydroponic instruction note.
[HarmonyPatch(typeof(MachineHydroponic), "CreateNote", new Type[] { })]
internal static class HydroponicNotePatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem __result)
    {
        PatchGuard.Safe("hydroponic note", () =>
        {
            if (__result == null)
            {
                return;
            }

            __result.flavorText += "\n\nPerformance: +25% adds +1 growth speed per night (base 8).\nQuality: +2% adds +1% harvest.";
        });
    }
}

// Whenever a furnace is created, hook its input/module slots so the items that
// will be consumed by the next smelt are visually darkened.
[HarmonyPatch(typeof(MachineFurnace), "Furnace", new Type[] { })]
internal static class FurnaceCreatedPatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem __result)
    {
        PatchGuard.Safe("furnace attach", () => FurnaceForecast.Attach(__result));
    }
}

// When the water scanner (aquascan) refreshes, append an overnight forecast for
// water that is currently inside a hydroponic.
[HarmonyPatch(typeof(WaterScannerUIManager), "RefreshUI", new Type[] { })]
internal static class WaterScannerRefreshPatch
{
    [HarmonyPostfix]
    internal static void Postfix(WaterScannerUIManager __instance)
    {
        PatchGuard.Safe("aquascan forecast", () => WaterScannerForecast.Append(__instance));
        PatchGuard.Safe("aquascan sample actions", () => ScannerTargets.HideSampleActions(__instance));
    }
}

// The composition spectrometer (chem scanner) shows the same readout for water
// containers, so it gets the same overnight forecast.
[HarmonyPatch(typeof(ChemScannerUIManager), "RefreshUI", new Type[] { })]
internal static class ChemScannerRefreshPatch
{
    [HarmonyPostfix]
    internal static void Postfix(ChemScannerUIManager __instance)
    {
        PatchGuard.Safe("chem scanner forecast", () => WaterScannerForecast.Append(__instance));
        PatchGuard.Safe("chem scanner sample actions", () => ScannerTargets.HideSampleActions(__instance));
    }
}

// Better Scanners conveniences: let the aquascan and composition spectrometer
// be used on machines/taps instead of only on the exact item. The funcs are
// combined with the vanilla ones, which are OR-reduced, so targets that already
// worked at least keep working.
[HarmonyPatch(typeof(AmenitiesItemDirectory), "AquaScan", new Type[] { })]
internal static class AquaScanCreatedPatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem __result)
    {
        PatchGuard.Safe("aquascan targets", () => ScannerTargets.AttachAquaScan(__result));
    }
}

[HarmonyPatch(typeof(MedsItemDirectory), "ChemScanner", new Type[] { })]
internal static class ChemScannerCreatedPatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem __result)
    {
        PatchGuard.Safe("chem scanner targets", () => ScannerTargets.AttachSpectrometer(__result));
    }
}

[HarmonyPatch(typeof(HydroponicDirectory), "PlantAnalyser", new Type[] { })]
internal static class PlantAnalyserCreatedPatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem __result)
    {
        PatchGuard.Safe("plant analyser toggle", () => PlantAnalyserMode.Attach(__result));
        PatchGuard.Safe("plant analyser targets", () => ScannerTargets.AttachPlantAnalyser(__result));
    }
}

[HarmonyPatch(typeof(EmporiumEntry), "OneSecPrefixFunction", new Type[] { })]
internal static class PlantAnalyserTickPatch
{
    [HarmonyPostfix]
    internal static void Postfix()
    {
        PatchGuard.Safe("plant analyser tick reset", PlantAnalyserMode.Reset);
    }
}

// Double-clicking the plant analyser toggles the tooltip mode. The old
// targeting use stays available from the context menu's Activate action.
[HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction", new Type[] { typeof(GameItem), typeof(Vector2) })]
internal static class PlantAnalyserDoubleClickPatch
{
    [HarmonyPrefix]
    internal static bool Prefix(GameItem newItem)
    {
        if (newItem == null
            || !string.Equals(newItem.identifier, "plant_analyser", StringComparison.Ordinal)
            || !newItem.MayToggleSlotItem()
            || !newItem.CanToggleSlotItem())
        {
            return true;
        }

        newItem.ToggleSlotItem();
        return false;
    }
}

// Widen seed tooltips enough for the plant analyser readout, like the gene
// scanner widens them for the genetics readout.
[HarmonyPatch(typeof(PlantGeneticsHelper), "GetTooltipWidth", new Type[] { typeof(GameItem), typeof(int) })]
internal static class PlantAnalyserTooltipWidthPatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem item, ref int __result)
    {
        if (!Settings.PlantForecast
            || !PlantAnalyserMode.IsOn
            || item == null
            || !item.IsTag("SEED_ITEM_TAG")
            || HydroponicHelper.GetPlant(item) == null)
        {
            return;
        }

        __result = Math.Max(__result, 72);
    }
}

// Legacy detailed plant-analyser window: keep the overnight health line while
// the toggle/tooltip mode is being validated.
[HarmonyPatch(typeof(PlantAnalyserUIManager), "Refresh", new Type[] { })]
internal static class PlantAnalyserRefreshPatch
{
    [HarmonyPostfix]
    internal static void Postfix(PlantAnalyserUIManager __instance)
    {
        PatchGuard.Safe("plant analyser window forecast", () => PlantAnalyserForecast.Append(__instance));
    }
}

[HarmonyPatch(typeof(WineHelper), "InitWineBottle", new Type[] { typeof(GameItem) })]
internal static class WineBottleCreatedPatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem item)
    {
        PatchGuard.Safe("wine bottle scanner target", () => ScannerTargets.AttachWineBottle(item));
    }
}

// When a module is added/removed from a machine, its performance/quality/
// efficiency bonuses change. Force the cached tooltip to re-render so the
// forecast shown on hover reflects the new module state immediately.
[HarmonyPatch(typeof(ModuleHelper), "ComputeModuleEffect", new Type[] { typeof(List<GameItem>), typeof(GameItem) })]
internal static class ModuleEffectComputedPatch
{
    [HarmonyPostfix]
    internal static void Postfix()
    {
        PatchGuard.Safe("tooltip invalidate", () => TooltipController.InvalidateTooltip());
    }
}

// Expand the hydroponic progress line ("9/18") with the overnight forecast arrow
// ("9/18 -> 18/18") instead of adding a separate duplicate Progress line.
[HarmonyPatch(typeof(MachineHydroponic), "CreateMachineTooltip", new Type[] { typeof(RichTextBuilder), typeof(GameItem) })]
internal static class HydroponicTooltipPatch
{
    [HarmonyPrefix]
    internal static bool Prefix(RichTextBuilder builder, GameItem item)
    {
        if (!Settings.HydroponicForecast || item == null || !item.IsTag("HYDROPONIC_MACHINE_TAG"))
        {
            return true;
        }

        if (MachineProgressHelper.GetMachineState(item).Equals(MachineProgressHelper.STATE_WORKING))
        {
            builder.AddLine(LocHelper.GetLocalizedMechanic("mech_hydroponic_tooltip_status", MachineHydroponic.GetGrowStatus(item)), ignoreEmpty: true, RenderHandler.ColorPalette.LightGreen);
            var (current, target) = MachineProgressHelper.GetProgress(item);
            builder.AddProgressBar((float)current / (float)Mathf.Max(1, target), 10, RenderHandler.ColorPalette.LightGreen, RenderHandler.ColorPalette.VeryDarkGreen, null, " ");
            int speed = item.GetTagReadonly(MachineProgressHelper.CURRENT_PROCESSING_SPEED_TAG).GetInt();
            int after = Mathf.Min(current + speed, target);
            builder.AddLine(current + "/" + target + " -> " + after + "/" + target, ignoreEmpty: true, RenderHandler.ColorPalette.LightGreen);
        }
        else
        {
            builder.AddLine(LocHelper.GetLocalizedMechanic("mech_hydroponic_tooltip_ready"), ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
        }

        return false;
    }
}

// Reorder the DNA manipulator tooltip: "Required work" belongs directly under
// "Progress speed" instead of at the very bottom of the tooltip. The generic
// machinery tooltip's module block is re-added by DnaManipulatorTooltip after
// the required-work line, so skip it in its original position.
[HarmonyPatch(typeof(MachineryHelper), "AddTooltipModuleBonus", new Type[] { typeof(RichTextBuilder), typeof(GameItem), typeof(string), typeof(string), typeof(string) })]
internal static class DnaManipulatorModuleBonusPatch
{
    [HarmonyPrefix]
    internal static bool Prefix(GameItem item)
    {
        return item == null
            || !item.IsTag("DNA_MANIPULATOR_TAG")
            || DnaManipulatorTooltip.AllowModuleBonus;
    }
}

[HarmonyPatch(typeof(MachineDnaManipulator), "CreateMachineTooltip", new Type[] { typeof(RichTextBuilder), typeof(GameItem) })]
internal static class DnaManipulatorTooltipPatch
{
    [HarmonyPrefix]
    internal static bool Prefix(RichTextBuilder builder, GameItem item)
    {
        if (builder == null || item == null || !item.IsTag("DNA_MANIPULATOR_TAG"))
        {
            return true;
        }

        try
        {
            // Build into a scratch builder so a failure cannot leave a partial
            // duplicate section in the tooltip.
            RichTextBuilder reordered = new RichTextBuilder();
            DnaManipulatorTooltip.Render(reordered, item);
            builder.Add(reordered);
            return false;
        }
        catch (Exception ex)
        {
            ModEntry.Log?.Warning("Could not reorder DNA manipulator tooltip: " + ex);
            return true;
        }
    }
}

internal static class PatchGuard
{
    /// <summary>
    /// Runs a patch action and logs any exception, so a bug in the mod can never
    /// break item creation / game loading.
    /// </summary>
    internal static void Safe(string context, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            try
            {
                ModEntry.Log?.Warning("Patch '" + context + "' failed: " + ex);
            }
            catch
            {
                // Never let logging itself throw.
            }
        }
    }
}

// Give liquid containers a configure action that fills them with tap water while
// they sit in a water purifier.
[HarmonyPatch(typeof(WaterHelper), "InitLiquidContainerItem", new Type[] { typeof(GameItem), typeof(int), typeof(int), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(int) })]
internal static class LiquidContainerConfigurePatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem item)
    {
        if (item == null)
        {
            return;
        }

        item.onConfigureSlotItemFunc = (GameItem it, GameInventory inv, SlotMarker slot) => PurifierFill.Fill(it);
    }
}

// Give the water purifier machine itself a configure action that fills the empty
// container sitting in its container slot.
[HarmonyPatch(typeof(MachinePurifier), "WaterPurifier", new Type[] { })]
internal static class PurifierConfigurePatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem __result)
    {
        if (__result == null)
        {
            return;
        }

        __result.onConfigureSlotItemFunc = (GameItem it, GameInventory inv, SlotMarker slot) => PurifierFill.FillPurifierMachine(it);
    }
}

// Show the "Configure" button for a water container that is inside a purifier,
// or for a purifier whose container slot holds an empty container.
[HarmonyPatch(typeof(GameItem), "MayConfigureSlotItem", new Type[] { })]
internal static class MayConfigureSlotItemPatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem __instance, ref bool __result)
    {
        if (!__result && PurifierFill.IsFillable(__instance))
        {
            __result = true;
        }
    }
}

// Rename the "Configure" button to "Fill with tap water" for a purifier (or its
// empty container). The mesh is forced to update before the following width
// equalisation so the (longer) label actually widens the button background.
[HarmonyPatch(typeof(ItemContextHandler), "SetButtonColor", new Type[] { typeof(RichTextElement), typeof(RichTextElement), typeof(bool) })]
internal static class ConfigureButtonTextPatch
{
    [HarmonyPostfix]
    internal static void Postfix(ItemContextHandler __instance, RichTextElement button, RichTextElement selectedButton, bool isEnabled)
    {
        if (button == null || button.handler == null || button.handler.gameObject.name != "nodeButtonConfigure")
        {
            return;
        }

        GameItem item = PurifierFill.GetCurrentItem();
        if (item == null || !PurifierFill.IsFillable(item))
        {
            return;
        }

        RenderHandler.ColorPalette color = isEnabled
            ? (button == selectedButton ? RenderHandler.ColorPalette.VeryLightGray : RenderHandler.ColorPalette.LightCyan)
            : RenderHandler.ColorPalette.DarkGray;
        button.SetText("Fill with tap water", 10000, color);
        button.GetText().text.ForceMeshUpdate();

        // Keep this row as wide as the other rows. The companion "Purifier
        // Forecast & Water Testing" mod widens the menu but leaves the
        // configure row out, which shows a strip of the window background.
        int widest = PurifierFill.GetWidestSiblingButton(__instance);
        if (widest > button.widthPixels)
        {
            button.SetFixedSize(widest, -1);
        }
    }
}
