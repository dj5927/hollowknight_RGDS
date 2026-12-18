# Hollow Knight · Silksong | RG DS

[English](README-EN.md) · [기존 v0.3.0](https://github.com/dj5927/hollowknight_RGDS/releases/tag/v0.3.0)

[**두 게임 다운로드 ↗**](https://github.com/dj5927/hollowknight_RGDS/releases/tag/v0.3.1-test.1)
게임 파일은 미포함. **원본 게임만 넣고 기기에서 첫 실행**하면 빌드 후 같은 메뉴에서 시작돼요.

| 게임 | 지원 원본 | RG DS 프레임 참고 |
| --- | --- | --- |
| Hollow Knight | GOG Linux **1.5.12620** / Steam Linux **1.5.12620** (시험판) | 기존 실기판 약 **55–60 FPS** |
| Silksong | Steam Linux **1.1.33404** / GOG Linux **1.1.33404** (시험판) | 416×260 실기판 **30 FPS 초중반** |

프레임은 이전 RG DS 실기 관측 기준이며 장면·드라이버에 따라 달라집니다. 최종 ZIP의 실기 첫 설치는 별도 확인 전입니다.

**신규 Steam 할로우 나이트와 GOG 실크송은 원본 파일을 확보하지 못해 실제 변환 및 실기 구동을 검증하지 못했습니다.**

## 설치

1. 원하는 ZIP을 SD 카드의 `roms/ports/`에 통째로 풉니다.
2. 아래 위치에 원본 Linux 게임만 넣습니다.
3. Wi-Fi를 켜고 Ports의 **Hollow Knight** 또는 **Silksong**을 실행합니다. 첫 실행은 PortMaster에서 변환하고 이후엔 바로 실행합니다. 구버전 PortMaster에선 A 버튼 확인이 필요할 수 있습니다.

```text
roms/ports/
├── Hollow Knight.sh
├── Hollow Knight/
│   └── gamedata/
│       └── hollow_knight_1_5_12620_89720.sh 또는 hollow_knight_Data/
├── silksong.sh
└── silksong/
    └── gamedata/
        └── Hollow Knight Silksong_Data/   또는 GOG Linux 설치 .sh
```

[Hollow Knight 상세 설치](ports/hollow-knight/README-KO.md) · [Silksong 상세 설치](ports/silksong/README-KO.md)

## 호환

- BananaOS 외 **ROCKNIX 등 일부 타 펌웨어와 싱글액정 기기에서 구동 확인**(사용자 실기 기준). 기종·펌웨어에 따라 작동하지 않을 수 있습니다.
- **1화면:** 게임 화면만 표시합니다. **2화면:** 지원되는 하단 패널에서 터치 메뉴가 작동합니다.
- **Silksong은 RAM 1GB 기기에서 실행되지 않거나 플레이 중 종료될 수 있습니다.**

## 실행 사진

### Silksong
<img src="docs/images/silksong-1.jpg" width="48%" alt="Silksong RG DS 실행 사진 1"> <img src="docs/images/silksong-2.jpg" width="48%" alt="Silksong RG DS 실행 사진 2">

### Hollow Knight
<img src="docs/images/hollow-knight-1.jpg" width="48%" alt="Hollow Knight RG DS 실행 사진 1"> <img src="docs/images/hollow-knight-2.jpg" width="48%" alt="Hollow Knight RG DS 실행 사진 2">

## 출처 · 라이선스

- [PortMaster Unity](https://github.com/wild1walker/portmaster-unity) · [PortMaster Hollow Knight](https://github.com/wild1walker/portmaster-hollowknight) · [SilksongAndroid](https://github.com/jakobkhansen/SilksongAndroid) — MIT.
- 렌더링 구성 참고: [Silksong R36S 포트](https://github.com/Osbornejmb/silksong-port-r36s) — MIT.
- [Galmuri](https://github.com/quiple/galmuri) · [Neo둥근모 Pro](https://github.com/neodgm/neodgm-pro) — SIL OFL 1.1.
- 소스 버전 핀과 제3자 고지: [Hollow Knight](ports/hollow-knight/) · [Silksong](ports/silksong/). 게임 자산과 Unity 독점 플레이어는 재배포하지 않습니다.
