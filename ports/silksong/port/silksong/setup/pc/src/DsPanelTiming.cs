// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;

// Profile-only monotonic elapsed times. Neither readback callbacks nor native
// queue acceptance indicate when pixels appeared on the LCD.
internal static class DsPanelTiming
{
    struct Stat
    {
        public int N;
        public long Sum, Max;
        public void Add(long started)
        {
            if (started == 0) return;
            long elapsed = Stopwatch.GetTimestamp() - started;
            if (elapsed < 0) return;
            ++N; Sum += elapsed;
            if (elapsed > Max) Max = elapsed;
        }
        public string Value(string name)
        {
            double ms = 1000d / Stopwatch.Frequency;
            return string.Format(CultureInfo.InvariantCulture, "{0}={1}/{2:F2}/{3:F2}",
                name, N, N > 0 ? ms * Sum / N : 0d, ms * Max);
        }
    }

    static readonly bool Enabled = Environment.GetEnvironmentVariable("SILKSONG_PROFILE") == "1";
    static Stat _dispatch, _async, _sync, _submit;
    static int _accepted, _rejected, _asyncError;
    static float _next;

    public static long Stamp() => Enabled ? Stopwatch.GetTimestamp() : 0L;
    public static void Dispatch(long stamp) { if (stamp != 0) _dispatch.Add(stamp); }
    public static void Readback(long stamp, bool failed)
    {
        if (stamp == 0) return;
        _async.Add(stamp);
        if (failed) ++_asyncError;
    }
    public static void ReadPixels(long stamp) { if (stamp != 0) _sync.Add(stamp); }
    public static void Submit(long stamp, bool accepted)
    {
        if (stamp == 0) return;
        _submit.Add(stamp);
        if (accepted) ++_accepted; else ++_rejected;
    }

    public static void Report()
    {
        if (!Enabled || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 5f;
        if (_dispatch.N + _async.N + _sync.N + _submit.N == 0) return;
        UnityEngine.Debug.Log("[panel-perf] n/avg_ms/max_ms " +
            _dispatch.Value("dispatch_wall") + " " + _async.Value("async_request_to_callback") + " " +
            _sync.Value("readpixels_block_wall") + " " + _submit.Value("native_enqueue_call_wall") +
            " accepted=" + _accepted + " rejected=" + _rejected + " readback_error=" + _asyncError);
        _dispatch = _async = _sync = _submit = default;
        _accepted = _rejected = _asyncError = 0;
    }
}
