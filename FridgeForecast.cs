using System;
using System.Collections.Generic;

namespace ProductionForecast;

/// <summary>
/// Adds a [forecast] item feature to anything placed in a fridge, and removes it
/// when the item is taken out. The feature shows which tag ([chilled]/[frozen]/
/// [ice cold]) and value change the item will receive at the end of the night.
/// </summary>
internal static class FridgeForecast
{
    internal const string ForecastFeatureId = "forecast";

    private const string ForecastCategory = "forecast";

    // Mirrors MachineFridge's night logic so the forecast matches the real
    // outcome. Values are the innate value modifiers of the chilled/frozen/ice
    // cold features (MachineFridge.CHILLED_VALUE_BONUS, FROZEN_VALUE_BONUS,
    // ICE_COLD_VALUE_BONUS).
    private const int ChilledBonus = 20;
    private const int FrozenBonus = 25;
    private const int IceColdBonus = 25;

    /// <summary>Called from a Harmony postfix every time a fridge is created.</summary>
    internal static void Attach(GameItem fridge)
    {
        if (fridge == null || !fridge.IsTag("FRIDGE_TAG"))
        {
            return;
        }

        HookZone(MachineFridge.GetChillZone(fridge), inFreezeZone: false);
        HookZone(MachineFridge.GetFreezeZone(fridge), inFreezeZone: true);
    }

    private static void HookZone(GameGridInventory zone, bool inFreezeZone)
    {
        if (zone == null)
        {
            return;
        }

        zone.onSlotAddItemEndFunc = (Action<GameItem, GameInventory, SlotMarker>)Delegate.Combine(
            zone.onSlotAddItemEndFunc,
            (Action<GameItem, GameInventory, SlotMarker>)((GameItem item, GameInventory inv, SlotMarker slot) => Apply(item, inFreezeZone)));

        zone.onSlotRemoveItemEndFunc = (Action<GameItem, GameInventory, SlotMarker>)Delegate.Combine(
            zone.onSlotRemoveItemEndFunc,
            (Action<GameItem, GameInventory, SlotMarker>)((GameItem item, GameInventory inv, SlotMarker slot) => Remove(item)));
    }

    /// <summary>Adds or refreshes the [forecast] feature on an item inside a fridge.</summary>
    internal static void Apply(GameItem item, bool inFreezeZone)
    {
        if (item == null || !Settings.FridgeForecast)
        {
            return;
        }

        string text = ForecastText(item, inFreezeZone);
        ItemFeature feature = item.FindItemFeatureByID(ForecastFeatureId);

        if (string.IsNullOrEmpty(text))
        {
            if (feature != null)
            {
                Remove(item);
            }

            return;
        }

        if (feature == null)
        {
            feature = new ItemFeature(ItemFeature.FeatureType.Normale)
            {
                identifier = ForecastFeatureId,
                category = ForecastCategory,
                valueStage = ItemFeature.ValueStage.Innate,
                isExposable = false,
                isFeatureMatch = true
            };
            feature.SetPreExposedValueMod(0);
            item.AddItemFeature(feature);
        }

        string display = "[Forecast] " + text;
        feature.SetPublicDisplay(display);
        feature.SetActualDisplay(display);
    }

    /// <summary>Removes the [forecast] feature when an item leaves a fridge.</summary>
    internal static void Remove(GameItem item)
    {
        if (item != null)
        {
            item.RemoveItemFeatureByID(ForecastFeatureId);
        }
    }

    /// <summary>
    /// Returns the human-readable forecast ("Chilled (+20%)") for an item inside
    /// a fridge zone, or null when the fridge would not add a feature to it.
    /// </summary>
    internal static string ForecastText(GameItem item, bool inFreezeZone)
    {
        if (item == null)
        {
            return null;
        }

        // Spirit (nudka): chilled in the chill zone, ice cold in the freeze zone.
        if (MachineFridge.IsSpirit(item))
        {
            return inFreezeZone
                ? Format("Ice Cold", IceColdBonus)
                : Format("Chilled", ChilledBonus);
        }

        // Only ice cream freezes, and only in the freeze zone.
        if (MachineFridge.IsFreezable(item))
        {
            return inFreezeZone ? Format("Frozen", FrozenBonus) : null;
        }

        // Beverages / water rations / premium water get chilled in either zone.
        if (MachineFridge.IsChillable(item))
        {
            return Format("Chilled", ChilledBonus);
        }

        // Plain liquid containers are only cooled (temperature), no tag is added.
        return null;
    }

    private static string Format(string tag, int bonus)
    {
        return tag + " (+" + bonus + "% value)";
    }

    /// <summary>Reconciles every owned item after a save/load or game start.</summary>
    internal static void ReconcileAll()
    {
        if (!Settings.FridgeForecast || !PlayerStore.HasInstance)
        {
            return;
        }

        try
        {
            List<GameItem> items = PlayerStore.Instance.FindAllItem();
            foreach (GameItem item in items)
            {
                bool inFreezeZone;
                GameItem fridge = FindFridge(item, out inFreezeZone);
                bool hasForecast = item.FindItemFeatureByID(ForecastFeatureId) != null;

                if (fridge != null)
                {
                    if (!hasForecast)
                    {
                        Apply(item, inFreezeZone);
                    }
                }
                else if (hasForecast)
                {
                    Remove(item);
                }
            }
        }
        catch (Exception ex)
        {
            ModEntry.Log.Warning("Fridge forecast reconcile failed: " + ex);
        }
    }

    /// <summary>Walks the parent chain to find the fridge an item sits in, if any.</summary>
    private static GameItem FindFridge(GameItem item, out bool inFreezeZone)
    {
        inFreezeZone = false;

        GameInventory inventory = item?.parentInventory;
        while (inventory != null)
        {
            GameItem parent = inventory.GetParentItem();
            if (parent != null && parent.IsTag("FRIDGE_TAG"))
            {
                inFreezeZone = item.parentInventory == MachineFridge.GetFreezeZone(parent);
                return parent;
            }

            inventory = parent?.parentInventory;
        }

        return null;
    }
}
