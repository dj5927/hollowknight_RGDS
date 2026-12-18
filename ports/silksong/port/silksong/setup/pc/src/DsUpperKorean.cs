// SPDX-License-Identifier: MIT
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TMProOld;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Localized screen-space UI uses old TMP and legacy UGUI.Text. Use their
// rebuild events, not game-wide object scans while the player is fighting.
internal sealed class DsUpperKorean : MonoBehaviour
{
    sealed class TmpStyle
    {
        public string Value;
        public bool Auto, Large, Native;
        public float Size, Min, Max;
        public TMP_FontAsset CheckedFont;
        public bool CheckedGameplay;
    }
    sealed class LegacyStyle
    {
        public string Value;
        public bool Auto, Large;
        public int Size, Min, Max;
        public Font OriginalFont, AppliedFont;
        public Material OriginalMaterial;
        public bool RetryPending;
        public int AuthoredMenuSize, AppliedMenuSize;
        public bool MenuLayoutChanged;
        public VerticalWrapMode MenuOverflow;
        public float BaseRectHeight, AppliedRectHeight;
        public string LastMenuValue;
        public bool VolumeSized;
        public DsKoreanMenuMesh MenuMesh;
        public string LastMeshValue;
    }
    static DsUpperKorean _live;
    readonly ConditionalWeakTable<TextMeshProUGUI, TmpStyle> _tmp =
        new ConditionalWeakTable<TextMeshProUGUI, TmpStyle>();
    readonly ConditionalWeakTable<Text, LegacyStyle> _legacy =
        new ConditionalWeakTable<Text, LegacyStyle>();
    readonly HashSet<TextMeshProUGUI> _tmpQueue = new HashSet<TextMeshProUGUI>();
    readonly HashSet<Text> _legacyQueue = new HashSet<Text>();
    readonly List<TextMeshProUGUI> _tmpWork = new List<TextMeshProUGUI>();
    sealed class WorldStyle { public string Value; public TMP_FontAsset Font; public float Stock, Applied; }
    readonly HashSet<TextMeshPro> _worldQueue = new HashSet<TextMeshPro>();
    readonly List<TextMeshPro> _worldWork = new List<TextMeshPro>();
    readonly ConditionalWeakTable<TextMeshPro,WorldStyle> _worldCache =
        new ConditionalWeakTable<TextMeshPro,WorldStyle>();
    readonly List<Text> _legacyWork = new List<Text>();
    static readonly bool TraceSettingsFonts =
        System.Environment.GetEnvironmentVariable("SILKSONG_FONT_TRACE") == "1";
    bool _tracedGame, _tracedAudio;
    static Font _menuKoreanFont;
    static TextGenerator _menuMetrics;
    static float _nextMenuFontSearch = -1f;
    int _lastSettingsProbe;
    Coroutine _discover;
    System.Reflection.FieldInfo _assigned;

    public static void StartWatching()
    {
        if (_live != null) return;
        var go = new GameObject("__SilksongKoreanUI__");
        DontDestroyOnLoad(go);
        _live = go.AddComponent<DsUpperKorean>();
    }

    void OnEnable()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTmpChanged);
        _assigned = typeof(TMP_Text).GetField("SilksongTextAssigned");
        if (_assigned != null) _assigned.SetValue(null, new System.Action<TMP_Text>(OnTmpAssigned));
        SceneManager.sceneLoaded += OnScene;
        _discover = StartCoroutine(FindLegacy());
    }

    void OnDisable()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTmpChanged);
        if (_assigned != null) _assigned.SetValue(null, null);
        SceneManager.sceneLoaded -= OnScene;
        if (_discover != null) StopCoroutine(_discover);
        _tmpQueue.Clear();
        _worldQueue.Clear();
        _legacyQueue.Clear();
    }

    void OnScene(Scene scene, LoadSceneMode mode)
    {
        if (_discover != null) StopCoroutine(_discover);
        _discover = StartCoroutine(FindLegacy());
    }

    static bool SettingsRow(Component text)
    {
        var ui = UIManager.instance;
        if (ui == null) return false;
        var game = ui.gameOptionsMenuScreen;
        var audio = ui.audioMenuScreen;
        return (game != null && text.transform.IsChildOf(game.transform)) ||
               (audio != null && text.transform.IsChildOf(audio.transform));
    }

    static bool Authored(Component text)
    {
        return text.GetComponent<ChangeTextFontScaleOnHandHeld>() != null ||
               text.GetComponent<ChangeFontByLanguage>() != null;
    }

    IEnumerator FindLegacy()
    {
        // One scan after the new scene's startup callbacks; no steady polling.
        yield return null;
        yield return null;
        foreach (var t in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null || t.gameObject.layer == DsPresentation.LAYER || _legacy.TryGetValue(t, out _)) continue;
            // The localized option VALUE lacks AutoLocalizeTextUI; register
            // all the legacy labels under these two exact roots.
            if (!SettingsRow(t) && !DsUpperGalmuri.IsFrontMenu(t) && (Authored(t) || t.GetComponent("AutoLocalizeTextUI") == null)) continue;
            _legacy.Add(t, new LegacyStyle());
            t.RegisterDirtyVerticesCallback(() => { if (t != null) _legacyQueue.Add(t); });
            if (t.isActiveAndEnabled) _legacyQueue.Add(t);
        }
        // Imported prefabs can contain serialized text without calling a
        // managed setter. Seed active Korean components once on scene activation.
        foreach (var box in FindObjectsByType<DialogueBox>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            DsUpperGalmuri.Track(box);
            var dialogue=DsUpperGalmuri.BoxText(box);
            if (dialogue!=null && dialogue.isActiveAndEnabled)
                ApplyWorld(dialogue,"dialogue");
        }
        foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            OnTmpChanged(t);
        _discover = null;
    }

    void ApplyWorld(TextMeshPro world, string role)
    {
        if (world==null || role==null) return;
        var stamp=_worldCache.GetValue(world,_=>new WorldStyle());
        // Dialogue pagination and authored sizes stay with the game's own code.
        if (role != "dialogue" && !Authored(world) && !world.enableAutoSizing &&
            world.fontSize > 0f && world.fontSize < 200f)
        {
            if (!Mathf.Approximately(world.fontSize, stamp.Applied))
                stamp.Stock=world.fontSize;
            stamp.Applied=stamp.Stock*1.2f;
            if (!Mathf.Approximately(world.fontSize,stamp.Applied)) world.fontSize=stamp.Applied;
        }
        stamp.Value=world.text; stamp.Font=world.font;
    }

    void OnTmpAssigned(TMP_Text text)
    {
        if (text is TextMeshPro world)
        {
            // The native setter runs before dialogue calculates pagination;
            // other world UI also has a post-generation check for font resets.
            ApplyWorld(world,DsUpperGalmuri.WorldRole(world));
        }
        else OnTmpChanged(text);
    }

    void OnTmpChanged(Object who)
    {
        if (who is TextMeshPro world)
        {
            if (DsUpperGalmuri.WorldRole(world)!=null &&
                (!_worldCache.TryGetValue(world,out var seen) || seen.Value!=world.text || seen.Font!=world.font))
                _worldQueue.Add(world);
            return;
        }
        var t = who as TextMeshProUGUI; // Never reflow paginated dialogue meshes here.
        if (t == null || t.gameObject.layer == DsPresentation.LAYER || t.name == DsKoreanMenuMesh.ChildName) return;
        bool galmuri=DsUpperGalmuri.IsGameMenu(t) || (DsUpperGalmuri.IsFrontMenu(t) && SettingsRow(t));
        if (!_tmp.TryGetValue(t, out var style) && !DsKoreanText.Contains(t.text) && !galmuri) return;
        if (style != null && style.Value == t.text &&
            style.CheckedGameplay==galmuri && style.CheckedFont==t.font) return;
        _tmpQueue.Add(t);
    }

    void LateUpdate()
    {
        if (TraceSettingsFonts && !(_tracedGame && _tracedAudio) &&
            Time.frameCount - _lastSettingsProbe >= 15)
        {
            _lastSettingsProbe = Time.frameCount;
            var ui = UIManager.instance;
            if (ui != null)
            {
                if (!_tracedGame && MenuVisible(ui.gameOptionsMenuScreen))
                    StartCoroutine(TraceMenu(ui.gameOptionsMenuScreen, false));
                if (!_tracedAudio && MenuVisible(ui.audioMenuScreen))
                    StartCoroutine(TraceMenu(ui.audioMenuScreen, true));
            }
        }
        if (_worldQueue.Count != 0)
        {
            _worldWork.AddRange(_worldQueue); _worldQueue.Clear();
            foreach (var world in _worldWork)
                if (world!=null && world.isActiveAndEnabled)
                    ApplyWorld(world,DsUpperGalmuri.WorldRole(world));
            _worldWork.Clear();
        }
        if (_tmpQueue.Count != 0)
        {
            _tmpWork.AddRange(_tmpQueue);
            _tmpQueue.Clear();
            foreach (var t in _tmpWork)
            {
                if (t==null) continue;
                UpdateTmp(t);
                bool game=DsUpperGalmuri.IsGameMenu(t) || (DsUpperGalmuri.IsFrontMenu(t) && SettingsRow(t));
                if (_tmp.TryGetValue(t,out var style))
                {
                    style.CheckedGameplay=game;
                    style.CheckedFont=t.font;
                }
            }
            _tmpWork.Clear();
        }
        if (_legacyQueue.Count != 0)
        {
            _legacyWork.AddRange(_legacyQueue);
            _legacyQueue.Clear();
            foreach (var t in _legacyWork) if (t != null) UpdateLegacy(t);
            _legacyWork.Clear();
        }
    }

    static bool MenuVisible(MenuScreen menu) => menu != null && menu.gameObject.activeInHierarchy;

    IEnumerator TraceMenu(MenuScreen menu, bool audio)
    {
        // Wait for localization, sizing and the canvas to finish the current layout.
        yield return new WaitForEndOfFrame();
        if (!MenuVisible(menu)) yield break;
        if (audio) _tracedAudio = true;
        else _tracedGame = true;
        string tag = audio ? "Audio" : "Game";
        int count = 0;
        foreach (var text in menu.GetComponentsInChildren<Text>(false))
        {
            if (text == null || !text.isActiveAndEnabled || count++ >= 28) continue;
            try
            {
                var font = text.font;
                string value = text.text ?? "";
                int hangeul = 0, unknown = 0;
                foreach (char c in value)
                {
                    if (!((c >= 0xAC00 && c <= 0xD7A3) || (c >= 0x1100 && c <= 0x11FF) ||
                        (c >= 0x3130 && c <= 0x318F))) continue;
                    hangeul++;
                    if (font == null || !font.HasCharacter(c)) unknown++;
                }
                var r = text.rectTransform.rect;
                var gen = text.cachedTextGenerator;
                var genSettings = text.GetGenerationSettings(r.size);
                float height = value.Length == 0 || font == null ? 0 :
                    text.cachedTextGeneratorForLayout.GetPreferredHeight(value, genSettings) /
                    Mathf.Max(.01f, text.pixelsPerUnit);
                Debug.Log("[font-settings] " + tag + "/" + text.name +
                    " length=" + value.Length + " ko=" + hangeul + " noGlyph=" + unknown +
                    " font=" + (font != null ? font.name : "-") +
                    " dynamic=" + (font != null && font.dynamic) +
                    " size=" + text.fontSize + " rect=" + r.width.ToString("F1") + "x" + r.height.ToString("F1") +
                    " needH=" + height.ToString("F1") + " visible=" + gen.characterCountVisible +
                    " verts=" + gen.vertexCount + " cull=" + text.canvasRenderer.cull +
                    " overlay=" + (text.GetComponent<DsKoreanMenuMesh>()?.Ready ?? false) +
                    " overflow=" + text.verticalOverflow +
                    " canvasScale=" + (text.canvas != null ? text.canvas.scaleFactor.ToString("F3") : "-") + " alpha=" + text.canvasRenderer.GetInheritedAlpha().ToString("F2"));
            }
            catch (System.Exception e) { Debug.Log("[font-settings] " + tag + " probe-error=" + e.GetType().Name); }
        }
    }

    void UpdateTmp(TextMeshProUGUI t)
    {
        var s = _tmp.GetValue(t, key => new TmpStyle { Native = Authored(key) });
        if (s.Value == t.text && s.CheckedFont == t.font) return;
        s.Value = t.text;
        // Keep the stock face/material. Only retain the game's own Korean
        // SDF fallback if the authored face does not cover a Korean string.
        DsKoreanAtlas.Apply(t, s.Value);
        if (s.Native) return;
        bool readable = !string.IsNullOrWhiteSpace(s.Value);
        if (readable == s.Large) return;
        if (readable)
        {
            s.Size = t.fontSize; s.Min = t.fontSizeMin; s.Max = t.fontSizeMax; s.Auto = t.enableAutoSizing;
            // Respect the label's built-in autosizing choice. Turning this on
            // globally adds recursive TMP mesh generation to fixed labels.
            if (s.Auto)
            {
                t.fontSizeMax = s.Max * 1.2f;
            }
            else
            {
                float h = t.rectTransform.rect.height;
                float max = h > 0 ? Mathf.Max(s.Size, h * 0.83f) : s.Size * 1.2f;
                t.fontSize = Mathf.Min(s.Size * 1.2f, max);
            }
        }
        else
        {
            if (!s.Auto) t.fontSize = s.Size;
            t.fontSizeMin = s.Min; t.fontSizeMax = s.Max;
        }
        s.Large = readable;
    }

    static Font FindMenuKoreanFont()
    {
        if (_menuKoreanFont != null) return _menuKoreanFont;
        float now = Time.realtimeSinceStartup;
        if (now < _nextMenuFontSearch) return null;
        _nextMenuFontSearch = now + 1f;
        // This is already a serialized fallback dependency of the game's
        // Trajan and Perpetua legacy fonts. Reuse it, not TMPro's SDF atlas.
        foreach (var font in Resources.FindObjectsOfTypeAll<Font>())
            if (font != null && font.name == "NotoSerifCJKsc-Regular" && font.dynamic &&
                font.HasCharacter((char)0xD55C))
                return _menuKoreanFont = font;
        return null;
    }

    IEnumerator RetryMenuFontOnce(Text t, LegacyStyle s, string value)
    {
        yield return new WaitForSecondsRealtime(1.1f);
        s.RetryPending = false;
        if (t != null && t.isActiveAndEnabled && t.text == value && SettingsRow(t))
        {
            ApplyMenuFont(t, s, value, false);
            UpdateMenuMesh(t, s, value);
        }
    }

    static TextGenerator MenuMetrics => _menuMetrics ?? (_menuMetrics = new TextGenerator());

    static void SetMenuHeight(RectTransform rect, float height)
    {
        var pos = rect.anchoredPosition;
        pos.y -= (0.5f - rect.pivot.y) * (height - rect.rect.height);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        rect.anchoredPosition = pos;
    }

    static void FitMenuText(Text t, LegacyStyle s, string value)
    {
        // Enlarge the actual text RECT, not the entire options menu or any
        // selected row / slider. Respect the stock row pitch (~105 units).
        if (t.name != "Title" && t.name != "Menu Option Label" && t.name != "Menu Option Text") return;
        if (value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0 ||
            t.font == null || !t.font.dynamic || t.resizeTextForBestFit) return;
        var rt = t.rectTransform;
        var r = rt.rect;
        if (r.width < 1f || r.height < 1f) return;
        if (!s.MenuLayoutChanged)
        {
            s.MenuLayoutChanged = true;
            s.MenuOverflow = t.verticalOverflow;
            s.AuthoredMenuSize = t.fontSize;
            s.BaseRectHeight = r.height;
        }
        else if (t.fontSize == s.AppliedMenuSize && s.LastMenuValue == value &&
                 Mathf.Abs(r.height - s.AppliedRectHeight) < .1f) return;
        else if (t.fontSize != s.AppliedMenuSize)
            s.AuthoredMenuSize = t.fontSize;

        int wanted = Mathf.Max(1, Mathf.RoundToInt(s.AuthoredMenuSize * 1.2f));
        var metrics = t.GetGenerationSettings(r.size);
        metrics.verticalOverflow = VerticalWrapMode.Overflow;
        metrics.fontSize = wanted;
        float unit = Mathf.Max(.01f, t.pixelsPerUnit);
        float max = t.name == "Title" ? 170f : 102f;
        float need = MenuMetrics.GetPreferredHeight(value, metrics) / unit;
        while (wanted > s.AuthoredMenuSize && (need + 2f > max ||
               (metrics.horizontalOverflow == HorizontalWrapMode.Overflow &&
                MenuMetrics.GetPreferredWidth(value, metrics) / unit > r.width)))
        {
            metrics.fontSize = --wanted;
            need = MenuMetrics.GetPreferredHeight(value, metrics) / unit;
        }
        float fitted = Mathf.Max(s.BaseRectHeight, Mathf.Min(max, Mathf.Ceil(need + 2f)));
        s.AppliedMenuSize = wanted;
        s.AppliedRectHeight = fitted;
        s.LastMenuValue = value;
        if (Mathf.Abs(r.height - fitted) >= .1f) SetMenuHeight(rt, fitted);
        if (t.verticalOverflow != VerticalWrapMode.Overflow) t.verticalOverflow = VerticalWrapMode.Overflow;
        if (t.fontSize != wanted) t.fontSize = wanted;
    }

    static void RestoreMenuSize(Text t, LegacyStyle s)
    {
        if (!s.MenuLayoutChanged) return;
        s.MenuLayoutChanged = false;
        if (t.fontSize == s.AppliedMenuSize) t.fontSize = s.AuthoredMenuSize;
        if (Mathf.Abs(t.rectTransform.rect.height - s.AppliedRectHeight) < .1f)
            SetMenuHeight(t.rectTransform, s.BaseRectHeight);
        t.verticalOverflow = s.MenuOverflow;
        s.AuthoredMenuSize = s.AppliedMenuSize = 0;
        s.LastMenuValue = null;
    }

    static void EnlargeVolume(Text t, LegacyStyle s)
    {
        if (s.VolumeSized || t.fontSize != 32 || t.alignment != TextAnchor.MiddleRight ||
            (t.name != "MasterVolValue" && t.name != "SoundValue" && t.name != "MusicValue")) return;
        var rt = t.rectTransform;
        if (Mathf.Abs(rt.rect.width - 74f) > .5f || Mathf.Abs(rt.rect.height - 40f) > .5f ||
            Mathf.Abs(rt.pivot.x - .5f) > .01f || t.font == null) return;
        var gen = t.GetGenerationSettings(new Vector2(82f, 66f));
        gen.horizontalOverflow = HorizontalWrapMode.Overflow;
        gen.verticalOverflow = VerticalWrapMode.Overflow;
        float unit = Mathf.Max(.01f, t.pixelsPerUnit);
        int chosen = 40;
        for (; chosen > 32; --chosen)
        {
            gen.fontSize = chosen;
            // Include the widest normal volume value, not just its current value.
            float width = Mathf.Max(MenuMetrics.GetPreferredWidth("100", gen),
                                     MenuMetrics.GetPreferredWidth("88", gen)) / unit;
            if (width <= 80f) break;
        }
        s.VolumeSized = true;
        var pos = rt.anchoredPosition;
        pos.x -= 4f;
        rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 82f);
        rt.anchoredPosition = pos; // retain the original right edge
        SetMenuHeight(rt, 66f);
        t.fontSize = chosen;
    }

    void ApplyMenuFont(Text t, LegacyStyle s, string value, bool retry)
    {
        if (s.AppliedFont != null && t.font != s.AppliedFont)
        {
            s.AppliedFont = null;
            s.OriginalFont = null;
            s.OriginalMaterial = null;
        }
        if (!DsKoreanText.Contains(value))
        {
            RestoreMenuSize(t, s);
            if (s.AppliedFont != null)
            {
                t.font = s.OriginalFont;
                t.material = s.OriginalMaterial;
                s.AppliedFont = null;
                s.OriginalFont = null;
                s.OriginalMaterial = null;
            }
            return;
        }
        if (s.AppliedFont != null)
        {
            FitMenuText(t, s, value);
            return;
        }
        var font = FindMenuKoreanFont();
        if (font == null)
        {
            if (retry && !s.RetryPending && t.isActiveAndEnabled)
            {
                s.RetryPending = true;
                StartCoroutine(RetryMenuFontOnce(t, s, value));
            }
            return;
        }
        if (t.font == font)
        {
            FitMenuText(t, s, value);
            return;
        }
        s.OriginalFont = t.font;
        var material = t.material;
        s.OriginalMaterial = t.font != null && material == t.font.material ? null : material;
        s.AppliedFont = font;
        t.font = font;
        t.material = null;  // use the replacement font's own atlas material
        FitMenuText(t, s, value);
    }

    static void UpdateMenuMesh(Text t, LegacyStyle s, string value)
    {
        if (!DsKoreanText.Contains(value))
        {
            if (s.MenuMesh != null) s.MenuMesh.Hide();
            s.LastMeshValue = null;
            return;
        }
        if (s.MenuMesh != null && s.LastMeshValue == value && s.MenuMesh.Matches(t)) return;
        var font = DsKoreanAtlas.ExactMenuFace(value);
        if (font == null)
        {
            if (s.MenuMesh != null) s.MenuMesh.Hide();
            return;
        }
        if (s.MenuMesh == null) s.MenuMesh = t.gameObject.AddComponent<DsKoreanMenuMesh>();
        if (s.MenuMesh.Paint(t, font, value)) s.LastMeshValue = value;
    }

    void UpdateLegacy(Text t)
    {
        if (!_legacy.TryGetValue(t, out var s) || !t.isActiveAndEnabled) return;
        if (SettingsRow(t))
        {
            string value = t.text ?? "";
            bool changed = s.Value != value;
            s.Value = value;
            EnlargeVolume(t, s);
            if (DsKoreanText.Contains(value))
            {
                // Legacy options with no Korean glyphs need the game's own
                // existing fallback atlas; never use the external Neo atlas.
                bool covered = t.font != null && s.AppliedFont == null;
                foreach (char c in value)
                    if (c >= 0xAC00 && c <= 0xD7A3 && (t.font == null || !t.font.HasCharacter(c)))
                    { covered=false; break; }
                if (!covered) { ApplyMenuFont(t, s, value, changed); UpdateMenuMesh(t, s, value); }
                else FitMenuText(t, s, value);
            }
            else
            {
                if(s.MenuMesh != null) s.MenuMesh.Hide();
                ApplyMenuFont(t, s, value, false);
                FitMenuText(t,s,value);
            }
            return;
        }
        if (s.Value == t.text) return;
        s.Value = t.text;
        bool ko = !string.IsNullOrWhiteSpace(s.Value);
        if (ko == s.Large) return;
        if (ko)
        {
            s.Size = t.fontSize; s.Min = t.resizeTextMinSize; s.Max = t.resizeTextMaxSize; s.Auto = t.resizeTextForBestFit;
            if (s.Auto) t.resizeTextMaxSize = Mathf.RoundToInt(s.Max * 1f);
            int desired = Mathf.RoundToInt(s.Size * 1.2f);
            float h = t.rectTransform.rect.height;
            t.fontSize = h > 0 && !s.Auto ? Mathf.Min(desired, Mathf.Max(s.Size, Mathf.FloorToInt(h * 0.83f))) : desired;
        }
        else
        {
            t.fontSize = s.Size; t.resizeTextMinSize = s.Min; t.resizeTextMaxSize = s.Max; t.resizeTextForBestFit = s.Auto;
        }
        s.Large = ko;
    }
}
