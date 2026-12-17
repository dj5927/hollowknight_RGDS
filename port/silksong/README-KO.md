# 실크송 PortMaster · RG DS / RG DS Plus

비공식 실험 이식판입니다. 이 빌드에는 실크송 원본이나 Unity의 독점 실행 파일이 없습니다.

1. **PC(리눅스/WSL2)**에서 같은 버전의 소스에 포함된 `tools/pc/prepare-gog.sh`에 보유한 GOG 리눅스 설치기 `.sh` 경로를 전달합니다. 최초 확인 대상은 GOG 1.0.29315입니다.
2. 준비가 끝나면 `Silksong.sh`와 `silksong/`을 ROM SD카드의 기존 `ports/`에 나란히 복사합니다. `silksong/.arm64-prepared-v1/`를 빠뜨리지 마세요. 원본 설치기와 PC 캐시는 복사하지 않습니다.
3. BananaOS PortMaster에서는 **Panfrost**로 먼저 실행하세요. libmali는 문제가 있을 때 게임별로 비교할 대안입니다. 별도 Unity/Mono 런타임 팩은 필요하지 않도록 구성했습니다.
4. 듀얼 화면을 시험할 때 BananaOS의 **PortMaster 게임 패널**을 꺼주세요. 포트를 업데이트할 때 기존 `silksong/userdata/`는 백업하고 보존하세요.

정확한 폴더 구조·설치 도구·검증 범위는 GitHub 저장소 `dj5927/hollowknight_RGDS`의 README를, 수동 PC 준비는 `setup/ENGINE.md`를 참고하세요.
