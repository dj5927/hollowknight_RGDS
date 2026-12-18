// SPDX-License-Identifier: MIT
using System;
using System.IO;
using TMProOld;
using UnityEngine;

// Only the Korean inventory detail on the lower panel. Work with a private
// SDF material, not the shared font asset, and keep native panel resolution.
internal static class DsInventoryLegibility
{
    static readonly string State = Environment.GetEnvironmentVariable("SILKSONG_STATE_DIR");
    internal static readonly bool Enabled = string.IsNullOrEmpty(State) ||
        !File.Exists(Path.Combine(State, "stock-lower-font"));
    static Material _source, _thicker;
    static readonly int Dilate = Shader.PropertyToID("_FaceDilate");

    internal static void ApplyPanelMaterial(TextMeshProUGUI t)
    {
        if (!Enabled || !DsKoreanText.Locale || t == null || !DsKoreanText.Contains(t.text) ||
            t.font == null || t.font.name != "korean_body" || t.font.material == null) return;
        var m = t.font.material;
        if (!m.HasProperty(Dilate)) return;
        if (_source != m || _thicker == null)
        {
            if (_thicker != null) UnityEngine.Object.Destroy(_thicker);
            _source = m;
            _thicker = new Material(m) { name = "Silksong lower inventory Korean SDF" };
            _thicker.SetFloat(Dilate, Mathf.Max(m.GetFloat(Dilate), .18f));
        }
        if (t.fontSharedMaterial != _thicker) t.fontSharedMaterial = _thicker;
    }

    internal static void RestorePanelMaterial(TextMeshProUGUI t)
    {
        if (t != null && _thicker != null && t.fontSharedMaterial == _thicker &&
            t.font != null && t.font.material != null)
            t.fontSharedMaterial = t.font.material;
    }

    public static void Apply(TextMeshProUGUI title, TextMeshProUGUI description)
    {
        if (!Enabled || !DsKoreanText.Locale) return;
        ApplyPanelMaterial(title);
        ApplyPanelMaterial(description);
        if (description != null && DsKoreanText.Contains(description.text))
        {
            float px = DsPresentation.PixelsPerUnit;
            if (px > 0f && px < 1f)
            {
                float size = 18f / px;
                if (description.fontSize < size) description.fontSize = size;
            }
        }
    }
}
