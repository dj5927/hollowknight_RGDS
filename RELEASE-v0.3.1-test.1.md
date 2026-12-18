## 두 스토어판을 받는 기기 설치 시험판

| ZIP | roms/ports/ 아래 원본을 넣을 곳 | 기존 입력 | 신규 입력 (실제 원본 미검증) |
| --- | --- | --- | --- |
| Hollow.Knight.zip | Hollow Knight/gamedata/ | GOG Linux 1.5.12620 설치기 **hollow_knight_1_5_12620_89720.sh** | Steam Linux 1.5.12620 **hollow_knight_Data/** 폴더 전체 |
| silksong.zip | silksong/gamedata/ | Steam Linux 1.1.33404 **Hollow Knight Silksong_Data/** 폴더 전체 | GOG Linux 1.1.33404 오프라인 설치 **.sh** |

ZIP을 SD 카드의 **roms/ports/**에 풀고, 각 게임에는 본인 소유 원본 하나만 넣으세요. **Hollow Knight.sh**, **silksong.sh**는 각각 게임 폴더 옆에 둡니다. Wi-Fi를 켜고 Ports에서 게임을 실행하면 첫 실행에 기기에서 빌드하고, 이후에는 기존 빌드를 사용합니다. 구형 PortMaster는 A 확인이 필요할 수 있습니다. 이미 빌드한 설치본은 원본만 바꿔도 자동으로 다시 빌드되지 않습니다.

**할로우 나이트 Steam Linux와 실크송 GOG Linux 원본은 확보하지 못해 실제 데이터 변환과 실기 실행을 테스트하지 못했습니다.** 원본 게임과 생성된 APK/OBB는 ZIP에 포함하지 않습니다. 실크송은 RAM 1GB 기기에서 변환 또는 플레이 중 종료될 수 있습니다.

[한국어 설치 안내](https://github.com/dj5927/hollowknight_RGDS/blob/v0.3.1-test.1/README.md)

## English: Dual-store installation preview

| ZIP | Input destination under roms/ports/ | Existing input | New input (not tested with original files) |
| --- | --- | --- | --- |
| Hollow.Knight.zip | Hollow Knight/gamedata/ | GOG Linux 1.5.12620: **hollow_knight_1_5_12620_89720.sh** | Steam Linux 1.5.12620: entire **hollow_knight_Data/** directory |
| silksong.zip | silksong/gamedata/ | Steam Linux 1.1.33404: entire **Hollow Knight Silksong_Data/** directory | GOG Linux 1.1.33404: original offline installer **.sh** |

Extract to **roms/ports/** and put only one copy you own into each game's **gamedata/** folder. Put the launcher next to its game directory. Connect Wi-Fi and start the game from **Ports**. The first launch builds on the handheld, then starts the game; subsequent launches reuse the build. Older PortMaster versions may ask you to press A. Replacing input files alone does not rebuild an already prepared installation.

**Original Steam Linux Hollow Knight and GOG Linux Silksong files were unavailable. Real-data conversion and gameplay on these new routes were not tested.** No game files or prepared APK/OBB are bundled. Silksong may fail during setup or play on 1 GB devices.

[English installation guide](https://github.com/dj5927/hollowknight_RGDS/blob/v0.3.1-test.1/README-EN.md)
