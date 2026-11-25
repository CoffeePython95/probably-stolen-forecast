using System;
using System.Reflection;

namespace ProductionForecast;

/// <summary>
/// Dispatches tooltip additions from the game's ModHook.OnCreateTooltipLate
/// event. Each forecast renderer is guarded so a failure in one never breaks the
/// others or the vanilla tooltip.
/// </summary>
internal static class TooltipController
{
    private static FieldInfo tooltipCacheField;

    internal static void OnTooltipLate(RichTextBuilder builder, GameItem item)
    {
        if (!ModEntry.Enabled || builder == null || item == null)
        {
            return;
        }

        if (Settings.FurnaceForecast)
        {
            Safe(builder, item, FurnaceForecast.Render, "furnace");
        }

        if (Settings.HydroponicForecast)
        {
            Safe(builder, item, HydroponicForecast.Render, "hydroponic");
        }

        if (Settings.EvaporatorForecast)
        {
            Safe(builder, item, EvaporatorForecast.Render, "evaporator");
        }

        if (Settings.FridgeForecast)
        {
            Safe(builder, item, FridgeForecast.Render, "fridge tag");
        }

        Safe(builder, item, PurifierForecast.Render, "purifier");

        if (Settings.WaterTesting)
        {
            Safe(builder, item, WaterForecast.Render, "water");
        }

        if (Settings.PlantForecast)
        {
            Safe(builder, item, PlantAnalyserForecast.Render, "plant analysis");
        }
    }

    private static void Safe(RichTextBuilder builder, GameItem item, Action<RichTextBuilder, GameItem> render, string name)
    {
        try
        {
            render(builder, item);
        }
        catch (Exception ex)
        {
            ModEntry.Log.Warning("Could not render " + name + " forecast for '" + (item?.identifier ?? "?") + "': " + ex);
        }
    }

    /// <summary>
    /// Forces the cached item tooltip to be re-rendered on the next frame. The
    /// game only rebuilds the tooltip window when the built RichText hash differs
    /// from its cache, so we reset that cache when module effects change.
    /// </summary>
    internal static void InvalidateTooltip()
    {
        try
        {
            if (OverlayHandler.current == null)
            {
                return;
            }

            if (tooltipCacheField == null)
            {
                tooltipCacheField = typeof(OverlayHandler).GetField("previousRichTextCache", BindingFlags.NonPublic | BindingFlags.Instance);
            }

            tooltipCacheField?.SetValue(OverlayHandler.current, null);
        }
        catch (Exception ex)
        {
            ModEntry.Log.Warning("Could not invalidate tooltip cache: " + ex);
        }
    }
}
