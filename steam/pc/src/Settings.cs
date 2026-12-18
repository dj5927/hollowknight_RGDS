// SPDX-License-Identifier: MIT
using System;
namespace SilksongPatches
{
    internal static class Settings
    {
        public static bool GetBool(string key, bool fallback)
        {
            // Keep the real game HUD shown even when lower transport is attached.
            if (key == "dualscreen_show_top_hud") return true;
            if (key != "dualscreen_enabled") return fallback;
            var v = Environment.GetEnvironmentVariable("SILKSONG_DUALSCREEN");
            return v == "auto" || v == "on";
        }
    }
}
