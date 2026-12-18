# Hollow Knight: Silksong | RG DS / RG DS Plus

[한국어](README-KO.md)

**Requires Steam Linux or GOG Linux 1.1.33404 (Sea of Sorrow).** See [Team Cherry's version notes](https://www.teamcherry.com.au/blog/sos-patch1). This ZIP does not support Windows/macOS files, Android APKs, the older GOG 1.0.29315 release, or other game versions.

1. Extract the ZIP into `roms/ports/` on the SD card. Keep `silksong.sh` next to `silksong/`.
2. Copy the entire `Hollow Knight Silksong_Data/` directory from your Steam **Linux** installation into `roms/ports/silksong/gamedata/`. Check for `gamedata/Hollow Knight Silksong_Data/Managed/Assembly-CSharp.dll`, and keep `StreamingAssets/` and `globalgamemanagers`. Alternatively, copy one original **GOG Linux 1.1.33404** offline installer `.sh` into the same `gamedata/` folder. Do not execute or unpack the installer, and supply only one game source. The GOG path has not been tested with an actual 1.1.33404 installer or on a handheld.
3. Connect to Wi-Fi and launch **Silksong** from **Ports**. The first run builds on the device and starts the game when ready; later runs reuse the prepared files.

Use an up-to-date PortMaster, **LÖVE 11.5**, Python 3 and the standard setup tools. **About 40 GB free is recommended.** First launch downloads the official Unity 6000.0.61f1 ARM64 player and .NET setup tools. Older PortMaster versions may ask you to press **A**. If the progress UI is unavailable, the setup script runs without it. For failures, check the first `PATCH_FAIL_MSG` in `silksong/patchlog.txt`.

- On the original 3 GB RG DS, the world is rendered at **416×260**, with a **640×400** upper UI. It falls back to stock rendering if the split is unsafe. Room lookup is optimized without changing callbacks, saves, general garbage collection or frame pacing. Supported lower screens retain the map, inventory and touch.
- RG DS Plus uses the standard 4:3 display path. Devices with 1 GB of RAM may run out of memory during setup or play. The final package has not been tested directly on both models.
- Audio defaults to 24 kHz and the separate background blur pass is reduced. Original upper-screen Korean text is sized at 1.3× without zooming the entire screen. Existing graphics settings are retained.
- If only `silksong-steam/userdata/` exists, it remains in use. If both it and `silksong/userdata/` exist, the new directory takes priority. Nothing is moved or merged. Back up both before migrating manually. First-run output goes into `silksong/.arm64-prepared-v1/`.
- To turn off only split resolution and the room-lookup optimization, create an empty `rgds-native-world-off.txt` in the active `userdata/` directory. Remove it to restore the defaults on next launch.

`gamedata/` is for your game files, `setup/` holds the open-source build tools, `bin/` holds the host runtime, and `licenses/` holds third-party notices. Game data, built APK/OBB and the proprietary Unity player are not supplied. Do not redistribute locally generated game files or personal saves.
