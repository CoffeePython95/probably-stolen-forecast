using TMPro;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// Compatibility shim for the "Better Liquid Scanner" mod. That mod replaces the
/// vanilla scanner composition text with its own bar list and disables
/// WaterScannerUIManager.contaminantTMP / ChemScannerUIManager.contaminantTMP,
/// which would hide this mod's forecast. When it is detected, the forecast is
/// shown in a dedicated text element at the bottom of the scanner panel instead.
/// </summary>
internal static class BetterLiquidScannerCompat
{
    private const string CompositionMarker = "BLS_Composition";
    private const string OverlayName = "ForecastScannerOverlay";

    private static GameObject overlayRoot;
    private static TextMeshProUGUI overlay;

    internal static bool IsActive(GameObject panel)
    {
        return panel != null && panel.transform.Find(CompositionMarker) != null;
    }

    internal static void Show(GameObject panel, TextMeshProUGUI template, string content)
    {
        if (panel == null || template == null)
        {
            return;
        }

        Ensure(panel, template);
        if (overlay == null)
        {
            return;
        }

        overlay.text = content;
        overlay.gameObject.SetActive(true);
    }

    internal static void Hide()
    {
        if (overlayRoot != null)
        {
            overlayRoot.SetActive(false);
        }
    }

    private static void Ensure(GameObject panel, TextMeshProUGUI template)
    {
        if (overlay != null && overlayRoot != null && overlayRoot.transform.parent == panel.transform)
        {
            return;
        }

        Destroy();

        overlayRoot = Object.Instantiate(template.gameObject, panel.transform);
        overlayRoot.name = OverlayName;
        overlay = overlayRoot.GetComponent<TextMeshProUGUI>();
        if (overlay == null)
        {
            Destroy();
            return;
        }

        overlay.enabled = true;
        overlay.raycastTarget = false;
        overlay.enableWordWrapping = false;
        overlay.overflowMode = TextOverflowModes.Overflow;
        overlay.richText = true;
        overlay.fontSize = 12f;
        overlay.alignment = TextAlignmentOptions.BottomLeft;

        RectTransform rect = overlay.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 2f);
        rect.sizeDelta = new Vector2(336f, 44f);
    }

    private static void Destroy()
    {
        if (overlayRoot != null)
        {
            Object.Destroy(overlayRoot);
        }

        overlayRoot = null;
        overlay = null;
    }
}
