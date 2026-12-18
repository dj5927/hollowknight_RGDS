// SPDX-License-Identifier: MIT
using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using TMProOld;
using UnityEngine;

// Use the game's own Korean atlas directly when it covers the full label.
// This avoids depending on a second submesh and its mask/atlas material for
// those labels, and never edits the shared font asset or an OBB.
internal static class DsKoreanAtlas
{
    sealed class Saved
    {
        public TMP_FontAsset Font, Applied;
        public Material Material;
    }

    static readonly ConditionalWeakTable<TextMeshProUGUI, Saved> Originals =
        new ConditionalWeakTable<TextMeshProUGUI, Saved>();
    static TMP_FontAsset _body;
    static float _nextSearch = -1f;
    static readonly bool TraceOn = Environment.GetEnvironmentVariable("SILKSONG_FONT_TRACE") == "1";
    static readonly HashSet<string> TraceSeen = new HashSet<string>();

    static bool Hangul(char c) => (c >= '\uAC00' && c <= '\uD7A3') ||
                                   (c >= '\u1100' && c <= '\u11FF') ||
                                   (c >= '\u3130' && c <= '\u318F');

    static bool ValidBody(TMP_FontAsset asset)
    {
        return asset != null && asset.material != null && asset.atlas != null &&
               asset.material.mainTexture == asset.atlas &&
               string.Equals(asset.name, "korean_body", StringComparison.OrdinalIgnoreCase) &&
               asset.characterDictionary != null && asset.characterDictionary.ContainsKey(0xAC00);
    }

    static TMP_FontAsset FindBody()
    {
        if (_body != null) return _body;
        if (Time.realtimeSinceStartup < _nextSearch) return null;
        _nextSearch = Time.realtimeSinceStartup + 2f;
        // Prefer the same game-authored Korean body/material pair used on top.
        foreach (var binding in Resources.FindObjectsOfTypeAll<ChangeFontByLanguage>())
        {
            if (binding != null && ValidBody(binding.fontKO))
            {
                _body = binding.fontKO;
                return _body;
            }
        }
        foreach (var asset in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            if (ValidBody(asset))
            {
                _body = asset;
                break;
            }
        return _body;
    }

    static bool Covers(TMP_FontAsset font, string value, bool justHangul)
    {
        if (font == null) return false;
        var glyphs = font.characterDictionary;
        if (glyphs == null) return false;
        for (int i = 0; i < value.Length; ++i)
        {
            char c = value[i];
            if (c == '<')
            {
                int end = value.IndexOf('>', i + 1);
                if (end >= 0)
                {
                    if (!justHangul && (
                        string.Compare(value, i + 1, "font", 0, 4, StringComparison.OrdinalIgnoreCase) == 0 ||
                        string.Compare(value, i + 1, "sprite", 0, 6, StringComparison.OrdinalIgnoreCase) == 0 ||
                        string.Compare(value, i + 1, "material", 0, 8, StringComparison.OrdinalIgnoreCase) == 0))
                        return false; // a label explicitly using other materials
                    i = end;
                    continue;
                }
            }
            if (char.IsWhiteSpace(c) || char.IsControl(c) || c == '\u200B' || c == '\u200C' || c == '\u200D' || c == '\uFEFF' || (justHangul && !Hangul(c))) continue;
            if (!glyphs.ContainsKey((int)c)) return false;
        }
        return true;
    }

    static void Trace(TextMeshProUGUI text, string value, TMP_FontAsset primary, TMP_FontAsset body, bool direct)
    {
        if (!TraceOn || TraceSeen.Count >= 24 || !DsKoreanText.Contains(value) || !text.isActiveAndEnabled) return;
        try
        {
            int missing = 0;
            var dict = (direct ? body : primary)?.characterDictionary;
            foreach (char c in value)
                if (Hangul(c) && (dict == null || !dict.ContainsKey(c))) { missing = c; break; }
            var mat = text.fontSharedMaterial;
            var mesh = text.mesh;
            var renderer = text.canvasRenderer;
            string key = text.name + "/" + (text.font != null ? text.font.name : "none") + "/" + missing;
            if (!TraceSeen.Add(key)) return;
            string shader = mat != null && mat.shader != null ? mat.shader.name : "-";
            string support = mat != null && mat.shader != null ? mat.shader.isSupported.ToString() : "-";
            Debug.LogWarning("[Silksong font trace] " + key + " direct=" + direct +
                " firstMissing=U+" + missing.ToString("X4") + " shader=" + shader + " supported=" + support +
                " vertices=" + (mesh != null ? mesh.vertexCount : -1) +
                " materials=" + (renderer != null ? renderer.materialCount : -1));
        }
        catch { /* Diagnostics must never change the game's text path. */ }
    }

    public static TMP_FontAsset ExactMenuFace(string value)
    {
        var body = FindBody();
        return body != null && Covers(body, value, false) ? body : null;
    }

    public static bool Apply(TextMeshProUGUI text, string value, bool lowerDetail = false)
    {
        if (text == null) return true;
        value = value ?? "";
        Originals.TryGetValue(text, out var original);
        if (original != null && text.font != original.Applied)
        {
            // A later stock localization refresh already chose another atlas.
            Originals.Remove(text);
            original = null;
        }
        var primary = original?.Font ?? text.font;
        bool needs = DsKoreanText.Contains(value) && !Covers(primary, value, true);
        var body = (needs || (lowerDetail && DsKoreanText.Contains(value))) ? FindBody() : null;
        if (body != null && (body != primary || lowerDetail) && Covers(body, value, false))
        {
            if (original == null)
            {
                Originals.Add(text, new Saved { Font = text.font, Material = text.fontSharedMaterial, Applied = body });
                if (text.font != body) text.font = body;
                if (text.fontSharedMaterial != body.material) text.fontSharedMaterial = body.material;
            }
            Trace(text, value, primary, body, true);
            return true;
        }
        if (original != null)
        {
            Originals.Remove(text);
            if (original.Font != null) text.font = original.Font;
            if (original.Material != null) text.fontSharedMaterial = original.Material;
        }
        Trace(text, value, primary, body, false);
        return body != null || !DsKoreanText.Contains(value);
    }
}
