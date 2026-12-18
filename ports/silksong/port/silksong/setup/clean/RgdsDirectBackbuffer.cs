// SPDX-License-Identifier: MIT
// Opt-in-only compositor for the actual R36-style 416x260 world source.
using System;
using UnityEngine;
using UnityEngine.Rendering;
internal static class RgdsDirectBackbuffer {
    private static Material copyMaterial;
    private static bool registered;
    private static readonly Action ReleaseAction = new Action(Release);


    static readonly Camera[] TempScan = new Camera[16];

    static bool IsExactTempName(string name) {
        const string prefix="TempBuffer ";
        const string suffix=" 416x260";
        if (name==null || !name.StartsWith(prefix,StringComparison.Ordinal) ||
            !name.EndsWith(suffix,StringComparison.Ordinal)) return false;
        int end=name.Length-suffix.Length;
        int digits=end-prefix.Length;
        if (digits<1 || digits>10) return false;
        for (int i=prefix.Length;i<end;++i)
            if (name[i]<'0' || name[i]>'9') return false;
        return true;
    }

    static bool IsCheckedTransient(RenderTexture prior,RenderTexture src) {
        try {
            var format=UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm;
            if (!prior || !src || prior==src ||
                !IsExactTempName(prior.name) ||
                !prior.IsCreated() || !src.IsCreated() ||
                prior.width!=416 || prior.height!=260 || src.width!=416 || src.height!=260 ||
                prior.dimension!=TextureDimension.Tex2D || src.dimension!=TextureDimension.Tex2D ||
                prior.volumeDepth!=1 || src.volumeDepth!=1 || prior.useMipMap || src.useMipMap ||
                prior.antiAliasing!=1 || src.antiAliasing!=1 ||
                prior.depth!=24 || src.depth!=32 ||
                prior.graphicsFormat!=format || src.graphicsFormat!=format) return false;
            var main=Camera.main;
            if (!main || main.name!="tk2dCamera" || main.targetDisplay!=0 || main.targetTexture!=src)
                return false;
            int count=Camera.allCamerasCount;
            if (count<1 || count>TempScan.Length) return false;
            try {
                int observed=Camera.GetAllCameras(TempScan);
                if (observed!=count || Camera.allCamerasCount!=count) return false;
                for (int i=0;i<observed;++i) {
                    var camera=TempScan[i];
                    if (!camera || camera.targetTexture==prior) return false;
                }
                return true;
            } finally {
                Array.Clear(TempScan,0,TempScan.Length);
            }
        } catch (Exception) { return false; }
    }

    private static Material GetCopyMaterial() {
        if (copyMaterial) return copyMaterial;
        Shader shader=Shader.Find("Hidden/BlitCopy");
        if (!shader || !shader.isSupported || shader.passCount != 1) return null;
        var material=new Material(shader);
        if (material.passCount != 1 || !material.HasProperty("_MainTex") || !material.HasProperty("_Color")) {
            UnityEngine.Object.Destroy(material);
            return null;
        }
        material.hideFlags=HideFlags.HideAndDontSave;
        material.SetColor("_Color",Color.white);
        material.SetTextureScale("_MainTex",Vector2.one);
        material.SetTextureOffset("_MainTex",Vector2.zero);
        copyMaterial=material;
        if (!registered) { Application.quitting += ReleaseAction; registered=true; }
        return material;
    }

    private static void Release() {
        if (registered) { Application.quitting -= ReleaseAction; registered=false; }
        if (copyMaterial) UnityEngine.Object.Destroy(copyMaterial);
        copyMaterial=null;
    }

    // Null return means copied. The caller emits the single activation marker
    // only after success; failures clear the opt-in resolution through stock.
    internal static string Copy(RenderTexture src,RenderTexture dest) {
        if (dest) { Graphics.Blit(src,dest); return null; }

        try {
            var camera=Camera.current;
            var display=Display.main;
            if (!camera || display==null || camera.name!="HudCamera" ||
                camera.targetDisplay!=0 || camera.targetTexture ||
                camera.clearFlags!=CameraClearFlags.Depth ||
                GraphicsSettings.currentRenderPipeline ||
                QualitySettings.activeColorSpace!=ColorSpace.Gamma ||
                (camera.allowMSAA && QualitySettings.antiAliasing>1))
                return "[r36-scale] fallback=backbuffer-camera-policy";
            var rect=camera.pixelRect;
            if (Screen.width!=640 || Screen.height!=400 ||
                !(Mathf.Abs(rect.x)<.05f && Mathf.Abs(rect.y)<.05f &&
                  Mathf.Abs(rect.width-640f)<.05f && Mathf.Abs(rect.height-400f)<.05f))
                return "[r36-scale] fallback=backbuffer-viewport";
            if (!src || src.width!=416 || src.height!=260 || !src.IsCreated())
                return "[r36-scale] fallback=backbuffer-world-source";

            var previous=RenderTexture.active;
            bool transient=previous && previous!=src;
            if (transient && !IsCheckedTransient(previous,src)) {
                return "[r36-scale] fallback=backbuffer-foreign-target";
            }
            var material=GetCopyMaterial();
            if (!material)
                return "[r36-scale] fallback=backbuffer-copy-shader";
            bool srgb=GL.sRGBWrite;
            RenderBuffer color=default,depth=default;
            if (transient) {
                if (!previous || !previous.IsCreated() || RenderTexture.active!=previous)
                    return "[r36-scale] fallback=backbuffer-temp-before-bind";
                // Retain the actual bound pair on the stack, not a rederived
                // pair from the temporary texture. It can have mixed depth.
                color=Graphics.activeColorBuffer;
                depth=Graphics.activeDepthBuffer;
                if (RenderTexture.active!=previous || !previous.IsCreated())
                    return "[r36-scale] fallback=backbuffer-temp-before-bind";
            }
            bool restored=false;
            try {
                // SetNullRT is explicit. This Blit overload uses the current
                // target (setRT=false), not Camera.main.targetTexture.
                Graphics.SetRenderTarget((RenderTexture)null);
                if (RenderTexture.active)
                    return "[r36-scale] fallback=backbuffer-bind";
                Graphics.Blit(src,material,0);
            } finally {
                try {
                    if (transient) {
                        if (previous && previous.IsCreated()) {
                            Graphics.SetRenderTarget(color,depth);
                            restored=RenderTexture.active==previous;
                        } else {
                            // The engine may retire its temporary; never bind a dead RT.
                            Graphics.SetRenderTarget((RenderTexture)null);
                        }
                    } else if (RenderTexture.active!=previous) Graphics.SetRenderTarget(previous);
                } finally {
                    if (GL.sRGBWrite!=srgb) GL.sRGBWrite=srgb;
                }
            }
            if (transient && !restored)
                return "[r36-scale] fallback=backbuffer-temp-restore";
            return null;
        } catch (Exception) {
            return "[r36-scale] fallback=backbuffer-copy-exception";
        }
    }
}






