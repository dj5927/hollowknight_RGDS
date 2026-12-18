# Hollow Knight | RG DS / RG DS Plus

[한국어](README-KO.md)

## Installation

1. Extract the ZIP into the SD card's `roms/ports/` directory. Keep `Hollow Knight.sh` next to `Hollow Knight/`.
2. Copy your purchased **GOG Linux 1.5.12620** offline installer, `hollow_knight_1_5_12620_89720.sh`, into `roms/ports/Hollow Knight/gamedata/`. Do not run or rename it. Alternatively, for **experimental Steam Linux 1.5.12620**, copy the entire **hollow_knight_Data/** directory into the same gamedata/ path. Use only one edition. Steam setup was checked with synthetic input only; conversion and gameplay with original Steam files were not tested. Windows files and other game versions are not supported.
3. Connect to Wi-Fi and launch **Hollow Knight** from **Ports**. Preparation runs on the device and launches the game when done. Older PortMaster versions may ask you to press **A**. If the progress UI is unavailable, preparation still runs and writes a log.
4. Use the same Ports entry next time. It will skip the build.

```text
roms/ports/
├── Hollow Knight.sh
└── Hollow Knight/
    ├── gamedata/
    │   └── hollow_knight_1_5_12620_89720.sh OR hollow_knight_Data/
    ├── setup/                  (installation tools)
    ├── userdata/               (settings and saves)
    └── .arm64-prepared-v1/      (created on first launch)
```

## Requirements, controls and saves

- **14 GiB free after copying the installer** is recommended. Setup needs ARM64 Linux, Bash, Python 3, curl for online setup, sha256sum/sha512sum, flock, gzip and tar.
- First launch downloads the official Unity Android support installer (about 501 MB) and Microsoft ARM64 .NET runtime, not game data. For offline setup, place both files in `Hollow Knight/setup/downloads/` using the names and checksums in `Hollow Knight/setup/dependencies.json`. Later play is offline.
- The lower touchscreen shows items, charms, Hunter's Journal and map. It follows the game's 11 supported languages. Browsing does not pause the game, equip charms, or edit saves. On compatible handhelds without a supported lower display, only the main screen is used.
- To migrate saves, close both versions and copy only `user*.dat` and their matching backups from `hollowknight-rgds/userdata/unity/` to the same relative location under `Hollow Knight/userdata/unity/`. Back up any existing files before replacing them. Keep the old launcher, folders and installer.
- Check `Hollow Knight/patchlog.txt` if setup fails. Interrupted work remains in `.hk-first-run`; retry the same entry with the same installer. The final ZIP still needs first-install and full-play verification on physical hardware.

Only the custom lower-screen mod, public setup tools and licenses are distributed. The original game, game APK, extracted assets and fonts, proprietary Unity player and modified game DLLs are not included.
