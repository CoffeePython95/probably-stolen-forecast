using System;
using System.Collections.Generic;
using HarmonyLib;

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

// Whenever a hydroponic machine is created, hook its seed slot so the seed gets
// a [forecast] tag (harvest readiness) while it is inserted.
[HarmonyPatch(typeof(MachineHydroponic), "Hydroponic", new Type[] { })]
internal static class HydroponicCreatedPatch
{
    [HarmonyPostfix]
    internal static void Postfix(GameItem __result)
    {
        PatchGuard.Safe("hydroponic attach", () => HydroponicForecast.Attach(__result));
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
