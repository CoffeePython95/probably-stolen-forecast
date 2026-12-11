using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// Adds the showcase category value and the next buyer-tier breakpoint to
/// each "- Buyer (Type)" line in the Clientele window.
///
/// The game picks the showcase buyer from the total current value of the
/// displayed category: 145 opens the mid-tier buyers, then 350 (300 for
/// household goods) opens the top-tier buyers. The readout is red below the
/// mid tier, yellow in the mid tier, and green once the top tier is reached.
/// A short note such as "(quality)" explains when a shortcut rather than the
/// displayed worth reached the bracket.
/// </summary>
[HarmonyPatch(typeof(ClienteleUIManager), "RefreshUI", new Type[] { })]
internal static class ClienteleUIManagerRefreshPatch
{
    [HarmonyPostfix]
    private static void Postfix(ClienteleUIManager __instance)
    {
        PatchGuard.Safe(
            "clientele category values",
            () => ClienteleWorthUI.Apply(__instance));
    }
}

[HarmonyPatch(typeof(ClienteleUIManager), "Update", new Type[] { })]
internal static class ClienteleUIManagerUpdatePatch
{
    [HarmonyPostfix]
    private static void Postfix(ClienteleUIManager __instance)
    {
        PatchGuard.Safe(
            "clientele live refresh",
            () => ClienteleWorthUI.Tick(__instance));
    }
}

internal static class ClienteleWorthUI
{
    private const int MidTierValue = 145;
    private const int TopTierValue = 350;
    private const int HouseholdTopTierValue = 300;
    private const int AttractivenessMidTier = 400;

    private const string RedColor = "#D9534F";
    private const string YellowColor = "#D6B83F";
    private const string GreenColor = "#55A65A";

    private static float nextLiveRefresh;

    internal static void Tick(ClienteleUIManager manager)
    {
        if (!ModEntry.Enabled || !Settings.ClienteleValues ||
            manager == null || manager.panel == null ||
            !manager.panel.activeSelf)
        {
            nextLiveRefresh = 0f;
            return;
        }

        if (Time.unscaledTime < nextLiveRefresh)
        {
            return;
        }

        // Display-case callbacks normally refresh the panel, but quantity and
        // value changes do not always run them. Keep the open panel current.
        nextLiveRefresh = Time.unscaledTime + 0.5f;
        manager.RefreshUI();
    }

    internal static void Apply(ClienteleUIManager manager)
    {
        if (!ModEntry.Enabled || !Settings.ClienteleValues ||
            manager == null || manager.panel == null ||
            !manager.panel.activeSelf || manager.merchandiseCustomerTMP == null)
        {
            return;
        }

        List<string> types = ShowcaseHelper.GetDisplayCaseType();
        int buyerCount = types != null ? types.Count : 0;

        // The vanilla section title does not say how many buyers the display
        // case will bring; it only lists one line per buyer category. Keep the
        // count in the title so the total is visible at a glance.
        UpdateTitleCount(manager, buyerCount);

        if (buyerCount == 0)
        {
            return;
        }

        string buyerText = LocHelper.GetLocalizedUI("ui_clientele_buyer");
        Dictionary<string, string> suffixes =
            new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < types.Count; i++)
        {
            string type = types[i];
            if (string.IsNullOrEmpty(type) || !IsKnownType(type))
            {
                continue;
            }

            string line = "- " + buyerText + " (" +
                          TypeHelper.GetTypeDisplayName(type) + ")";
            suffixes[line] = " " + Format(type, GetTotalValue(type));
        }

        if (suffixes.Count == 0)
        {
            return;
        }

        string text = manager.merchandiseCustomerTMP.text;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        string[] lines = text.Split('\n');
        StringBuilder builder = new StringBuilder(text.Length + 32);
        bool changed = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string ending = "";
            if (line.EndsWith("\r", StringComparison.Ordinal))
            {
                ending = "\r";
                line = line.Substring(0, line.Length - 1);
            }

            if (suffixes.TryGetValue(line, out string suffix))
            {
                line += suffix;
                changed = true;
            }

            builder.Append(line).Append(ending);
            if (i < lines.Length - 1)
            {
                builder.Append('\n');
            }
        }

        if (changed)
        {
            manager.merchandiseCustomerTMP.text = builder.ToString();
        }
    }

    private static void UpdateTitleCount(ClienteleUIManager manager, int count)
    {
        Transform titleTransform = manager.panel.transform.Find("MerchBuyerTitleTMP");
        if (titleTransform == null)
        {
            return;
        }

        TextMeshProUGUI title = titleTransform.GetComponent<TextMeshProUGUI>();
        if (title == null)
        {
            return;
        }

        string text = title.text;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        // The localized title ends with the info-icon link. Keep the count
        // before that link so the vanilla icon stays clickable.
        int linkIndex = text.IndexOf("<link=", StringComparison.Ordinal);
        string label = linkIndex >= 0 ? text.Substring(0, linkIndex) : text;
        string suffix = linkIndex >= 0 ? text.Substring(linkIndex) : "";
        label = label.TrimEnd();

        // Remove a count added by an earlier refresh so live refreshes do not
        // stack suffixes like "(2) (2)".
        int open = label.LastIndexOf(" (", StringComparison.Ordinal);
        if (open >= 0 && label.EndsWith(")", StringComparison.Ordinal))
        {
            string previous = label.Substring(open + 2, label.Length - open - 3);
            int parsed;
            if (int.TryParse(previous, out parsed))
            {
                label = label.Substring(0, open);
            }
        }

        string desired = label + " (" + count + ")" +
                         (suffix.Length > 0 ? " " + suffix : "");
        if (title.text != desired)
        {
            title.text = desired;
        }
    }

    private static string Format(string type, int total)
    {
        if (total < 0)
        {
            total = 0;
        }

        int top = type == "HOUSEHOLD_GOOD"
            ? HouseholdTopTierValue
            : TopTierValue;
        bool topTierUnlocked = total >= top ||
                               IsPureWater(type);
        bool midTierUnlocked = topTierUnlocked ||
                               IsMidTierUnlocked(type, total);

        string color;
        int breakpoint;
        if (topTierUnlocked)
        {
            color = GreenColor;
            breakpoint = top;
        }
        else if (midTierUnlocked)
        {
            color = YellowColor;
            breakpoint = top;
        }
        else
        {
            color = RedColor;
            breakpoint = MidTierValue;
        }

        string note = ShortcutNote(type, total, top);
        return "<color=" + color + ">" + total + "/" + breakpoint + "</color>" + note +
               EventEffectNote(type);
    }

    private static string EventEffectNote(string type)
    {
        if (!Settings.ClienteleEvents || !PlayerStore.HasInstance)
        {
            return "";
        }

        int effect = 0;
        try
        {
            if (StoreStation.Instance == null || StoreStation.Instance.storeEventManager == null)
            {
                return "";
            }

            foreach (StoreEvent storeEvent in StoreStation.Instance.storeEventManager.GetActiveEvents())
            {
                if (storeEvent == null || storeEvent.negociationDatas == null)
                {
                    continue;
                }

                foreach (NegociationData data in storeEvent.negociationDatas)
                {
                    if (data == null)
                    {
                        continue;
                    }

                    // GetTypeTotalValue counts energy cells as material, so an
                    // energy-cell event also moves the material buyer value.
                    if (data.itemType == type ||
                        (type == "MATERIAL" && data.itemType == "ENERGY_CELL"))
                    {
                        effect += data.value;
                    }
                }
            }
        }
        catch
        {
            return "";
        }

        if (effect == 0)
        {
            return "";
        }

        // Positive market effects mean a shortage (higher prices), negative
        // effects mean a surplus.
        string kind = effect > 0 ? "shortage" : "surplus";
        string sign = effect > 0 ? "+" : "";
        return " (" + sign + effect + "% " + kind + ")";
    }

    private static string ShortcutNote(string type, int total, int top)
    {
        if (type == "WATER" && total < top && IsPureWater(type))
        {
            return " (quality)";
        }

        if (type == "WATER" && total < MidTierValue && IsHighQualityWater(type))
        {
            return " (quality)";
        }

        if (total < MidTierValue && (type == "MODULE" || type == "TOOL"))
        {
            return " (" + type.ToLowerInvariant() + ")";
        }

        if (total < MidTierValue &&
            CurrentAttractiveness() >= AttractivenessMidTier)
        {
            return " (attractiveness)";
        }

        return "";
    }

    private static int GetTotalValue(string type)
    {
        // This is the same value the game uses when it chooses the showcase
        // buyer, so the displayed number and breakpoints stay consistent.
        return ShowcaseHelper.GetTypeTotalValue(type);
    }

    private static bool IsMidTierUnlocked(string type, int total)
    {
        if (total >= MidTierValue)
        {
            return true;
        }

        if (type == "WATER" && IsHighQualityWater(type))
        {
            // High-quality water already reaches the mid-tier buyer.
            return true;
        }

        // Modules and tools already use the mid-tier inventor at any value.
        // A store attractiveness of 400 also unlocks the mid-tier buyer for
        // the other categories.
        return type == "MODULE" ||
               type == "TOOL" ||
               CurrentAttractiveness() >= AttractivenessMidTier;
    }

    private static bool IsPureWater(string type)
    {
        if (type != "WATER")
        {
            return false;
        }

        string quality = ShowcaseHelper.GetMostCommonWaterTypeInDisplay();
        return string.Equals(
            quality,
            WaterFeatureHelper.PURE_WATER_DISPLAY,
            StringComparison.Ordinal);
    }

    private static bool IsHighQualityWater(string type)
    {
        if (type != "WATER")
        {
            return false;
        }

        string quality = ShowcaseHelper.GetMostCommonWaterTypeInDisplay();
        return string.Equals(
            quality,
            WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY,
            StringComparison.Ordinal);
    }

    private static int CurrentAttractiveness()
    {
        try
        {
            return PlayerStore.HasInstance
                ? PlayerStore.Instance.GetCurrentStoreAttractiveness()
                : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static bool IsKnownType(string type)
    {
        switch (type)
        {
            case "FOOD":
            case "MEDICAL":
            case "MATERIAL":
            case "HOUSEHOLD_GOOD":
            case "SUBSTANCE":
            case "WEAPON":
            case "WATER":
            case "ARMOR":
            case "TOOL":
            case "MODULE":
            case "AMMUNITION":
            case "ENERGY_CELL":
                return true;
            default:
                return false;
        }
    }
}
