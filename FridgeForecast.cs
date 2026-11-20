using System;
using System.Collections.Generic;

namespace ProductionForecast;

/// <summary>
/// Adds a [forecast] item feature to anything placed in a fridge, and removes it
/// when the item is taken out. The feature shows which tag ([chilled]/[frozen]/
/// [ice cold]) and value change the item will receive at the end of the night.
///
/// The feature is hidden from the generic label renderer and drawn by
/// <see cref="Render"/> instead, so it does not get the "[Label]" prefix.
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

    private struct ForecastInfo
    {
        public string Text;
        public string FeatureId;
    }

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

        ForecastInfo info = ForecastFor(item, inFreezeZone);
        ItemFeature feature = item.FindItemFeatureByID(ForecastFeatureId);

        if (string.IsNullOrEmpty(info.Text))
        {
            if (feature != null)
            {
                Remove(item);
            }

            return;
        }

        // If the item already carries the tag the forecast predicts, the
        // forecast is redundant — drop it.
        if (!string.IsNullOrEmpty(info.FeatureId) && item.FindItemFeatureByID(info.FeatureId) != null)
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
            feature.SetPublicHidden(true);
            item.AddItemFeature(feature);
        }

        string display = "[Forecast] " + info.Text;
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

    /// <summary>Renders the [forecast] line in the tooltip, without a label prefix.</summary>
    internal static void Render(RichTextBuilder builder, GameItem item)
    {
        if (item == null || !Settings.FridgeForecast)
        {
            return;
        }

        ItemFeature feature = item.FindItemFeatureByID(ForecastFeatureId);
        if (feature == null)
        {
            return;
        }

        builder.AddLine(" ", ignoreEmpty: true);
        builder.AddLine(feature.GetBaseCurrentDisplay(), ignoreEmpty: true, RenderHandler.ColorPalette.LightYellow);
    }

    /// <summary>Returns the forecast (text + predicted feature id) for an item in a fridge zone.</summary>
    private static ForecastInfo ForecastFor(GameItem item, bool inFreezeZone)
    {
        ForecastInfo info = default;
        if (item == null)
        {
            return info;
        }

        // Spirit (nudka): chilled in the chill zone, ice cold in the freeze zone.
        if (MachineFridge.IsSpirit(item))
        {
            return inFreezeZone
                ? Make(Format("Ice Cold", IceColdBonus), "iceCold")
                : Make(Format("Chilled", ChilledBonus), "chilled");
        }

        // Only ice cream freezes, and only in the freeze zone.
        if (MachineFridge.IsFreezable(item))
        {
            return inFreezeZone ? Make(Format("Frozen", FrozenBonus), "frozen") : info;
        }

        // Beverages / water rations / premium water get chilled in either zone.
        if (MachineFridge.IsChillable(item))
        {
            return Make(Format("Chilled", ChilledBonus), "chilled");
        }

        // Plain liquid containers are only cooled (temperature), no tag is added.
        return info;
    }

    private static ForecastInfo Make(string text, string featureId)
    {
        return new ForecastInfo { Text = text, FeatureId = featureId };
    }

    private static string Format(string tag, int bonus)
    {
        return tag + " (+" + bonus + "% value)";
    }

    /// <summary>Reconciles every owned item after a save/load, game start or settings change.</summary>
    internal static void ReconcileAll()
    {
        if (!PlayerStore.HasInstance)
        {
            return;
        }

        try
        {
            bool enabled = Settings.FridgeForecast;
            List<GameItem> items = PlayerStore.Instance.FindAllItem();
            foreach (GameItem item in items)
            {
                bool inFreezeZone;
                GameItem fridge = FindFridge(item, out inFreezeZone);
                bool hasForecast = item.FindItemFeatureByID(ForecastFeatureId) != null;

                if (enabled && fridge != null)
                {
                    Apply(item, inFreezeZone);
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
