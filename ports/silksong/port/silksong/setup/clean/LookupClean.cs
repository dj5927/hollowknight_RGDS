// SPDX-License-Identifier: MIT
using System;
using System.Linq;
using UnityEngine;
internal static partial class GameManager {
    internal interface ISceneManualSimulatePhysics { }
    private static byte RgdsLookupModeCache;
    private static Comparison<ISceneManualSimulatePhysics> RgdsLookupComparator;
    private static byte RgdsLookupMode() {
        if (RgdsLookupModeCache == 0) {
            RgdsLookupModeCache = 1;
            try {
                if (Environment.GetEnvironmentVariable("SILKSONG_ROOM_LOOKUP_CLEAN") == "1")
                    RgdsLookupModeCache = 3;
            } catch (Exception) {}
        }
        return RgdsLookupModeCache;
    }
    private static int RgdsLookupCompare(ISceneManualSimulatePhysics a, ISceneManualSimulatePhysics b) {
        int x = ((UnityEngine.Object)a).GetInstanceID(), y = ((UnityEngine.Object)b).GetInstanceID();
        return x < y ? -1 : x > y ? 1 : 0;
    }
    private static ISceneManualSimulatePhysics[] RgdsLookupClean() {
        try {
            var candidates = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var survivors = candidates.OfType<ISceneManualSimulatePhysics>().ToArray();
            if (survivors.Length > 1) {
                if (RgdsLookupComparator == null)
                    RgdsLookupComparator = new Comparison<ISceneManualSimulatePhysics>(RgdsLookupCompare);
                Array.Sort(survivors, RgdsLookupComparator);
            }
            return survivors;
        } catch (Exception) {
            RgdsLookupModeCache = 1;
#pragma warning disable 618
            return UnityEngine.Object.FindObjectsOfType<MonoBehaviour>().OfType<ISceneManualSimulatePhysics>().ToArray();
#pragma warning restore 618
        }
    }
}