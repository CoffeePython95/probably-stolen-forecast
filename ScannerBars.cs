using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProductionForecast;

/// <summary>
/// Renders the scanned liquid composition as compact UI rows: the liquid name on
/// the left, the amounts on the right, and a full-width bar with the percentage
/// drawn inside it. The bar is the current share in the liquid colour, the
/// projected change in green (increase) or red (decrease), and the remainder in
/// grey. Rendered as its own widget so the text can be small and the bar tall.
/// </summary>
internal static class ScannerBars
{
    private static readonly Color TrackGrey = new Color32(112, 112, 126, 255);
    private static readonly Color WaterColor = new Color32(91, 143, 201, 255);
    private static readonly Color PollutantColor = new Color32(168, 127, 201, 255);
    private static readonly Color IngredientColor = new Color32(214, 178, 94, 255);
    private static readonly Color OtherColor = new Color32(184, 169, 138, 255);
    private static readonly Color GoodColor = new Color32(107, 230, 117, 255);
    private static readonly Color BadColor = new Color32(255, 90, 90, 255);
    private static readonly Color InsideColor = new Color32(240, 240, 248, 255);

    private const float RowHeight = 34f;
    private const float TextHeight = 14f;
    private const float BarTop = -17f;
    private const float BarHeight = 14f;
    private const float NameFont = 10f;
    private const float ValueFont = 10f;
    private const float InsideFont = 9f;

    private sealed class Row
    {
        public RectTransform Root;
        public TextMeshProUGUI Name;
        public TextMeshProUGUI Value;
        public RectTransform Track;
        public Image Normal;
        public Image Change;
        public TextMeshProUGUI Inside;
    }

    private sealed class Entry
    {
        public string Identifier;
        public string Name;
        public long Before;
        public long After;
    }

    private static RectTransform container;
    private static TextMeshProUGUI template;
    private static TextMeshProUGUI hiddenText;
    private static bool hiddenTextWasEnabled;
    private static readonly List<Row> rows = new List<Row>();
    private static string lastDiag;

    internal static void Render(TextMeshProUGUI contaminantTMP, Dictionary<string, long> before, Dictionary<string, long> after, GameItem machine)
    {
        if (contaminantTMP == null)
        {
            return;
        }

        List<Entry> entries = BuildEntries(before, after);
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
        if (width <= 1f)
        {
            width = 240f;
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
            bool changed = entry.Before != entry.After || Math.Abs(afterPct - beforePct) > 0.0001;
            bool increase = afterPct > beforePct;

            float y = -i * RowHeight;
            SetTopLeft(row.Root, 0f, y, width, RowHeight);
            SetTopLeft(row.Name.rectTransform, 0f, 0f, width * 0.55f, TextHeight);
            SetTopLeft(row.Value.rectTransform, width * 0.55f, 0f, width * 0.45f, TextHeight);
            SetTopLeft(row.Track, 0f, BarTop, width, BarHeight);

            row.Name.fontSize = NameFont;
            row.Name.color = BaseColor(entry.Identifier);
            row.Name.text = entry.Name;

            row.Value.fontSize = ValueFont;
            row.Value.color = BaseColor(entry.Identifier);
            row.Value.text = changed ? AmountText(entry.Before, entry.After) : SingleAmount(entry.Before);

            row.Normal.color = BaseColor(entry.Identifier);
            SetSegment(row.Normal.rectTransform, 0f, (float)(Math.Min(beforePct, afterPct) / 100.0));
            row.Change.color = increase ? GoodColor : BadColor;
            SetSegment(row.Change.rectTransform, (float)(Math.Min(beforePct, afterPct) / 100.0), (float)(Math.Max(beforePct, afterPct) / 100.0));

            row.Inside.fontSize = InsideFont;
            row.Inside.color = InsideColor;
            row.Inside.text = changed
                ? beforePct.ToString("0.00") + "->" + afterPct.ToString("0.00") + "%"
                : afterPct.ToString("0.00") + "%";
        }

        string key = entries.Count + "|" + (entries[0] != null ? entries[0].Identifier : "?") + "|" + container.rect;
        if (key != lastDiag)
        {
            lastDiag = key;
            ModEntry.Log.Log("[scanner-bars] rect=" + container.rect + " entries=" + entries.Count + " first=" + (entries[0] != null ? entries[0].Identifier : "?") + " firstY=" + rows[0].Root.anchoredPosition);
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

    private static List<Entry> BuildEntries(Dictionary<string, long> before, Dictionary<string, long> after)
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

            entries.Add(new Entry { Identifier = liquid.identifier, Name = liquid.displayName, Before = b, After = a });
        }

        entries.Sort((Entry left, Entry right) =>
        {
            int byAfter = right.After.CompareTo(left.After);
            return byAfter != 0 ? byAfter : right.Before.CompareTo(left.Before);
        });

        return entries;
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
        SetTopLeft(root, 0f, 0f, 100f, RowHeight);

        Row row = new Row { Root = root };
        row.Name = CreateText(root, "Name", TextAlignmentOptions.MidlineLeft);
        row.Value = CreateText(root, "Value", TextAlignmentOptions.MidlineRight);

        GameObject trackObject = new GameObject("Track", typeof(RectTransform));
        trackObject.layer = template.gameObject.layer;
        row.Track = (RectTransform)trackObject.transform;
        row.Track.SetParent(root, false);
        Image track = trackObject.AddComponent<Image>();
        track.color = TrackGrey;
        track.raycastTarget = false;

        row.Normal = CreateImage(row.Track, "Normal");
        row.Change = CreateImage(row.Track, "Change");

        row.Inside = CreateText(row.Track, "Inside", TextAlignmentOptions.Center);
        Stretch(row.Inside.rectTransform);

        rows.Add(row);
        return row;
    }

    private static TextMeshProUGUI CreateText(RectTransform parent, string name, TextAlignmentOptions alignment)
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
        text.alignment = alignment;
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

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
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
