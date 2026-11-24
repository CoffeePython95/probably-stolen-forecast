using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProductionForecast;

/// <summary>
/// Renders the scanned liquid composition as horizontal bars (like the Better
/// Liquid Scanner mod) and overlays the overnight forecast as a green/red
/// segment whose length is proportional to the projected change.
/// </summary>
internal static class ScannerBars
{
    private static readonly Color TrackColor = new Color32(69, 64, 79, 255);
    private static readonly Color WaterColor = new Color32(117, 182, 179, 255);
    private static readonly Color IngredientColor = new Color32(173, 147, 193, 255);
    private static readonly Color OtherColor = new Color32(201, 191, 154, 255);
    private static readonly Color PollutantColor = new Color32(217, 144, 121, 255);
    private static readonly Color GoodColor = new Color32(107, 230, 117, 255);
    private static readonly Color BadColor = new Color32(255, 90, 90, 255);

    private const float BarHeight = 8f;

    private sealed class Row
    {
        public RectTransform Root;
        public TextMeshProUGUI Name;
        public RectTransform Track;
        public Image Fill;
        public Image Change;
        public TextMeshProUGUI Percent;
    }

    private sealed class Entry
    {
        public string Identifier;
        public string Name;
        public long Before;
        public long After;
        public double BeforeFraction;
        public double AfterFraction;
        public bool IncreaseIsGood;
    }

    private static RectTransform container;
    private static TextMeshProUGUI template;
    private static TextMeshProUGUI hiddenText;
    private static bool hiddenTextWasEnabled;
    private static readonly List<Row> rows = new List<Row>();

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

        float width = container.rect.width;
        float height = container.rect.height;
        if (width <= 1f || height <= 1f)
        {
            return;
        }

        float rowHeight = Mathf.Clamp(height / entries.Count, 9f, 22f);
        float labelWidth = Mathf.Round(width * 0.40f);
        float trackX = Mathf.Round(width * 0.41f);
        float trackWidth = Mathf.Round(width * 0.42f);
        float percentX = Mathf.Round(width * 0.84f);
        float percentWidth = Mathf.Round(width * 0.16f);
        float fontSize = Mathf.Clamp(rowHeight - 6f, 8f, 11f);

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
            float y = -i * rowHeight;

            SetTopLeft(row.Root, 0f, y, width, rowHeight);
            SetTopLeft(row.Name.rectTransform, 0f, y, labelWidth - 2f, rowHeight);
            SetTopLeft(row.Track, trackX, y - (rowHeight - BarHeight) * 0.5f, trackWidth, BarHeight);
            SetTopLeft(row.Percent.rectTransform, percentX, y, percentWidth, rowHeight);

            row.Name.fontSize = fontSize;
            row.Name.text = entry.Name;
            row.Name.color = BaseColor(entry.Identifier);

            row.Percent.fontSize = fontSize;
            row.Percent.text = (entry.AfterFraction * 100.0).ToString("0.0") + "%";
            row.Percent.color = BaseColor(entry.Identifier);

            row.Fill.color = BaseColor(entry.Identifier);
            SetSegment(row.Fill.rectTransform, 0f, (float)entry.BeforeFraction);

            bool increase = entry.AfterFraction > entry.BeforeFraction;
            if (Math.Abs(entry.AfterFraction - entry.BeforeFraction) < 0.00005)
            {
                row.Change.gameObject.SetActive(false);
            }
            else
            {
                bool good = increase == entry.IncreaseIsGood;
                row.Change.gameObject.SetActive(true);
                row.Change.color = good ? GoodColor : BadColor;
                SetSegment(
                    row.Change.rectTransform,
                    (float)Math.Min(entry.BeforeFraction, entry.AfterFraction),
                    (float)Math.Max(entry.BeforeFraction, entry.AfterFraction));
            }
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
        long beforeTotal = 0;
        long afterTotal = 0;
        foreach (KeyValuePair<string, long> pair in before)
        {
            beforeTotal += pair.Value;
        }

        foreach (KeyValuePair<string, long> pair in after)
        {
            afterTotal += pair.Value;
        }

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
                BeforeFraction = beforeTotal > 0 ? (double)b / beforeTotal : 0.0,
                AfterFraction = afterTotal > 0 ? (double)a / afterTotal : 0.0,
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

    private static void SetSegment(RectTransform rect, float from, float to)
    {
        from = Mathf.Clamp01(from);
        to = Mathf.Clamp01(to);
        rect.anchorMin = new Vector2(from, 0f);
        rect.anchorMax = new Vector2(to, 1f);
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
        container.offsetMin = source.offsetMin;
        container.offsetMax = source.offsetMax;
        container.SetSiblingIndex(source.GetSiblingIndex() + 1);
    }

    private static Row CreateRow()
    {
        GameObject rootObject = new GameObject("Row", typeof(RectTransform));
        rootObject.layer = template.gameObject.layer;
        RectTransform root = (RectTransform)rootObject.transform;
        root.SetParent(container, false);
        SetTopLeft(root, 0f, 0f, 100f, 16f);

        Row row = new Row { Root = root };
        row.Name = CreateText(root, "Name");
        row.Percent = CreateText(root, "Percent");

        GameObject trackObject = new GameObject("Track", typeof(RectTransform));
        trackObject.layer = template.gameObject.layer;
        row.Track = (RectTransform)trackObject.transform;
        row.Track.SetParent(root, false);
        Image trackImage = trackObject.AddComponent<Image>();
        trackImage.color = TrackColor;
        trackImage.raycastTarget = false;

        row.Fill = CreateImage(row.Track, "Fill");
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
        SetTopLeft(rect, 0f, 0f, 100f, 16f);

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
