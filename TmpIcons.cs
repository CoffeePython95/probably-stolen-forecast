using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace ProductionForecast;

/// <summary>
/// Adds the game's plant-analyser icons (mineral, water, sensitivity, growth)
/// to TextMeshPro as named sprites so tooltips can use them with
/// &lt;sprite name="pa_..."&gt; tags.
/// </summary>
internal static class TmpIcons
{
    internal const string Mineral = "pa_mineral";
    internal const string Water = "pa_water";
    internal const string Sensitivity = "pa_sensitivity";
    internal const string Growth = "pa_growth";

    private const string SheetKey = "plant_icons";
    private static bool ready;
    private static bool failed;

    internal static bool Ready => ready;

    internal static void Ensure()
    {
        if (ready || failed)
        {
            return;
        }

        try
        {
            TMP_SpriteAsset defaultAsset = TMP_Settings.defaultSpriteAsset;
            if (defaultAsset == null)
            {
                return;
            }

            LoadedMod mod = ModLoader.Mods.Find(m => m.Manifest.ID.Equals(ModEntry.ModId));
            if (mod == null || !mod.Sprites.TryGetValue(SheetKey, out Sprite sheet) || sheet == null)
            {
                return;
            }

            Texture2D texture = sheet.texture;
            if (texture == null)
            {
                return;
            }

            TMP_SpriteAsset asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            asset.name = "ProductionForecastPlantIcons";
            asset.spriteSheet = texture;

            Material material = defaultAsset.material != null
                ? new Material(defaultAsset.material)
                : new Material(Shader.Find("TextMeshPro/Sprite"));
            material.mainTexture = texture;

            // UpdateLookupTables() upgrades legacy sprite assets when the
            // version is empty; that would clear the tables we are building.
            FieldInfo version = typeof(TMP_SpriteAsset).GetField("m_Version", BindingFlags.NonPublic | BindingFlags.Instance);
            version?.SetValue(asset, "1.1.0");

            AddGlyph(asset, Mineral, 0, 17);
            AddGlyph(asset, Water, 18, 9);
            AddGlyph(asset, Sensitivity, 28, 13);
            AddGlyph(asset, Growth, 42, 14);
            asset.UpdateLookupTables();
            asset.material = material;

            if (defaultAsset.fallbackSpriteAssets == null)
            {
                defaultAsset.fallbackSpriteAssets = new List<TMP_SpriteAsset>();
            }

            if (!defaultAsset.fallbackSpriteAssets.Contains(asset))
            {
                defaultAsset.fallbackSpriteAssets.Add(asset);
            }

            ready = true;
        }
        catch (Exception ex)
        {
            failed = true;
            ModEntry.Log?.Warning("Could not create the plant tooltip icons: " + ex);
        }
    }

    private static void AddGlyph(TMP_SpriteAsset asset, string name, int x, int width)
    {
        const int height = 14;
        const int columnWidth = 17;
        uint index = (uint)asset.spriteGlyphTable.Count;

        Sprite sprite = Sprite.Create(
            (Texture2D)asset.spriteSheet,
            new Rect(x, 0, width, height),
            new Vector2(0.5f, 0.5f),
            100f);

        float bearingX = (columnWidth - width) / 2f;
        TMP_SpriteGlyph glyph = new TMP_SpriteGlyph(
            index,
            new GlyphMetrics(width, height, bearingX, height, columnWidth),
            new GlyphRect(x, 0, width, height),
            1f,
            0)
        {
            sprite = sprite
        };

        asset.spriteGlyphTable.Add(glyph);

        TMP_SpriteCharacter character = new TMP_SpriteCharacter(0xE000 + index, asset, glyph)
        {
            name = name
        };
        asset.spriteCharacterTable.Add(character);
    }
}
