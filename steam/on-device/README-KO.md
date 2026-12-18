# 실크송 4:3 | RG DS / RG DS Plus

**silksong-RGDS.zip 하나만 받으면 됩니다.** 게임기 첫 실행 때 빌드하는 테스트판입니다. PC 빌드 키트, 게임 원본, DLC, 완성된 APK·OBB는 들어 있지 않습니다.

## 필요한 게임 버전과 복사 위치

ZIP에서 `Silksong Steam.sh`와 `silksong-steam/`을 SD 카드 `roms/ports/`에 함께 풉니다. 아래 두 가지 중 하나만 넣으세요.

- **Steam Linux용 1.1.33404 (Sea of Sorrow)**: 설치 폴더의 `Hollow Knight Silksong_Data` 폴더 **전체**를 `roms/ports/silksong-steam/gamedata/` 바로 아래에 복사합니다.
- **GOG Linux용 1.1.33404**: Steam 파일 대신 원본 GOG Linux 설치용 `.sh` 파일 **하나**를 `roms/ports/silksong-steam/gamedata/`에 그대로 복사합니다. 설치 파일을 풀거나 직접 실행하지 마세요.

    roms/ports/
      Silksong Steam.sh
      silksong-steam/
        gamedata/
          Hollow Knight Silksong_Data/   ← Steam Linux 폴더 전체
            Managed/
            StreamingAssets/
            globalgamemanagers
          또는 GOG Linux 1.1.33404 설치 .sh 하나
        userdata/                        ← 세이브와 설정, 유지

Windows/macOS판, Android APK, 구버전 GOG 1.0.29315는 지원하지 않습니다.

## 첫 실행

Wi-Fi 연결 후 포트 메뉴에서 **Silksong Steam**을 실행하세요. 별도 준비 런처는 없습니다. PortMaster 패치 화면과 Love2D 11.5 런타임이 설치되어 있으면 첫 빌드 진행 화면이 나옵니다. 완료 후 **A 한 번** 누르면 같은 실행에서 게임이 이어집니다. 다음 실행부터는 빌드하지 않습니다.

첫 빌드 전 여유 공간 약 40 GB를 권장합니다. 4 GB 초과 GOG 설치 파일은 FAT32에 복사할 수 없습니다. RG DS Plus 1 GB에서 첫 빌드가 끝까지 되는지는 아직 실기 확인되지 않았습니다. 문제가 생기면 `silksong-steam/patchlog.txt`의 마지막 `PATCH_FAIL_MSG`를 확인하세요.

이전 일반 화면판에서 업데이트한다면 게임을 종료하고 `userdata/`를 백업한 뒤, 기존 `silksong-steam/.arm64-prepared-v1/` 폴더를 **삭제하지 말고 다른 곳으로 옮기세요**. 같은 게임 입력의 준비 캐시는 재사용할 수 있습니다.

## 4:3 화면

RG DS(640×480)·Plus(1024×768)의 상단 게임 화면에서 좌우를 자르거나 늘이지 않고 위아래 시야를 넓힙니다. 영상은 강제로 늘이지 않습니다. 하단 화면, 패드, 방 이동 메모리 관리는 그대로입니다. 실험용 프레임 옵션은 넣지 않았습니다.
