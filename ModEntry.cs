using System;

namespace ProductionForecast;

/// <summary>
/// Built-in Probably Stolen mod entry point.
/// Adds overnight production forecasts to furnaces, hydroponics and fridges,
/// plus real mineral-content water testing.
/// </summary>
public sealed class ModEntry : IMod
{
    internal const string ModId = "production_forecast";

    internal static bool Enabled { get; private set; }

    internal static ModLog Log { get; private set; }

    public void Init(ModManifest manifest)
    {
        Log = new ModLog(manifest);
        try
        {
            Settings.Initialize();
        }
        catch (Exception ex)
        {
            Log.Error("Could not initialize settings: " + ex);
        }
    }

    public void OnEnable()
    {
        if (Enabled)
        {
            return;
        }

        Enabled = true;
        ModHook.OnCreateTooltipLate += TooltipController.OnTooltipLate;
        ModHook.OnGameLoadedNormal += OnGameLoaded;
        Log.Log("Production Forecast & Water Testing enabled.");
    }

    public void OnDisable()
    {
        Enabled = false;
        ModHook.OnCreateTooltipLate -= TooltipController.OnTooltipLate;
        ModHook.OnGameLoadedNormal -= OnGameLoaded;
        Log.Log("Production Forecast & Water Testing disabled.");
    }

    private static void OnGameLoaded()
    {
        // Items that were saved while sitting inside a fridge already carry the
        // forecast feature. Re-sync every item so tags stay accurate after load.
        FridgeForecast.ReconcileAll();
    }
}
