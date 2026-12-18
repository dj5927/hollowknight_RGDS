// SPDX-License-Identifier: MIT
using System;
using System.IO;
using TMProOld;
using Unity.Collections;
using UnityEngine;

// One-shot opt-in. Capture the exact frame fed to the native lower display,
// not a second render/readback, and only for the user's pictured item.
internal static class DsLowerFontProbe
{
    static readonly string State = Environment.GetEnvironmentVariable("SILKSONG_STATE_DIR");
    static readonly bool Enabled = !string.IsNullOrEmpty(State) &&
        File.Exists(Path.Combine(State, "capture-lower-font"));
    static bool _done;
    static float _since;
    static TextMeshProUGUI _title, _description;
    const string Item = "사냥꾼의 망토";

    public static void Offer(TextMeshProUGUI title, TextMeshProUGUI description)
    {
        if (!Enabled || _done) return;
        if (title == null || description == null || title.text != Item ||
            !DsKoreanText.Contains(description.text))
        {
            if (title == _title) { _title = null; _description = null; }
            return;
        }
        if (_description == description && _title == title) return;
        _title = title;
        _description = description;
        _since = Time.realtimeSinceStartup;
    }

    public static void Capture(NativeArray<byte> pixels, int width, int height)
    {
        if (!Enabled || _done || _title == null || _description == null ||
            !_title.isActiveAndEnabled || !_description.isActiveAndEnabled ||
            _title.text != Item || Time.realtimeSinceStartup - _since < .45f) return;
        _done = true;
        Texture2D copy = null;
        try
        {
            copy = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            copy.LoadRawTextureData(pixels);
            var png = ImageConversion.EncodeToPNG(copy);
            if (png == null || png.Length == 0) throw new IOException("could not encode lower buffer");
            File.WriteAllBytes(Path.Combine(State, "lower-font-capture.png"), png);
            Log(_title, "title");
            Log(_description, "detail");
        }
        catch (Exception e) { Debug.LogWarning("[Silksong lower font] capture failed: " + e.GetType().Name); }
        finally { if (copy != null) UnityEngine.Object.Destroy(copy); }
    }

    static void Log(TextMeshProUGUI text, string label)
    {
        var font = text.font;
        var map = font == null ? null : font.characterDictionary;
        int missing = 0;
        foreach (char c in text.text)
            if (c >= 0xAC00 && c <= 0xD7A3 && (map == null || !map.ContainsKey(c))) missing++;
        var mat = text.fontSharedMaterial;
        var tex = mat == null ? null : mat.mainTexture;
        Debug.LogWarning("[Silksong lower font] " + label + " size=" + text.fontSize +
            " font=" + (font == null ? "-" : font.name) + " missingHangul=" + missing +
            " shader=" + (mat == null || mat.shader == null ? "-" : mat.shader.name) +
            " atlas=" + (tex == null ? "-" : tex.name + "/" + tex.width + "x" + tex.height) +
            " materialCount=" + text.textInfo.materialCount);
    }
}
