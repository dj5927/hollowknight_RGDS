// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;

// Does not alter vanilla map state, input, pause, player data, or camera.
public sealed class HollowKnightLowerMap : MonoBehaviour
{
    const int Layer=7, Limit=640;
    static readonly Vector3 Isolated=new Vector3(12000f,12000f,0f);
    static readonly FieldInfo MapField=typeof(GameManager).GetField("gameMap",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
    static readonly FieldInfo HudField=typeof(GameCameras).GetField("hudCamera",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
    static readonly string[] AreaNames = { "areaAncientBasin", "areaCity", "areaCliffs", "areaCrossroads", "areaCrystalPeak", "areaDeepnest", "areaFogCanyon", "areaFungalWastes", "areaGreenpath", "areaKingdomsEdge", "areaQueensGardens", "areaRestingGrounds", "areaDirtmouth", "areaWaterways" };
    static readonly BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    [DllImport("__Internal",CallingConvention=CallingConvention.Cdecl)] static extern int silk_panel_open(out int w,out int h);
    [DllImport("__Internal",CallingConvention=CallingConvention.Cdecl)] static extern void silk_panel_close();
    [DllImport("__Internal",CallingConvention=CallingConvention.Cdecl)] static extern int silk_panel_frame(IntPtr data,int w,int h);
    [DllImport("__Internal",CallingConvention=CallingConvention.Cdecl)] static extern int silk_panel_poll([Out] double[] output,int capacity);

    static readonly string[] Ownership = { "mapAbyss", "mapCity", "mapCliffs", "mapCrossroads", "mapMines", "mapDeepnest", "mapFogCanyon", "mapFungalWastes", "mapGreenpath", "mapOutskirts", "mapRoyalGardens", "mapRestingGrounds", "mapDirtmouth", "mapWaterways" };
    static readonly FieldInfo[] Own=Array.ConvertAll(Ownership,n=>typeof(PlayerData).GetField(n,Fields));
    static readonly FieldInfo Width=typeof(GameMap).GetField("sceneWidth",Fields);
    static readonly FieldInfo Height=typeof(GameMap).GetField("sceneHeight",Fields);
    static readonly FieldInfo OffsetX=typeof(GameMap).GetField("originOffsetX",Fields);
    static readonly FieldInfo OffsetY=typeof(GameMap).GetField("originOffsetY",Fields);
    static readonly string[][] Zones={
        new[]{"ABYSS"},new[]{"CITY","KINGS_STATION","SOUL_SOCIETY","LURIENS_TOWER"},
        new[]{"CLIFFS"},new[]{"CROSSROADS","SHAMAN_TEMPLE"},new[]{"MINES"},new[]{"DEEPNEST","BEASTS_DEN"},
        new[]{"FOG_CANYON","MONOMON_ARCHIVE"},new[]{"WASTES","QUEENS_STATION"},new[]{"GREEN_PATH"},
        new[]{"OUTSKIRTS","HIVE","COLOSSEUM"},new[]{"ROYAL_GARDENS"},new[]{"RESTING_GROUNDS"},
        new[]{"TOWN","KINGS_PASS"},new[]{"WATERWAYS","GODSEEKER_WASTE"}
    };
    readonly List<SpriteRenderer> active=new List<SpriteRenderer>(256);
    readonly Dictionary<SpriteRenderer,SpriteRenderer> copies=new Dictionary<SpriteRenderer,SpriteRenderer>();
    readonly List<SpriteRenderer> stale=new List<SpriteRenderer>();
    readonly double[] drain=new double[128];
    Camera cam;
    GameObject art;
    RenderTexture rt;
    Texture2D cpu;
    Material spriteMat;
    FieldInfo[] area;
    readonly HashSet<Transform> visibleAreas=new HashSet<Transform>();
    GameMap last;
    bool panel, busy, broken, noAsync, visible, exiting;
    int generation;
    float nextTick,nextTry,nextRefresh;
    bool live, hasFrame;
    int savedMapped=-1;
    bool savedQuill,savedAll,savedCompass;
    GameObject shownRegion;
    string shownScene;
    HashSet<SpriteRenderer> currentRoom=new HashSet<SpriteRenderer>();
    readonly List<SpriteRenderer> roomRenderers=new List<SpriteRenderer>(32);
    Bounds markerBounds;
    bool markerRoomReady;
    SpriteRenderer marker;
    Sprite markerImage;
    Texture2D markerPixels;

    static readonly bool UseLegacy=LegacyOnly();
    static readonly bool UseTabs=HkLiveTabBridge.Enabled();
    HkLiveTabBridge tabs;
    bool tabsOwn,tabsFailed,tabsMap,tabsMapMissing,tabsTransientReported;
    float nextTabsAttempt;
    int invalidTouch;
    RenderTexture tabsPending;
    int tabsPendingGen=-1;
    bool tabsPendingExtra,tabsCpuValid,tabsPanelVisible;
    float tabsCpuDue;
    void DropTabsPending()
    {
        tabsPending=null;tabsPendingGen=-1;tabsCpuValid=false;
    }
    readonly double[] tabsTap=UseTabs?new double[1284]:null;
    void Update()
    {
        if(!tabsOwn||tabs==null||!panel||tabsFailed||exiting)return;
        try
        {
            int n=silk_panel_poll(tabsTap,tabsTap.Length);
            if(n>=0&&(n<4||n>tabsTap.Length||(n-4)%5!=0))
            {if(++invalidTouch>=12)FailTabs("lower touch protocol");return;}
            if(n>=4){invalidTouch=0;tabsPanelVisible=tabsTap[3]==1;}
            tabs.Touch(tabsTap,n);
        }
        catch(Exception e){FailTabs(e.GetType().Name);}
    }
    void ReleaseTabs()
    {
        if(!tabsOwn)return;
        tabsOwn=false;tabsMap=false;tabsMapMissing=false;tabsPanelVisible=false;hasFrame=false;visible=false;
        shownScene=null;++generation;
        DropTabsPending();
        tabs?.Reset();
        if(cam!=null)cam.rect=new Rect(0,0,1,1);
    }
    void FailTabs(string why)
    {
        if(tabsFailed)return;
        tabsFailed=true;
        ReleaseTabs();
        Debug.LogWarning("[HK live lower] retaining existing live map: "+why);
    }
    bool TryTabs()
    {
        if(!HkLiveTabBridge.Observe(HudField,out var pd,out var hud))
        {
            ReleaseTabs();
            Close();
            return true;
        }
        if(!panel&&!Open())return false;
        if(tabs==null)tabs=HkLiveTabBridge.Load(transform);
        var map=tabs.Map();
        if(map!=tabsMap||!tabsOwn)
        {
            tabsMap=map;tabsOwn=true;tabsMapMissing=false;
            shownScene=null;hasFrame=false;visible=false;++generation;
            DropTabsPending();
        }
        if(busy)return true; // pending texture cannot be resized/destroyed
        if(!tabs.Bind(pd,hud,rt.width,rt.height))
        {ReleaseTabs();nextTabsAttempt=Time.unscaledTime+1f;return false;}
        // A private frame can precede the native pump's first visible frame or lose
        // its nonblocking mutex. Retry the same frame without another camera render.
        if(tabsPending!=null&&tabsPendingGen==generation)
        {
            SubmitTabsPending();
            if(tabsPending!=null)return true;
        }
        if(map)
        {
            tabsMapMissing=false;
            LiveUpdate();
            if(!tabsMapMissing)return true;
        }
        var frame=tabs.Redraw(Time.unscaledTime,tabsMapMissing);
        if(frame!=null){visible=true;PresentTexture(frame,true);}
        return true;
    }
    static bool LegacyOnly()
    {
        string path=Environment.GetEnvironmentVariable("SILKSONG_STATE_DIR");
        return !string.IsNullOrEmpty(path) && File.Exists(Path.Combine(path,"stock-quick-map"));
    }

    public static void Bootstrap()
    {
        HollowKnightBananaVolume.Bootstrap();
        var mode=Environment.GetEnvironmentVariable("SILKSONG_DUALSCREEN");
        if (mode=="off" || UnityEngine.Object.FindFirstObjectByType<HollowKnightLowerMap>()!=null) return;
        var obj=new GameObject("Hollow Knight RG DS map");
        DontDestroyOnLoad(obj);
        obj.AddComponent<HollowKnightLowerMap>();
    }
    void LateUpdate()
    {
        if (UseLegacy&&!UseTabs) { LegacyUpdate(); return; }
        if (broken || exiting || Time.unscaledTime<nextTick) return;
        nextTick=Time.unscaledTime+.25f;
        if(UseTabs&&!tabsFailed&&Time.unscaledTime>=nextTabsAttempt)
        {
            try
            {
                if(TryTabs()){nextTick=Time.unscaledTime+(tabsMap?.25f:.125f);return;}
            }
            catch(Exception e)
            {
                ReleaseTabs();tabs?.Dispose(busy);tabs=null;
                nextTabsAttempt=Time.unscaledTime+2f;
                if(!tabsTransientReported)
                {tabsTransientReported=true;Debug.LogWarning("[HK live lower] retrying visual setup: "+e.GetType().Name);}
            }
        }
        try { LiveUpdate(); }
        catch(Exception e){Debug.LogWarning("[HK lower map] live mode failed: "+e.GetType().Name);broken=true;Close();}
    }
    void LiveUpdate()
    {
        var gm=GameManager.instance;
        var pd=PlayerData.instance;
        if(gm==null||pd==null||!gm.IsGameplayScene()||MapField==null)
        { Invalidate();return; }
        var root=MapField.GetValue(gm) as GameObject;
        var source=root!=null ? root.GetComponent<GameMap>() : null;
        if(source==null){Invalidate();return;}
        if(last!=source)
        {
            Invalidate();last=source;
            area=Array.ConvertAll(AreaNames,n=>typeof(GameMap).GetField(n,Fields));
        }
        string scene=gm.sceneName;
        string zone=gm.GetCurrentMapZone();
        if(string.IsNullOrWhiteSpace(scene)||zone=="DREAM_WORLD"||zone=="WHITE_PALACE"||zone=="GODS_GLORY")
        {Invalidate();return;}
        bool quill=pd.hasQuill, all=pd.mapAllRooms, compass=pd.equippedCharm_2;
        var mapped=pd.scenesMapped;
        int count=mapped==null?0:mapped.Count;
        if(busy) return;
        if(shownRegion!=null && scene==shownScene && count==savedMapped &&
            quill==savedQuill && all==savedAll && compass==savedCompass && panel && hasFrame)
        {
            if(markerRoomReady && marker!=null && compass)
            {
                var next=PositionMarker(markerBounds);
                float step=cam.orthographicSize*3f/rt.height;
                if((next-marker.transform.position).sqrMagnitude>=step*step)
                { marker.transform.position=next;cam.Render();Present();return; }
            }
            if(Time.unscaledTime<nextRefresh) return;
            nextRefresh=Time.unscaledTime+2f;
            Present(); // Re-present cached view; do not crawl the scene.
            return;
        }
        GameObject region=null, zoneRegion=null;
        Transform activeRoom=null;
        for(int i=0;i<area.Length;++i)
        {
            if(Own[i]==null || !(Own[i].GetValue(pd) is bool own) || !own) continue;
            var x=area[i]!=null ? area[i].GetValue(source) as GameObject : null;
            if(x==null) continue;
            if(Array.IndexOf(Zones[i],zone)>=0)zoneRegion=x;
            var t=x.transform.Find(scene);
            if(t==null || t.parent!=x.transform) continue;
            if(region!=null){Invalidate();return;} // ambiguous scene ID
            region=x;activeRoom=t;
        }
        if(region==null)region=zoneRegion; // owned regional map only; no current-room marker in unknown rooms
        if(region==null){Invalidate();return;}
        if(!panel&&!Open()) return;
        bool regionChanged=shownRegion!=region;
        if(regionChanged) ClearCopies();
        shownRegion=region;shownScene=scene;savedMapped=count;savedQuill=quill;savedAll=all;savedCompass=compass;
        visibleAreas.Clear();visibleAreas.Add(region.transform);
        currentRoom.Clear();active.Clear();
        for(int i=0;i<region.transform.childCount;++i)
        {
            var room=region.transform.GetChild(i);
            bool known=room.gameObject.activeSelf || (quill && (all || (mapped!=null&&mapped.Contains(room.name))));
            if(!known) continue;
            roomRenderers.Clear();room.GetComponentsInChildren(true,roomRenderers);
            foreach(var rr in roomRenderers)
            {
                if(rr==null||!rr.enabled||rr.sprite==null||rr.color.a<=.025f||!ChildVisible(rr.transform,room))continue;
                active.Add(rr);
                if(compass&&room==activeRoom)currentRoom.Add(rr);
                if(active.Count>=Limit)break;
            }
            if(active.Count>=Limit)break;
        }
        if(active.Count==0){Invalidate();return;}
        live=true;hasFrame=false;
        Paint(root.transform);
    }
    static bool ChildVisible(Transform p,Transform root)
    {
        for(;p!=null&&p!=root;p=p.parent)if(!p.gameObject.activeSelf)return false;
        return p==root;
    }
    void Invalidate()
    {
        shownRegion=null;shownScene=null;hasFrame=false;live=false;currentRoom.Clear();
        if(marker!=null)marker.enabled=false;
        markerRoomReady=false;
        Close();
    }

    void LegacyUpdate()
    {
        if(broken||exiting||Time.unscaledTime<nextTick) return;
        if(live) Invalidate();
        nextTick=Time.unscaledTime+(noAsync?.32f:.16f);
        var gm=GameManager.instance;
        if (gm==null || MapField==null) { Close();return; }
        var root=MapField.GetValue(gm) as GameObject;
        var source=root!=null&&root.activeInHierarchy ? root.GetComponent<GameMap>() : null;
        var cameras=GameCameras.instance;
        var hud=cameras!=null&&HudField!=null ? HudField.GetValue(cameras) as Camera : null;
        if (source==null||hud==null) { Close(); return; }
        if (last!=source)
        {
            ClearCopies();
            last=source;
            area=Array.ConvertAll(AreaNames,s=>typeof(GameMap).GetField(s,Fields));
        }
        if (!AnyActiveRealArea(source)) { Close();return; }
        active.Clear();
        root.GetComponentsInChildren(false,active);
        if(active.Count==0 || active.Count>Limit || !HasViewportMap(hud,root)) { Close();return; }
        if (busy) return;
        if (!panel && !Open()) return;
        try { Paint(root.transform); }
        catch(Exception e){ Debug.LogWarning("[HK lower map] stopped: "+e.GetType().Name);broken=true;Close(); }
    }
    bool AnyActiveRealArea(GameMap map)
    {
        visibleAreas.Clear();
        foreach(var f in area)
        {
            var go=f!=null ? f.GetValue(map) as GameObject : null;
            if(go!=null&&go.activeInHierarchy) visibleAreas.Add(go.transform);
        }
        return visibleAreas.Count!=0;
    }
    bool HasViewportMap(Camera hud,GameObject root)
    {
        foreach(var source in active)
        {
            if(source==null || !source.enabled || source.sprite==null || source.color.a<=.025f ||
                !UnderArea(source.transform,root.transform)) continue;
            var v=hud.WorldToViewportPoint(source.bounds.center);
            if(v.z>0f&&v.x>=-.2f&&v.x<=1.2f&&v.y>=-.2f&&v.y<=1.2f) return true;
        }
        return false;
    }
    bool UnderArea(Transform source,Transform root)
    {
        for(var p=source;p!=null&&p!=root;p=p.parent)
            if(visibleAreas.Contains(p)) return true;
        return false;
    }
    bool Open()
    {
        if(Time.unscaledTime<nextTry) return false;
        nextTry=Time.unscaledTime+2f;
        try
        {
            if(silk_panel_open(out int w,out int h)==0) return false;
            if(w<240||h<180||w>1280||h>1024) { silk_panel_close();return false; }
            panel=true;
            if (rt==null || rt.width!=w || rt.height!=h)
            {
                if(rt!=null) Destroy(rt);
                if(cpu!=null) Destroy(cpu);
                rt=new RenderTexture(w,h,16,RenderTextureFormat.ARGB32) {name="Hollow Knight map panel",antiAliasing=1};
                if(!rt.Create()) { Close();return false; }
            }
            if(cam==null)
            {
                var co=new GameObject("Map Camera");co.transform.SetParent(transform,false);
                cam=co.AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;
                cam.nearClipPlane=0.01f;cam.farClipPlane=80f;
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cam.cullingMask=1<<Layer;
            }
            if(art==null){art=new GameObject("Map Sprites");art.layer=Layer;art.transform.SetParent(transform,false);}
            if(spriteMat==null){var sh=Shader.Find("Sprites/Default");if(sh!=null&&sh.isSupported)spriteMat=new Material(sh);}
            noAsync=!SystemInfo.supportsAsyncGPUReadback;
            cam.targetTexture=rt;
            return true;
        }
        catch(EntryPointNotFoundException){broken=true;return false;}
        catch(DllNotFoundException){broken=true;return false;}
    }
    void Paint(Transform pivot)
    {
        Bounds b=new Bounds(), hint=new Bounds(); bool first=true, firstHint=true;
        foreach(var pair in copies) if(pair.Value!=null) pair.Value.enabled=false;
        foreach(var s in active)
        {
            if(s==null||!s.enabled||s.sprite==null||s.color.a<=.025f) continue;
            if(!copies.TryGetValue(s,out var d) || d==null)
            {
                if(copies.Count>=Limit) continue;
                var go=new GameObject("Map sprite");go.layer=Layer;go.transform.SetParent(art.transform,false);
                d=go.AddComponent<SpriteRenderer>();copies[s]=d;
            }
            var p=s.transform.position-pivot.position;
            d.transform.position=Isolated+new Vector3(p.x,p.y,Mathf.Clamp(p.z,-12f,12f));
            d.transform.rotation=s.transform.rotation;
            d.transform.localScale=s.transform.lossyScale;
            d.sprite=s.sprite;d.color=s.color;d.flipX=s.flipX;d.flipY=s.flipY;
            d.drawMode=s.drawMode; if(s.drawMode!=SpriteDrawMode.Simple) d.size=s.size;
            d.sortingLayerID=s.sortingLayerID;d.sortingOrder=s.sortingOrder;
            d.sharedMaterial=spriteMat!=null?spriteMat:s.sharedMaterial;d.enabled=true;
            if(live&&currentRoom.Contains(s))
            {
                if(firstHint){hint=d.bounds;firstHint=false;}else hint.Encapsulate(d.bounds);
            }
            if(UnderArea(s.transform,pivot))
            {
                if(first){b=d.bounds;first=false;}else b.Encapsulate(d.bounds);
            }
        }
        stale.Clear();
        foreach(var pair in copies) if(pair.Key==null || pair.Value==null || !pair.Value.enabled) stale.Add(pair.Key);
        foreach(var k in stale){if(copies.TryGetValue(k,out var old)&&old!=null) Destroy(old.gameObject);copies.Remove(k);}
        if(first){Close();return;}
        cam.transform.position=new Vector3(b.center.x,b.center.y,-40f);
        float mapH=tabsOwn&&tabsMap?.855f:1f;
        cam.rect=new Rect(0,0,1,mapH);
        cam.aspect=(float)rt.width/(rt.height*mapH);
        cam.orthographicSize=Mathf.Max(.5f,b.extents.y,b.extents.x/cam.aspect)*1.10f;
        PaintMarker(!firstHint,hint);
        cam.Render();
        visible=true;
        nextRefresh=Time.unscaledTime+2f;
        Present();
    }

    void PaintMarker(bool draw,Bounds room)
    {
        markerRoomReady=draw;
        if(!draw) { if(marker!=null)marker.enabled=false; return; }
        markerBounds=room;
        if(marker==null)
        {
            var go=new GameObject("Current mapped room");go.layer=Layer;go.transform.SetParent(art.transform,false);
            marker=go.AddComponent<SpriteRenderer>();marker.sortingOrder=32767;
            if(spriteMat!=null)marker.sharedMaterial=spriteMat;
            markerPixels=new Texture2D(11,11,TextureFormat.RGBA32,false) {filterMode=FilterMode.Point};
            var pixels=new Color32[121];
            for(int y=0;y<11;++y)for(int x=0;x<11;++x)
            {
                int d=Mathf.Abs(x-5)+Mathf.Abs(y-5);
                pixels[y*11+x]=d<=3 ? new Color32(255,205,80,255) : d<=5 ? new Color32(23,17,12,255) : new Color32(0,0,0,0);
            }
            markerPixels.SetPixels32(pixels);markerPixels.Apply(false,true);
            markerImage=Sprite.Create(markerPixels,new Rect(0,0,11,11),new Vector2(.5f,.5f),11f);
            marker.sprite=markerImage;
        }
        marker.transform.position=PositionMarker(room);
        marker.transform.localScale=Vector3.one*(cam.orthographicSize*2f*13f/rt.height);
        marker.enabled=true;
    }

    static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
    Vector3 PositionMarker(Bounds room)
    {
        var center=new Vector3(room.center.x,room.center.y,-20f);
        var hero=HeroController.SilentInstance;
        if(hero==null||last==null||Width==null||Height==null||OffsetX==null||OffsetY==null)return center;
        if(!(Width.GetValue(last) is float w)||!(Height.GetValue(last) is float h)||
           !(OffsetX.GetValue(last) is float ox)||!(OffsetY.GetValue(last) is float oy)||
           !Finite(w)||!Finite(h)||w<=1f||h<=1f||!Finite(ox)||!Finite(oy))return center;
        var point=hero.transform.position;
        float x=(point.x+ox)/w,y=(point.y+oy)/h;
        if(!Finite(x)||!Finite(y)||x<-.2f||x>1.2f||y<-.2f||y>1.2f)return center;
        center.x+=(Mathf.Clamp01(x)-.5f)*room.size.x;
        center.y+=(Mathf.Clamp01(y)-.5f)*room.size.y;
        return center;
    }

    void Present()
    {
        if(!panel||rt==null||busy)return;
        if(tabsOwn&&tabsMap)tabs.Header(rt);
        else silk_panel_poll(drain,drain.Length);
        PresentTexture(rt,false);
    }
    void PresentTexture(RenderTexture source,bool extra)
    {
        if(!panel||source==null||busy)return;
        if(tabsOwn)
        {
            tabsPending=source;tabsPendingGen=generation;tabsPendingExtra=extra;tabsCpuValid=false;
            SubmitTabsPending();
            return;
        }
        if(noAsync){if(!extra)ReadSync();return;}
        int token=generation, w=source.width,h=source.height;busy=true;
        try {AsyncGPUReadback.Request(source,0,TextureFormat.RGBA32,req=>ReadAsync(req,token,w,h,extra));}
        catch {busy=false;throw;}
    }
    void SubmitTabsPending()
    {
        var source=tabsPending;
        if(source==null||!tabsOwn||tabsPendingGen!=generation||!panel||!visible||!tabsPanelVisible||busy)return;
        if(noAsync)
        {
            // At most four real GPU readbacks per second. A rejected native copy
            // can retry over the retained CPU pixels without blocking the GPU again.
            if(!tabsCpuValid)
            {
                if(Time.unscaledTime<tabsCpuDue)return;
                tabsCpuDue=Time.unscaledTime+.25f;
                CopyCpu(source);tabsCpuValid=true;
            }
            var ok=SendCpu(source.width,source.height);
            if(ok)FinishTabsFrame(tabsPendingExtra);
            return;
        }
        int token=generation,w=source.width,h=source.height;
        bool extra=tabsPendingExtra;
        busy=true;
        try {AsyncGPUReadback.Request(source,0,TextureFormat.RGBA32,req=>ReadAsync(req,token,w,h,extra));}
        catch {busy=false;noAsync=true;}
    }
    void FinishTabsFrame(bool extra)
    {
        if(!extra)hasFrame=true;
        DropTabsPending();
    }
    unsafe void ReadAsync(AsyncGPUReadbackRequest req,int token,int w,int h,bool extra)
    {
        busy=false;
        if(exiting||token!=generation||!panel||!visible)return;
        if(req.hasError){noAsync=true;return;}
        var data=req.GetData<byte>();
        if(data.Length!=w*h*4)
        {
            if(tabsOwn)noAsync=true; // use audited RGBA32 ReadPixels route instead
            return;
        }
        bool ok=silk_panel_frame((IntPtr)data.GetUnsafeReadOnlyPtr(),w,h)!=0;
        if(tabsOwn)
        {
            if(ok)FinishTabsFrame(extra);
            // A skipped frame is normal for the nonblocking native queue: retain and retry.
        }
        else if(!extra)hasFrame=ok;
    }
    void CopyCpu(RenderTexture source)
    {
        var previous=RenderTexture.active;
        try
        {
            if(cpu==null||cpu.width!=source.width||cpu.height!=source.height)
            {
                if(cpu!=null)Destroy(cpu);
                cpu=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false,true);
            }
            RenderTexture.active=source;
            cpu.ReadPixels(new Rect(0,0,source.width,source.height),0,0,false);
        }
        finally {RenderTexture.active=previous;}
    }
    unsafe bool SendCpu(int width,int height)
    {
        var data=cpu.GetRawTextureData<byte>();
        return data.Length==width*height*4&&silk_panel_frame((IntPtr)data.GetUnsafeReadOnlyPtr(),width,height)!=0;
    }
    void ReadSync()
    {
        CopyCpu(rt);
        hasFrame=SendCpu(rt.width,rt.height);
    }
    void ClearCopies(){foreach(var d in copies.Values)if(d!=null) Destroy(d.gameObject);copies.Clear();}
    void Close()
    {
        if(tabsOwn&&tabsMap&&!exiting)
        {
            tabsMapMissing=true;ClearCopies();return; // Keep four tabs when no owned map is available.
        }
        if(!panel)return;
        panel=false;visible=false;++generation;
        silk_panel_close();ClearCopies();
    }
    void OnDestroy(){exiting=true;tabs?.Dispose(busy);ReleaseTabs();Close();if(rt!=null&&!busy)Destroy(rt);if(cpu!=null)Destroy(cpu);if(spriteMat!=null)Destroy(spriteMat);if(markerImage!=null)Destroy(markerImage);if(markerPixels!=null)Destroy(markerPixels);}
}
