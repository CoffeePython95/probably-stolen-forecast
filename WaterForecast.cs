namespace ProductionForecast;

/// <summary>
/// "Water testing" — adds content information to a machine's water container
/// tooltip:
/// - hydroponic: real mineral content (relative to water),
/// - hydroponic + aquaculture (RAS): total contaminant content (relative to the
///   whole container volume).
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

        bool inHydroponic = HydroponicForecast.FindHydroponic(item) != null;
        bool inRas = FindRas(item) != null;
        if (!inHydroponic && !inRas)
        {
            return;
        }

        // Mineral is the nutrient a plant consumes, so it is reported separately
        // (relative to water) and only for hydroponics.
        if (inHydroponic)
        {
            int mineral = WaterHelper.GetContaminantPercentage(item, "mineral");
            if (mineral > 0)
            {
                builder.AddLine(
                    "Real mineral content: " + (mineral / 100.0).ToString("F2") + "% (of water)",
                    ignoreEmpty: true,
                    RenderHandler.ColorPalette.LightYellow);
            }
        }

        // Total contaminants (everything that is neither water nor mineral) as a
        // percentage of the whole container volume.
        long contaminants = 0;
        foreach (Liquid liquid in Liquid.Liquids)
        {
            if (liquid.identifier == "water" || liquid.identifier == "mineral")
            {
                continue;
            }

            contaminants += item.GetTagReadonly(liquid.currentPart).GetInt();
        }

        int total = WaterHelper.GetTotalVolume(item);
        if (total > 0 && contaminants > 0)
        {
            float percent = (float)contaminants / total * 100f;
            builder.AddLine(
                "Contaminants: " + percent.ToString("F1") + "% (of bottle)",
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightYellow);
        }
    }

    private static GameItem FindRas(GameItem water)
    {
        GameItem parent = water?.parentInventory?.GetParentItem();
        while (parent != null)
        {
            if (parent.IsTag("RAS_TAG"))
            {
                return parent;
            }

            parent = parent.parentInventory?.GetParentItem();
        }

        return null;
    }
}
