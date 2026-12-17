# 실크송 하단화면 이식 소스

SilksongAndroid의 지도, 인벤토리, 장비, 임무, 일지 화면을 그대로 사용한다.
게임 코드·폰트·스프라이트는 사용자가 보유한 PC 게임에서 읽고, 이 패키지에 포함하지 않는다.
원본 프로젝트는 MIT이며, 원본 커밋은 b15d4a32948c301de4f802bd1cd5c5ebe583b771이다.

## 실행 구조

- 상단은 PortMaster Unity의 기본 SDL/KMSDRM 화면이다. 하단 모듈은 SDL이 소유한 DRM FD만 빌린다.
- BananaOS가 하단 화면을 맡는 DRM 임대가 있으면 모듈은 작동하지 않는다. 확실한 다른 DSI 단자가 없거나 상단 CRTC와 겹칠 때도 시작하지 않는다.
- 하단 화면은 독립된 Unity Canvas/카메라를 사용한다. 비동기 읽기가 가능할 때 기본 20 FPS, 아니면 8 FPS로 하단 전송만 제한한다. 상단의 게임 HUD는 항상 유지한다.
- 터치는 커널이 지정한 하단 멀티터치 장치만 읽는다. 상단 터치나 게임패드 설정은 바꾸지 않는다.
- 이 구현은 Linux를 위한 새 전송 경로다. Android 원본의 Unity 보조 Display 직접 출력과 같지 않다.

## 로컬 빌드

정품 PC 게임의 Silksong_Data와 그 게임 버전에 맞는 Mono donor Managed가 있어야 한다.
원본 데이터를 수정하지 말고 빌드 전용 경로로 결과를 받는다.

```sh
python3 managed/prepare.py --verify-git \
  --engine-managed /private/unity-donor/Managed \
  --compiler 'dotnet /path/to/Roslyn/bincore/csc.dll' \
  /local/SilksongAndroid /local/Silksong_Data /local/silksong-dual-build
```

실제 game data를 패키징하는 변환기의 작업본에 결과 JSON 두 개를 넣고, SilksongDualScreen.dll을
게임 Managed에 추가한다(PortMaster Unity의 옵션: --managed-file). 원본 JSON의 기존 항목은 남는다.
호스트 쪽에서는 native/silk_panel.c를 SDL2/libdrm/pthreads와 함께 링크하고 헤더의 세 메인스레드
함수를 호출한다. Mono __Internal로 네 데이터 함수(open/frame/poll/close)를 내보낸다.
별도 Linux 패키지로 배포하거나 펌웨어 업데이트 파일로 만들지는 않는다.

## 검증

```sh
sh tests/run.sh
```

SDL 더미 렌더링의 프레임 방향 및 바이트, 터치 정규화·멀티터치·오버플로 복구, 임대 중 비활성화,
DSI-1/DSI-3와 상단/HDMI/사용 중 CRTC 제외, Unity 시작 JSON 패치의 반복성과 충돌 처리까지
검증했다. 실제 게임 실행과 RG DS/Plus의 화면·터치·성능은 기기 테스트 전이다.
