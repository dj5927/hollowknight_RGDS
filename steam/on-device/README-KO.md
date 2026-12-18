# 실크송 1.1.33404 · RG DS/Plus 기기 첫 실행 빌드

**개발 테스트판입니다.** 이번 ZIP으로 기기 빌드나 플레이는 실행하지 않았습니다.

1. `Silksong-RGDS-1.1.33404-First-Run.zip`을 풀어 **`Silksong Steam.sh`와 `silksong-steam/`**을 SD 카드의 `roms/ports/`에 함께 복사합니다.
2. `roms/ports/silksong-steam/gamedata/`에 아래 중 **하나만** 넣습니다.
   - **GOG:** 본인 소유 **리눅스 1.1.33404 설치 파일 `.sh`** 하나. 설치 파일은 실행하지 않습니다.
   - **Steam:** 본인 소유 **리눅스 1.1.33404**의 `Hollow Knight Silksong_Data/` 폴더 전체. Steam판에는 GOG식 설치 `.sh`가 없습니다.
3. Wi-Fi를 연결하고 PortMaster에서 **Silksong Steam**을 처음 실행합니다. 기기에서 공식 Unity와 빌드 도구를 받아 해시를 확인한 뒤 변환합니다. 완료 뒤에는 변환을 건너뜁니다. 별도 PC 빌드나 Android 앱 설치는 하지 않습니다.
4. 진행/오류는 `silksong-steam/patchlog.txt`에서, 실행 기록은 `silksong-steam/logs/launch.log`에서 확인합니다.

```text
roms/ports/
├── Silksong Steam.sh
└── silksong-steam/
    ├── gamedata/             소유한 GOG 설치 .sh 또는 Steam Linux 데이터
    ├── setup/                ARM64 변환 도구와 패치 소스
    ├── bin/                  게임 실행기
    ├── .arm64-prepared-v1/   첫 실행 때 생성
    └── userdata/            세이브와 설정 (백업·보존)
```

BananaOS RG DS/Plus 전용 테스트 대상입니다. 첫 빌드를 하려면 SD 여유 공간 약 40GB를 권장합니다. 설치 파일이 4GB를 넘으면 FAT32에 복사할 수 없습니다. 별도 포맷을 하기 전에 먼저 백업하고, 기기가 이미 읽을 수 있는 파일시스템을 사용하세요. RG DS Plus 1GB에서는 변환 작업의 스레드를 제한하지만 성공 여부는 아직 확인되지 않았습니다. 기기에서 메모리 부족이 나면 릴리스의 별도 PC 변환 키트를 사용하세요. PC 키트는 Linux 또는 기존 WSL2가 필요하며 Windows 무설치 빌더는 포함되지 않습니다.

구판을 유지하려면 다른 폴더에 백업하세요. 먼저 빌드한 Steam판에서 이번 판을 다시 생성하려면 `userdata/`를 보존하고, 기존 `.arm64-prepared-v1` 폴더는 다른 위치에 옮긴 뒤 새로 실행합니다. 실패 후 같은 파일이면 다시 실행할 수 있습니다. 원본을 교체했다면 `.silksong-first-run`도 다른 위치로 옮기고 재시도합니다. GOG 1.0.29315와 Windows/macOS 파일은 이 판에서 지원하지 않습니다.

## 테스터
- 패드, 하단 터치·지도, 종료 후 하단 복귀, 방 이동을 확인해 주세요.
- Sea of Sorrow 지역 플레이는 미검증입니다. Linecaster와 미끼 2개 이상을 얻었다면 벤치에서 **하단 문장 탭 → Linecaster → 미끼 변경**으로 아이콘과 실제 장착 상태가 바뀌는지 확인해 주세요. 벤치 밖에서 비활성화되는 건 정상입니다. Seafarer 문장의 추가 슬롯이 겹치지 않는지도 확인해 주세요.
- 문제는 기종·BananaOS 버전·GPU 모드와 `patchlog.txt` 또는 `logs/launch.log`로 알려주세요. 게임 파일과 개인 세이브는 첨부하지 마세요.

게임·DLC·공식 Unity 플레이어·완성 APK/OBB는 포함하지 않습니다. 홈 런처 메모리 정리 OTA도 포함하지 않습니다.
