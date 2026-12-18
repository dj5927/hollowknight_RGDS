# 실크송 Steam 1.1.33404 · RG DS / RG DS Plus

**기기 첫 실행 빌드:** [Steam Linux / GOG Linux 안내](on-device/README-KO.md). 아래 PC 준비 방식과 별개의 ZIP입니다.

BananaOS용 커뮤니티 테스트. 입력은 **본인 소유 Steam Linux 1.1.33404 (depot 1030303)** 의 `Hollow Knight Silksong_Data` 폴더입니다. Windows/macOS판 데이터와 GOG 구판은 이 빌더에서 지원하지 않습니다. **Sea of Sorrow는 이 버전에 포함되는 무료 업데이트**라 DLC를 따로 설치할 필요가 없습니다.

공개 키트에는 게임 데이터, 공식 Unity 플레이어 바이너리, 완성 APK/OBB, 세이브가 없습니다. 준비 도구는 공식 Unity Android 지원 파일을 내려받아 SHA-256을 검사하고 로컬 작업 폴더에서만 추출합니다. 생성한 게임 파일은 재배포하지 마세요.

## PC에서 준비하기

1. Releases의 Steam 테스트 키트 ZIP을 풉니다. GitHub 자동 생성 Source code ZIP과 구분하세요.
2. x86-64 Ubuntu 24.04 또는 Ubuntu 24.04가 이미 준비된 WSL2에서 Linux .NET 10 SDK, Python 3, curl, file, unzip을 사용합니다. 인터넷과 작업 디스크 여유 약 40GB를 권장합니다. Unity Editor 전체 설치나 기기에서의 컴파일은 필요하지 않습니다.
3. 아래처럼 실행합니다. 입력 폴더는 건드리지 않고 결과와 작업 폴더를 새로 만듭니다.

```bash
bash prepare-steam.sh "/경로/Hollow Knight Silksong_Data" "/경로/Silksong-Steam-RGDS"
```

WSL에서 Windows 드라이브는 `/mnt/d/...` 같은 경로로 지정합니다. 실패한 실행의 `.work` 폴더는 진단용으로 남습니다. 다시 시도할 때는 새 출력 경로를 지정하세요. **이 키트는 Windows 네이티브 무설치 빌더가 아닙니다.**

## SD 카드에 넣기

완성된 `Silksong Steam.sh`와 `silksong-steam/`을 SD 카드 `roms/ports/` 아래에 함께 복사합니다.

```text
roms/ports/
├── Silksong Steam.sh
└── silksong-steam/
    ├── bin/                       ARM64 실행기 및 런타임 스크립트
    ├── .arm64-prepared-v1/         로컬 변환 결과, 숨김 폴더
    │   ├── Silksong.apk           Android에 설치하는 파일 아님
    │   ├── lib/
    │   └── Game_Data/StreamingAssets/
    ├── userdata/                  세이브와 설정, 업데이트 전 백업
    └── logs/launch.log             실행/종료 확인용
```

BananaOS의 PortMaster 환경과 본 키트가 출력하는 ARM64 런타임을 사용합니다. 게임 폴더는 통째로 복사하고, 기존 `userdata/`는 삭제하지 마세요. 다른 펌웨어와 기기는 이 릴리스의 검증 대상이 아닙니다. GPU는 BananaOS 기본값(Panfrost)부터 시도하고, RG DS에서 프레임이 낮으면 libmali와 같은 구간을 비교하세요. Plus 1GB 장시간 안정성이나 30 FPS 고정은 보장하지 않습니다.

## 이번 테스트에서 바뀐 점
- Steam판 패드 인식 수정. 기본 HUD 크기는 큼, VSync·디더링·노이즈 끔, 셰이더와 파티클은 낮음. 상단은 원본 글꼴을 유지하며 지원되는 텍스트만 최대 1.2배로 조정합니다. 일부 설정 줄은 잘림 방지를 위해 원본 크기를 유지합니다.
- 방 전환 시 Linux의 가용 메모리가 150 MiB 미만이면 게임 내 기존 메모리 회수 경로를 추가로 요청합니다. 추가 요청 간격은 12초, 96 MiB 미만에서는 4초입니다. 원래 게임의 정리 동작을 유지하며 실시간 성능 로그는 끕니다. 비교하려면 `silksong-steam/userdata/disable-room-reclaim` 빈 파일을 만들어 재실행하세요.
- 이 키트에 BananaOS 홈 런처 메모리 변경이나 OTA는 포함하지 않습니다.

## 테스터 체크리스트
- 한국어 설정/인게임 메뉴, 패드와 진동, 하단 터치와 지도, 게임 종료 후 BananaOS 하단 복귀.
- DLC: Linecaster와 다른 미끼 2개 이상을 얻은 세이브로 벤치에 앉아 **하단 문장 탭 → Linecaster → 미끼 변경**을 누릅니다. 아이콘과 실제 장착 미끼가 같이 바뀌는지, Seafarer 문장의 추가 슬롯이 겹치지 않는지 확인합니다. 코드는 포함되어 있으나 RG DS 실기 동작은 미확인입니다.
- 문제가 있으면 기종 / BananaOS 버전 / GPU 모드 / 발생 장소 / 사진이나 `logs/launch.log`를 알려주세요. 원본과 세이브는 첨부하지 마세요.

`pc/`는 변환 및 패치 소스/도구, `device/`는 실행기, `upstream-patches/`는 이식 변경점, `licenses/`와 `SOURCES.lock`은 라이선스와 기준 소스입니다.

[Team Cherry Sea of Sorrow 공지](https://www.teamcherry.com.au/blog/sos-release) · [안드 포트 v2.5.0](https://github.com/jakobkhansen/SilksongAndroid/releases/tag/v2.5.0)
