using System;

namespace ProductionForecast;

/// <summary>
/// Turns the plant analyser into a toggle tool like the gene scanner. While the
/// analyser is on, every plant tooltip gets the analysis readout.
/// </summary>
internal static class PlantAnalyserMode
{
    private const string ToggleTag = "IS_ITEM_TOGGLE_ON_TAG";
    private const string Description = "Toggle on to add its readout to plant tooltips, or use it on a seed to open the detailed analysis.";

    private static bool active;
    private static int onSpriteState;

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
            Safe("plant analyser toggle", () =>
            {
                AudioManager.Instance.Play3("scanner_activate");
                if (s.IsTag(ToggleTag))
                {
                    s.DisableTag(ToggleTag);
                    active = false;
                }
                else
                {
                    s.EnableTag(ToggleTag);
                    active = true;
                }

                UpdateSprite(s);
                TooltipController.InvalidateTooltip();
            });
        };

        scanner.onLoaded = (Action<GameItem>)Delegate.Combine(
            scanner.onLoaded,
            new Action<GameItem>(Loaded));
        scanner.onOneSecondItemFunc = (Action<GameItem, GameInventory, SlotMarker>)Delegate.Combine(
            scanner.onOneSecondItemFunc,
            new Action<GameItem, GameInventory, SlotMarker>((s, inventory, slot) => Tick(s)));

        // The legacy target behaviour stays available for now (and for testing)
        // alongside the toggle: using the analyser on a seed still opens the
        // detailed plant analyser window.
        scanner.shortDescription = Description;
    }

    private static void Loaded(GameItem scanner)
    {
        Safe("plant analyser load", () =>
        {
            // The saved description overrides the one set when the item was
            // created, so restore the new explanation after loading.
            scanner.shortDescription = Description;

            if (scanner.IsTag(ToggleTag) && GeneralHelper.IsItemOwned(scanner))
            {
                active = true;
            }

            UpdateSprite(scanner);
        });
    }

    private static void Tick(GameItem scanner)
    {
        Safe("plant analyser tick", () =>
        {
            if (GeneralHelper.IsItemOwned(scanner) && scanner.IsTag(ToggleTag))
            {
                active = true;
            }
        });
    }

    private static void UpdateSprite(GameItem scanner)
    {
        bool on = scanner.IsTag(ToggleTag);
        if (on)
        {
            if (onSpriteState == 0)
            {
                onSpriteState = RenderHandler.TryLoadFromAtlas("Items/items_hydroponic_plant", "plant_analyser_on") != null
                    ? 1
                    : 2;
            }

            if (onSpriteState == 1)
            {
                scanner.SetSpriteAndShape("Items/items_hydroponic_plant", "plant_analyser_on");
                scanner.Validate();
                return;
            }
        }

        scanner.SetSpriteAndShape("Items/items_hydroponic_plant", "plant_analyser");
        scanner.Validate();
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
