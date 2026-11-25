using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// Turns the plant analyser into a toggle tool like the gene scanner. While the
/// analyser is on, every plant tooltip gets the analysis readout and the tool
/// icon shows a green scanner screen.
/// </summary>
internal static class PlantAnalyserMode
{
    private const string ToggleTag = "IS_ITEM_TOGGLE_ON_TAG";
    private const string IconKey = "plant_analyser_on";
    private const string Description = "Double-click to toggle the tooltip analysis. Right-click and choose Activate to analyse a seed or a hydroponic.";

    private static bool active;
    private static Sprite onSprite;

    internal static bool IsOn => active;

    /// <summary>Called once per second before every item's one-second hook.</summary>
    internal static void Reset()
    {
        active = false;
    }

    internal static void Attach(GameItem scanner)
    {
        if (scanner == null)
        {
            return;
        }

        scanner.mayToggleSlotItemFunc = (GameItem s, GameInventory _, SlotMarker _) => GeneralHelper.IsItemOwned(s);
        scanner.canToggleSlotItemFunc = (GameItem s, GameInventory _, SlotMarker _) => GeneralHelper.IsItemOwned(s);
        scanner.onToggleSlotItemFunc = delegate(GameItem s, GameInventory _, SlotMarker _)
        {
            Safe("toggle", () => Toggle(s));
        };

        // The old targeting use is now the explicit Activate action, so a
        // double click can toggle the tooltip mode instead.
        scanner.mayActivateSlotItemFunc = (GameItem s, GameInventory _, SlotMarker _) => GeneralHelper.IsItemOwned(s);
        scanner.canActivateSlotItemFunc = (GameItem s, GameInventory _, SlotMarker _) => GeneralHelper.IsItemOwned(s);
        scanner.onActivateSlotItemFunc = delegate(GameItem s, GameInventory _, SlotMarker _)
        {
            Safe("activate", () =>
            {
                if (ItemSelectHandler.current != null)
                {
                    ItemSelectHandler.current.TrySelectItem(s);
                }
            });
        };

        Func<GameItem, List<ItemSpriteModifier>> original = scanner.getItemSpriteModifierForItemFunc;
        scanner.getItemSpriteModifierForItemFunc = delegate(GameItem item)
        {
            List<ItemSpriteModifier> mods = original != null ? original(item) : null;
            Sprite sprite = OnSprite();
            if (sprite == null || !item.IsTag(ToggleTag))
            {
                return mods;
            }

            mods = mods != null ? new List<ItemSpriteModifier>(mods) : new List<ItemSpriteModifier>();
            mods.Add(new ItemSpriteModifier(sprite, Vector2.zero));
            return mods;
        };

        scanner.onLoaded = (Action<GameItem>)Delegate.Combine(
            scanner.onLoaded,
            new Action<GameItem>(Loaded));
        scanner.onOneSecondItemFunc = (Action<GameItem, GameInventory, SlotMarker>)Delegate.Combine(
            scanner.onOneSecondItemFunc,
            new Action<GameItem, GameInventory, SlotMarker>((s, inventory, slot) => Tick(s)));

        scanner.shortDescription = Description;
    }

    private static void Toggle(GameItem scanner)
    {
        AudioManager.Instance.Play3("scanner_activate");
        if (scanner.IsTag(ToggleTag))
        {
            scanner.DisableTag(ToggleTag);
            active = false;
        }
        else
        {
            scanner.EnableTag(ToggleTag);
            active = true;
        }

        scanner.Validate();
        TooltipController.InvalidateTooltip();
    }

    private static void Loaded(GameItem scanner)
    {
        Safe("load", () =>
        {
            // The saved description overrides the one set when the item was
            // created, so restore the new explanation after loading.
            scanner.shortDescription = Description;

            if (scanner.IsTag(ToggleTag) && GeneralHelper.IsItemOwned(scanner))
            {
                active = true;
            }

            scanner.Validate();
        });
    }

    private static void Tick(GameItem scanner)
    {
        Safe("tick", () =>
        {
            if (GeneralHelper.IsItemOwned(scanner) && scanner.IsTag(ToggleTag))
            {
                active = true;
            }
        });
    }

    private static Sprite OnSprite()
    {
        if (onSprite == null)
        {
            LoadedMod mod = ModLoader.Mods.Find(m => m.Manifest.ID.Equals(ModEntry.ModId));
            if (mod != null && mod.Sprites.TryGetValue(IconKey, out Sprite sprite))
            {
                onSprite = sprite;
            }
        }

        return onSprite;
    }

    private static void Safe(string context, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            ModEntry.Log?.Warning("Plant analyser " + context + " failed: " + ex);
        }
    }
}
