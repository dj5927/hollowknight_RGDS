# 실크송 | RG DS / RG DS Plus용 커뮤니티 포트

[English](README-EN.md)

**지원 원본: Steam Linux 1.1.33404 또는 GOG Linux 1.1.33404 (Sea of Sorrow).** [Team Cherry 버전 기록](https://www.teamcherry.com.au/blog/sos-patch1). Windows/macOS, Android APK, 구버전 GOG 1.0.29315 및 다른 버전은 이 패키지의 지원 대상이 아닙니다. 게임 데이터, 완성 APK/OBB, Unity Android 플레이어는 ZIP에 포함되지 않습니다.

1. 압축을 SD 카드의 `roms/ports/`에 풀어 `silksong.sh`와 `silksong/`을 나란히 둡니다.
2. 본인 Steam **Linux** 설치의 `Hollow Knight Silksong_Data` 폴더 전체를 `roms/ports/silksong/gamedata/`에 복사합니다. 최종 경로는 `gamedata/Hollow Knight Silksong_Data/Managed/Assembly-CSharp.dll`입니다. `StreamingAssets/`와 `globalgamemanagers`도 빠뜨리지 마세요. 또는 **GOG Linux 1.1.33404** 오프라인 설치 `.sh`를 같은 `gamedata/`에 그대로 넣습니다. `.sh`를 직접 실행하거나 풀지 마세요. 두 입력을 동시에 넣지 마세요. GOG 경로는 실제 1.1.33404 설치 원본과 실기 구동을 아직 검증하지 못했습니다.
3. Wi-Fi를 연결하고 Ports 메뉴에서 **Silksong**을 실행합니다. 첫 실행 때 ARM64 변환·컴파일을 진행하고 준비가 성공하면 같은 실행에서 게임으로 이어집니다. 이후에는 준비 결과를 확인하고 빌드를 건너뜁니다.

첫 실행에 최신 PortMaster와 **LÖVE 11.5 런타임**, BananaOS의 Python 3 등 기본 설치 도구, 충분한 저장 공간(약 **40 GB 권장**)이 필요합니다. ARM64 Unity 6000.0.61f1 플레이어와 .NET 준비 도구를 공식 서버에서 처음 한 번 받습니다. 지원되는 PortMaster 진행 화면은 자동 시작·자동 종료됩니다. 구조가 다른 예전 버전에서는 기본 PortMaster 화면의 A 확인이 남을 수 있습니다. PortMaster 화면을 읽을 수 없는 환경에서는 일반 준비 스크립트와 로그를 사용합니다. 준비 실패 시 `silksong/patchlog.txt`의 첫 `PATCH_FAIL_MSG`를 확인하세요.

- 원래 RG DS 3 GB에서 416×260 게임 월드와 640×400 상단 UI를 분리합니다. 안전 조건이 맞지 않으면 기본 렌더링으로 돌아갑니다. 방 준비의 오브젝트 조회만 줄였고 콜백 순서, 세이브, 일반 GC와 프레임 페이싱은 바꾸지 않았습니다. 하단 지도·인벤토리/터치는 계속 사용합니다.
- RG DS Plus는 기본 4:3 화면 경로를 사용합니다. 1 GB 기기에서는 변환 또는 플레이 중 메모리가 부족할 수 있으며, 이번 통합 빌드를 양 기기에서 직접 확인하지는 못했습니다.
- 기본 오디오는 24 kHz, 배경의 별도 블러 패스만 줄입니다. 모든 화면 확대 없이 기존 상단 한글 글꼴 크기만 1.3배로 조정합니다. 이미 저장된 그래픽 설정은 덮어쓰지 않습니다.
- 이전 `silksong-steam/userdata/`가 있고 새 `silksong/userdata/`가 없으면 이전 저장 폴더를 그대로 사용합니다. 기존 폴더를 이동하거나 합치지 않습니다. 두 폴더가 있으면 새 폴더를 우선하므로 수동 이전 전에 두 폴더를 백업하세요. 최초 준비 결과는 새 `silksong/.arm64-prepared-v1/`에 저장됩니다.
- 해상도 분리와 방 조회 최적화만 끄려면 사용 중인 `userdata/`에 빈 `rgds-native-world-off.txt`를 만듭니다. 삭제하면 다음 실행에 기본값으로 돌아갑니다.

`gamedata/`: 소유한 게임 입력 · `setup/`: 오픈소스 준비·변환 코드 · `bin/`: 호스트 런타임 · `licenses/`: 배포 도구와 UI 소스 라이선스. 포트가 만든 플레이어/변환 파일과 개인 저장 데이터는 재배포하지 마세요.
