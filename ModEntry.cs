using System;
using System.Collections.Generic;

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
        // One item scan is shared by both reconcilers instead of each walking
        // every store window itself.
        ReconcileAll();
    }

    private static void OnWakingUp()
    {
        ReconcileAll();
    }

    private static void ReconcileAll()
    {
        try
        {
            ScannerTargets.ClearSamples();

            if (!PlayerStore.HasInstance)
            {
                return;
            }

            List<GameItem> items = PlayerStore.Instance.FindAllItem();
            FridgeForecast.ReconcileAll(items);
            FurnaceForecast.RefreshAllFurnaces(items);
        }
        catch (Exception ex)
        {
            Log.Warning("Mod reconcile failed: " + ex);
        }
    }

    private static void OnConfigApplied(string modId)
    {
        // Toggling a forecast setting on/off should add or remove tags right away.
        if (modId == ModId)
        {
            ReconcileAll();
        }
    }
}
