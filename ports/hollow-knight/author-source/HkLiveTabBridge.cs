// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using UnityEngine;
internal sealed class HkLiveTabBridge
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static FieldInfo gmInstance, gmCams;
    internal readonly Func<PlayerData,Camera,int,int,bool> Bind;
    internal readonly Func<float,bool,RenderTexture> Redraw;
    internal readonly Func<bool> Map;
    internal readonly Action<RenderTexture> Header;
    internal readonly Action<double[],int> Touch;
    internal readonly Action Reset;
    internal readonly Action<bool> Dispose;
    internal static bool Enabled()=>Environment.GetEnvironmentVariable("HK_RGDS_LIVE_TABS_OVERRIDE")=="1";
    internal static bool Observe(FieldInfo hudField,out PlayerData pd,out Camera hud)
    {
        pd=null;hud=null;
        if(!Enabled()||hudField==null)return false;
        if(gmInstance==null)gmInstance=typeof(GameManager).GetField("_instance",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
        var gm=gmInstance?.GetValue(null) as GameManager;
        if(gm==null||!gm.IsGameplayScene())return false;
        pd=PlayerData.instance;
        if(pd==null)return false;
        if(gmCams==null)gmCams=typeof(GameManager).GetField("gameCams",F);
        var cameras=gmCams?.GetValue(gm) as GameCameras;
        hud=cameras==null?null:hudField.GetValue(cameras) as Camera;
        return hud!=null;
    }
    internal static Assembly ReadAddon(string state)
    {
        if(string.IsNullOrEmpty(state))throw new FileNotFoundException();
        string path=Path.Combine(state,"hk-live-tabs-v4","HollowKnightLiveLowerAddon.dll");
        var f=new FileInfo(path);
        if(!f.Exists||f.Length<4096||f.Length>128*1024)throw new InvalidDataException();
        var raw=File.ReadAllBytes(path);
        if(raw.Length<4096||raw.Length>128*1024)throw new InvalidDataException();
        using(var sha=SHA256.Create())
        {
            string got=BitConverter.ToString(sha.ComputeHash(raw)).Replace("-","").ToLowerInvariant();
            if(got!=HkLiveTabPin.SHA256)throw new InvalidDataException();
        }
        return Assembly.Load(raw);
    }
    internal static HkLiveTabBridge Load(Transform owner)
    {
        if(!Enabled())throw new InvalidOperationException();
        return new HkLiveTabBridge(ReadAddon(Environment.GetEnvironmentVariable("SILKSONG_STATE_DIR")),owner);
    }
    HkLiveTabBridge(Assembly asm,Transform owner)
    {
        var t=asm.GetType("HkLiveLowerTabs",true);
        var ctor=t.GetConstructor(F,null,new[]{typeof(Transform)},null);
        var obj=ctor.Invoke(new object[]{owner});
        Bind=(Func<PlayerData,Camera,int,int,bool>)Make(typeof(Func<PlayerData,Camera,int,int,bool>),obj,t.GetMethod("Bind",F));
        Redraw=(Func<float,bool,RenderTexture>)Make(typeof(Func<float,bool,RenderTexture>),obj,t.GetMethod("Redraw",F));
        Map=(Func<bool>)Make(typeof(Func<bool>),obj,t.GetProperty("IsMap",F).GetGetMethod(true));
        Header=(Action<RenderTexture>)Make(typeof(Action<RenderTexture>),obj,t.GetMethod("OverlayMap",F));
        Touch=(Action<double[],int>)Make(typeof(Action<double[],int>),obj,t.GetMethod("Touch",F));
        Reset=(Action)Make(typeof(Action),obj,t.GetMethod("Reset",F));
        Dispose=(Action<bool>)Make(typeof(Action<bool>),obj,t.GetMethod("Dispose",F));
    }
    static Delegate Make(Type delegateType,object obj,MethodInfo method) => Delegate.CreateDelegate(delegateType,obj,method);
}
