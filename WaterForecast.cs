namespace ProductionForecast;

/// <summary>
/// "Water testing" — shows the real content of a machine's water tank:
/// - hydroponic: mineral content relative to water,
/// - aquaculture (RAS): organic waste percentage.
///
/// Only shown while the container sits inside the relevant machine.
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

        if (HydroponicForecast.FindHydroponic(item) != null)
        {
            int mineral = WaterHelper.GetContaminantPercentage(item, "mineral");
            if (mineral > 0)
            {
                builder.AddLine(
                    "Real mineral content: " + (mineral / 100.0).ToString("F2") + "% (of water)",
                    ignoreEmpty: true,
                    RenderHandler.ColorPalette.LightYellow);
            }

            return;
        }

        if (WaterScannerForecast.FindRas(item) != null)
        {
            float waste = AquacultureHelper.GetWastePercent(item);
            if (waste > 0f)
            {
                builder.AddLine(
                    "Waste: " + waste.ToString("F1") + "%",
                    ignoreEmpty: true,
                    RenderHandler.ColorPalette.LightYellow);
            }
        }
    }
}
