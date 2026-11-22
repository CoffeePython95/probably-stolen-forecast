using System;
using System.Reflection;

namespace ProductionForecast;

/// <summary>
/// Adds a "Fill with tap water" context-menu action to a water container sitting
/// inside a water purifier, filling it to the purifier's current max purifiable
/// amount.
/// </summary>
internal static class PurifierFill
{
    private static FieldInfo currentItemField;

    internal static bool IsFillableContainer(GameItem item)
    {
        if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG"))
        {
            return false;
        }

        if (WaterHelper.GetTotalVolume(item) > 0)
        {
            return false;
        }

        GameItem parent = item.parentInventory?.GetParentItem();
        return parent != null && string.Equals(parent.identifier, "water_purifier", StringComparison.Ordinal);
    }

    internal static void Fill(GameItem container)
    {
        GameItem purifier = container?.parentInventory?.GetParentItem();
        if (purifier == null || !string.Equals(purifier.identifier, "water_purifier", StringComparison.Ordinal))
        {
            return;
        }

        long maxVolumeUl = PurifierForecast.ComputeMaxVolumeUl(purifier);
        long current = WaterHelper.GetTotalVolume(container);
        long capacity = WaterHelper.GetTotalCapacity(container);
        long target = Math.Min(maxVolumeUl, capacity);
        long toAdd = Math.Max(0L, target - current);
        if (toAdd <= 0)
        {
            return;
        }

        int tapPurity = PurifierForecast.GetCurrentTapPurity();
        WaterHelper.AddWater(container, 1, (int)toAdd, useRange: true, tapPurity, tapPurity);
    }

    internal static GameItem GetCurrentItem()
    {
        if (ItemContextHandler.current == null)
        {
            return null;
        }

        if (currentItemField == null)
        {
            currentItemField = typeof(ItemContextHandler).GetField("currentItem", BindingFlags.NonPublic | BindingFlags.Instance);
        }

        return currentItemField?.GetValue(ItemContextHandler.current) as GameItem;
    }
}
