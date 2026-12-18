> **새 4:3판 (RG DS / RG DS Plus):** [silksong-RGDS.zip](https://github.com/dj5927/hollowknight_RGDS/releases/tag/v0.2.1-4x3-test.1) 하나로 게임기에서 첫 빌드. **Steam Linux 1.1.33404 (Sea of Sorrow)**의 `Hollow Knight Silksong_Data/` 폴더 전체 또는 **GOG Linux 1.1.33404** 설치 `.sh`를 `roms/ports/silksong-steam/gamedata/`에 넣으세요. [설치 안내](steam/on-device/README-KO.md).

# 실크송 듀얼 화면 · PortMaster (RG DS / RG DS Plus)

**기기 첫 실행 빌드:** [Steam Linux / GOG Linux 안내](steam/on-device/README-KO.md). 아래 PC 준비 방식과 별개의 ZIP입니다.

**Linux 1.1.33404 (Sea of Sorrow)**: [Steam 전용 안내](steam/README-KO.md) · [Steam 테스트 키트](https://github.com/dj5927/hollowknight_RGDS/releases/tag/v0.2.0-steam-test.1)

아래는 별도 **GOG 1.0.29315** 테스트판 안내입니다.

BananaOS용 비공식 실험 포트입니다. 상단은 게임 화면, 하단은 지도·인벤토리를 목표로 합니다. 게임 데이터, 세이브, Unity 공식 설치기와 독점 실행 라이브러리는 배포에 포함하지 않습니다.

## 1. PC에서 준비

- 소유한 **Hollow Knight: Silksong GOG 리눅스 오프라인 설치 파일** (`hollow_knight_silksong_*.sh`)이 필요합니다. 첫 번째 Hollow Knight 또는 Windows 설치 파일은 이 절차에 사용할 수 없습니다.
- 이 버전의 확인 대상은 GOG **1.0.29315**입니다. 게임에 기록된 Unity는 `6000.0.50f1-uum-100966-branch1`, ARM64 변환에 사용하는 공식 Unity 실행 엔진은 `6000.0.52f1`입니다. 확인되지 않은 다른 게임 버전은 동일하게 작동한다는 뜻이 아닙니다.
- x86-64 Linux 또는 Windows의 **WSL2 Ubuntu**, Python 3, Git, curl, 최신 stable Rust/Cargo와 C/C++ 빌드 도구, PC용 `pkg-config`·`libvpx-dev`(Ubuntu), **.NET SDK 8 이상**이 필요합니다. Windows에 설치한 .NET SDK도 WSL에서 사용할 수 있습니다. 첫 실행은 도구 다운로드가 필요하고, SSD에 **최소 25 GiB, 여유 있게 30 GiB 이상** 공간을 권장합니다.
- GitHub Releases의 포트 빌드는 게임을 바로 실행하는 번들이 아닙니다. 같은 태그의 저장소/소스 패키지를 풀어 그 폴더에서 아래 명령을 실행합니다.

```bash
bash tools/pc/prepare-gog.sh "/mnt/d/Games/hollow_knight_silksong_1_0_29315_86481.sh"
```

예시 경로만 본인 파일로 바꿉니다. 설치기 `.sh`를 실행할 필요는 없습니다. 준비 도구는 설치기 안의 게임 데이터를 읽어 PC의 사본에만 적용합니다. Unity 공식 모듈은 PC에서 별도로 내려받아 SHA-256 확인 뒤 필요한 파일만 풉니다. 원본과 기존 게임 세이브는 수정하지 않습니다. 설정이나 경로를 직접 지정하려면 [엔진 준비 문서](port/silksong/setup/ENGINE.md)를 참고하세요.

## 2. SD카드 폴더 구조

PC에서 준비가 성공하면 `port/` **안의** `Silksong.sh`와 `silksong/`을 ROM SD카드의 기존 `ports/`에 나란히 복사합니다. BananaOS의 기본 기기 경로는 `/data/roms/ports/`이며 `/roms/ports/`로도 접근할 수 있습니다. RG DS Plus의 TF2를 쓰는 경우에는 그 카드의 `roms/ports/`가 대상입니다. 기본 카드에 설치된 PortMaster를 재사용할 수 있어 TF2에 관리 앱을 따로 설치할 필요는 없지만, 이 포트의 TF2 실기 실행은 아직 확인하지 않았습니다. PortMaster 게임들이 이미 들어 있는 위치를 기준으로 하세요. `PortMaster/` 관리 앱 폴더 안에는 넣지 않습니다.

```text
roms/
└── ports/
    ├── PortMaster/                     # 기존 PortMaster 관리 앱 (있는 경우 그대로)
    ├── Silksong.sh                     # 게임 항목이 실행하는 파일
    └── silksong/
        ├── bin/                        # ARM64 호스트와 실행 스크립트
        ├── setup/                      # PC 변환 보조 파일
        ├── gamedata/                   # 빈 안내 폴더; 설치기를 SD에 복사할 필요 없음
        ├── .arm64-prepared-v1/           # PC에서 만든 개인용 게임 실행 데이터 (폴더째 복사)
        │   ├── Silksong.apk
        │   ├── *.obb
        │   └── lib/
        └── userdata/                   # 기기 첫 실행 시 생기는 개인 데이터; 업데이트 시 보존
```

- 이름이 점으로 시작하는 `.arm64-prepared-v1/`가 빠지면 실행되지 않습니다. 이 폴더의 APK는 안드로이드 기기에 따로 설치하는 파일이 아니라 포트가 읽는 형식입니다.
- `.pc-cache/`, Git 저장소, GOG 원본 설치기, Unity 설치기는 SD카드에 넣지 않습니다. 완성된 개인용 게임 폴더를 다시 공유하지 마세요.
- 기존 포트를 업데이트할 때는 먼저 `userdata/`를 백업하고 보존하세요. 다른 버전의 기존 세이브 가져오기는 첫 테스트에서 별도 복사본으로 확인하세요.

## 3. PortMaster 추가 설치와 그래픽 드라이버

| 항목 | 필요한 것 |
| --- | --- |
| 기기 | **BananaOS ARM64**의 PortMaster 실행 환경. 기존 PortMaster가 없다면 BananaOS **스토어 → PortMaster**에서 설치하고 Ports 목록을 새로고침합니다. |
| 추가 런타임 | PortMaster의 별도 Unity/Mono 런타임 팩, Box64, Wine, Android 앱 설치는 필요하지 않도록 구성했습니다. 네이티브 호스트와 공개 Mono 런타임은 빌드에 포함되고, 공식 Unity 파일은 PC 준비 과정이 채웁니다. |
| GPU | **첫 실행은 Panfrost** 권장. 확인한 BananaOS 0.8.0.8의 PortMaster 기본값이고, 이 포트는 OpenGL ES를 사용합니다. libmali를 수동 설치하거나 시스템 기본 드라이버를 바꿀 필요는 없습니다. |
| GPU 비교 | Panfrost에서 검은 화면이나 그래픽 이상이 생기면, Ports 목록에서 실크송을 선택한 뒤 **X → 그래픽 드라이버**에서 이 게임만 **libmali**로 바꿔 재시작해 비교하고 문제가 나면 Panfrost로 돌리세요. 두 드라이버의 실기 호환성과 FPS는 가상 테스트만으로 확정할 수 없습니다. |
| 듀얼 화면 | BananaOS의 **PortMaster 게임 패널**이 하단을 차지하고 있으면 포트 하단 화면은 비활성화됩니다. 듀얼 화면을 시험할 때만 그 패널을 꺼주세요. 화면 문제가 있으면 `SILKSONG_DUALSCREEN=off`로 단일 화면을 확인할 수 있습니다. |

- 실기 검증은 Ports 목록에서 실행하고 **상단이 켜지는 것뿐 아니라 하단 지도 표시와 터치까지** 확인합니다. 초기 듀얼 화면 실행이 실패하면 바나나OS가 단일 화면 모드로 다시 실행할 수 있습니다. 문제가 있으면 `/data/banana/logs/ports/last-log-path.txt`가 가리키는 현재 로그와 같은 게임의 `.previous.log`를 함께 확인하세요.

## 검증 범위와 출처

확인된 단계는 [테스트 기록](STATUS-KO.md)에 적습니다. 가상 실행·모의 터치 테스트는 RG DS·Plus 실기에서 지도, 터치, 세이브를 확인한 것과 구분합니다.

- [PortMaster Hollow Knight](https://github.com/wild1walker/portmaster-hollowknight): 포트 구조와 컨트롤러 초기화.
- [PortMaster Unity](https://github.com/wild1walker/portmaster-unity): ARM64 Unity 호스트, Mono 연동 및 PC 변환기.
- [SilksongAndroid](https://github.com/jakobkhansen/SilksongAndroid): 듀얼 화면의 지도·인벤토리 UI.
- 정확한 원본 커밋: [SOURCES.lock](SOURCES.lock). 라이선스: [port/silksong/licenses/](port/silksong/licenses/).
