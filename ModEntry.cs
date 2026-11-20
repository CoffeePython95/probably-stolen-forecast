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
        ModHook.OnWakingUpLate += OnWakingUp;
        ModHook.OnModConfigApplied += OnConfigApplied;
        Log.Log("Production Forecast & Water Testing enabled.");
    }

    public void OnDisable()
    {
        Enabled = false;
        ModHook.OnCreateTooltipLate -= TooltipController.OnTooltipLate;
        ModHook.OnGameLoadedNormal -= OnGameLoaded;
        ModHook.OnWakingUpLate -= OnWakingUp;
        ModHook.OnModConfigApplied -= OnConfigApplied;
        Log.Log("Production Forecast & Water Testing disabled.");
    }

    private static void OnGameLoaded()
    {
        // Items that were saved while sitting inside a fridge/hydroponic already
        // carry the forecast feature. Re-sync every item so tags stay accurate.
        FridgeForecast.ReconcileAll();
        HydroponicForecast.RefreshAllSeedTags();
        FurnaceForecast.RefreshAllFurnaces();
    }

    private static void OnWakingUp()
    {
        // The night cycle has advanced growth progress, so refresh the
        // "Harvest in N nights" tags on growing seeds, and re-evaluate which
        // furnace inputs will be consumed next. Items chilled/frozen during the
        // night no longer need their [forecast] tag, so reconcile fridges too.
        HydroponicForecast.RefreshAllSeedTags();
        FurnaceForecast.RefreshAllFurnaces();
        FridgeForecast.ReconcileAll();
    }

    private static void OnConfigApplied(string modId)
    {
        // Toggling a forecast setting on/off should add or remove tags right away.
        if (modId == ModId)
        {
            FridgeForecast.ReconcileAll();
            HydroponicForecast.RefreshAllSeedTags();
        }
    }
}
