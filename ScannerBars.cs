using System;
using System.Collections.Generic;
using System.Text;
using TMPro;

namespace ProductionForecast;

/// <summary>
/// Renders the scanned liquid composition as compact text blocks: one line with
/// the name, amounts and percentages, followed by a full-width bar. The bar is
/// the current share in the liquid colour, the projected change in green (good)
/// or red (bad) for its exact percentage range, and the remainder in grey.
/// </summary>
internal static class ScannerBars
{
    private const int BarBlocks = 48;
    private const int NameColumn = 20;
    private const int ContentColumn = 28;

    private const string WaterHex = "75B6B3";
    private const string PollutantHex = "D99079";
    private const string IngredientHex = "AD93C1";
    private const string OtherHex = "C9BF9A";
    private const string GoodHex = "6BE675";
    private const string BadHex = "FF5A5A";
    private const string GreyHex = "5A5866";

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

        contaminantTMP.text = Build(before, after);
    }

    internal static void Hide()
    {
    }

    private static string Build(Dictionary<string, long> before, Dictionary<string, long> after)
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
                : AmountText(b, a);

            text.Append(PadRight(liquid.displayName, NameColumn))
                .Append(PadLeft(content, ContentColumn))
                .Append('\n')
                .Append(BuildBar(beforePct, afterPct, increase, BaseHex(liquid.identifier)))
                .Append('\n');
        }

        return text.ToString();
    }

    private static string BuildBar(double beforePct, double afterPct, bool increase, string baseHex)
    {
        double lower = Math.Min(beforePct, afterPct);
        double upper = Math.Max(beforePct, afterPct);

        int normal = (int)Math.Floor(lower / 100.0 * BarBlocks);
        int end = (int)Math.Round(upper / 100.0 * BarBlocks);
        int change = end - normal;

        if (Math.Abs(afterPct - beforePct) > 0.0001 && change < 1)
        {
            change = 1;
        }

        normal = Math.Clamp(normal, lower > 0.0001 ? 1 : 0, BarBlocks);
        change = Math.Clamp(change, 0, BarBlocks - normal);
        int grey = BarBlocks - normal - change;

        string changeHex = increase ? GoodHex : BadHex;
        return Block(baseHex, normal) + Block(changeHex, change) + Block(GreyHex, grey);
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

    private static string PadRight(string text, int width)
    {
        return text.Length >= width ? text : text + new string(' ', width - text.Length);
    }

    private static string PadLeft(string text, int width)
    {
        return text.Length >= width ? text : new string(' ', width - text.Length) + text;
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
