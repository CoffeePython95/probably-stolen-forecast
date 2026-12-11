namespace ProductionForecast;

/// <summary>
/// Mod settings, exposed through the game's ModConfig system so the Mods screen
/// builds the rows automatically.
/// </summary>
internal static class Settings
{
    private const string ForecastSection = "Forecasts";
    private const string WaterSection = "Water testing";
    private const string ClienteleSection = "Clientele";

    private static ConfigEntry<bool> furnaceForecast;
    private static ConfigEntry<bool> hydroponicForecast;
    private static ConfigEntry<bool> evaporatorForecast;
    private static ConfigEntry<bool> fridgeForecast;
    private static ConfigEntry<bool> waterTesting;
    private static ConfigEntry<bool> clienteleValues;
    private static ConfigEntry<bool> clienteleEvents;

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

        clienteleValues = config.Define(
            "clientele_values",
            true,
            ClienteleSection,
            () => "Buyer category values",
            () => "In the Clientele panel, show each buyer category's current showcase worth and next buyer-tier breakpoint, how many buyers the display case will bring, and the event price effects, all coloured by bracket.");

        clienteleEvents = config.Define(
            "clientele_events",
            true,
            ClienteleSection,
            () => "Event forecast",
            () => "In the Clientele panel, list the customers added by current events (for example shortage buyers) and show event price effects on the buyer category values.");
    }

    internal static bool FurnaceForecast => furnaceForecast == null || furnaceForecast.Value;

    internal static bool HydroponicForecast => hydroponicForecast == null || hydroponicForecast.Value;

    internal static bool EvaporatorForecast => evaporatorForecast == null || evaporatorForecast.Value;

    internal static bool FridgeForecast => fridgeForecast == null || fridgeForecast.Value;

    internal static bool WaterTesting => waterTesting == null || waterTesting.Value;

    internal static bool ClienteleValues => clienteleValues == null || clienteleValues.Value;

    internal static bool ClienteleEvents => clienteleEvents == null || clienteleEvents.Value;
}
