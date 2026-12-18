// SPDX-License-Identifier: MIT
// Linux transport for the SilksongAndroid companion, preserving its mapping and gesture batch contract.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

public static class DsTouch
{
    public struct Point
    {
        public int FingerId;
        public TouchPhase Phase;
        public Vector2 Position;
        public double Time;
    }

    const int Header = 4, Stride = 5;
    static readonly double[] _batch = new double[Header + 256 * Stride];
    static int _count, _frame = -1;
    static bool _available, _missing;
    static Vector2 _size;

    [DllImport("__Internal", CallingConvention = CallingConvention.Cdecl)]
    static extern int silk_panel_open(out int width, out int height);
    [DllImport("__Internal", CallingConvention = CallingConvention.Cdecl)]
    static extern int silk_panel_poll([Out] double[] output, int capacity);
    [DllImport("__Internal", CallingConvention = CallingConvention.Cdecl)]
    static extern void silk_panel_close();
    [DllImport("__Internal", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int silk_panel_frame(IntPtr rgba, int width, int height);

    public static bool Ready { get { Refresh(); return _available && _count >= Header && _batch[3] != 0; } }
    public static long Generation { get { Refresh(); return _count >= Header ? (long)_batch[0] : -1; } }
    public static Vector2 SurfaceSize => _size;
    static float _lastTouch = -10f;
    public static uint InputRevision { get; private set; }
    public static bool RecentTouch => Time.unscaledTime - _lastTouch < 0.18f;

    public static bool Begin()
    {
        if (_available) return true;
        if (_missing) return false;
        try
        {
            if (silk_panel_open(out int w, out int h) != 0 && w > 0 && h > 0)
            {
                _available = true;
                _size = new Vector2(w, h);
                _frame = -1;
            }
        }
        catch (Exception e)
        {
            _missing = true;
            Debug.LogWarning("[DualScreen] Linux lower panel unavailable: " + e.Message);
        }
        return _available;
    }

    public static void Stop()
    {
        if (_available) silk_panel_close();
        _available = false;
        _count = 0;
        _frame = -1;
    }

    static void Refresh()
    {
        if (!_available || _frame == Time.frameCount) return;
        _frame = Time.frameCount;
        int count = silk_panel_poll(_batch, _batch.Length);
        // A busy display thread has no new events; keep only the last header.
        _count = count < 0 ? (_count >= Header ? Header : 0) : count;
        if (_count < Header || _count > _batch.Length || (_count - Header) % Stride != 0)
            _count = 0;
        if (_count <= Header) return;
        float now = Time.unscaledTime;
        bool urgent = now - _lastTouch > 0.18f;
        for (int i = Header; i < _count; i += Stride)
        {
            var phase = (TouchPhase)(int)_batch[i + 1];
            if (phase == TouchPhase.Began || phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
                urgent = true;
        }
        _lastTouch = now;
        if (urgent) unchecked { InputRevision++; }
    }

    public static void CollectSecondScreen(List<Point> into)
    {
        into.Clear();
        if (!Ready) return;
        for (int i = Header; i < _count; i += Stride)
        {
            into.Add(new Point
            {
                FingerId = (int)_batch[i],
                Phase = (TouchPhase)(int)_batch[i + 1],
                Position = DsPresentation.FromSurface(new Vector2((float)_batch[i + 2], (float)_batch[i + 3])),
                Time = _batch[i + 4] / 1000.0,
            });
        }
    }

    public static Vector2 MapToCanvas(Vector2 normalized, Vector2 canvasSize, float layoutHeight)
    {
        return new Vector2(normalized.x * canvasSize.x, layoutHeight - normalized.y * canvasSize.y);
    }
}
