# NoteBuddy Atelier × SpecForge Windows 검증 기록

2026년 12월 12일에 Unity 6000.3.30f1과 Windows x64에서 검사했다. [게임 사용법](unity/README.md#버디에게-개발-지시서-맡기기)과 [서비스 계약](unity/service/README.md#specforge)에 설정, 실행 조건, 제한과 재현 명령이 있다.

## 통합 범위

- `release-unity`와 `v0.7.0`의 커밋은 `edbedf4`다. `feat/unity-visual-polish`의 `8e92003`까지 7개 커밋에 U1~U5가 있고, 그 위 `feat/diorama-visual-polish`의 `3ae48ab`까지 6개 커밋에 D1~D5가 있다. 이 순서를 유지해 별도 작업 트리의 `feat/atelier-specforge`에서 개발했다.
- [SpecForge v0.1.2](https://github.com/kdkrkwhr/specforge/tree/b07b7f3405195641400db6a510d3079248adde7b)의 스캐너와 검증 규칙을 [서비스 모듈](unity/service/specforge.py)로 옮겼다. 원본 테스트 39건을 확인했다. 실행 시 참조 저장소의 코드를 내려받지 않는다.
- 먼저 `e6177f7`에서 작성, 검증, 양면 공책, 저장과 폴더 열기를 확인했다. 이후 별도 승인, 실행, 이동 연출, 지갑과 결과 재열기를 검증했다. 게임 버전과 배포 브랜치를 유지했다. Agent Hub와 Steam은 작업 범위에 포함하지 않았다.

## 사용자 흐름

[설치본 검사](unity/Tools/Smoke-SpecForge.py)는 전용 Windows 데스크톱과 별도의 공책을 사용했다. 각 언어와 에디터 실행마다 새 임시 Git 저장소에 `calc.py`와 `tests/test_add.py`를 만들었다. 실제 Codex CLI 0.177.1로 덧셈 함수를 고치도록 요청했다.

| 동작 | 확인 결과 |
| --- | --- |
| 설정과 재시작 | 한국어와 영어에서 대상 프로젝트, 사용자 지정 저장 위치와 CLI 선택을 유지했다. |
| 작성과 검토 | 책상에 도착해 작성하고 카메라 앞으로 이동했다. 검증 도장, 수정 대상, 참고 파일과 원문을 확인하고 오른쪽 페이지를 끝까지 스크롤했다. |
| 저장과 폴더 열기 | 날짜와 제목으로 만든 Markdown의 바이트가 원문과 일치했다. 탐색기가 지정한 폴더를 열었다. 생성·저장·승인 취소 뒤 대상 Git 상태가 깨끗했다. |
| 실행과 보고 | 실제 프로젝트, CLI 경로, 검사 명령과 원문을 확인하고 다시 승인했다. 작업대에서 제작한 뒤 앞으로 돌아왔다. `git diff --numstat`의 `calc.py` 1줄 추가·1줄 삭제와 공책 표시가 일치했다. 격리된 복사본에서 `python -m unittest discover -s tests -v`가 종료 코드 0으로 통과했다. |
| 정산과 재열기 | 각 공책에 40코인과 24 XP를 한 차례 지급했다. 닫으면 원래 구역과 위치로 돌아갔다. 재시작 후 언어별 15회씩 열어도 실행 기록과 지갑이 같았고 추가 실행 버튼이 없었다. |

실험 모드를 끈 별도 일반 공책에서도 한국어와 영어로 오류 흐름을 확인했다. 검사용 고정 지시서에 존재하지 않는 심볼을 넣자 실행이 차단됐고 원문은 기본 `.specs`에 저장됐다. 검증을 통과한 지시서에 미설치 CLI를 선택하면 설치 안내를 보여 주고 소스와 지갑을 유지했다.

지시서가 검증을 통과해도 별도의 사용자 승인이 필요하다. 승인 유효 시간은 5분이다. 원문이나 경로, 파일, CLI가 달라지면 실행을 멈춘다. 프로젝트의 소스 파일은 사용자가 승인한 대상과 참조에 한해 구현 요청에 보낸다. 로컬 서비스가 제안의 범위와 검사 결과를 확인한 뒤 대상 파일에 적용한다. 공백 검사만 지원되는 경우 테스트 미실행을 명시한다.

## 회귀 검사

| 명령 또는 검사 | 결과 |
| --- | --- |
| `python -B -X utf8 tools/check_docs.py` | 누락 0 |
| `node unity/service/export_catalog.mjs --check` | 종료 0 |
| `python -m unittest discover -s tests -p "test_*.py" -v` | 259건 통과 |
| `python -m unittest discover -s unity/service/tests -v` | 114건 통과 |
| `python -m unittest discover -s unity/Tools/tests -v` | 9건 통과 |
| `BUDDY_SERVICE_TEST_EXE`를 설치본 서비스로 지정한 서비스 테스트 | 114건 재통과. 하위 프로세스 검사가 설치된 실행 파일을 사용했다. |
| `tools/release-windows.ps1`과 `Verify-Bundle.py` | 프로젝트 빌드와 격리 설치 후 모두 통과. 같은 빌드 파일에 별도 설치 ID·경로를 적용해 검사했다. |
| Unity 에디터 PlayMode와 Windows 빌드 | C# 오류 0건, C# 경고 0건 |
| `HideoutMovementChecks`, `SegmentMotionChecks`, `VillageChecks`, `DungeonEncounterChecks`, `WildEncounterChecks`, `AtelierPolishChecks`, `AtelierArtChecks` | 7개 진입점 통과 |
| 설치된 플레이어 | 마을, 첫 실행 안내, 언어, 수집품, 모험, 오디오, HUD 사진, 꾸미기와 수첩 60회 반복 검사 통과. 기본 모드의 그림·사진 입력 경로에서 양 언어의 올리버 의뢰 3종, 중복 정산 차단과 가구 구매도 확인했다. |

테스트는 저장 폴더가 프로젝트 상위에 있는 경우, Windows 정션과 하드링크, 새 파일과 기존 파일의 구분, 파일 충돌, 비밀 정보 제외, 경고와 승인 취소, 실행 환경과 대상 변경, 동시 요청, 실패·시간 초과와 부분 쓰기 복구를 포함한다. 검증용 CLI 호출은 임시 Git 프로젝트에서만 진행했다.

## 확인 범위와 로컬 자료

- Claude Code는 이 PC에 설치되어 있지 않았다. 두 CLI 계약과 실패 처리는 테스트용 프로세스로 확인했고 실제 모델 왕복은 Codex에서 확인했다.
- 분리된 데스크톱에서 `Smoke-Home.py`의 실제 마우스 입력이 거부됐다. 창 메시지로 재시도했으나 3D 가구의 목표 좌표를 전달하지 못했다. 물리 드래그와 네이티브 바탕화면 클릭 전달은 미확인이다. 별도의 가구 저장·회전·이동 경로 검사를 이 항목의 통과로 계산하지 않았다.
- 반복 측정에서 오브젝트와 렌더링 리소스 수가 유지돼도 프로세스의 커밋 메모리는 변동했다. 결과 재열기 5회에서 15회까지 한국어는 816.2에서 819.1 MiB, 영어는 716.2에서 779.4 MiB로 바뀌었다. 기존 메모리 증가 문제가 해결됐다고 판단하지 않았다.
- 검증 PC의 `unity/Artifacts/SpecForge/Verification.html`에서 실제 장면과 로그를 확인할 수 있다. 캡처, 공책, 설치 파일과 실행 기록은 Git에 포함하지 않았다. 설치본 캡처는 `player-D/ko/frames`와 `player-D/en/frames`, 에디터 캡처는 `editor-D`에 있다. 일반 공책의 경고와 설치 안내는 `review-D`에서 확인할 수 있다.
