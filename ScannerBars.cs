using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProductionForecast;

/// <summary>
/// Renders the scanned liquid composition as bars, one block per liquid:
/// a text line (amounts and percentages) followed by a full-width bar.
/// The bar has three parts: the current share in the liquid colour, the
/// projected change in green (good) or red (bad), and the remainder greyed out.
/// </summary>
internal static class ScannerBars
{
    private static readonly Color TrackColor = new Color32(84, 82, 96, 255);
    private static readonly Color WaterColor = new Color32(117, 182, 179, 255);
    private static readonly Color IngredientColor = new Color32(173, 147, 193, 255);
    private static readonly Color OtherColor = new Color32(201, 191, 154, 255);
    private static readonly Color PollutantColor = new Color32(217, 144, 121, 255);
    private static readonly Color GoodColor = new Color32(107, 230, 117, 255);
    private static readonly Color BadColor = new Color32(255, 90, 90, 255);

    private const float TextHeight = 15f;
    private const float BarHeight = 8f;
    private const float GapBelowText = 2f;
    private const float BlockGap = 4f;

    private sealed class Row
    {
        public RectTransform Root;
        public TextMeshProUGUI Text;
        public RectTransform Track;
        public Image Normal;
        public Image Change;
    }

    private sealed class Entry
    {
        public string Identifier;
        public string Name;
        public long Before;
        public long After;
        public bool IncreaseIsGood;
    }

    private static RectTransform container;
    private static TextMeshProUGUI template;
    private static TextMeshProUGUI hiddenText;
    private static bool hiddenTextWasEnabled;
    private static readonly List<Row> rows = new List<Row>();

    internal static void Render(TextMeshProUGUI contaminantTMP, Dictionary<string, long> before, Dictionary<string, long> after, GameItem machine)
    {
        if (contaminantTMP == null)
        {
            return;
        }

        List<Entry> entries = BuildEntries(before, after, machine);
        if (entries.Count == 0)
        {
            Hide();
            return;
        }

        Ensure(contaminantTMP);
        if (container == null)
        {
            return;
        }

        HideText(contaminantTMP);
        container.gameObject.SetActive(true);

        long beforeTotal = Total(before);
        long afterTotal = Total(after);
        float width = container.rect.width;

        float blockHeight = TextHeight + GapBelowText + BarHeight + BlockGap;
        if (width <= 1f)
        {
            return;
        }

        while (rows.Count < entries.Count)
        {
            rows.Add(CreateRow());
        }

        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            bool visible = i < entries.Count;
            row.Root.gameObject.SetActive(visible);
            if (!visible)
            {
                continue;
            }

            Entry entry = entries[i];
            double beforePct = beforeTotal > 0 ? (double)entry.Before * 100.0 / beforeTotal : 0.0;
            double afterPct = afterTotal > 0 ? (double)entry.After * 100.0 / afterTotal : 0.0;

            float y = -i * blockHeight;
            SetTopLeft(row.Root, 0f, y, width, blockHeight);
            SetTopLeft(row.Text.rectTransform, 0f, 0f, width, TextHeight);
            SetTopLeft(row.Track, 0f, -(TextHeight + GapBelowText), width, BarHeight);

            row.Text.fontSize = Mathf.Clamp(template.fontSize * 0.7f, 9f, 12f);
            row.Text.color = BaseColor(entry.Identifier);
            row.Text.text = entry.Name + ": " + AmountText(entry.Before, entry.After) +
                            " (" + beforePct.ToString("0.00") + "% -> " + afterPct.ToString("0.00") + "%)";

            bool increase = afterPct > beforePct;
            bool good = (entry.After > entry.Before) == entry.IncreaseIsGood;
            Color changeColor = good ? GoodColor : BadColor;

            double lower = Math.Min(beforePct, afterPct);
            double upper = Math.Max(beforePct, afterPct);

            row.Normal.color = BaseColor(entry.Identifier);
            SetSegment(row.Normal.rectTransform, 0f, (float)(lower / 100.0));
            SetSegment(row.Change.rectTransform, (float)(lower / 100.0), (float)(upper / 100.0));
            row.Change.color = changeColor;
        }
    }

    internal static void Hide()
    {
        if (container != null)
        {
            container.gameObject.SetActive(false);
        }

        RestoreText();
    }

    private static List<Entry> BuildEntries(Dictionary<string, long> before, Dictionary<string, long> after, GameItem machine)
    {
        List<Entry> entries = new List<Entry>();
        foreach (Liquid liquid in Liquid.Liquids)
        {
            long b;
            long a;
            before.TryGetValue(liquid.identifier, out b);
            after.TryGetValue(liquid.identifier, out a);
            if (b <= 0 && a <= 0)
            {
                continue;
            }

            entries.Add(new Entry
            {
                Identifier = liquid.identifier,
                Name = liquid.displayName,
                Before = b,
                After = a,
                IncreaseIsGood = WaterScannerForecast.IsIncreaseGood(machine, liquid.identifier)
            });
        }

        entries.Sort((Entry left, Entry right) =>
        {
            int byAfter = right.After.CompareTo(left.After);
            return byAfter != 0 ? byAfter : right.Before.CompareTo(left.Before);
        });

        return entries;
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

    private static Color BaseColor(string id)
    {
        if (id == "water")
        {
            return WaterColor;
        }

        if (IsPollutant(id))
        {
            return PollutantColor;
        }

        return IsIngredient(id) ? IngredientColor : OtherColor;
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

    private static void SetSegment(RectTransform rect, float from, float to)
    {
        rect.anchorMin = new Vector2(Mathf.Clamp01(from), 0f);
        rect.anchorMax = new Vector2(Mathf.Clamp01(to), 1f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Ensure(TextMeshProUGUI contaminantTMP)
    {
        if (container != null && template == contaminantTMP)
        {
            return;
        }

        Destroy();

        template = contaminantTMP;
        RectTransform source = contaminantTMP.rectTransform;

        GameObject go = new GameObject("ForecastCompositionBars", typeof(RectTransform));
        go.layer = contaminantTMP.gameObject.layer;
        container = (RectTransform)go.transform;
        container.SetParent(source.parent, false);
        container.anchorMin = source.anchorMin;
        container.anchorMax = source.anchorMax;
        container.pivot = source.pivot;
        container.anchoredPosition = source.anchoredPosition;
        container.sizeDelta = source.sizeDelta;
        container.SetSiblingIndex(source.GetSiblingIndex() + 1);
    }

    private static Row CreateRow()
    {
        GameObject rootObject = new GameObject("Row", typeof(RectTransform));
        rootObject.layer = template.gameObject.layer;
        RectTransform root = (RectTransform)rootObject.transform;
        root.SetParent(container, false);
        SetTopLeft(root, 0f, 0f, 100f, TextHeight + GapBelowText + BarHeight + BlockGap);

        Row row = new Row { Root = root };
        row.Text = CreateText(root, "Text");

        GameObject trackObject = new GameObject("Track", typeof(RectTransform));
        trackObject.layer = template.gameObject.layer;
        row.Track = (RectTransform)trackObject.transform;
        row.Track.SetParent(root, false);
        Image track = trackObject.AddComponent<Image>();
        track.color = TrackColor;
        track.raycastTarget = false;

        row.Normal = CreateImage(row.Track, "Normal");
        row.Change = CreateImage(row.Track, "Change");

        rows.Add(row);
        return row;
    }

    private static TextMeshProUGUI CreateText(RectTransform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = template.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        SetTopLeft(rect, 0f, 0f, 100f, TextHeight);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.font = template.font;
        text.fontSharedMaterial = template.fontSharedMaterial;
        text.enableAutoSizing = false;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.richText = false;
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = template.color;
        return text;
    }

    private static Image CreateImage(RectTransform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = template.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);

        Image image = go.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static void HideText(TextMeshProUGUI contaminantTMP)
    {
        if (hiddenText != contaminantTMP)
        {
            RestoreText();
            hiddenText = contaminantTMP;
            hiddenTextWasEnabled = contaminantTMP.enabled;
        }

        contaminantTMP.enabled = false;
    }

    private static void RestoreText()
    {
        if (hiddenText == null)
        {
            return;
        }

        hiddenText.enabled = hiddenTextWasEnabled;
        hiddenText = null;
    }

    private static void Destroy()
    {
        RestoreText();

        if (container != null)
        {
            UnityEngine.Object.Destroy(container.gameObject);
        }

        container = null;
        template = null;
        rows.Clear();
    }
}
