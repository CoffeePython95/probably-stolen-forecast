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
    private const float ExtraWidth = 30f;

    private static string lastBuilt;
    private static TextMeshProUGUI sizedText;
    private static float sizedOriginalFont;
    private static Vector2 sizedOriginalSize;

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
            sizedOriginalSize = contaminantTMP.rectTransform.sizeDelta;
        }

        contaminantTMP.fontSize = TextFontSize;

        RectTransform rectTransform = contaminantTMP.rectTransform;
        if (rectTransform.sizeDelta.x <= sizedOriginalSize.x)
        {
            rectTransform.sizeDelta = new Vector2(sizedOriginalSize.x + ExtraWidth, sizedOriginalSize.y);
        }

        float lineWidth = rectTransform.rect.width;
        if (lineWidth <= 1f)
        {
            lineWidth = 260f;
        }

        string built = Build(contaminantTMP, before, after, lineWidth);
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
        sizedText.rectTransform.sizeDelta = sizedOriginalSize;
        sizedText = null;
    }

    private sealed class RowData
    {
        public string Identifier;
        public string Name;
        public string Amount;
        public string Percent;
        public double BeforePct;
        public double AfterPct;
        public bool Changed;
        public bool Increase;
    }

    private static string Build(TextMeshProUGUI contaminantTMP, Dictionary<string, long> before, Dictionary<string, long> after, float lineWidth)
    {
        long beforeTotal = Total(before);
        long afterTotal = Total(after);

        List<RowData> entries = new List<RowData>();
        float percentWidth = 0f;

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

            string percent = changed
                ? beforePct.ToString("0.00") + " % -> " + afterPct.ToString("0.00") + " %"
                : afterPct.ToString("0.00") + " %";

            // Size the percentage column from the widest possible text (the
            // range) so the bar length is the same whether or not this liquid
            // changes overnight.
            string percentMeasure = beforePct.ToString("0.00") + " % -> " + afterPct.ToString("0.00") + " %";

            entries.Add(new RowData
            {
                Identifier = liquid.identifier,
                Name = liquid.displayName,
                Amount = changed ? AmountText(b, a) : SingleAmount(b),
                Percent = percent,
                BeforePct = beforePct,
                AfterPct = afterPct,
                Changed = changed,
                Increase = afterPct > beforePct
            });

            percentWidth = Mathf.Max(percentWidth, contaminantTMP.GetPreferredValues(percentMeasure).x);
        }

        float blockWidth = contaminantTMP.GetPreferredValues("\u2588").x * BarFontSize / Mathf.Max(1f, TextFontSize);
        if (blockWidth <= 0.1f)
        {
            blockWidth = 8f;
        }

        // Leave room for the percentage column on the right of the bar.
        float barWidth = Mathf.Max(20f, lineWidth - percentWidth - 6f);
        int barBlocks = Mathf.Max(4, Mathf.FloorToInt(barWidth / blockWidth));

        StringBuilder text = new StringBuilder();
        foreach (RowData entry in entries)
        {
            float amountPos = PositionPct(contaminantTMP, entry.Amount, lineWidth);
            text.Append(entry.Name)
                .Append("<pos=").Append(amountPos.ToString("0.0")).Append("%>")
                .Append(entry.Amount)
                .Append('\n');

            float percentPos = PositionPct(contaminantTMP, entry.Percent, lineWidth);
            text.Append("<size=").Append(BarFontSize.ToString("0")).Append(">")
                .Append(BuildBar(entry.BeforePct, entry.AfterPct, entry.Changed, entry.Increase, BaseHex(entry.Identifier), barBlocks))
                .Append("</size>")
                .Append("<pos=").Append(percentPos.ToString("0.0")).Append("%>")
                .Append(entry.Percent)
                .Append('\n');
        }

        return text.ToString();
    }

    private static float PositionPct(TextMeshProUGUI contaminantTMP, string content, float lineWidth)
    {
        Vector2 size = contaminantTMP.GetPreferredValues(content);
        return Mathf.Clamp((lineWidth - size.x) / Mathf.Max(1f, lineWidth) * 100f, 0f, 100f);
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
        return value.ToString("0.##") + " " + unit;
    }

    private static string AmountText(long beforeUl, long afterUl)
    {
        double beforeValue;
        string beforeUnit;
        FormatAmount(beforeUl, out beforeValue, out beforeUnit);

        double afterValue;
        string afterUnit;
        FormatAmount(afterUl, out afterValue, out afterUnit);

        return beforeValue.ToString("0.##") + " " + beforeUnit +
               " -> " + afterValue.ToString("0.##") + " " + afterUnit;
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
