// BananaOS publishes "volume PERCENT" to /run/banana/osd.
// Read the system's actual value; never intercept volume keys or write the mixer.
using System;
using System.IO;
using System.Globalization;
using UnityEngine;

internal sealed class HollowKnightBananaVolume : MonoBehaviour {
    const string path="/run/banana/osd";
    internal static void Bootstrap() {
        if (Environment.GetEnvironmentVariable("HK_VOLUME_OSD")=="0") return;
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BANANA_RA_CMD")) &&
            !File.Exists("/usr/libexec/banana/volume")) return;
        if (UnityEngine.Object.FindFirstObjectByType<HollowKnightBananaVolume>()!=null) return;
        var go=new GameObject("BananaOS Volume OSD");
        DontDestroyOnLoad(go);
        go.AddComponent<HollowKnightBananaVolume>();
    }

    DateTime seen;
    float next;
    HollowKnightVolumeCard card;
    void Awake() {
        seen=File.GetLastWriteTimeUtc(path); // ignore events before game launch
        card=gameObject.AddComponent<HollowKnightVolumeCard>();
        card.enabled=false;
    }
    void Update() {
        float now=Time.unscaledTime;
        if (card.enabled && now>=card.until) card.enabled=false;
        if (now<next) return;
        next=now+.1f;
        try {
            var stamp=File.GetLastWriteTimeUtc(path);
            if (stamp==seen) return;
            seen=stamp;
            double age=(DateTime.UtcNow-stamp).TotalSeconds;
            if (age<-.25 || age>2) return;
            // OSD events are tiny trusted system records; never consume arbitrary files.
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                if (f.Length<8 || f.Length>40) return;
                using(var rd=new StreamReader(f)) {
                    if (Parse(rd.ReadLine(),out int level)) card.Show(level,now);
                }
            }
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
    }

    public static bool Parse(string line,out int percent) {
        percent=0;
        if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("volume ",StringComparison.Ordinal)) return false;
        return int.TryParse(line.Substring(7).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out percent)
            && percent>=0 && percent<=100;
    }
}

internal sealed class HollowKnightVolumeCard : MonoBehaviour {
    static readonly Color labelColor=new Color32(255,230,138,255);
    static readonly Color offColor=new Color32(58,53,64,255);
    static readonly Color iconColor=new Color32(241,237,226,255);
    static readonly Color muteColor=new Color32(255,138,150,255);
    static readonly string[] iconRows={
        "............",".....#......","....##...#..","...###....#.","####.#..#..#","#..#.#...#.#",
        "#..#.#...#.#","####.#..#..#","...###....#.","....##...#..",".....#......","............"};
    static readonly string[] muteRows={
        "............",".....#......","....##......","...###.#...#","####.#..#.#.","#..#.#...#..",
        "#..#.#...#..","####.#..#.#.","...###.#...#","....##......",".....#......","............"};
    Texture2D skin, speaker, mute;
    GUIStyle label;
    int value;
    string caption;
    float from;
    internal float until;
    internal void Show(int pct,float now) {
        if (!enabled || now>=until) from=now;
        until=now+1.5f;
        if(caption==null||pct!=value) caption=pct.ToString(CultureInfo.InvariantCulture)+"%";
        value=pct;
        enabled=true;
    }

    static Texture2D Make(int w,int h,Func<int,int,Color32> at) {
        var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
        t.wrapMode=TextureWrapMode.Clamp;
        t.filterMode=FilterMode.Point;
        var pix=new Color32[w*h];
        for(int y=0;y<h;y++) for(int x=0;x<w;x++)pix[(h-1-y)*w+x]=at(x,y);
        t.SetPixels32(pix);
        t.Apply(false,true);
        return t;
    }
    static bool Inside(int x,int y,int w,int h,int r) {
        int a=Math.Max(0,Math.Max(r-1-x,x-(w-r)));
        int b=Math.Max(0,Math.Max(r-1-y,y-(h-r)));
        return a*a+b*b<r*r;
    }
    static Color32 CardPixel(int x,int y) {
        if(!Inside(x,y,310,42,8))return new Color32(0,0,0,0);
        if(!Inside(x-1,y-1,308,40,7)||x==0||y==0||x==309||y==41)
            return new Color32(107,91,109,232);
        return new Color32(31,26,34,241);
    }
    void OnGUI() {
        if (Event.current.type!=EventType.Repaint) return;
        float now=Time.unscaledTime;
        if (now>=until) return;
        float s=Screen.width/640f;
        if(s<=0) return;
        if(skin==null) {
            skin=Make(310,42,CardPixel);
            speaker=Make(12,12,(x,y)=>new Color32(255,255,255,(byte)(iconRows[y][x]=='#'?255:0)));
            mute=Make(12,12,(x,y)=>new Color32(255,255,255,(byte)(muteRows[y][x]=='#'?255:0)));
        }
        if(label==null) {
            label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleRight,fontStyle=FontStyle.Bold};
            label.normal.textColor=labelColor;
        }
        float phase=Mathf.Clamp01(Mathf.Min(now-from,until-now)/.16f);
        float x0=(Screen.width-310*s)*.5f, y0=(4-(1-phase)*(1-phase)*46)*s;
        int depth=GUI.depth;
        Color color=GUI.color;
        try {
            GUI.depth=-16000;
            GUI.color=Color.white;
            GUI.DrawTexture(new Rect(x0,y0,310*s,42*s),skin);
            GUI.color=value==0?muteColor:iconColor;
            GUI.DrawTexture(new Rect(x0+14*s,y0+9*s,24*s,24*s),value==0?mute:speaker);
            for(int i=0;i<10;i++) {
                GUI.color=i<(value+5)/10?labelColor:offColor;
                GUI.DrawTexture(new Rect(x0+(50+i*17.7f)*s,y0+13*s,14.7f*s,16*s),Texture2D.whiteTexture);
            }
            GUI.color=Color.white;
            label.fontSize=Mathf.RoundToInt(19*s);
            GUI.Label(new Rect(x0+238*s,y0+4*s,58*s,34*s),caption,label);
        } finally { GUI.depth=depth; GUI.color=color; }
    }
    void OnDestroy() {
        if(skin!=null) Destroy(skin);
        if(speaker!=null) Destroy(speaker);
        if(mute!=null) Destroy(mute);
    }
}
