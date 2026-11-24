using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// Renders the scanned liquid composition as text blocks inside the scanner's
/// contaminantTMP: one aligned line with name, amounts and percentages, then a
/// bar that fills the same width. The bar is the current share in the liquid
/// colour, the projected change in green (increase) or red (decrease), and the
/// remainder in grey. Widths are measured from the TMP font so the bar and the
/// right-aligned values share the same right edge.
/// </summary>
internal static class ScannerBars
{
    private const string WaterHex = "5B8FC9";
    private const string PollutantHex = "A87FC9";
    private const string IngredientHex = "D6B25E";
    private const string OtherHex = "B8A98A";
    private const string GoodHex = "6BE675";
    private const string BadHex = "FF5A5A";
    private const string GreyHex = "70707E";

    private const float TextFontSize = 11f;
    private const float BarFontSize = 15f;

    private static string lastBuilt;
    private static TextMeshProUGUI sizedText;
    private static float sizedOriginalFont;

    internal static void Render(TextMeshProUGUI contaminantTMP, Dictionary<string, long> before, Dictionary<string, long> after, GameItem machine)
    {
        if (contaminantTMP == null)
        {
            return;
        }

        if (!contaminantTMP.enabled)
        {
            contaminantTMP.enabled = true;
        }

        contaminantTMP.alignment = TextAlignmentOptions.TopLeft;

        if (sizedText != contaminantTMP)
        {
            RestoreFont();
            sizedText = contaminantTMP;
            sizedOriginalFont = contaminantTMP.fontSize;
        }

        contaminantTMP.fontSize = TextFontSize;

        float lineWidth = contaminantTMP.rectTransform.rect.width;
        if (lineWidth <= 1f)
        {
            lineWidth = 260f;
        }

        float blockWidth = contaminantTMP.GetPreferredValues("\u2588").x;
        if (blockWidth <= 0.1f)
        {
            blockWidth = 6f;
        }

        // The bar is drawn at BarFontSize, so rescale the block width from the
        // text font size to keep it filling the same line width.
        float scaledBlockWidth = blockWidth * BarFontSize / Mathf.Max(1f, TextFontSize);
        int barBlocks = Mathf.Max(8, Mathf.FloorToInt((lineWidth - 2f) / Mathf.Max(0.1f, scaledBlockWidth)));

        string built = Build(contaminantTMP, before, after, barBlocks, lineWidth);
        contaminantTMP.text = built;

        if (built != lastBuilt)
        {
            lastBuilt = built;
            ModEntry.Log.Log("[scanner-bars]\n" + built);
        }
    }

    internal static void Hide()
    {
        RestoreFont();
    }

    private static void RestoreFont()
    {
        if (sizedText == null)
        {
            return;
        }

        sizedText.fontSize = sizedOriginalFont;
        sizedText = null;
    }

    private static string Build(TextMeshProUGUI contaminantTMP, Dictionary<string, long> before, Dictionary<string, long> after, int barBlocks, float lineWidth)
    {
        long beforeTotal = Total(before);
        long afterTotal = Total(after);

        StringBuilder text = new StringBuilder();
        foreach (Liquid liquid in Sorted(after))
        {
            long b;
            long a;
            before.TryGetValue(liquid.identifier, out b);
            after.TryGetValue(liquid.identifier, out a);
            if (b <= 0 && a <= 0)
            {
                continue;
            }

            double beforePct = beforeTotal > 0 ? (double)b * 100.0 / beforeTotal : 0.0;
            double afterPct = afterTotal > 0 ? (double)a * 100.0 / afterTotal : 0.0;
            bool changed = b != a || Math.Abs(afterPct - beforePct) > 0.0001;
            bool increase = afterPct > beforePct;

            string content = changed
                ? AmountText(b, a) + " " + beforePct.ToString("0.00") + "->" + afterPct.ToString("0.00") + "%"
                : SingleAmount(b) + " " + beforePct.ToString("0.00") + "%";

            Vector2 contentSize = contaminantTMP.GetPreferredValues(content);
            float posPct = Mathf.Clamp((lineWidth - contentSize.x) / lineWidth * 100f, 0f, 100f);

            text.Append(liquid.displayName)
                .Append("<pos=").Append(posPct.ToString("0.0")).Append("%>")
                .Append(content)
                .Append('\n')
                .Append("<size=").Append(BarFontSize.ToString("0")).Append(">")
                .Append(BuildBar(beforePct, afterPct, changed, increase, BaseHex(liquid.identifier), barBlocks))
                .Append("</size>")
                .Append('\n');
        }

        return text.ToString();
    }

    private static string BuildBar(double beforePct, double afterPct, bool changed, bool increase, string baseHex, int barBlocks)
    {
        double lower = Math.Min(beforePct, afterPct);
        double upper = Math.Max(beforePct, afterPct);

        int normal = (int)Math.Round(lower / 100.0 * barBlocks);
        int end = changed ? (int)Math.Round(upper / 100.0 * barBlocks) : normal;
        int change = Math.Max(0, end - normal);
        if (changed && change < 1)
        {
            change = 1;
        }

        normal = Math.Clamp(normal, lower > 0.0001 ? 1 : 0, barBlocks);
        change = Math.Clamp(change, 0, barBlocks - normal);
        int grey = barBlocks - normal - change;

        string changeHex = increase ? GoodHex : BadHex;
        return Block(baseHex, normal) + Block(changeHex, change) + Block(GreyHex, grey);
    }

    private static string SingleAmount(long ul)
    {
        double value;
        string unit;
        FormatAmount(ul, out value, out unit);
        return value.ToString("0.##") + unit;
    }

    private static string AmountText(long beforeUl, long afterUl)
    {
        double beforeValue;
        string beforeUnit;
        FormatAmount(beforeUl, out beforeValue, out beforeUnit);

        double afterValue;
        string afterUnit;
        FormatAmount(afterUl, out afterValue, out afterUnit);

        if (beforeUnit == afterUnit)
        {
            return beforeValue.ToString("0.##") + "->" + afterValue.ToString("0.##") + beforeUnit;
        }

        return beforeValue.ToString("0.##") + beforeUnit + "->" + afterValue.ToString("0.##") + afterUnit;
    }

    private static IEnumerable<Liquid> Sorted(Dictionary<string, long> amounts)
    {
        List<Liquid> copy = new List<Liquid>(Liquid.Liquids);
        copy.Sort((Liquid left, Liquid right) =>
        {
            long a;
            long b;
            amounts.TryGetValue(left.identifier, out a);
            amounts.TryGetValue(right.identifier, out b);
            return b.CompareTo(a);
        });
        return copy;
    }

    private static void FormatAmount(long ul, out double value, out string unit)
    {
        if (ul >= 1000000L)
        {
            value = ul / 1000000.0;
            unit = "L";
        }
        else if (ul >= 1000L)
        {
            value = ul / 1000.0;
            unit = "mL";
        }
        else
        {
            value = ul;
            unit = "uL";
        }
    }

    private static long Total(Dictionary<string, long> parts)
    {
        long total = 0;
        foreach (KeyValuePair<string, long> pair in parts)
        {
            total += pair.Value;
        }

        return total;
    }

    private static string BaseHex(string id)
    {
        if (id == "water")
        {
            return WaterHex;
        }

        if (IsPollutant(id))
        {
            return PollutantHex;
        }

        return IsIngredient(id) ? IngredientHex : OtherHex;
    }

    private static string Block(string hex, int count)
    {
        return count > 0 ? Colorize(new string('\u2588', count), hex) : "";
    }

    private static string Colorize(string text, string hex)
    {
        return "<color=#" + hex + ">" + text + "</color>";
    }

    private static bool IsPollutant(string id)
    {
        switch (id)
        {
            case "heavy_metal":
            case "organic_waste":
            case "microbe":
            case "chemical_contaminant":
            case "physical_contaminant":
            case "microplastic":
                return true;
            default:
                return false;
        }
    }

    private static bool IsIngredient(string id)
    {
        switch (id)
        {
            case "fanta":
            case "coffee_mush":
            case "contraceptive":
            case "zyanide":
            case "livestock_immunity":
            case "nightmare_cap_mush":
            case "caffeine":
            case "methylol":
            case "dream_cap_extract":
            case "livestock_steroid":
            case "nightmare_extract":
            case "dream_cap_mush":
            case "nomore":
            case "synaprest":
                return true;
            default:
                return false;
        }
    }
}
