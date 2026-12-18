// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using TMProOld;
using UnityEngine;
using UnityEngine.UI;

// An unscaled 12px bitmap on the lower canvas only. Keep the original
// renderer alive as a fallback for rich text, missing glyphs and tight layouts.
internal sealed class DsGalmuri : MaskableGraphic
{
    struct Glyph { public int X,Y,W,H,Dx,Dy,Advance; }
    struct Row { public int Start, End, Width; }
    static readonly ConditionalWeakTable<TextMeshProUGUI,DsGalmuri> Overlays =
        new ConditionalWeakTable<TextMeshProUGUI,DsGalmuri>();
    static Dictionary<char,Glyph> _glyphs, _largeGlyphs;
    static Texture2D _atlas;
    static int _w,_h,_ascent,_descent;
    static readonly bool LargeEnabled = string.IsNullOrEmpty(StateDir()) ||
        !File.Exists(Path.Combine(StateDir(),"lower-galmuri-11"));
    static string StateDir() => Environment.GetEnvironmentVariable("SILKSONG_STATE_DIR");
    static bool _tried;
    static readonly string State = Environment.GetEnvironmentVariable("SILKSONG_STATE_DIR");
    static readonly bool Enabled = string.IsNullOrEmpty(State) ||
        (!File.Exists(Path.Combine(State,"stock-lower-galmuri")) &&
         !File.Exists(Path.Combine(State,"stock-lower-font")));
    static readonly bool Trace = Environment.GetEnvironmentVariable("SILKSONG_FONT_TRACE") == "1";
    static bool _reported;
    TextMeshProUGUI _source;
    string _value;
    bool _hidden;
    float _originalAlpha;
    readonly List<Row> _rows = new List<Row>(8);

    public override Texture mainTexture => _atlas != null ? _atlas : base.mainTexture;

    static Dictionary<char,Glyph> ReadFont(BinaryReader r, out int ascent, out int descent)
    {
        int count=r.ReadUInt16(); ascent=r.ReadByte(); descent=r.ReadByte();
        if (count<11172 || count>12500 || ascent+descent>24) throw new InvalidDataException();
        var glyphs=new Dictionary<char,Glyph>(count);
        for (int i=0;i<count;++i)
        {
            char c=(char)r.ReadUInt16();
            Glyph g=new Glyph { X=r.ReadUInt16(),Y=r.ReadUInt16(),W=r.ReadByte(),H=r.ReadByte(),
                Dx=r.ReadSByte(),Dy=r.ReadSByte(),Advance=r.ReadByte() };
            if (g.X+g.W>_w || g.Y+g.H>_h) throw new InvalidDataException();
            glyphs.Add(c,g);
        }
        return glyphs;
    }

    static bool Ready()
    {
        if (_tried) return _atlas != null;
        _tried = true;
        Texture2D next = null;
        try
        {
            using (var stream = new MemoryStream(Convert.FromBase64String(DsGalmuriData.Base64),false))
            using (var compressed = new GZipStream(stream,CompressionMode.Decompress))
            using (var reader = new BinaryReader(compressed))
            {
                _w = reader.ReadUInt16(); _h = reader.ReadUInt16();
                if (_w != 2048 || _h != 2048) throw new InvalidDataException();
                var glyphs=ReadFont(reader,out _ascent,out _descent);
                var largeGlyphs=ReadFont(reader,out _,out _);
                byte[] bits = reader.ReadBytes(_w*_h);
                if (bits.Length != _w*_h) throw new InvalidDataException();
                var rgba = new Color32[bits.Length];
                for (int i=0;i<bits.Length;++i) rgba[i] = new Color32(255,255,255,bits[i]);
                next = new Texture2D(_w,_h,TextureFormat.RGBA32,false,true) {
                    name="Galmuri11 and 14 lower panel", filterMode=FilterMode.Point, wrapMode=TextureWrapMode.Clamp };
                next.SetPixels32(rgba);
                next.Apply(false,true);
                _glyphs = glyphs;
                _largeGlyphs = largeGlyphs;
                _atlas = next;
                return true;
            }
        }
        catch (Exception ex)
        {
            if (next != null) Destroy(next);
            Debug.LogWarning("[Silksong lower font] Galmuri unavailable: " + ex.GetType().Name);
            return false;
        }
    }

    internal static void Paint(TextMeshProUGUI source, string value)
    {
        if (source == null) return;
        Overlays.TryGetValue(source,out var g);
        if (!Enabled || string.IsNullOrWhiteSpace(value) ||
            value.Length > 1400 || value.IndexOf('<') >= 0 || !Ready())
        {
            if (g != null) g.SetValue(null);
            return;
        }
        foreach (char c in value)
            if (c != '\n' && c != '\r' && !_glyphs.ContainsKey(c) && (!LargeEnabled || !_largeGlyphs.ContainsKey(c)))
            {
                if (g != null) g.SetValue(null);
                return;
            }
        if (g == null)
        {
            var go = new GameObject("Galmuri lower label",typeof(RectTransform));
            go.SetActive(false);
            go.layer = source.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(source.transform,false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            g = go.AddComponent<DsGalmuri>();
            g._source = source;
            g.raycastTarget = false;
            Overlays.Add(source,g);
            source.RegisterDirtyVerticesCallback(g.SourceChanged);
            go.SetActive(true);
        }
        g.SetValue(value);
    }

    void SetValue(string value)
    {
        _value = value;
        if (string.IsNullOrEmpty(value)) Restore();
        SetVerticesDirty();
    }

    void SourceChanged() { SetVerticesDirty(); }
    protected override void OnDisable() { Restore(); base.OnDisable(); }
    protected override void OnDestroy()
    {
        Restore();
        if (_source != null) _source.UnregisterDirtyVerticesCallback(SourceChanged);
        base.OnDestroy();
    }
    void Restore()
    {
        if (!_hidden) return;
        _hidden=false;
        if (_source != null) _source.canvasRenderer.SetAlpha(_originalAlpha);
    }
    void Hide()
    {
        if (!_hidden)
        {
            _originalAlpha=_source.canvasRenderer.GetAlpha();
            _hidden=true;
        }
        _source.canvasRenderer.SetAlpha(0f);
    }

    bool Layout(string s, int width, int maxRows, bool wrap, Dictionary<char,Glyph> glyphs, bool allowTruncate)
    {
        _rows.Clear();
        int i=0;
        while (i<s.Length)
        {
            while (i<s.Length && (s[i]==' ' || s[i]=='\r')) ++i;
            if (i==s.Length) break;
            int start=i, span=0, lastSpace=-1, beforeSpace=0;
            while (i<s.Length && s[i]!='\n')
            {
                if (s[i]=='\r') { ++i; continue; }
                if (s[i]==' ') { lastSpace=i; beforeSpace=span; }
                int advance=glyphs[s[i]].Advance;
                if (span+advance>width) break;
                span+=advance; ++i;
            }
            int end=i;
            if (i<s.Length && s[i]!='\n')
            {
                if (i==start) return false;
                if (!wrap) { if (!allowTruncate) return false; _rows.Add(new Row { Start=start,End=end,Width=span }); return _rows.Count<=maxRows; }
                if (lastSpace>start) { end=lastSpace; i=lastSpace+1; span=beforeSpace; }
            }
            else if (i<s.Length) ++i;
            if (end>start)
                while (end>start && s[end-1]==' ') { span-=glyphs[' '].Advance; --end; }
            _rows.Add(new Row { Start=start,End=end,Width=span });
            if (_rows.Count>maxRows) return false;
        }
        return _rows.Count>0;
    }

    bool Fit(Dictionary<char,Glyph> glyphs, int aw, int ah, bool large,
             out int asc, out int height, out int lineHeight)
    {
        asc=1; int desc=0; height=0; lineHeight=0;
        foreach (char c in _value)
        {
            if (c=='\n' || c=='\r') continue;
            if (!glyphs.TryGetValue(c,out var g)) return false;
            asc=Mathf.Max(asc,g.H+g.Dy); desc=Mathf.Max(desc,-g.Dy);
        }
        height=asc+desc;
        lineHeight=large ? Mathf.Max(18,height+2) : Mathf.Max(14,_ascent+_descent);
        return aw>=12 && ah>=height && Layout(_value,aw,1+(ah-height)/lineHeight,
            _source.enableWordWrapping,glyphs,!large);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (string.IsNullOrEmpty(_value) || _source == null || _source.text != _value ||
            _atlas == null || !_source.isActiveAndEnabled || DsPresentation.UiCamera == null)
        { Restore(); return; }
        var cam=DsPresentation.UiCamera;
        var rt=rectTransform;
        var pos=cam.WorldToViewportPoint(rt.TransformPoint(Vector3.zero));
        var vx=cam.WorldToViewportPoint(rt.TransformPoint(Vector3.right));
        var vy=cam.WorldToViewportPoint(rt.TransformPoint(Vector3.up));
        float ox=pos.x*DsPresentation.PanelW, oy=pos.y*DsPresentation.PanelH;
        float sx=(vx.x-pos.x)*DsPresentation.PanelW, sy=(vy.y-pos.y)*DsPresentation.PanelH;
        if (sx<=0.05f || sy<=0.05f || Mathf.Abs(vx.y-pos.y)>0.00001f || Mathf.Abs(vy.x-pos.x)>0.00001f)
        { Restore(); return; }
        var r=rt.rect;
        var margins=_source.margin;
        float xmin=r.xMin+margins.x, xmax=r.xMax-margins.z;
        float ymin=r.yMin+margins.w, ymax=r.yMax-margins.y;
        int aw=Mathf.FloorToInt((xmax-xmin)*sx), ah=Mathf.FloorToInt((ymax-ymin)*sy);
        int alignH=0,alignV=0;
        switch (_source.alignment)
        {
            case TextAlignmentOptions.TopLeft: break;
            case TextAlignmentOptions.Top: alignH=1; break;
            case TextAlignmentOptions.TopRight: alignH=2; break;
            case TextAlignmentOptions.Left: alignV=1; break;
            case TextAlignmentOptions.Center: alignH=1; alignV=1; break;
            case TextAlignmentOptions.Right: alignH=2; alignV=1; break;
            case TextAlignmentOptions.BottomLeft: alignV=2; break;
            case TextAlignmentOptions.Bottom: alignH=1; alignV=2; break;
            case TextAlignmentOptions.BottomRight: alignH=2; alignV=2; break;
            default: Restore(); return;
        }
        int asc=0, contentHeight=0, lineHeight=0;
        bool large=LargeEnabled && Fit(_largeGlyphs,aw,ah,true,out asc,out contentHeight,out lineHeight);
        var glyphs=large ? _largeGlyphs : _glyphs;
        if (!large && !Fit(glyphs,aw,ah,false,out asc,out contentHeight,out lineHeight))
        { Restore(); return; }
        int ink=contentHeight+(_rows.Count-1)*lineHeight;
        int top=Mathf.RoundToInt(oy+ymax*sy) - (alignV==0 ? 0 : (alignV==1 ? (ah-ink)/2 : ah-ink));
        Color32 color=_source.color;
        int baseline=top-asc;
        foreach (var row in _rows)
        {
            int x=Mathf.RoundToInt(ox+xmin*sx)+(alignH==0?0:alignH==1?(aw-row.Width)/2:aw-row.Width);
            for (int k=row.Start;k<row.End;++k)
            {
                char c=_value[k];
                if (c=='\r') continue;
                Glyph g=glyphs[c];
                if(g.W>0 && g.H>0)
                {
                    float left=(x+g.Dx-ox)/sx, right=left+g.W/sx;
                    float bottom=(baseline+g.Dy-oy)/sy, upper=bottom+g.H/sy;
                    float u0=(float)g.X/_w, u1=(float)(g.X+g.W)/_w;
                    float v0=1f-(float)(g.Y+g.H)/_h, v1=1f-(float)g.Y/_h;
                    int i=mesh.currentVertCount;
                    mesh.AddVert(new Vector3(left,bottom),color,new Vector2(u0,v0));
                    mesh.AddVert(new Vector3(left,upper),color,new Vector2(u0,v1));
                    mesh.AddVert(new Vector3(right,upper),color,new Vector2(u1,v1));
                    mesh.AddVert(new Vector3(right,bottom),color,new Vector2(u1,v0));
                    mesh.AddTriangle(i,i+1,i+2); mesh.AddTriangle(i,i+2,i+3);
                }
                x+=g.Advance;
            }
            baseline-=lineHeight;
        }
        if (mesh.currentVertCount>0)
        {
            Hide();
            if (Trace && !_reported)
            {
                _reported=true;
                Debug.Log("[Silksong lower font] native pixel glyphs active, first face=" + (large ? "Galmuri14" : "Galmuri11"));
            }
        }
        else Restore();
    }
}

