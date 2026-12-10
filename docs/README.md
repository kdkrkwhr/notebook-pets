# 노트버디 아틀리에 문서

[기능 소개](../README.md) · [English overview](../README.en.md)

이 브랜치의 게임은 Windows용 Unity 플레이어다. 설치와 조작, 로컬 AI 설정은 [Unity 게임 안내](../unity/README.md), 분석 요청과 공책 저장 형식은 [로컬 서비스 안내](../unity/service/README.md)를 참고한다.

| 개발할 부분 | 시작점 |
| --- | --- |
| 그림판, AI 설정, 탄생 확인 | [Unity UI](../unity/Assets/Scripts/UI) |
| 3D 캐릭터, 마당과 방, 이동 | [Unity 월드](../unity/Assets/Scripts/World) |
| 공용 게임 엔진의 탄생 처리 | [게임 API](../engine/game_api.py) |
| Windows 플레이어와 설치 파일 | [빌드 스크립트](../unity/Tools/Build-Windows.ps1) |

## 공용 엔진과 다른 플랫폼 기록

아래는 이 브랜치가 이어받은 엔진·Anna 문서다. 현재 Anna 배포 상태는 [Anna 브랜치의 인계 기록](https://github.com/kdkrkwhr/notebook-pets/blob/release/anna/HANDOFF.md)에서 확인한다.

| 하고 싶은 일 | 시작 문서 |
| --- | --- |
| 공통 코어·멀티 플랫폼 구조와 출시 방향 | [아키텍처](ARCHITECTURE.md) |
| Anna에서 친구 만나기 | [Anna 사용 안내](../anna/README.md) |
| Anna UI·도구 개발 및 테스트 배포 | [Anna 개발·배포](../anna/DEVELOPMENT.md) |
| 분기 당시 Anna 설치 버전·검증 확인 | [Anna 작업 인계 기록](../anna/HANDOFF.md) |
| Anna 기능·저장·리셋·후속 계획 확인 | [Anna 기술 문서](../anna/docs/README.md) |
| Python 엔진·Discord 실행 | [개발 안내](DEVELOPMENT.md) · [English](DEVELOPMENT.en.md) |
| 공통 설정과 실행기 | [설정](CONFIGURATION.md) |
| 에이전트·MCP 연결 | [에이전트 연결](AGENT_INTEGRATION.md) · [런타임 연결](INTEGRATION.md) |
| 로컬 이미지 생성 | [이미지 파이프라인](IMAGES.md) |
| 운영 전 점검·백업 | [점검](OPERATIONS.md) · [백업](BACKUP.md) |
| 테스트·밸런스·앨범 | [하네스](HARNESS.md) · [밸런스](BALANCE_REPORT.md) · [앨범](ALBUM.md) |
| 스크린샷 출처 | [화면 기록](screenshots/README.md) |

## 폴더 기준

- `engine/`, `tools/`, `data/`, `tests/`: 원본 엔진, 실행 도구, 규칙 데이터, 회귀 검사.
- `anna/bundle/`, `anna/executas/`, `anna/tests/`: Anna UI, 게임 도구, 검사.
- `assets/`: 원본 아트·생성 프롬프트·비교 갤러리. 이전 실험도 그림 출처와 재현을 위해 보존한다.
- `anna/releases/`, `anna/reviews/`, `anna/HANDOFF_HISTORY.md`: 배포·심사·설치 검증 이력.
- `anna/archive/`, `docs/archive/`: 현재 절차에서 제외한 과거 계획과 검증 문서.
- `state/`, `artwork/`, `.local/`: 로컬 저장·개인 그림·작업 백업. 정리 대상으로 취급하지 않는다.

과거 문서에 적힌 버전과 검증 결과는 당시 플랫폼 기준이다. Windows Unity 버전은 [플레이어 설정](../unity/ProjectSettings/ProjectSettings.asset)과 [설치 파일 설정](../unity/Tools/Atelier.iss)에서 확인한다.

저장소 루트에서 아래 명령을 실행하면 Unity 안내, 스크린샷, 다른 플랫폼의 과거 문서를 포함해 Markdown의 로컬 링크 대상을 검사한다.

```powershell
python -B -X utf8 tools/check_docs.py
```

초기 계획과 Hermes 운영 매뉴얼은 [과거 문서](archive/README.md), 로컬 그림 실험은 [스타일 비교](STYLE_REVIEW.md)와 [로컬 검증](LOCAL_IMAGE_VALIDATION.md)에 남아 있다.

최근 폴더 이동·삭제 기준과 검증 범위는 [저장소 정리 기록](MAINTENANCE.md)에 남겼다.
