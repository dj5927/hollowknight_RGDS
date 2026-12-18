// SPDX-License-Identifier: MIT
using TMProOld;
using UnityEngine;
using UnityEngine.UI;

// Keep the localized Text and selectable components alive. Only replace their
// picture when the game's static Korean atlas covers the string and draws it.
internal sealed class DsKoreanMenuMesh : BaseMeshEffect
{
    internal const string ChildName = "__SilkSettingsKorean";
    Text _owner;
    TextMeshProUGUI _picture;
    int _size;
    Vector2 _rect;
    public bool Ready { get; private set; }

    static TextAlignmentOptions Align(TextAnchor a)
    {
        switch (a)
        {
            case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
            case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
            case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
            case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
            case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
            case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
            case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
            case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
            default: return TextAlignmentOptions.Center;
        }
    }

    public bool Matches(Text t) => Ready && _size == t.fontSize && _rect == t.rectTransform.rect.size;

    public bool Paint(Text source, TMP_FontAsset font, string value,bool fitNeo=false)
    {
        if (!source.isActiveAndEnabled) return false;
        _owner = source;
        if (_picture == null)
        {
            var go = new GameObject(ChildName, typeof(RectTransform), typeof(CanvasRenderer));
            go.layer = source.gameObject.layer;
            go.SetActive(false);
            var rt = (RectTransform)go.transform;
            rt.SetParent(source.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _picture = go.AddComponent<TextMeshProUGUI>();
            _picture.raycastTarget = false;
            _picture.enableAutoSizing = false;
            _picture.enableWordWrapping = source.horizontalOverflow == HorizontalWrapMode.Wrap;
            _picture.OverflowMode = TextOverflowModes.Overflow;
        }
        _size = source.fontSize;
        _rect = source.rectTransform.rect.size;
        _picture.font = font;
        _picture.fontSharedMaterial = font.material;
        _picture.fontSize = _size;
        _picture.alignment = Align(source.alignment);
        _picture.color = source.color;
        _picture.enableWordWrapping = source.horizontalOverflow == HorizontalWrapMode.Wrap;
        _picture.text = value;
        _picture.gameObject.SetActive(true);
        try
        {
            _picture.ForceMeshUpdate();
            if (fitNeo && _rect.x>1f && _rect.y>1f)
            {
                var info=_picture.textInfo;
                float width=0f,height=0f;
                for (int j=0;j<info.lineCount;++j)
                {
                    var l=info.lineInfo[j];
                    width=Mathf.Max(width,l.length);
                    height=Mathf.Max(height,info.lineInfo[0].ascender-l.descender);
                }
                float fit=Mathf.Min(1f,_rect.x/Mathf.Max(1f,width),_rect.y/Mathf.Max(1f,height));
                if (fit<.80f) { Hide(); return false; }
                if (fit<.99f) { _picture.fontSize=_size*fit*.98f; _picture.ForceMeshUpdate(); }
            }
            if (_picture.mesh == null || _picture.mesh.vertexCount < 4)
            {
                Hide();
                return false;
            }
        }
        catch (System.Exception)
        {
            Hide();
            return false;
        }
        _picture.canvasRenderer.SetColor(source.canvasRenderer.GetColor());
        bool already = Ready;
        Ready = true;
        if (!already) source.SetVerticesDirty();
        return true;
    }

    public void Hide()
    {
        bool was = Ready;
        Ready = false;
        if (_picture != null && _picture.gameObject.activeSelf) _picture.gameObject.SetActive(false);
        if (was && _owner != null) _owner.SetVerticesDirty();
    }

    void LateUpdate()
    {
        if (!Ready || _owner == null || _picture == null) return;
        if (!_owner.isActiveAndEnabled) { Hide(); return; }
        if (_picture.color != _owner.color) _picture.color = _owner.color;
        var tint = _owner.canvasRenderer.GetColor();
        if (_picture.canvasRenderer.GetColor() != tint) _picture.canvasRenderer.SetColor(tint);
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (Ready && IsActive()) vh.Clear();
    }
}
