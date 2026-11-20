namespace ProductionForecast;

/// <summary>
/// "Water testing" — shows the real mineral content of a water container as a
/// percentage of the water itself. The vanilla water scanner reports every
/// liquid as a percentage of the whole container volume; the plant in a
/// hydroponic only cares about the concentration relative to water, which is
/// what the growth checks (HydroponicHelper.HandleNutriment) actually use.
///
/// This is only shown for water that is currently sitting in a hydroponic.
/// </summary>
internal static class WaterForecast
{
    internal static void Render(RichTextBuilder builder, GameItem item)
    {
        if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG") || item.IsTag("WINE_CONTAINER_TAG"))
        {
            return;
        }

        if (WaterHelper.IsEmpty(item))
        {
            return;
        }

        // Only relevant while the container is in a hydroponic water slot.
        if (HydroponicForecast.FindHydroponic(item) == null)
        {
            return;
        }

        int mineral = WaterHelper.GetContaminantPercentage(item, "mineral");
        if (mineral <= 0)
        {
            return;
        }

        builder.AddLine(
            "Real mineral content: " + (mineral / 100.0).ToString("F2") + "% (of water)",
            ignoreEmpty: true,
            RenderHandler.ColorPalette.LightYellow);
    }
}
