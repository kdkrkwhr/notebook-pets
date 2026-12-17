# 노트버디 아틀리에 던전 직접 탐험 RPG 작업 지시서

> SpecForge · REPO_DOCS · 2026-12-17 KST · `release`의 `a9b65ea`에서 분기한 **feat/playable-dungeon-rpg**

## 1. 목표 (Objective)

여덟 던전을 버디와 직접 걷는 3D 필드로 만든다. 플레이어가 몬스터를 찾아 공격하고, 예고된 공격을 피하고, 마지막 수호자를 쓰러뜨려 상자를 연다. 조작에 따라 승패와 남은 체력이 달라진다. 이 PC에서 바로 검토할 수 있는 별도 Windows 플레이어를 준비한다.

## 2. 근거 (Source-of-Truth Ledger)

| ID | 요구 | 확인 위치와 근거 | 우선순위 |
|---|---|---|---|
| R1 | 직접 이동과 사냥이 기본 | 사용자 2026-12-17 요청 “던전에서도 맵처럼 움직이면서 잡는 RPG”. `unity/Assets/Scripts/UI/DungeonJournalUI.cs:112`의 `BeginRoom`은 현재 자동 이동과 선택을 연결한다. | must |
| R2 | 지역·몸체·장비·입자와 전투 반응 유지 | `unity/Assets/Scripts/World/DungeonAutoExplorer.cs:43`의 `Open`, `unity/Assets/Scripts/World/DungeonGenerator3D.cs:99`의 `Build`, `unity/VILLAGE-AND-ENCOUNTERS.md#Dungeon residents`에 여덟 지역과 두 종류의 적이 있다. | must |
| R3 | 선택, 스탯, HP 이월, 코인·아이템·메모리의 공용 엔진 판정 | `AGENTS.md`의 노트버디 아틀리에 개발 규칙, `engine/engine.py:485`의 입장과 `engine/engine.py:522`의 선택·지급, `engine/dungeons.py:225`의 stage-v1 검증 | must |
| R4 | 재진입과 중복 방지, 일일 제한과 실험 공책 분리 | `unity/service/buddy_adventure.py:318`의 트랜잭션과 영수증, `unity/service/buddy_lab.py`의 `unlock`, `unity/README.md#테스트 공책` 및 직전 사용자 요청 | must |
| R5 | 한국어·영어 실제 설치본과 회귀 검증 | `unity/VILLAGE-AND-ENCOUNTERS.md#Checking a Windows build`, `AGENTS.md`의 검증 규칙. SpecForge 루트 스캔 `--max-depth 2` 결과 C#, Python 3.11 이상, Unity 6000.3.30f1, REPO_DOCS, 미추적 문서 1개 | must |

## 3. 문서 차이와 결정 (Doc Conflicts & Drift)

| 차이 | 문서 | 확인한 동작 | 결정과 근거 |
|---|---|---|---|
| 전투 진행 | `unity/README.md` 성장·탐험 수첩은 자동 이동과 배속을 설명한다. | `DungeonAutoExplorer.Travel`과 `Resolve`가 경로와 판정된 턴을 재생한다. | 12월 17일 사용자 요청에 따라 직접 조작을 기본값으로 하고 기존 자동 탐험을 별도 선택으로 보존한다. 직접 조작 중 배속·건너뛰기는 제공하지 않는다. |
| 이동의 소유권 | `AGENTS.md`에서 마이홈 이동은 CharacterController가 맡는다. | `unity/Assets/Scripts/UI/BirthAdventure.cs`의 `ShowAdventurePanel`이 마이홈을 멈춘다. | 기존 컨트롤러는 그대로 두고 던전 필드에만 독립 좌표와 입력을 부여한다. |
| 대상 브랜치 | 과거 대화는 release-unity를 지칭한다. | 루트 스캔, 현재 `AGENTS.md`와 `VERSION`은 release 0.12.0이다. | 현재 설치본과 동일한 커밋을 기준으로 로컬 기능 브랜치에서 작업한다. |

## 4. 가정 (Assumptions & Unknowns)

| ID | 가정 | 확인 방법과 영향 |
|---|---|---|
| A1 | 직접 조작은 실시간 이동·공격·회피를 포함한다. | 공격하지 않으면 적 HP가 그대로이고 예고에서 벗어나면 피해를 받지 않는지 같은 방에서 재현한다. |
| A2 | 일반 방의 여러 적과 수호자 한 마리를 기존 방 단위로 묶는다. | 각 처치로 출구가 열리는 조건을 확인하고 원래 코인·장비 수량과 비교한다. 새 경제나 포획 시스템은 도입하지 않는다. |
| A3 | 사용자는 즉시 반복 검토할 수 있는 격리된 로컬 시험판이 필요하다. | 일반 설치본·공책의 변경 없이 전용 바로 가기에서 실험 공책을 열고 입장과 재입장을 확인한다. |

## 5. 범위 (Scope)

- 지도·마을 포탈 공통 입구에서 기본 직접 조작과 기존 자동 탐험을 선택한다. 이동은 WASD 또는 방향키, 기본 공격은 Space 또는 왼쪽 클릭, 회피는 Shift, 범위기는 Q, 상호작용은 F, 일시정지는 Esc와 화면 버튼으로 한다. 입력과 화면 안내를 함께 제공한다.
- 각 지역의 전투방, 회복방이 있는 경우 샘, 수호자와 상자를 필드에 배치한다. 벽·장애물을 넘을 수 없고 출구는 조건을 충족해야 열린다. 경고 영역, 체력, 기술 재사용 시간, 남은 목표와 필드 지도를 보여 준다.
- 범위 밖은 일반 공책 편집, 다른 플랫폼 게임 변경, 버전 인상, 공개 릴리스와 스토어 배포다.

## 6. 대상 파일 (Target Files)

| 경로 | 작업 | 목적 | 요구 |
|---|---|---|---|
| [NEW] `specs/2026-12-17-playable-dungeon-rpg.md` | CREATE | 지시서 | R1–R5 |
| [NEW] `engine/dungeon_field.py` | CREATE | 정수 좌표 필드와 입력 재현, HP·행동·완료 조건 | R1,R3 |
| `engine/engine.py`, `engine/dungeons.py`, `engine/game_api.py` | MODIFY | 기존 선택·정산 재사용, 필드 상태 검증, 실행 컨텍스트 | R3,R4 |
| `unity/service/buddy_adventure.py`, `unity/service/buddy_locale.py` | MODIFY | 방 토큰과 기록, 영수증과 번역 | R3,R4 |
| `unity/Assets/Scripts/Runtime/AdventureState.cs`, `unity/Assets/Scripts/Runtime/GameBridge.cs` | MODIFY | 요청과 응답 필드 | R3 |
| `unity/Assets/Scripts/UI/BirthAdventure.cs`, `unity/Assets/Scripts/UI/DungeonJournalUI.cs` | MODIFY | 기본 모드 전환과 저장·재시도 | R1,R4 |
| [NEW] `unity/Assets/Scripts/UI/DungeonFieldUI.cs` | CREATE | 조작 HUD, 일시정지, 미니맵, 출구 | R1,R5 |
| `unity/Assets/Scripts/World/DungeonAutoExplorer.cs`, `unity/Assets/Scripts/World/DungeonGenerator3D.cs` | MODIFY | 기존 카메라·시각 생성기와 수명 주기 공유 | R2 |
| [NEW] `unity/Assets/Scripts/World/DungeonField.cs` | CREATE | 실시간 입력 예측, 정수 틱과 충돌 | R1,R3 |
| [NEW] `unity/Assets/Scripts/World/DungeonFieldStage.cs` | CREATE | 필드 메시, 지역 장식, 표식과 조명 | R2 |
| [NEW] `unity/Assets/Scripts/World/DungeonFieldExplorer.cs` | CREATE | 카메라, 버디, 적과 전투 연출 | R1,R2 |
| `unity/Assets/Scripts/UI/BirthVillageProbe.cs` | MODIFY | 마을 설치본 검사의 기존 Skip 시나리오에서 자동 탐험을 명시적으로 선택 | R5 |
| `unity/Assets/Scripts/UI/BirthSmokeProbe.cs`, `unity/Tools/Smoke-Adventure.py`, `unity/Tools/Smoke-Expeditions.py` | MODIFY | 읽기 전용 관찰, 기존 자동 경로 명시 선택 | R5 |
| [NEW] `tests/test_dungeon_field.py` | CREATE | 직접 조작 규칙과 공용 정산 회귀 | R3 |
| [NEW] `unity/service/tests/test_dungeon_field.py` | CREATE | 이전 공책, 요청 재전송, 보상·재실행 | R4 |
| [NEW] `unity/Assets/Scripts/World/DungeonFieldChecks.cs` | CREATE | PlayMode에서 실제 필드, 입력, 효과, 해제 | R2,R5 |
| [NEW] `unity/Tools/Smoke-DungeonField.py` | CREATE | 설치본 키 입력과 한·영 플레이, 검증 화면 | R1,R4,R5 |
| `README.md`, `README.ko.md`, `unity/README.md`, `unity/VILLAGE-AND-ENCOUNTERS.md` | MODIFY | 최신 조작과 검사 안내 | R5 |
| [NEW] `docs/DUNGEON_FIELD_REPORT.md` | CREATE | 실측 결과, 경계와 사용법 | R5 |
| [NEW] `unity/Captures/dungeon-field/ko-hunt.png`, [NEW] `unity/Captures/dungeon-field/en-guardian.png` | CREATE | 별도 공책의 실제 플레이 화면 | R5 |

새 C# 파일에 대응하는 메타데이터는 Unity 에디터가 만든 원본만 동반한다. 생성되는 빌드·로그·검사용 공책은 버전 관리 외부에 둔다.

## 7. 구현 순서 (Implementation Steps)

1. **공용 판정 R3·R4** — `engine`과 `unity/service`에서 기존 입장과 이벤트 처리를 공유한다. 방 토큰으로 경로를 한 번 고정한다. 이동·공격·회피·상호작용 입력을 제한된 길이로 기록한다. Python이 고정 시간 간격으로 재현하고 이탈 시 체크포인트, 전멸 또는 상호작용 성공 시 기존 정산을 저장한다. 받은 HP나 클리어 선언을 신뢰하지 않는다. 중복·오래된 요청을 단위 테스트한다.
2. **필드 R1·R2** — `DungeonField`의 정수 좌표 예측과 공용 규칙을 비교한다. `DungeonFieldStage`와 `DungeonFieldExplorer`에서 버디, 기존 적 모델, 지역 지형, 추격·경고·타격과 출구를 하나의 카메라에 그린다. 화면을 닫으면 오브젝트와 이펙트를 해제한다.
3. **조작 R1·R4·R5** — `DungeonJournalUI`와 `DungeonFieldUI`를 연결한다. 새 방에서만 선택지를 제시한다. 저장한 방은 위치, 적, HP와 기술 재사용 시간을 복원한다. 다음 방 입장 실패 시 재시도와 귀환을 제공한다. 포커스가 사라지면 상호작용을 멈춘다.
4. **검증과 전달 R5** — 자동 재생 회귀와 직접 플레이를 따로 확인한다. 새로 빌드한 Windows 번들을 격리 설치하고 전용 테스트 공책과 바로 가기를 준비한다.

## 8. 안전 규칙 (Guardrails)

- Never hand-edit dependency lockfiles. Regenerate them with the project's package manager instead.
- Treat binary and generated assets as read-only unless the task explicitly targets them.
- Prefer additive changes; do not delete or rewrite files outside the task's stated scope.
- Binary assets detected (.dll x10789, .png x7537, .mat x681, .asset x472, .prefab x445, .obj x393): do not patch them; regenerate or replace through their source tool.
- Unity project: never edit .unity, .prefab, .mat, .asset, or .meta YAML files directly. Serialized YAML carries fileIDs/guids that corrupt the project when hand-patched.
- Implement behaviour through runtime C# scripts injected or attached at runtime (e.g. a bootstrap component under unity/Assets/Scripts) instead of editing scene or prefab YAML.
- Scenes, prefabs, and materials should only be changed through the Unity Editor or a dedicated Editor script.
- Respect .meta files: they must stay paired 1:1 with their assets; never delete or regenerate them by hand.
- Protected patterns: `*.unity`, `*.prefab`, `*.mat`, `*.asset`, `*.meta` (read-only)
- Lockfiles: `anna/package-lock.json`, `tests/pyodide/package-lock.json`, `unity/Packages/packages-lock.json` (read-only)

## 9. 검증 (Verification)

작업 디렉터리는 모두 저장소 루트다. `Unity`는 6000.3.30f1 실행 파일이며 실제 시험판 경로를 `$player`에 지정한다. 출력 폴더는 실행마다 새로 만든다.

| 명령 | 기대 결과 |
|---|---|
| `python -m unittest discover -s tests -v` | 0 종료, 필드 규칙과 기존 던전 테스트 통과 |
| `python -m unittest discover -s unity/service/tests -v` | 번들 실행 파일을 설정하고 SQLite·격리·재시도 통과 |
| `python -m unittest discover -s unity/Tools/tests -v`, `python tools/check_docs.py` | 도구 테스트와 문서 경로 정상 |
| `Unity -batchmode -nographics -quit -projectPath unity -logFile -` | 종료 0, error CS 0건 |
| `Unity -batchmode -force-d3d11 -projectPath unity -executeMethod NoteBuddy.UnityGame.DungeonFieldChecks.Run -logFile field.log` | 직접 조작 PlayMode 통과. 같은 형식으로 VillageChecks, HideoutMovementChecks, DungeonEncounterChecks, WildEncounterChecks도 각각 통과 |
| `Unity -batchmode -nographics -quit -projectPath unity -executeMethod BuildPipelineWin64.Build -logFile build.log` | Windows x64 빌드 성공 |
| `python unity/Tools/Verify-Bundle.py --player "$player"` | 빌드·설치본 각각 통과 |
| `python unity/Tools/Smoke-DungeonField.py --player "$player" --out unity/Artifacts/field-play` | 실제 키 입력으로 한국어·영어 탐험 성공과 캡처 |
| `python unity/Tools/Smoke-Adventure.py --player "$player" --out unity/Artifacts/field-lab` | 자동 탐험 8종 성공 |
| `python unity/Tools/Smoke-Expeditions.py --player "$player" --out unity/Artifacts/field-expeditions` | 경로와 장비 재실행 통과 |
| `python unity/Tools/Smoke-VillageRelease.py --player "$player" --out unity/Artifacts/field-village` | 양 언어 마을 회귀 통과 |

## 10. 완료 조건 (Done Criteria)

- [x] R1. 새 지도에서 직접 조작이 기본이다. 이동하면 버디와 카메라가 따라가고 공격이 없으면 자동 처치되지 않는다. 공격 범위, 회피, 재사용 시간과 장애물에 따라 결과가 달라진다.
- [x] R2. 여덟 지역의 일반 적과 수호자를 확인한다. 살아 있는 적을 두고 출구를 사용하거나 거리가 먼 상자를 열 수 없다. 일시정지 중 피해와 이동이 없다.
- [x] R3. 조작 기록을 공용 엔진에서 재현해 HP와 승패를 일치시킨다. 패배에 수호자 보상을 주지 않고, 승리 재전송에도 코인과 장비를 한 번 지급한다.
- [x] R4. 전투 중 마이홈으로 돌아간 뒤 재실행해 같은 방을 이어 간다. 이동과 귀환에 추가 에너지가 들지 않는다. 일반 공책의 발견·소모 규칙과 실험 공책의 반복 입장을 각각 확인한다.
- [x] R5. 위 검사들의 통과·실패·미실행과 건수를 기록한다. 설치본 두 언어의 HUD와 기존 자동 재생의 일시정지·배속·건너뛰기를 확인한다. 엔진 소유 파일을 직접 편집하지 않는다.

## 11. 전달 메모 (Handoff Notes)

설치본 검증 중 기존 마을 검사가 자동 재생을 전제하고 Skip을 호출하는 것을 확인했다. 마을 검사만 자동 모드를 명시하고, 직접 조작은 별도 입력 검사에서 확인한다. PC 검토 바로 가기는 -notebuddy-dungeon-lab 옵션을 사용해 전용 공책에서 던전 지도를 연다.

명시적 승인을 더 받아야 하는 외부 배포는 이번 작업에 없다. 검토할 때는 입력 재현, 이벤트 비용의 중복 차감 여부와 출구에서의 보상 저장을 먼저 본다. SpecForge 점수와 실제 게임 검증은 분리해서 보고한다.
