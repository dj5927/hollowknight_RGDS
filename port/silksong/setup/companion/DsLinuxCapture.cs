// SPDX-License-Identifier: MIT
using System;
using System.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;

// Render the original companion canvas against its own render target, not a capture of the game.
// Throttling the companion makes the main display's update and audio independent of this transfer.
public sealed class DsLinuxCapture : MonoBehaviour
{
    Camera _camera;
    RenderTexture _target;
    Texture2D _scratch;
    uint _generation;
    bool _live, _pending, _badAsync, _destroyed;
    float _next;
    float _rate = 20f;

    public void Configure(Camera camera, int width, int height)
    {
        _camera = camera;
        _rate = Mathf.Clamp(DsConfig.Int("linux_panel_fps", 20), 5, 30);
        _target = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32);
        _target.name = "Silksong lower screen";
        _target.antiAliasing = 1;
        _target.useMipMap = _target.autoGenerateMips = false;
        _target.Create();
        _camera.targetTexture = _target;
        _camera.enabled = false;
        StartCoroutine(AfterRender());
    }

    public void SetLive(bool on)
    {
        _live = on;
        if (on)
        {
            _next = 0f;
            _badAsync = !SystemInfo.supportsAsyncGPUReadback;
        }
        else
        {
            if (_camera != null) _camera.enabled = false;
            ++_generation;
        }
    }

    void LateUpdate()
    {
        if (_camera == null) return;
        bool due = _live && !_pending && _target != null && _target.IsCreated()
            && Time.unscaledTime >= _next;
        _camera.enabled = due;
        if (due) _next = Time.unscaledTime + 1f / (_badAsync ? Mathf.Min(8f, _rate) : _rate);
    }

    IEnumerator AfterRender()
    {
        var end = new WaitForEndOfFrame();
        while (!_destroyed)
        {
            yield return end;
            if (!_live || _camera == null || !_camera.enabled || _target == null) continue;
            _camera.enabled = false;
            if (_badAsync)
            {
                ReadSync();
            }
            else
            {
                _pending = true;
                var generation = _generation;
                try
                {
                    AsyncGPUReadback.Request(_target, 0, TextureFormat.RGBA32, req => ReadAsync(req, generation));
                }
                catch (Exception e)
                {
                    _pending = false;
                    _badAsync = true;
                    Debug.LogWarning("[DualScreen] asynchronous lower-screen capture unavailable: " + e.Message);
                }
            }
        }
    }

    unsafe void ReadAsync(AsyncGPUReadbackRequest request, uint generation)
    {
        _pending = false;
        if (_destroyed || !_live || generation != _generation || _target == null) return;
        if (request.hasError)
        {
            _badAsync = true;
            Debug.LogWarning("[DualScreen] switching lower panel to bounded synchronous capture");
            return;
        }
        var raw = request.GetData<byte>();
        if (raw.Length != _target.width * _target.height * 4) return;
        DsTouch.silk_panel_frame((IntPtr)raw.GetUnsafeReadOnlyPtr(), _target.width, _target.height);
    }

    unsafe void ReadSync()
    {
        RenderTexture old = RenderTexture.active;
        try
        {
            if (_scratch == null)
                _scratch = new Texture2D(_target.width, _target.height, TextureFormat.RGBA32, false, true);
            RenderTexture.active = _target;
            _scratch.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0, false);
            var pixels = _scratch.GetRawTextureData<byte>();
            DsTouch.silk_panel_frame((IntPtr)pixels.GetUnsafeReadOnlyPtr(), _target.width, _target.height);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DualScreen] synchronous lower-screen capture failed: " + e.Message);
            SetLive(false);
        }
        finally { RenderTexture.active = old; }
    }

    void OnDestroy()
    {
        _destroyed = true;
        SetLive(false);
        if (_camera != null) _camera.targetTexture = null;
        if (_scratch != null) Destroy(_scratch);
        // A Unity-produced readback request owns the GPU peer until callback; releasing
        // its texture early on shutdown is not required or safe.
        if (_target != null && !_pending) Destroy(_target);
    }
}
