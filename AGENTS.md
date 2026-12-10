# 노트버디 아틀리에 개발 규칙

- `release-unity`는 Windows용 NoteBuddy Atelier 배포 브랜치다. 이 브랜치의 기능 브랜치와 PR도 Unity 프로젝트를 대상으로 한다. 한국어로 답한다.
- 플레이어 코드·리소스·프로젝트 설정은 `unity/`에 있고, `engine/`과 `data/`는 플랫폼들이 함께 쓰는 게임 규칙과 데이터다. 탄생 처리는 `engine/game_api.py`의 명시적 실행 컨텍스트를 사용한다. 모델은 버디의 3D 형태와 초기 제안을 제공하고, 공용 엔진이 게임 상태를 결정한다.
- 그림 분석은 사용자가 요청할 때 저장된 활성 CLI로 실행한다. 그림 불러오기, 설정 저장, 탄생 확정, 이동과 재실행은 로컬에서 처리한다. 분석이 끝난 그림과 기존 버디의 원본, 3D 도안, 저장 위치를 보존한다.
- Windows 기능 변경은 관련 테스트를 실행하고 설치된 플레이어에서 확인한다. 저장 복구와 실제 플레이 검증에는 별도 테스트 프로필을 사용한다. 검증·패키징 방법은 [Unity 안내](unity/README.md)와 [로컬 서비스 안내](unity/service/README.md)를 따른다.
- Unity 플레이어 버전은 `unity/ProjectSettings/ProjectSettings.asset`의 `bundleVersion`, 설치 버전은 `unity/Tools/Atelier.iss`의 `AppVersion`이다. 두 값을 함께 관리한다. 루트 `VERSION`은 기존 공용 엔진 백업 도구가 읽는 버전이다.
- Unity 소스와 `.meta`, 프로젝트 설정, 패키지 잠금 파일을 함께 커밋한다. 설치 파일과 중간 빌드 결과는 `unity/Artifacts/`, `unity/Builds/`에 둔다.
- 버디의 이동 좌표는 경로와 저장이 공유한다. 회전·점프·탄성은 [버디 프리팹](unity/Assets/Resources/RecipeBuddy.prefab)의 시각 자식에 적용하고, 바닥 그림자는 이동 부모 아래에서 실제 지면 높이와 점프 높이를 따른다. 미리보기와 아지트는 같은 생성기를 사용한다.
- 공책 초기화는 사용자가 확인한 뒤에만 수행한다. 복구 가능한 백업을 먼저 기록하고 활성 AI 설정을 이어간다. 자동 초기화 백업은 최신 3개를 보관하며 보관 한도와 복구 테스트에는 별도 공책을 사용한다.
- Anna, 웹, Android, 기존 데스크톱 및 Python 배포는 각 플랫폼 브랜치의 절차를 따른다. Unity 변경에 대한 요청이 다른 플랫폼으로의 배포, 심사 제출 또는 스토어 공개 권한까지 부여하지 않는다. Anna 개발·배포 이력은 [해당 브랜치의 지침](https://github.com/kdkrkwhr/notebook-pets/blob/release/AGENTS.md)에서 확인한다.
