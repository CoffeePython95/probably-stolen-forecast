namespace ProductionForecast;

/// <summary>
/// Mod settings, exposed through the game's ModConfig system so the Mods screen
/// builds the rows automatically.
/// </summary>
internal static class Settings
{
    private const string ForecastSection = "Forecasts";
    private const string WaterSection = "Water testing";
    private const string ScannerSection = "Scanners";

    private static ConfigEntry<bool> furnaceForecast;
    private static ConfigEntry<bool> hydroponicForecast;
    private static ConfigEntry<bool> plantForecast;
    private static ConfigEntry<bool> evaporatorForecast;
    private static ConfigEntry<bool> fridgeForecast;
    private static ConfigEntry<bool> waterTesting;
    private static ConfigEntry<bool> aquascanForecast;
    private static ConfigEntry<bool> scannerBars;
    private static ConfigEntry<bool> scannerTargets;

    internal static void Initialize()
    {
        ModConfig config = ModHelper.GetConfig(ModEntry.ModId);

        furnaceForecast = config.Define(
            "furnace_forecast",
            true,
            ForecastSection,
            () => "Furnace forecast",
            () => "Show which ingots (quality and quantity) a furnace will produce overnight, together with the quality/efficiency breakpoints.");

        hydroponicForecast = config.Define(
            "hydroponic_forecast",
            true,
            ForecastSection,
            () => "Hydroponics forecast",
            () => "Show growth progress after the night, water usage/quality changes, the real mineral content of the water, and quality/performance/efficiency breakpoints.");

        evaporatorForecast = config.Define(
            "evaporator_forecast",
            true,
            ForecastSection,
            () => "Evaporator forecast",
            () => "Show how much liquid the evaporator will evaporate overnight and how much it will recover into the distillate, given the current contents, modules and power.");

        plantForecast = config.Define(
            "plant_forecast",
            true,
            ForecastSection,
            () => "Plant analyser tooltip",
            () => "Double-click the plant analyser to toggle its readout in plant tooltips. Activate it from the context menu to open the detailed analysis. The tooltip shows the optimal nutriment range (with the water's mineral content now -> after the night), mineral use, water usage, contaminant sensitivity with the maximum safe contaminant percentage, and the growth score after one night.");

        fridgeForecast = config.Define(
            "fridge_forecast",
            true,
            ForecastSection,
            () => "Fridge forecast tag",
            () => "Add a [forecast] tag to items placed in a fridge. The tag shows the value change and which tag ([chilled]/[frozen]/[ice cold]) the item will receive overnight, and disappears when the item is taken out.");

        waterTesting = config.Define(
            "water_testing",
            true,
            WaterSection,
            () => "Real mineral content",
            () => "Show the real mineral content of water as a percentage of the water itself (not of the whole container volume), only while it sits in a hydroponic.");

        aquascanForecast = config.Define(
            "aquascan_forecast",
            true,
            WaterSection,
            () => "Scanner overnight forecast",
            () => "When the aquascan or the composition spectrometer (chem scanner) is used on water inside a hydroponic, show the projected overnight change of each substance. Green when pollutants decrease or water/mineral increase, red otherwise.");

        scannerBars = config.Define(
            "scanner_bars",
            true,
            WaterSection,
            () => "Composition bars",
            () => "Show the scanned liquid composition as bars. The part of the bar that changes overnight is coloured green (good) or red (bad), with a length proportional to the projected change.");

        scannerTargets = config.Define(
            "scanner_targets",
            true,
            ScannerSection,
            () => "Better scanner targets",
            () => "Use the aquascan and composition spectrometer on a machine to scan the liquid inside, or on a tap to sample today's tap water. The plant analyser can inspect a plant growing in a hydroponic, and the water scanners can scan wine bottles.");
    }

    internal static bool FurnaceForecast => furnaceForecast == null || furnaceForecast.Value;

    internal static bool HydroponicForecast => hydroponicForecast == null || hydroponicForecast.Value;

    internal static bool PlantForecast => plantForecast == null || plantForecast.Value;

    internal static bool EvaporatorForecast => evaporatorForecast == null || evaporatorForecast.Value;

    internal static bool FridgeForecast => fridgeForecast == null || fridgeForecast.Value;

    internal static bool WaterTesting => waterTesting == null || waterTesting.Value;

    internal static bool AquascanForecast => aquascanForecast == null || aquascanForecast.Value;

    internal static bool ScannerBars => scannerBars == null || scannerBars.Value;

    internal static bool ScannerTargets => scannerTargets == null || scannerTargets.Value;
}
