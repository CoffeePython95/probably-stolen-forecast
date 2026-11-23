namespace ProductionForecast;

/// <summary>
/// Mod settings, exposed through the game's ModConfig system so the Mods screen
/// builds the rows automatically.
/// </summary>
internal static class Settings
{
    private const string ForecastSection = "Forecasts";
    private const string WaterSection = "Water testing";

    private static ConfigEntry<bool> furnaceForecast;
    private static ConfigEntry<bool> hydroponicForecast;
    private static ConfigEntry<bool> fridgeForecast;
    private static ConfigEntry<bool> waterTesting;
    private static ConfigEntry<bool> aquascanForecast;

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
    }

    internal static bool FurnaceForecast => furnaceForecast == null || furnaceForecast.Value;

    internal static bool HydroponicForecast => hydroponicForecast == null || hydroponicForecast.Value;

    internal static bool FridgeForecast => fridgeForecast == null || fridgeForecast.Value;

    internal static bool WaterTesting => waterTesting == null || waterTesting.Value;

    internal static bool AquascanForecast => aquascanForecast == null || aquascanForecast.Value;
}
