// SPDX-License-Identifier: MIT
using System;
using System.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;

// Render the original companion canvas against its own render target, not a capture of the game.
// Throttling the companion makes the main display's update and audio independent of this transfer.
[DefaultExecutionOrder(-50)]
public sealed class DsLinuxCapture : MonoBehaviour
{
    // The panel owns one physical secondary display; its map cameras
    // only need to draw when that display will read the composed frame.
    static int _scheduledFrame = -1;
    internal static bool RenderScheduled => _scheduledFrame == Time.frameCount;
    Camera _camera;
    RenderTexture _target;
    Texture2D _scratch;
    uint _generation, _submittedInput, _capturedInput, _pendingGeneration, _pendingInput;
    Action<AsyncGPUReadbackRequest> _handleReadback;
    float _releaseAfter = float.PositiveInfinity;
    bool _live, _pending, _badAsync, _destroyed;
    float _lastCapture = -10f;
    float _rate = 10f;

    public void Configure(Camera camera, int width, int height)
    {
        _camera = camera;
        _rate = Mathf.Clamp(DsConfig.Int("linux_panel_fps", 10), 5, 30);
        _target = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32);
        _target.name = "Silksong lower screen";
        _target.antiAliasing = 1;
        _target.useMipMap = _target.autoGenerateMips = false;
        _handleReadback = ReadAsync;
        _target.Create();
        _releaseAfter = Time.unscaledTime + 2f;
        _camera.targetTexture = _target;
        _camera.enabled = false;
        StartCoroutine(AfterRender());
    }

    public void SetLive(bool on)
    {
        if (_live == on) return;
        _live = on;
        if (on)
        {
            _releaseAfter = float.PositiveInfinity;
            if (_target != null && !_target.IsCreated()) _target.Create();
            _lastCapture = -10f;
            _badAsync = !SystemInfo.supportsAsyncGPUReadback;
        }
        else
        {
            if (_camera != null) _camera.enabled = false;
            ++_generation;
            _releaseAfter = Time.unscaledTime + 2f;
        }
    }

    void LateUpdate()
    {
        if (_camera == null) return;
        float now = Time.unscaledTime;
        if (!_live)
        {
            if (!_pending && now >= _releaseAfter)
            {
                _releaseAfter = float.PositiveInfinity;
                if (_target != null && _target.IsCreated()) _target.Release();
                if (_scratch != null) { Destroy(_scratch); _scratch = null; }
            }
            return;
        }
        float rate = DsTouch.RecentTouch ? (_badAsync ? 14f : 20f)
                   : (_badAsync ? Mathf.Min(8f, _rate) : _rate);
        uint input = DsTouch.InputRevision;
        bool due = _live && !_pending && _target != null && _target.IsCreated()
            && (input != _capturedInput || now - _lastCapture >= 1f / rate);
        _camera.enabled = due;
        if (due)
        {
            _scheduledFrame = Time.frameCount;
            _lastCapture = now;
            _submittedInput = input;
        }
    }

    IEnumerator AfterRender()
    {
        var end = new WaitForEndOfFrame();
        while (!_destroyed)
        {
            yield return end;
            if (!_live || _camera == null || !_camera.enabled || _target == null) continue;
            _camera.enabled = false;
            var input = _submittedInput;
            if (_badAsync)
            {
                ReadSync(input);
            }
            else
            {
                _pending = true;
                _pendingGeneration = _generation;
                _pendingInput = input;
                try
                {
                    AsyncGPUReadback.Request(_target, 0, TextureFormat.RGBA32, _handleReadback);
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

    unsafe void ReadAsync(AsyncGPUReadbackRequest request)
    {
        _pending = false;
        if (_destroyed)
        {
            if (_target != null) { Destroy(_target); _target = null; }
            return;
        }
        if (!_live || _pendingGeneration != _generation || _target == null) return;
        if (request.hasError)
        {
            _badAsync = true;
            Debug.LogWarning("[DualScreen] switching lower panel to bounded synchronous capture");
            return;
        }
        var raw = request.GetData<byte>();
        if (raw.Length != _target.width * _target.height * 4) return;
        Submit((IntPtr)raw.GetUnsafeReadOnlyPtr(), _pendingInput);
    }

    unsafe void ReadSync(uint input)
    {
        RenderTexture old = RenderTexture.active;
        try
        {
            if (_scratch == null)
                _scratch = new Texture2D(_target.width, _target.height, TextureFormat.RGBA32, false, true);
            RenderTexture.active = _target;
            _scratch.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0, false);
            var pixels = _scratch.GetRawTextureData<byte>();
            Submit((IntPtr)pixels.GetUnsafeReadOnlyPtr(), input);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DualScreen] synchronous lower-screen capture failed: " + e.Message);
            SetLive(false);
        }
        finally { RenderTexture.active = old; }
    }

    void Submit(IntPtr frame, uint input)
    {
        bool ok = DsTouch.silk_panel_frame(frame, _target.width, _target.height) != 0;
        if (ok) _capturedInput = input;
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
