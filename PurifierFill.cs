using System;
using System.Reflection;

namespace ProductionForecast;

/// <summary>
/// Adds a "Fill with tap water" context-menu action to an empty water container
/// sitting inside a water purifier (or directly on the purifier itself), filling
/// it to the purifier's current max purifiable amount.
/// </summary>
internal static class PurifierFill
{
    private static FieldInfo currentItemField;

    /// <summary>
    /// True when the item is an empty liquid container sitting in a water purifier.
    /// </summary>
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
        return IsPurifier(parent);
    }

    /// <summary>
    /// True when the item is a water purifier whose container slot holds an empty
    /// liquid container.
    /// </summary>
    internal static bool IsFillablePurifierMachine(GameItem item)
    {
        if (!IsPurifier(item))
        {
            return false;
        }

        GameItem container = GetBottleContainer(item);
        return container != null && WaterHelper.GetTotalVolume(container) == 0;
    }

    /// <summary>Any item the "Fill with tap water" action applies to.</summary>
    internal static bool IsFillable(GameItem item)
    {
        return IsFillableContainer(item) || IsFillablePurifierMachine(item);
    }

    private static bool IsPurifier(GameItem item)
    {
        return item != null && string.Equals(item.identifier, "water_purifier", StringComparison.Ordinal);
    }

    /// <summary>The container currently placed in the purifier's container slot.</summary>
    private static GameItem GetBottleContainer(GameItem purifier)
    {
        return MachineHelper.GetBodyStorage(purifier, 2) is GameSlotInventory slot ? slot.childItem : null;
    }

    /// <summary>Fills a container that sits directly in a purifier.</summary>
    internal static void Fill(GameItem container)
    {
        GameItem purifier = container?.parentInventory?.GetParentItem();
        if (!IsPurifier(purifier))
        {
            return;
        }

        FillContainer(purifier, container);
    }

    /// <summary>Fills the empty container inside a purifier machine.</summary>
    internal static void FillPurifierMachine(GameItem machine)
    {
        GameItem container = GetBottleContainer(machine);
        if (container == null)
        {
            return;
        }

        FillContainer(machine, container);
    }

    private static void FillContainer(GameItem purifier, GameItem container)
    {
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

    private static readonly string[] SiblingFieldNames =
    {
        "buttonOpen", "buttonUse", "buttonEquip", "buttonActivate", "buttonToggle", "buttonUnload", "buttonPin"
    };

    private static readonly FieldInfo[] SiblingFields = new FieldInfo[SiblingFieldNames.Length];

    /// <summary>
    /// The widest of the seven vanilla context-menu rows. Other mods (such as
    /// Purifier Forecast &amp; Water Testing) widen those rows but skip the
    /// configure button, so the configure row has to match them explicitly or a
    /// strip of the window background is left visible on its right.
    /// </summary>
    internal static int GetWidestSiblingButton(ItemContextHandler handler)
    {
        if (handler == null)
        {
            return 0;
        }

        int widest = 0;
        for (int i = 0; i < SiblingFieldNames.Length; i++)
        {
            if (SiblingFields[i] == null)
            {
                SiblingFields[i] = typeof(ItemContextHandler).GetField(SiblingFieldNames[i], BindingFlags.NonPublic | BindingFlags.Instance);
            }

            if (SiblingFields[i]?.GetValue(handler) is RichTextElement sibling
                && sibling.handler != null
                && sibling.handler.gameObject.activeSelf)
            {
                widest = Math.Max(widest, sibling.widthPixels);
            }
        }

        return widest;
    }
}
