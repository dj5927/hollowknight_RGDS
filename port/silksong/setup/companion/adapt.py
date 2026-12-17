#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Produce the locally compilable Mono patch sources from the pinned MIT upstream."""
import argparse
from pathlib import Path
import shutil
import subprocess

REV = "b15d4a32948c301de4f802bd1cd5c5ebe583b771"
HERE = Path(__file__).resolve().parent

def edit(s, old, new):
    if s.count(old) != 1:
        raise ValueError(f"upstream changed near {old!r}")
    return s.replace(old, new)

def span(s, start, stop, new):
    i = s.index(start)
    j = s.index(stop, i)
    return s[:i] + new + s[j:]

def presentation(s):
    s = span(s, "        var displays = Display.displays;", "        MeasurePanel();", '''        if (!DsTouch.Begin()) yield break;
        float time = 0f;
        while (canRender() && !DsTouch.Ready && time < 2f)
        {
            time += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            yield return null;
        }
        if (!canRender() || !DsTouch.Ready) { DsTouch.Stop(); yield break; }

''')
    s = edit(s, "    CanvasScaler _scaler;", "    CanvasScaler _scaler;\n    DsLinuxCapture _capture;")
    s = edit(s, "            BuildCanvas();", "            BuildCamera();\n            BuildCanvas();")
    s = edit(s, "        Camera.targetDisplay = DISPLAY;", "        Camera.targetDisplay = 0;")
    s = edit(s, "        Camera.depth = -50f;", '''        Camera.depth = -50f;
        _capture = camGo.AddComponent<DsLinuxCapture>();
        _capture.Configure(Camera, Width, Height);''')
    s = span(s, "        Canvas.targetDisplay = DISPLAY;", "        // Authored at the panel", '''        Canvas.targetDisplay = 0;
        Canvas.renderMode = RenderMode.ScreenSpaceCamera;
        Canvas.worldCamera = Camera;
        Canvas.planeDistance = 1f;
        UiCamera = Camera;

''')
    s = edit(s, "        if (Camera != null && Camera.enabled != visible) Camera.enabled = visible;",
             "        if (_capture != null) _capture.SetLive(visible);")
    s = edit(s, "        SetVisible(false);\n        Ready = false;",
             "        SetVisible(false);\n        DsTouch.Stop();\n        Ready = false;")
    return s

def boot(s):
    s = edit(s, "    static void Bootstrap()", "    public static void Bootstrap()")
    s = edit(s, "        if (!ShouldRun()) return;",
             '        if (!ShouldRun() || GameObject.Find("__DualScreenV2__") != null) return;')
    s = span(s, "        // Watch for displays", "        yield return Bringup();", "")
    s = edit(s, "    int _displayCount;\n", "")
    s = span(s, "    // Hot-plug.", "    IEnumerator Reacquire()", "")
    s = edit(s, "        try { Display.onDisplaysUpdated -= OnDisplaysUpdated; } catch { }\n", "")
    return s

def hud(s):
    s = edit(s, '''            _showTop = DsConfig.Bool("hud_show_top",
                SilksongPatches.Settings.GetBool("dualscreen_show_top_hud", false));''',
             "            _showTop = true; // Main HUD remains available regardless of lower panel bandwidth.")
    return edit(s, '''            return DsHudRouting.CanvasCanPresent(canvas.isActiveAndEnabled, canvas.renderMode, canvas.targetDisplay,
                camera != null && camera.isActiveAndEnabled, camera != null ? camera.targetDisplay : -1,
                DsPresentation.DISPLAY);''',
                '''            return canvas.isActiveAndEnabled && canvas.renderMode == RenderMode.ScreenSpaceCamera
                && camera != null && camera.targetTexture != null;''')

def main():
    p = argparse.ArgumentParser()
    p.add_argument("upstream", type=Path)
    p.add_argument("out", type=Path)
    p.add_argument("--verify-git", action="store_true")
    args = p.parse_args()
    if args.verify_git:
        rev = subprocess.check_output(["git", "-C", str(args.upstream), "rev-parse", "HEAD"], text=True).strip()
        if rev != REV:
            raise ValueError(f"expected {REV}, found {rev}")
    args.out.mkdir(parents=True, exist_ok=True)
    src = args.upstream / "tools/silksong-patches/src/dualscreen"
    patches = {"DsPresentation.cs": presentation, "DualScreenV2.cs": boot, "DsHudView.cs": hud}
    files = sorted(src.glob("*.cs"))
    if len(files) < 30:
        raise ValueError("missing upstream dual-screen sources")
    for path in files:
        if path.name == "DsTouch.cs":
            continue
        s = path.read_text(encoding="utf-8")
        s = edit(s, "#if UNITY_ANDROID && !UNITY_EDITOR", "#if SILK_LINUX && !UNITY_EDITOR")
        if path.name in patches:
            s = patches[path.name](s)
        (args.out / path.name).write_text(s, encoding="utf-8")
    for path in HERE.glob("*.cs"):
        shutil.copy2(path, args.out / path.name)

if __name__ == "__main__":
    main()
