// SPDX-License-Identifier: MIT
using System;
using System.Collections;
using System.Runtime.CompilerServices;
using TMProOld;
using UnityEngine;

// Keep the existing game font and material. Only Hangul-bearing labels grow;
// numbers, glyphs, icons and English labels do not change.
internal static class DsKoreanText
{
    sealed class Size
    {
        public float Base;
        public float Min, Max;
        public bool Auto, Large;
        public string Value;
    }

    static readonly ConditionalWeakTable<TextMeshProUGUI, Size> Sizes =
        new ConditionalWeakTable<TextMeshProUGUI, Size>();

    public static bool Locale => (int)TeamCherry.Localization.Language.CurrentLanguage() == 117;

    public static bool Contains(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        foreach (char c in value)
            if ((c >= '\uAC00' && c <= '\uD7A3') || (c >= '\u1100' && c <= '\u11FF') ||
                (c >= '\u3130' && c <= '\u318F')) return true;
        return false;
    }

    public static void Register(TextMeshProUGUI text, float size)
    {
        if (text == null) return;
        Sizes.Add(text, new Size { Base = size, Min = text.fontSizeMin, Max = text.fontSizeMax,
                                  Auto = text.enableAutoSizing });
        Paint(text, text.text);
    }

    // No per-frame lookup. If the menu opened just before the game loaded
    // its language assets, retry this still-visible description once.
    static IEnumerator RetryDetailAtlas(TextMeshProUGUI text, Size style, string value)
    {
        yield return new WaitForSecondsRealtime(2.1f);
        if (text != null && text.isActiveAndEnabled && style.Value == value && text.text == value)
        {
            DsKoreanAtlas.Apply(text, value, true);
            DsInventoryLegibility.ApplyPanelMaterial(text);
        }
    }

    public static void Paint(TextMeshProUGUI text, string value, float authored = 0)
    {
        if (text == null) return;
        value = value ?? "";
        if (!Sizes.TryGetValue(text, out var style))
        {
            text.text = value;
            return;
        }
        bool changedBase = authored > 0f && Math.Abs(authored - style.Base) > 0.01f;
        if (style.Value == value && !changedBase) return;
        if (changedBase) style.Base = authored;
        bool large = Contains(value);
        style.Value = value;
        bool detail = text.name == "desc" || text.name == "notes";
        bool ready = DsKoreanAtlas.Apply(text, value, detail);
        if (detail && !ready && text.isActiveAndEnabled)
            text.StartCoroutine(RetryDetailAtlas(text, style, value));
        if (large)
        {
            if (!style.Large)
            {
                style.Min = text.fontSizeMin;
                style.Max = text.fontSizeMax;
                style.Auto = text.enableAutoSizing;
            }
            // Keep native AutoSizing off for fixed-size labels. The 1.2x
            // target is capped in short rows instead of overlapping art.
            float h = text.rectTransform.rect.height;
            float target = style.Base * 1.2f;
            float px = DsPresentation.PixelsPerUnit;
            if (detail && DsInventoryLegibility.Enabled && DsKoreanText.Locale && px > 0f && px < 1f)
                target = Mathf.Max(target, 18f / px);
            if (style.Auto) text.fontSizeMax = target;
            else if (h > 0f) target = Mathf.Min(target, Mathf.Max(style.Base, h * .83f));
            if (!style.Auto) text.fontSize = target;
        }
        else if (style.Large || changedBase)
        {
            text.enableAutoSizing = style.Auto;
            text.fontSizeMin = style.Min;
            text.fontSizeMax = style.Auto && changedBase ? style.Base : style.Max;
            if (!style.Auto) text.fontSize = style.Base;
        }
        style.Large = large;
        if (text.text != value) text.text = value;
        if (large) DsInventoryLegibility.ApplyPanelMaterial(text);
        else DsInventoryLegibility.RestorePanelMaterial(text);
        DsGalmuri.Paint(text, value);
    }
}
