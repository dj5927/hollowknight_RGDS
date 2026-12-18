# Hollow Knight & Silksong | RG DS

[한국어](README.md) · [Download v0.3.1-test.1](https://github.com/dj5927/hollowknight_RGDS/releases/tag/v0.3.1-test.1) · [Previous v0.3.0](https://github.com/dj5927/hollowknight_RGDS/releases/tag/v0.3.0)

Two standalone PortMaster packages. Game files are not included. Add your own Linux game files and launch from **Ports**. The first launch builds on the handheld and starts the game when ready. Later launches skip the build.

| Game | Required game version | Observed on RG DS |
| --- | --- | --- |
| Hollow Knight | **GOG Linux 1.5.12620** / **Steam Linux 1.5.12620** (experimental) | About **55–60 FPS** |
| Silksong | **Steam Linux 1.1.33404** / **GOG Linux 1.1.33404** (experimental) | **Low to mid 30s FPS** at 416×260 world resolution |

Figures are from earlier hardware tests and vary by scene and graphics driver. First-time installation of the final ZIPs has not yet been verified on physical hardware.

**Original Steam Hollow Knight and GOG Silksong files were unavailable. On-device conversion and gameplay on the newly added routes have not been verified.**

## Installation

1. Extract the ZIP for your game into the SD card's existing `roms/ports/` folder. Keep each launcher next to its matching folder.
2. Add your original game files as shown below.
3. Connect to Wi-Fi and launch the game from **Ports**. Older PortMaster versions may ask you to press **A** during preparation.

```text
roms/ports/
├── Hollow Knight.sh
├── Hollow Knight/
│   └── gamedata/
│       └── hollow_knight_1_5_12620_89720.sh or hollow_knight_Data/
├── silksong.sh
└── silksong/
    └── gamedata/
        └── Hollow Knight Silksong_Data/   or the GOG Linux installer .sh
```

[Hollow Knight installation guide](ports/hollow-knight/README-EN.md) · [Silksong installation guide](ports/silksong/README-EN.md)

## Compatibility

Some users have reported success on ROCKNIX and other firmware, and on some single-screen handhelds. Compatibility varies by device and firmware. Single-screen devices show only the game; supported dual-screen devices also show the touch menu. **Silksong may fail to launch or exit during play on devices with 1 GB of RAM.**

## Screenshots

### Silksong

<img src="docs/images/silksong-1.jpg" width="48%" alt="Silksong on RG DS, photo 1"> <img src="docs/images/silksong-2.jpg" width="48%" alt="Silksong on RG DS, photo 2">

### Hollow Knight

<img src="docs/images/hollow-knight-1.jpg" width="48%" alt="Hollow Knight on RG DS, photo 1"> <img src="docs/images/hollow-knight-2.jpg" width="48%" alt="Hollow Knight on RG DS, photo 2">

## Credits and licenses

- [PortMaster Unity](https://github.com/wild1walker/portmaster-unity), [PortMaster Hollow Knight](https://github.com/wild1walker/portmaster-hollowknight), [SilksongAndroid](https://github.com/jakobkhansen/SilksongAndroid), and the [Silksong R36S port](https://github.com/Osbornejmb/silksong-port-r36s) rendering reference: MIT.
- [Galmuri](https://github.com/quiple/galmuri) and [NeoDunggeunmo Pro](https://github.com/neodgm/neodgm-pro): SIL OFL 1.1.
- Source pins and third-party notices: [Hollow Knight](ports/hollow-knight/) · [Silksong](ports/silksong/). Game assets and the proprietary Unity player are not redistributed.
