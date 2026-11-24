using System;
using System.Collections.Generic;
using System.Text;
using TMPro;

namespace ProductionForecast;

/// <summary>
/// Renders the scanned liquid composition as text bars, one compact line per
/// liquid, with the current share and the projected overnight share. The part of
/// the bar that changes is coloured green (good) or red (bad), with a length
/// proportional to the projected change.
/// </summary>
internal static class ScannerBars
{
    private const int BarBlocks = 8;

    private const string WaterHex = "75B6B3";
    private const string PollutantHex = "D99079";
    private const string IngredientHex = "AD93C1";
    private const string OtherHex = "C9BF9A";
    private const string GoodHex = "6BE675";
    private const string BadHex = "FF5A5A";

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

        contaminantTMP.text = Build(before, after, machine);
    }

    internal static void Hide()
    {
    }

    private static string Build(Dictionary<string, long> before, Dictionary<string, long> after, GameItem machine)
    {
        long beforeTotal = Total(before);
        long afterTotal = Total(after);

        List<Liquid> liquids = new List<Liquid>(Liquid.Liquids);

        StringBuilder text = new StringBuilder();
        foreach (Liquid liquid in Sorted(liquids, after))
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
            bool increase = afterPct > beforePct;
            bool good = (a > b) == WaterScannerForecast.IsIncreaseGood(machine, liquid.identifier);
            string changeHex = good ? GoodHex : BadHex;
            string baseHex = BaseHex(liquid.identifier);

            int fill = (int)Math.Round(beforePct / 100.0 * BarBlocks);
            fill = Math.Clamp(fill, b > 0 ? 1 : 0, BarBlocks);

            int change = (int)Math.Round(Math.Abs(afterPct - beforePct) / 100.0 * BarBlocks);
            if (a != b && change < 1)
            {
                change = 1;
            }

            string bar;
            if (increase)
            {
                int grow = Math.Min(change, BarBlocks - fill);
                bar = Block(baseHex, fill) + Block(changeHex, grow);
            }
            else
            {
                int removed = Math.Min(change, fill);
                bar = Block(baseHex, fill - removed) + Block(changeHex, removed);
            }

            text.Append(liquid.displayName)
                .Append(' ')
                .Append(AmountText(b, a, changeHex))
                .Append(' ')
                .Append(bar)
                .Append('\n');
        }

        return text.ToString();
    }

    private static string AmountText(long beforeUl, long afterUl, string changeHex)
    {
        double beforeValue;
        string beforeUnit;
        FormatAmount(beforeUl, out beforeValue, out beforeUnit);

        double afterValue;
        string afterUnit;
        FormatAmount(afterUl, out afterValue, out afterUnit);

        if (beforeUnit == afterUnit)
        {
            return beforeValue.ToString("0.##")
                + " -> "
                + Colorize(afterValue.ToString("0.##"), changeHex)
                + " "
                + beforeUnit;
        }

        return beforeValue.ToString("0.##")
            + " "
            + beforeUnit
            + " -> "
            + Colorize(afterValue.ToString("0.##") + " " + afterUnit, changeHex);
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

    private static IEnumerable<Liquid> Sorted(List<Liquid> liquids, Dictionary<string, long> amounts)
    {
        List<Liquid> copy = new List<Liquid>(liquids);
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
