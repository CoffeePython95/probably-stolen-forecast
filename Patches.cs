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
