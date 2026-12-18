using System;
using System.IO;
#if !ROOM_TEST
using System.Reflection;
#endif

internal static class SilkRoomPressure {
    static int _sampleAt, _sampleKib, _unloadAt;
    static bool _sampled, _unloaded;
    // Match the original-port policy and use extra room before an early OOM.
    const int ThresholdKib = 150 * 1024, EmergencyKib = 96 * 1024;
    internal static int ParseAvailable(string status) {
        const string key = "MemAvailable:";
        if (string.IsNullOrEmpty(status)) return -1;
        int pos = status.IndexOf(key, StringComparison.Ordinal);
        if (pos < 0 || (pos > 0 && status[pos - 1] != '\n')) return -1;
        int p = pos + key.Length;
        while (p < status.Length && (status[p] == ' ' || status[p] == '\t')) p++;
        int val = 0, n = 0;
        while (p < status.Length && status[p] >= '0' && status[p] <= '9') {
            if (val > (int.MaxValue - 9) / 10) return -1;
            val = val * 10 + status[p++] - '0'; n++;
        }
        if (n == 0) return -1;
        while (p < status.Length && (status[p] == ' ' || status[p] == '\t')) p++;
        if (p + 2 > status.Length || status[p] != 'k' || status[p+1] != 'B') return -1;
        p += 2;
        if (p < status.Length && status[p] != '\r' && status[p] != '\n') return -1;
        return val;
    }
    internal static bool ShouldReclaim(int kib, bool cleared, uint elapsed) {
        if (kib < 0 || kib >= ThresholdKib) return false;
        return !cleared || elapsed >= (kib < EmergencyKib ? 4000u : 12000u);
    }
    static bool CheckPressure() {
        int now = Environment.TickCount;
        if (!_sampled || unchecked((uint)(now - _sampleAt)) >= 750u) {
            _sampled = true;
            _sampleAt = now;
            try { _sampleKib = ParseAvailable(File.ReadAllText("/proc/meminfo")); }
            catch (Exception) { _sampleKib = -1; }
        }
        return ShouldReclaim(_sampleKib, _unloaded, unchecked((uint)(now - _unloadAt)));
    }
    static void MarkScheduled() {
        _unloaded = true; _unloadAt = Environment.TickCount;
        // Next transition can sample again instead of using a stale low value.
        _sampled = false;
    }
#if !ROOM_TEST
    internal static void Install() {
        if (Environment.GetEnvironmentVariable("SILKSONG_ROOM_RECLAIM") == "0") return;
        string state = Environment.GetEnvironmentVariable("SILKSONG_STATE_DIR");
        if (!string.IsNullOrEmpty(state) && File.Exists(Path.Combine(state,"disable-room-reclaim"))) return;
        try {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public;
            var check=typeof(SceneLoad).GetField("SilksongPressureCheck",flags);
            var mark=typeof(SceneLoad).GetField("SilksongPressureMarked",flags);
            if (check == null || mark == null) return;
            mark.SetValue(null, new Action(MarkScheduled));
            check.SetValue(null, new Func<bool>(CheckPressure));
        } catch (Exception) { /* Keep the unmodified game decision. */ }
    }
#endif
}