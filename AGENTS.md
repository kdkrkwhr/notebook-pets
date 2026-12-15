# 노트버디 아틀리에 개발 규칙

- `release`는 Windows용 NoteBuddy Atelier의 기본 브랜치이자 배포 브랜치다. 플랫폼 지정이 없는 개발 요청은 이 브랜치에서 진행한다. 이 브랜치의 기능 브랜치와 PR도 Unity 프로젝트를 대상으로 한다. 한국어로 답한다.
- 플레이어 코드·리소스·프로젝트 설정은 `unity/`에 있고, `engine/`과 `data/`는 플랫폼들이 함께 쓰는 게임 규칙과 데이터다. 탄생 처리는 `engine/game_api.py`의 명시적 실행 컨텍스트를 사용한다. Unity는 그림으로부터 3D 형태와 초기 종족·속성을 제안하고, 공용 엔진이 게임 상태를 결정한다.
- Windows 플레이어의 표시 언어는 영어와 한국어다. 게임 요청에 `language`를 전달하고 번역은 화면 표시와 새 AI 응답에 적용한다. 버디 이름·그림·기존 대화·보상 ID는 보존한다. 새 화면은 두 언어의 실제 설치본에서 확인한다.
- 새 공책은 기본 모드로 시작한다. 기본 모드는 버전이 지정된 로컬 매퍼로 원본의 색과 실루엣을 SD 카탈로그에 맞춘다. AI 모드는 활성 Claude Code 또는 Codex에 원본과 색상 힌트를 보내며 신규 분석이 실패하면 기본 도안을 저장한다. 도안 출처와 매퍼 버전을 기록한다. 두 모드 모두 체형별 공통 소켓과 선언된 파츠만 사용하고 종족을 되돌리면 저장된 원안을 복원한다. 특정 그림을 판별하는 예외를 만들지 않는다. 이전의 미확정 도안은 명시적인 다시 그리기로 교체하며 탄생 확정·저장 복구·이동·재실행에는 AI를 호출하지 않는다. 기존 그림·버디와 성장 기록을 보존한다.
- Windows 기능 변경은 관련 테스트를 실행하고 설치된 플레이어에서 확인한다. 저장 복구와 실제 플레이 검증에는 별도 테스트 프로필을 사용한다. 검증·패키징 방법은 [Unity 안내](unity/README.md)와 [로컬 서비스 안내](unity/service/README.md)를 따른다.
- `release`의 루트 `VERSION`이 Windows 배포 버전이다. `BuildPipelineWin64.Build`와 Inno Setup이 이 값을 플레이어와 설치 파일에 적용하고 GitHub 릴리스는 `v{VERSION}`을 쓴다. 기존 공책의 스키마 버전은 별도로 관리한다.
- Unity 소스와 `.meta`, 프로젝트 설정, 패키지 잠금 파일을 함께 커밋한다. 플레이어는 `unity/Builds/Win64/`, 서비스와 로그는 `unity/Artifacts/`, 배포용 설치 파일과 체크섬은 `dist/`에 생성한다.
- 버디의 이동 좌표는 경로와 저장이 공유한다. 회전·점프·탄성은 [버디 프리팹](unity/Assets/Resources/RecipeBuddy.prefab)의 시각 자식에 적용하고, 바닥 그림자는 이동 부모 아래에서 실제 지면 높이와 점프 높이를 따른다. 미리보기와 아지트는 같은 생성기를 사용한다.
- 실제 URP 렌더러와 투명 바탕화면을 패키징한 설치본에서 확인한다. 방향키·WASD 입력은 마이홈 조작 상태에서 CharacterController로만 갱신한다. 이동 검사 진입점은 `NoteBuddy.UnityGame.HideoutMovementChecks.Run`이다.
- 마디를 조립할 때 도안의 원래 파츠, 얼굴과 착용 소켓을 함께 보존한다. 마디 모션 변경 시 Unity 배치 플레이 모드의 `-executeMethod NoteBuddy.UnityGame.SegmentMotionChecks.Run`으로 정면·위상·추종 지연·바닥 높이·단일 몸체를 검증한다.
- 공책 초기화는 사용자가 확인한 뒤에만 수행한다. 복구 가능한 백업을 먼저 기록하고 활성 AI 설정을 이어간다. 일반 자동 백업과 초기화 직전 백업을 합쳐 최대 3개를 보관하며 보관 한도와 복구 테스트에는 별도 공책을 사용한다.
- 돌봄의 보상·거절·쿨타임은 공용 Python 엔진이 결정한다. 입력 한 건의 요청 ID를 재사용하고, AI 대화는 명시적인 전송에서만 실행한다. 아지트와 바탕화면은 하나의 버디와 공책을 공유한다.
- 바탕화면 전용 이동은 아지트 저장 좌표와 분리한다. 에디터에서는 Game 뷰를 사용하고, Windows 플레이어에서는 투명 영역의 클릭 전달과 원래 창의 복귀를 확인한다.
- 진화 조건·방 선택·전투·지역 보상은 공용 엔진의 판정을 저장한다. Unity는 기록된 단계·속성과 원본 도안으로 외형을 복원하고 저장된 전투 턴을 재생한다. 배속·일시정지·건너뛰기와 앨범 회전은 게임 보상을 변경하지 않는다.
- 진화 조건 채우기와 즉시 던전 입장은 전용 실험 공책에서 검증한다. 일반 공책과 실험 공책의 SQLite 경계, 이전 버전의 탄생 기록, 진화 후 과거 앨범의 속성과 부여된 보상의 재전송을 함께 테스트한다.
- 도감 미리보기는 저장하지 않는다. 확정된 착용·구매와 일일 보상은 요청 ID로 한 번만 적용하고, 산책 이야기의 이어보기는 저장된 선택 토큰을 사용한다. 장착 위치는 실제 도안의 관절에 맞추고 오라는 모든 도안에서 허용한다.
- 루트에서 `./tools/release-windows.ps1`로 Windows 설치본을 만든다. `Verify-Bundle.py`로 x64 서비스, 한글 장경로의 공책, 복구를 확인한다. 설치 후 같은 검사를 반복하고 `Smoke-Collection.py`로 재실행과 보상 저장을 확인한다. GitHub 게시를 요청받으면 `-Publish`로 검증한 커밋의 설치 파일과 SHA-256을 배포한다.
- Unity의 3D 자유 배치는 공용 가구 카탈로그·구매 규칙과 Unity 전용 격자를 쓴다. 버디 ID, 공책 ID, 배치 리비전을 확인하고 구매·배치를 같은 공책에서 검증한다. 액자와 대사 보관에서 실제 그림·게임·대화 기록을 읽는다.
- 신규 안내와 복구 테스트에는 전용 프로필을 쓴다. 설치된 `NoteBuddy Atelier.exe`에 `Verify-Bundle.py`, `Smoke-Home.py`, `Smoke-Onboarding.py`를 실행하고 네이티브 오버레이의 클릭 전달과 마이홈 복귀를 점검한다. 설치·검사 명령은 [빌드 가이드](unity/README.md#빌드)를 따른다.
- Anna와 Python CLI는 `release-anna`, 웹과 GitHub Pages는 `release-web`, Android는 `release-android`에서 관리한다. 기존 NoteBuddy Desktop은 `archive/2026-12-15/release-desktop` 태그에 보관한다. Unity 변경에 대한 요청이 다른 플랫폼의 배포, 심사 제출 또는 스토어 공개 권한까지 부여하지 않는다. Anna 개발·배포 이력은 [Anna 지침](https://github.com/kdkrkwhr/notebook-pets/blob/release-anna/AGENTS.md)에서 확인한다.
- GitHub Actions 수동 실행 메뉴를 유지하기 위해 기본 브랜치에도 `anna.yml`, `ci.yml`, `pypi.yml`을 둔다. 이 세 워크플로를 수동 실행할 때는 `release-anna`를 선택한다. Python 패키지 발행은 이 브랜치에서 `publish`를 명시적으로 선택할 때만 허용한다.

- For Unity reference likeness changes, compare the original, previous build and real turntable views of both a drawing and a photograph. Keep older confirmed appearances stable and upgrade older drafts only on an explicit redraw.

- The village uses the existing yard save coordinates. Preserve the original room, yard, housing mask and bridge. Before a Windows release, check the gate, village routes and the elevated portal with an isolated notebook. Combat actors and encounter effects replay authoritative Python outcomes.

- For the village, dungeon and wild encounters, run the four batch play-mode checks and the Korean/English packaged-player smoke test listed in the [village and encounter guide](unity/VILLAGE-AND-ENCOUNTERS.md#checking-a-windows-build). Use an isolated notebook.

- Wild encounters use the original species and element PNG from `assets/starters-v1`. Preserve the full set of 72 identities. Run the source-hash, geometry and battle playback checks in `WildEncounterChecks.Run` after changing their appearance.

- 업무 평가·촌장 팁·상점은 공책의 `companion.core.coins`를 공유한다. 모델은 업무 텍스트만 작성하고 Python이 실행 시간·경험치·지급액을 결정한다. 새 업무·상점 변경은 동시 요청·재실행 및 한국어/영어 임시 공책의 `Smoke-VillageRelease.py`로 검증한다.

- Publish current player captures with each HUD release. Both English READMEs use English UI captures. Run `python unity/Tools/Smoke-HudPhoto.py --player "<player.exe>" --out "<captures>"` on Windows for English and Korean with a disposable notebook on a private desktop. Compare creek, workshop and square at 1920×1080 with the batch D3D11 method `NoteBuddy.UnityGame.AtelierArtChecks.Run`, flag `-notebuddy-art-check`, and isolated directories in `NOTEBUDDY_UNITY_STORE` and `NOTEBUDDY_ART_OUTPUT`.
