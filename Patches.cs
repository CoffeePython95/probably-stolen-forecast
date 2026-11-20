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
