// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using TMProOld;
using System.Reflection;
using UnityEngine;

internal sealed class HkLiveLowerTabs
{
    const int Layer=7, Slots=6;
    const float Header=HkLowerLayout.Header;
    const BindingFlags InstanceFields=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static readonly FieldInfo InitialFont=typeof(TMP_Text).GetField("m_fontAsset",InstanceFields);
    static readonly FieldInfo InitialText=typeof(TMP_Text).GetField("m_text",InstanceFields);
    static readonly FieldInfo RendererCache=typeof(TextMeshPro).GetField("m_renderer",InstanceFields);
    static readonly FieldInfo Overflow=typeof(TMP_Text).GetField("m_overflowMode",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
    static readonly Vector3 Remote=new Vector3(-6000f,6000f,0f);
    static readonly Color Fg=new Color(.95f,.94f,.91f), Dim=new Color(.71f,.70f,.68f),
        Dark=new Color(.032f,.034f,.040f), Veil=new Color(.02f,.021f,.025f,.94f),
        Rule=new Color(.72f,.71f,.67f,.42f), Soft=new Color(.76f,.75f,.71f,.58f),
        Focus=new Color(.96f,.94f,.85f,.90f), IconIdle=new Color(.94f,.93f,.91f,1);
    readonly HkLowerData data=new HkLowerData();
    readonly HkLowerTouch touch=new HkLowerTouch();
    readonly List<HkLowerData.Card> cards=new List<HkLowerData.Card>(180);
    readonly Action<float,float> tap;
    readonly Action<float> swipe;
    readonly Transform owner;
    readonly SpriteRenderer[] tabAccents=new SpriteRenderer[4], focusCorners=new SpriteRenderer[4], slotIcons=new SpriteRenderer[Slots];
    readonly TextMeshPro[] tabLabels=new TextMeshPro[4], slotNames=new TextMeshPro[Slots];
    Camera cam;
    Transform header, body, detail;
    Sprite white,dividerArt,cursorArt;
    bool ownsDivider,ownsCursor;
    Texture2D whiteImage;
    Material flat,privateFontMaterial;
    TMP_FontAsset font;
    TextMeshPro summary,name,description,previous,next;
    SpriteRenderer detailIcon;
    RenderTexture rt;
    PlayerData player;
    Camera hud;
    string locale,selected;
    int tab,page,part,w,h,digest;
    bool expanded,dirty=true,ownsFrame,visualReady,reportedLabel;
    float nextVisualTry;
    float nextRefresh, swipeAccum, lastSwipe;
    internal HkLiveLowerTabs(Transform owner)
    {
        this.owner=owner;tap=Tap;swipe=Swipe;
    }
    internal bool IsMap => tab==3;
    internal bool Visible => touch.Visible;
    internal bool Bind(PlayerData p,Camera camera,int width,int height)
    {
        if(owner==null||p==null||camera==null||width<240||height<180||width>1280||height>1024||!data.Bind(camera))return false;
        string l=HkLowerData.Locale();
        var f=data.Font(l);
        if(f==null||f.atlas==null||f.material==null)return false;
        if(player!=p||hud!=camera){Reset(); player=p;hud=camera;dirty=true;}
        if(font!=f||locale!=l||width!=w||height!=h)
        {
            if(cam!=null)ClearVisual();
            w=width;h=height;font=f;locale=l;dirty=true;
        }
        return true;
    }
    internal void Touch(double[] batch,int count) {touch.Consume(batch,count,tap,swipe);}
    internal void Reset()
    {
        touch.Reset(); cards.Clear(); tab=page=part=digest=0;selected=null;expanded=false;
        nextRefresh=0;dirty=true;ownsFrame=false;swipeAccum=lastSwipe=0;nextVisualTry=0;
    }
    public void Tap(float x,float y)
    {
        int action=HkLowerLayout.Hit(x,y,IsMap,expanded);
        if(action==HkLowerLayout.None)return;
        if(action<4)
        {
            if(action!=tab)
            {tab=action;page=part=0;selected=null;expanded=false;dirty=true;nextRefresh=0;ownsFrame=false;swipeAccum=lastSwipe=0;}
            return;
        }
        if(action==HkLowerLayout.Details)
        {
            if(expanded||Selected()!=null){expanded=!expanded;part=0;dirty=true;}
            return;
        }
        if(action==HkLowerLayout.Previous){Page(-1);return;}
        if(action==HkLowerLayout.Next){Page(1);return;}
        int i=page*Slots+action-HkLowerLayout.FirstCard;
        if(i>=0&&i<cards.Count)
        {
            var id=cards[i].Id;
            selected=id;part=0;expanded=true;dirty=true;
        }
    }
    public void Swipe(float dy)
    {
        if(IsMap)return;
        int d=HkLowerLayout.Accumulate(dy,Time.unscaledTime,ref swipeAccum,ref lastSwipe);
        if(d==0)return;
        if(expanded)
        {
            var target=Selected();
            if(target==null)return;
            string text=Body(target);
            int at=Mathf.Clamp(part+d,0,Math.Max(0,(text.Length+245-1)/245-1));
            if(at!=part){part=at;dirty=true;}
        }
        else Page(d);
    }
    void Page(int d)
    {
        int p=Mathf.Clamp(page+d,0,Math.Max(0,(cards.Count-1)/Slots));
        if(p!=page){page=p;selected=null;part=0;dirty=true;}
    }
    HkLowerData.Card Selected()
    {
        if(selected!=null)
            foreach(var c in cards)if(c.Id==selected)return c;
        return null;
    }
    string Hint(int key)=>HkLowerWords.Hint(locale,key);
    static string StockUi(string key)=>HkLowerData.Localize(key,"UI");
    string StockOr(string key,int hint)
    {
        var s=StockUi(key);
        return string.IsNullOrWhiteSpace(s)?Hint(hint):s;
    }
    static int Hash(int a,int b)=>unchecked(a*31+b);
    void Refresh(float now)
    {
        if(IsMap||now<nextRefresh)return;
        nextRefresh=now+(tab==2?2f:1.1f);
        if(tab==0)data.Items(player,cards);else if(tab==1)data.Charms(player,cards);else data.Monsters(player,cards);
        int d=cards.Count;
        foreach(var c in cards)
        {
            d=Hash(d,c.Id.GetHashCode());d=Hash(d,c.NameKey.GetHashCode());d=Hash(d,c.DescriptionKey.GetHashCode());
            d=Hash(d,c.Count);d=Hash(d,c.Cost);d=Hash(d,c.Remaining);d=Hash(d,c.Equipped?1:0);
            d=Hash(d,c.Icon!=null?c.Icon.GetInstanceID():0);
        }
        int p=Mathf.Clamp(page,0,Math.Max(0,(cards.Count-1)/Slots));
        if(p!=page){page=p;selected=null;part=0;expanded=false;dirty=true;}
        if(selected!=null&&Selected()==null){selected=null;expanded=false;part=0;dirty=true;}
        if(digest!=d){digest=d;dirty=true;}
    }
    string Name(HkLowerData.Card c)
    {
        var s=HkLowerData.Localize(c.NameKey,c.Sheet);
        return string.IsNullOrEmpty(s)?Hint(HkLowerWords.Unknown):s;
    }
    string JournalRemaining(int count)
    {
        string a=HkLowerData.Localize("KILL_COUNT_1","Journal");
        string b=HkLowerData.Localize("KILL_COUNT_2","Journal");
        if(string.IsNullOrWhiteSpace(a)||string.IsNullOrWhiteSpace(b))
            return string.Format(Hint(HkLowerWords.Remaining),count);
        // The CJK phrases intentionally attach a counter to the number.
        bool cjk=locale=="JA"||locale=="KO"||locale=="ZH"||locale=="ZH_TW";
        return a.TrimEnd()+(cjk&&locale!="KO"?"":" ")+count+(cjk?"":" ")+b.TrimStart();
    }
    string Body(HkLowerData.Card c)
    {
        string s=HkLowerData.Localize(c.DescriptionKey,c.Sheet);
        if(tab==2)
        {
            if(c.Remaining>=0)s=(c.Remaining>0?JournalRemaining(c.Remaining):Hint(HkLowerWords.Done))+"\n"+s;
            string note=HkLowerData.Localize(c.NoteKey,c.Sheet);
            if(!string.IsNullOrEmpty(note))s+="\n"+note;
        }
        else if(tab==1)
        {
            if(c.Equipped)s=StockOr("CHARM_TXT_EQUIPPED",HkLowerWords.Equipped)+"\n"+s;
            if(c.Cost>=0)s=StockOr("CHARM_TXT_COST",HkLowerWords.Cost)+" "+c.Cost+"\n"+s;
        }
        return s.Replace("<br>","\n").Replace("<br/>","\n").Replace("\\n","\n");
    }
    // Render only after data or interaction changes. This camera never sees scene
    // or HUD renderers; it is disabled except for the explicit offscreen call.
    internal RenderTexture Redraw(float now,bool mapMissing)
    {
        if(!Ensure())return null;
        if(IsMap&&!mapMissing)return null;
        Refresh(now);
        if(!dirty&&ownsFrame)return null;
        RenderBody(mapMissing);HeaderLabels();
        cam.targetTexture=rt;cam.clearFlags=CameraClearFlags.SolidColor;
        var prev=RenderTexture.active;
        try{cam.Render();}finally{RenderTexture.active=prev;}
        dirty=false;ownsFrame=true;return rt;
    }
    internal void OverlayMap(RenderTexture map)
    {
        if(map==null||!IsMap||!Ensure())return;
        ownsFrame=false; // redraw the no-map state after leaving owned coverage.
        body.gameObject.SetActive(false);detail.gameObject.SetActive(false);
        HeaderLabels();
        cam.targetTexture=map;
        cam.clearFlags=CameraClearFlags.Depth;
        var prev=RenderTexture.active;
        try{cam.Render();}
        finally{cam.targetTexture=rt;cam.clearFlags=CameraClearFlags.SolidColor;RenderTexture.active=prev;}
    }
    void HeaderLabels()
    {
        for(int i=0;i<4;++i)
        {
            SetText(tabLabels[i],HkLowerWords.Tab(locale,i,StockUi));SetColor(tabLabels[i],i==tab?Fg:Dim);
            tabAccents[i].enabled=i==tab;
        }
    }
    static float CellX(int i)=>HkLowerLayout.GridX+(i%3)*HkLowerLayout.GridGapX;
    static float CellY(int i)=>HkLowerLayout.GridY+(i/3)*HkLowerLayout.GridGapY;
    void RenderBody(bool noMap)
    {
        detail.gameObject.SetActive(expanded&&!IsMap);
        body.gameObject.SetActive(!expanded||IsMap);
        var chosen=Selected();
        if(expanded&&!IsMap)
        {
            Art(detailIcon,chosen?.Icon,.5f,HkLowerLayout.DetailIconY,HkLowerLayout.DetailIcon,Color.white);
            SetText(name,chosen==null?"":Name(chosen));
            string d=chosen==null?"":Body(chosen);
            int start=Mathf.Min(part*245,d.Length);
            if(start>0&&start<d.Length&&char.IsLowSurrogate(d[start]))++start;
            int end=Math.Min(start+245,d.Length);
            if(end>start&&end<d.Length&&char.IsHighSurrogate(d[end-1]))--end;
            SetText(description,d.Substring(start,end-start));
            string returnLabel=StockOr("OPT_MENU_BACK_BUTTON",HkLowerWords.Back);
            SetText(back,d.Length>245?returnLabel+"  /  "+Hint(HkLowerWords.Swipe):returnLabel);
            return;
        }
        int focus=-1;
        for(int i=0;i<Slots;++i)
        {
            int at=page*Slots+i;var c=!IsMap&&at<cards.Count?cards[at]:null;
            if(c!=null&&c==chosen)focus=i;
            Art(slotIcons[i],c?.Icon,CellX(i),CellY(i),HkLowerLayout.GridIcon,c==chosen?Color.white:IconIdle);
            SetColor(slotNames[i],c==chosen?Fg:Dim);
            SetText(slotNames[i],c==null?"":Name(c)+(c.Equipped?("  "+StockOr("CHARM_TXT_EQUIPPED",HkLowerWords.Equipped)):c.Count>=0?"  "+c.Count:""));
        }
        PaintFocus(focus);
        footer.gameObject.SetActive(!IsMap);
        SetText(summary,IsMap?Hint(HkLowerWords.NoMap):
            cards.Count==0?(tab==2?Hint(HkLowerWords.NoJournal):Hint(HkLowerWords.NoEntries)):
            (page+1)+" / "+Math.Max(1,(cards.Count+Slots-1)/Slots));
        SetText(previous,!IsMap&&page>0?"<":"");
        SetText(next,!IsMap&&(page+1)*Slots<cards.Count?">":"");
        SetText(footerTitle,chosen==null?"":Name(chosen));
        SetText(footerHint,IsMap||cards.Count==0?"":Hint(HkLowerWords.Inspect));
    }

    Transform footer;
    TextMeshPro footerTitle,footerHint,back;
    float UnitsX=>12f*w/h;
    bool Ensure()
    {
        if(w<=0||h<=0||font==null||font.material==null||font.atlas==null)return false;
        if(visualReady&&cam!=null&&rt!=null&&rt.IsCreated())return true;
        if(Time.unscaledTime<nextVisualTry)return false;
        nextVisualTry=Time.unscaledTime+1f;
        ClearVisual();
        var shader=Shader.Find("Sprites/Default");
        if(shader==null||!shader.isSupported)return false;
        flat=new Material(shader);
        // Old TMP changes its own renderer's shared material in Awake. Seed a
        // private clone carrying the SAME atlas so it picks ours, not the HUD's.
        privateFontMaterial=new Material(font.material){name="HK private lower font"};
        ShaderUtilities.GetShaderPropertyIDs();
        privateFontMaterial.SetTexture(ShaderUtilities.ID_MainTex,font.atlas);
        if(privateFontMaterial.mainTexture!=font.atlas||
           privateFontMaterial.GetTexture(ShaderUtilities.ID_MainTex)!=font.atlas)
        {ClearVisual();return false;}
        whiteImage=new Texture2D(1,1,TextureFormat.RGBA32,false)
            {filterMode=FilterMode.Point,name="HK Free Tabs white"};
        whiteImage.SetPixel(0,0,Color.white); whiteImage.Apply(false,true);
        white=Sprite.Create(whiteImage,new Rect(0,0,1,1),new Vector2(.5f,.5f),1);
        var g=new GameObject("HK free lower camera");g.transform.SetParent(owner,false);g.transform.position=Remote+Vector3.back*12;
        cam=g.AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=6f;
        cam.aspect=(float)w/h;cam.nearClipPlane=.1f;cam.farClipPlane=30f;
        cam.allowHDR=false;cam.allowMSAA=false;cam.cullingMask=1<<Layer;cam.backgroundColor=Dark;
        rt=new RenderTexture(w,h,16,RenderTextureFormat.ARGB32){name="HK free lower image",antiAliasing=1,useMipMap=false,autoGenerateMips=false};
        if(!rt.Create()){ClearVisual();return false;}
        cam.targetTexture=rt;
        // This installed port can carry a 768px downscaled UI atlas with
        // 2048px packed placement metadata. Only these two audited stock
        // images are repaired locally; no asset or material in the game is changed.
        dividerArt=Decoration(data.DividerArt(),1308,1686,201,8,out ownsDivider);
        cursorArt=Decoration(data.CursorArt(),748,704,55,55,out ownsCursor);
        header=Group("Header");
        body=Group("Cards");
        detail=Group("Details");
        footer=Group("Footer");footer.SetParent(body,false);footer.position=Remote;
        Background(header,.5f,Header*.5f,1,Header,Veil,0);
        Background(header,.5f,HkLowerLayout.HeaderRuleY,.935f,.0027f,Rule,2);
        for(int i=0;i<4;++i)
        {
            float x=(i+.5f)*.25f;
            tabAccents[i]=Background(header,x,HkLowerLayout.TabAccentY,.11f,.0043f,Focus,3);
            tabLabels[i]=Label(header,x,HkLowerLayout.HeaderTextY,.230f,.100f,i==2?5.30f:5.80f,true);
        }
        for(int i=0;i<Slots;++i)
        {
            float x=CellX(i),y=CellY(i);
            slotIcons[i]=ArtSlot(body,5);
            slotNames[i]=Label(body,x,y+HkLowerLayout.GridLabelOffset,.252f,.059f,4.45f,true);
        }
        for(int i=0;i<4;++i)focusCorners[i]=ArtSlot(body,8);
        summary=Label(body,.5f,HkLowerLayout.PageY,.52f,.066f,4.35f,true);
        previous=Label(body,.161f,HkLowerLayout.PageY,.14f,.07f,6.10f,true);
        next=Label(body,.839f,HkLowerLayout.PageY,.14f,.07f,6.10f,true);
        SetColor(summary,Dim);SetColor(previous,Fg);SetColor(next,Fg);
        OrnamentRule(footer,HkLowerLayout.FooterRuleY);
        footerTitle=Label(footer,.5f,HkLowerLayout.FooterTitleY,.88f,.079f,5.85f,true);
        footerHint=Label(footer,.5f,HkLowerLayout.FooterHintY,.88f,.064f,4.0f,true);
        SetColor(footerHint,Dim);

        detailIcon=ArtSlot(detail,5);
        name=Label(detail,.5f,HkLowerLayout.DetailTitleY,.885f,.085f,6.3f,true);
        OrnamentRule(detail,HkLowerLayout.DetailRuleY);
        description=Label(detail,.50f,HkLowerLayout.DetailBodyY,.820f,.372f,5.45f,false);
        Background(detail,.5f,.883f,.83f,.0025f,Rule,2);
        back=Label(detail,.5f,HkLowerLayout.DetailBackY,.86f,.055f,4.5f,true);
        SetColor(back,Dim);
        visualReady=true;return true;
    }
    Transform Group(string n)
    {
        var g=new GameObject("HK lower "+n);g.transform.SetParent(cam.transform,false);
        g.transform.position=Remote;g.layer=Layer;return g.transform;
    }
    GameObject Picture(Transform p,string n,float x,float y,float z,bool rect=false)
    {
        var g=rect?new GameObject(n,typeof(RectTransform)):new GameObject(n);g.layer=Layer;
        g.transform.SetParent(p,false);g.transform.position=Remote+new Vector3((x-.5f)*UnitsX,(.5f-y)*12f,z);return g;
    }
    SpriteRenderer Background(Transform p,float x,float y,float sx,float sy,Color color,int order)
    {
        var g=Picture(p,"lower shape",x,y,0);
        g.transform.localScale=new Vector3(UnitsX*sx,12f*sy,1);
        var r=g.AddComponent<SpriteRenderer>();r.sharedMaterial=flat;r.sprite=white;r.color=color;r.sortingOrder=order;
        return r;
    }
    static Sprite Decoration(Sprite stock,int x,int y,int width,int height,out bool owned)
    {
        owned=false;
        if(stock==null)return null;
        try
        {
            var t=stock.texture;
            if(t==null)return null;
            const string auditedAtlas="sactx-0-2048x2048-DXT5|BC3-UI-9f05445c";
            if(t.name!=auditedAtlas)return stock;
            if(t.width==2048&&t.height==2048)return stock;
            if(t.width!=768||t.height!=768)return null;
            const float scale=768f/2048f;
            var region=new Rect(x*scale,y*scale,width*scale,height*scale);
            var sprite=Sprite.Create(t,region,new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
            owned=sprite!=null;return sprite;
        }
        catch(UnityException){return null;}
        catch(ArgumentException){return null;}
    }
    void OrnamentRule(Transform p,float y)
    {
        // Draw the original long rule as a single aspect-preserved sprite.
        // If absent in a compatible stock variant use a quiet plain line only.
        var line=ArtSlot(p,3);
        if(dividerArt!=null)ArtBound(line,dividerArt,.5f,y,.58f,.0095f,Soft);
        else Background(p,.5f,y,.58f,.0027f,Rule,2);
    }
    SpriteRenderer ArtSlot(Transform p,int order)
    {
        var g=Picture(p,"HK lower native ornament or icon",.5f,.5f,0);
        var a=g.AddComponent<SpriteRenderer>();
        a.sharedMaterial=flat;a.sortingOrder=order;a.enabled=false;
        return a;
    }
    void Art(SpriteRenderer r,Sprite sprite,float x,float y,float size,Color tint)
        =>ArtBound(r,sprite,x,y,12f*size/UnitsX,size,tint);
    void ArtBound(SpriteRenderer r,Sprite sprite,float x,float y,float boxX,float boxY,Color tint,bool flipX=false,bool flipY=false)
    {
        if(r==null)return;
        r.sprite=sprite;r.enabled=sprite!=null;
        if(!r.enabled)return;
        var bounds=sprite.bounds;
        if(bounds.size.x<=.0001f||bounds.size.y<=.0001f){r.enabled=false;return;}
        float k=Mathf.Min(UnitsX*boxX/bounds.size.x,12f*boxY/bounds.size.y);
        Vector3 pivot=bounds.center;
        r.color=tint;r.flipX=flipX;r.flipY=flipY;r.transform.localScale=new Vector3(k,k,1);
        r.transform.position=Remote+new Vector3((x-.5f)*UnitsX-(flipX?-1:1)*pivot.x*k,
            (.5f-y)*12f-(flipY?-1:1)*pivot.y*k,0);
    }
    void PaintFocus(int focus)
    {
        for(int i=0;i<4;++i)
        {
            bool right=(i&1)!=0,bottom=(i&2)!=0;
            if(focus<0||cursorArt==null){focusCorners[i].enabled=false;continue;}
            ArtBound(focusCorners[i],cursorArt,CellX(focus)+(right?.069f:-.069f),
                CellY(focus)+(bottom?.055f:-.055f),.023f,.032f,Focus,right,bottom);
        }
    }
    static void SetText(TextMeshPro t,string value){if(t!=null)t.text=value??"";}
    static void SetColor(TextMeshPro t,Color value){if(t!=null)t.color=value;}
    TextMeshPro Label(Transform p,float x,float y,float sx,float sy,float size,bool centered)
    {
        GameObject g=null;
        try
        {
            if(InitialFont==null||InitialText==null||RendererCache==null||privateFontMaterial==null)return null;
            g=Picture(p,"lower type",x,y,-.01f,true);
            g.SetActive(false);
            var rect=(RectTransform)g.transform;
            var bounds=new Vector2(UnitsX*sx,12f*sy);
            rect.sizeDelta=bounds;
            var renderer=g.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=privateFontMaterial;
            renderer.sortingOrder=20;
            g.AddComponent<MeshFilter>();
            var t=g.AddComponent<TextMeshPro>();
            // Do not call TMP_Text.font while the object is inactive. Exact old
            // TMP's setter immediately calls LoadFontAsset before Awake initializes m_renderer.
            InitialFont.SetValue(t,font);
            InitialText.SetValue(t,"");
            g.SetActive(true);
            if((RendererCache.GetValue(t) as Renderer)!=renderer||renderer.sharedMaterial!=privateFontMaterial)
                throw new InvalidOperationException("Legacy TMP did not bind the private renderer/material");
            var container=g.GetComponent<TextContainer>();
            if(container!=null)container.size=bounds;
            t.fontSize=size;t.fontSizeMin=size*.77f;t.fontSizeMax=size;
            t.enableAutoSizing=true;t.enableWordWrapping=true;t.richText=false;t.color=Fg;
            t.alignment=centered?TextAlignmentOptions.Center:TextAlignmentOptions.TopLeft;
            if(Overflow!=null)Overflow.SetValue(t,TextOverflowModes.Truncate);
            return t;
        }
        catch(Exception e)
        {
            if(g!=null){g.SetActive(false);UnityEngine.Object.Destroy(g);}
            if(!reportedLabel){reportedLabel=true;Debug.LogWarning("[HK live lower] one label unavailable: "+e.GetType().Name);}
            return null;
        }
    }
    void ClearVisual(bool pending=false)
    {
        if(cam!=null){cam.targetTexture=null;cam.gameObject.SetActive(false);UnityEngine.Object.Destroy(cam.gameObject);}
        if(rt!=null&&!pending)UnityEngine.Object.Destroy(rt);
        if(white!=null)UnityEngine.Object.Destroy(white);
        if(ownsDivider&&dividerArt!=null)UnityEngine.Object.Destroy(dividerArt);
        if(ownsCursor&&cursorArt!=null)UnityEngine.Object.Destroy(cursorArt);
        dividerArt=cursorArt=null;ownsDivider=ownsCursor=false;
        if(whiteImage!=null)UnityEngine.Object.Destroy(whiteImage);
        if(flat!=null)UnityEngine.Object.Destroy(flat);
        if(privateFontMaterial!=null)UnityEngine.Object.Destroy(privateFontMaterial);
        cam=null;rt=null;white=null;whiteImage=null;flat=null;privateFontMaterial=null;visualReady=false;ownsFrame=false;dirty=true;
    }
    internal void Dispose(bool pending){Reset();ClearVisual(pending);}
}
