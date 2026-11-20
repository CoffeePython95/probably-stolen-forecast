using System;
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
        FridgeForecast.Attach(__result);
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
        HydroponicForecast.Attach(__result);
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
        FurnaceForecast.Attach(__result);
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
        WaterScannerForecast.Append(__instance);
    }
}
