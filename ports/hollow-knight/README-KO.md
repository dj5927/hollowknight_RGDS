# Hollow Knight | RG DS / RG DS Plus

[English](README-EN.md)

## 설치 및 첫 실행

1. ZIP 안의 `Hollow Knight.sh`와 `Hollow Knight/`를 SD 카드의 같은 `roms/ports/`에 풉니다.
2. **소유한 GOG Linux 1.5.12620** 오프라인 설치 원본 `hollow_knight_1_5_12620_89720.sh`를 `roms/ports/Hollow Knight/gamedata/` 안에 그대로 넣습니다. 셸 설치 파일을 직접 실행하거나 이름을 바꿀 필요가 없습니다. **Steam Linux 1.5.12620(시험 지원)**은 같은 위치에 원본 hollow_knight_Data/ 폴더 전체를 넣으세요. 두 원본 중 하나만 넣습니다. Steam 원본을 사용한 실제 변환 및 실기 구동은 미검증입니다. Windows와 다른 버전은 지원하지 않습니다.
3. Ports의 **Hollow Knight**를 실행합니다. 첫 실행에 기기에서 데이터를 읽고 변환합니다. 호환되는 PortMaster 진행 화면이 있으면 자동으로 시작하고, 빌드가 성공하면 게임이 이어서 실행됩니다. 그 밖의 PortMaster 버전은 기본 확인 화면(A)이 나타날 수 있습니다. 진행 화면 구성요소가 없으면 설치 로그와 함께 직접 빌드를 진행합니다.
4. 준비가 끝난 다음부터는 같은 **Hollow Knight** 항목이 다시 빌드하지 않고 게임을 실행합니다.

    roms/ports/
    ├── Hollow Knight.sh
    └── Hollow Knight/
        ├── gamedata/
        │   └── hollow_knight_1_5_12620_89720.sh 또는 hollow_knight_Data/
        ├── setup/                               (설치 도구)
        ├── userdata/                            (게임 설정·세이브)
        └── .arm64-prepared-v1/                  (기기가 최초 실행 시 생성)

## Wi-Fi, 용량, 화면

- 첫 실행 때 Unity 공식 Android 지원 설치기(약 501 MB)와 Microsoft ARM64 .NET 런타임을 다운로드합니다. 게임 파일은 다운로드하지 않습니다. 두 파일을 미리 준비하려면 `Hollow Knight/setup/dependencies.json`의 주소·파일명·해시와 일치하게 `Hollow Knight/setup/downloads/`에 넣으세요. 이 경우 설치기도 네트워크 없이 준비할 수 있습니다. 이후 일반 실행은 오프라인입니다.
- 원본을 넣은 후 SD 여유 공간은 **14 GiB 권장**. 설치기가 실제로 필요한 공간을 먼저 확인하며 기기/SD 속도에 따라 첫 설치 시간이 달라집니다. ARM64 Linux, bash, Python 3, curl(온라인 설치), sha256sum/sha512sum, flock, gzip/tar 등의 기본 도구가 필요합니다.
- **RG DS / RG DS Plus** 하단에는 아이템 / 부적 / 몬스터처치정보 / 지도가 표시됩니다. 기존 포트가 돌아가던 1화면 기기에서는 하단 패널을 따로 찾지 못하면 자동으로 주 화면만 표시합니다. 이 ZIP으로 다른 기기의 기존 구동 문제가 해결된다는 뜻은 아닙니다.
- 게임이 지원하는 11개 언어를 따라갑니다. 하단 조작 때문에 상단 게임이 멈추지 않으며 부적을 바꾸거나 세이브를 수정하지 않습니다.
- 예전 테스트 메뉴나 폴더는 덮어쓰지 않습니다. 이전 포트에서 하던 세이브를 옮기려면 두 버전을 모두 종료한 뒤, 기존 hollowknight-rgds/userdata/unity/ 아래의 user*.dat와 해당 백업만 새 Hollow Knight/userdata/unity/ 아래 같은 상대 위치로 복사하세요. 기존 파일과 이름이 같다면 먼저 백업하고, 원본·캐시·APK·기존 런처는 지우지 마세요. 이전 경로가 다르다면 예전 세이브 파일이 있는 폴더를 먼저 확인하세요.
- 문제 시 설치 기록은 `Hollow Knight/patchlog.txt`입니다. 전원이 꺼져도 중단한 작업 파일은 `.hk-first-run`에 남습니다. 원본과 버전이 같은 상태에서 같은 항목을 다시 실행하세요. 설치 검사는 했으며 새 ZIP의 실기 첫 설치·전체 플레이는 별도 확인이 필요합니다.

ZIP에는 게임에 원래 포함된 APK, 설치 원본, 추출 자산·폰트, Unity 독점 실행 파일, Unity donor, 게임의 수정 DLL이 없습니다. 직접 작성한 하단 모드와 공개 설치 도구, 라이선스만 포함되어 있습니다. 게임 APK와 게임 코드 패치는 기기의 로컬 사본에만 생성됩니다.
