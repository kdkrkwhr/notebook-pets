# 노트버디 아틀리에 0.10.0 생활과 교감 개발 지시서

SpecForge · REPO_DOCS · 자율 실행 목표 · 2026-12-14 · Windows release-unity · 출발점 de6eb39

## 1. 목표

사용자가 선택한 공책에서 버디가 스스로 하루를 보내고 주인과 놀며 마을과 집에서 겪은 일을 사진과 함께 회상할 수 있게 한다. 기존 진행은 그대로 이어진다. 모든 생활 기능과 대화는 오프라인 기본 모드에서 실행한다.

### 근거 장부 (Source-of-Truth Ledger)

| ID | 필수 결과 | 근거와 관찰 |
|---|---|---|
| R0 | 이 PC의 설치본과 개발 환경을 최신화한다 | 사용자 승인 2026-12-14 ‘이것들 반영’ 및 전 단계 제안. 설치 프로그램 등록 및 globalgamemanagers에서 0.7.0, 개발 출력은 0.8.0. `VERSION`과 공개 태그 v0.9.0은 de6eb39. |
| R1 | 가구 이용, 산책, 독서, 창밖 보기, 잠들기 | `unity/Assets/Scripts/World/HideoutWorld.cs:955`의 15초 배회, `unity/Assets/Scripts/UI/BirthScreen.cs:190`의 입력 조건, `engine/home.py:13`의 휴식·호기심 태그 |
| R2 | 테마 7종 모두 입체 상호작용, 도장 수집 | `unity/README.md`의 공책에 따라 달라지는 풍경, `unity/Assets/Resources/NotebookThemes.json`의 ID. 사용자의 눈사람·별똥별·나비 제안 승인 |
| R3 | 먼저 인사하고 유대감과 컨디션에 따라 말과 행동이 달라진다 | `unity/Assets/Scripts/Runtime/GameBridge.cs:34`의 care 상태, `AGENTS.md`의 명시적인 전송에서만 AI 대화 실행 원칙 |
| R4 | 네 주민의 일과, 영업시간, 축제, 특별 의뢰 | `unity/VILLAGE-AND-ENCOUNTERS.md`의 Village directory와 Work and the village shops, `engine/village_affinity.py:33`의 earn |
| R5 | 날짜별 1인칭 일기와 사진이 재실행 후 유지된다 | `unity/README.md`의 방 꾸미기와 추억 노트, `unity/Assets/Scripts/World/PhotoCaptureMode.cs:164`의 사진 저장, `unity/service/buddy_service.py:539`의 공책·버디 검사 |
| R6 | 2층, 다락방, 정원과 텃밭을 드나들고 작물을 기른다 | `unity/service/README.md`의 3D 배치 저장, `unity/Assets/Scripts/World/HideoutPaths.cs:40`과 `unity/service/buddy_housing.py:41`의 기존 두 구역과 격자 |
| R7 | 버전 알림, 변경 사항, 확인 후 설치 파일 다운로드 | `unity/README.md`의 GitHub Releases 게시, `tools/release-windows.ps1`의 Windows 설치 파일 및 SHA-256 쌍. 공개 버전 0.9.0 응답에서 실물 확인 |
| R8 | 실설치, 한·영 전환 및 저장 회귀 검증 | `AGENTS.md`의 노트버디 아틀리에 개발 규칙, `unity/VILLAGE-AND-ENCOUNTERS.md`의 Checking a Windows build. 스캔에서 C#, Python 3.11 이상, Unity 6000.3.30f1, 문서 28개, 미커밋 항목 1개 확인 |

### 문서 차이와 설계 가정 (Assumptions)

- `AGENTS.md`의 최초 AI 필수 문구와 0.9.0 기본 모드가 다르다. 사용자가 승인한 오프라인 기능과 `unity/README.md`의 처음 플레이하기를 따른다. 최초 탄생과 확정 도안 로직은 그대로 둔다.
- 일자와 보상에는 기존 일일 퀘스트의 한국 표준시를 쓴다. 시각 미리보기 F6로 보상이나 영업시간이 바뀌면 실패다. 조명 미리보기는 그대로 유지한다.
- 기존 마을에서 밤에도 필수 구매가 가능한 점을 유지한다. 영업 중에는 주인이 응대하고, 그 외 시각에는 무인 주문으로 전환한다. 축제는 날마다 주인공을 바꾸고 일상 의뢰 달성에 따라 한 번 정산한다. 코인·호감도는 테스트로 잔액을 대조한다.
- 게임 화면 사진에는 바탕화면이나 다른 창이 들어가지 않는다. 사진은 일기 안에서 최근 7일분, 글은 최근 28일분으로 한정하며 원본 F9 사진과 공책 자동 백업 세대는 건드리지 않는다.
- Windows 기본 설치에는 공개 버전을 사용한다. 0.10.0은 로컬 개발 빌드와 전용 체험 공책으로 배포 전 확인한다. 외부 게시와 Steam, 타 플랫폼, 기존 공책 초기화는 범위 밖이다.

## 2. 성공 기준 (Done Criteria)

- [ ] R0. 실행 중인 게임이 없는 상태에서 공책을 별도 경로에 복제하고 무결성·해시 확인. 기본 설치 0.9.0과 기존 공책 해시 일치, 0.10.0 설치본은 실험 공책을 쓴다.
- [ ] R1·R3. 입력 대기 후 버디가 갈 수 있는 지점에서 행동하고, 수동 이동·돌봄·팝업·사진 모드·편집·대화가 우선한다. 자동 행동으로 보상·채팅·CLI 호출이 생기지 않는다.
- [ ] R2. 일곱 ID별로 서로 다른 장면에서 세 번 상호작용한 후 도장이 생긴다. 같은 날 다시 놀아도 하루 보상이 늘지 않는다.
- [ ] R4. 네 주민 교대, 두 상점의 시간대 표시와 주문, 축제 의뢰의 미완료·완료·중복·날짜 변경을 검증한다.
- [ ] R5. 실제 수락된 사건만 일기에 반영된다. 사진의 공책 경계와 수량 제한, 재시작, 한국어·영어, 손상된 사진 대체 표시를 확인한다.
- [ ] R6. 추가 공간 세 곳에 진입·조작·복귀하고 파종·물 주기·수확을 검증한다. 원래 저장 좌표와 배치가 유지된다.
- [ ] R7. 0.9.0보다 0.10.0이 최신으로 판정되며 사전 공개, 오프라인, 위조 주소, 체크섬 불일치, 중단된 다운로드를 안전히 처리한다. 자동 실행은 없다.
- [ ] R8. §8 명령의 종료값 0, Unity 오류 0건, 두 언어 설치본 검사, 별도 프로필 저장 복구, 직접 편집한 직렬화 파일 0개를 증빙한다.

## 3. 범위 (Scope)와 자율 실행 경계

검증한 파일만 변경한다. 2026-12-15 13시 16분 UTC 이내에 구현·검증·보고한다. 새 런타임 의존성은 도입하지 않는다. 기존 SQLite 테이블의 구조는 유지하고 버디 core의 선택 필드와 요청을 추가한다. 검증용 빌드·검사 기록·캐시·공책·기존 설치의 외부 백업은 소스 범위와 분리한다. 원격 푸시와 게시 권한은 이 작업에 포함하지 않는다.

## 4. 대상 파일 (Target Files)

| 경로 | 작업 | 이유 | 요구 |
|---|---|---|---|
| `tests/test_offline_design.py` | MODIFY | 0.9.0 기본 생성기의 실제 프로필로 네 체형 회귀 검사. 기존 테스트만 profiles 누락으로 중단됨 | R8 |
| `VERSION` | MODIFY | 개발 빌드 0.10.0 식별 | R0 |
| [NEW] `engine/atelier_life.py` | CREATE | 날짜, 테마와 도장, 의뢰·축제·텃밭 규칙, 회고·보상 판정 | R2–R6 |
| [NEW] `tests/test_atelier_life.py` | CREATE | 자정, 전이, 중복, 호감도, 도장, 텃밭, 기록 보존 | R2–R6 |
| [NEW] `unity/service/buddy_life.py` | CREATE | SQLite 트랜잭션, 사진 및 사건, 응답 변환 | R1–R6 |
| [NEW] `unity/service/buddy_updates.py` | CREATE | 고정 저장소의 정식 Windows 버전 비교와 다운로드 검증 | R7 |
| `unity/service/buddy_service.py` | MODIFY | 요청 진입점, 로드 상태, 공책 ID 확인 | R1–R7 |
| `unity/service/buddy_adventure.py` | MODIFY | 실제 산책·방문·퀘스트·던전 사건 기록 | R4–R5 |
| `unity/service/buddy_care.py` | MODIFY | 수락한 돌봄과 대화 요약 | R3–R5 |
| `unity/service/buddy_housing.py` | MODIFY | 배치·구매 기록 | R5–R6 |
| `unity/service/buddy_work.py` | MODIFY | 평가 기록 | R5 |
| `unity/service/build.py` | MODIFY | 배포용 서비스 모듈 탐색 점검 | R8 |
| [NEW] `unity/service/tests/test_buddy_life.py` | CREATE | 동시 쓰기, 재시작, 타 공책, 되돌리기, 사진, 일기 | R1–R6 |
| [NEW] `unity/service/tests/test_buddy_updates.py` | CREATE | 비공개·사전 릴리스, 다운로드 오류와 해시 불일치 | R7 |
| `unity/Assets/Scripts/Runtime/GameBridge.cs` | MODIFY | 요청과 응답 직렬화, 실행 시간 | R1–R7 |
| [NEW] `unity/Assets/Scripts/Runtime/AtelierLifeState.cs` | CREATE | 생활·일기·버전 응답 형식 | R1–R7 |
| [NEW] `unity/Assets/Scripts/Runtime/AtelierLifeState.cs.meta` | Unity 자동 생성, 직접 편집 금지 | 소스와 쌍으로 보관 | R8 |
| `unity/Assets/Scripts/World/HideoutWorld.cs` | MODIFY | 장소 이동, 입력 우선권, 경로 종료, 테마 연동 | R1–R6 |
| `unity/Assets/Scripts/World/HideoutPaths.cs` | MODIFY | 별관별 통행 영역과 장애물 | R6 |
| `unity/Assets/Scripts/World/HomeHousingEditor.cs` | MODIFY | 기존 가구 좌표와 조작 충돌 예방 | R1·R6 |
| `unity/Assets/Scripts/World/HideoutWorldDesktop.cs` | MODIFY | 바탕화면 전환과 복원 경계 | R1·R6 |
| `unity/Assets/Scripts/World/PetProceduralAnimator.cs` | MODIFY | 상태별 표정, 시선, 동작 | R1·R3 |
| `unity/Assets/Scripts/World/PhotoCaptureMode.cs` | MODIFY | 게임 화면만 저장하는 일기 사진, 사진 모드 입력 분리 | R5 |
| `unity/Assets/Scripts/World/VillageNpcInteractable.cs` | MODIFY | 시간대·축제에 따른 인사와 동작 | R4 |
| `unity/Assets/Scripts/World/AtelierVillageBuilder.cs` | MODIFY | 행사 장식과 시간대 표지 | R4 |
| [NEW] `unity/Assets/Scripts/World/BuddyLifeMotion.cs` | CREATE | 자율 경로, 행동, 먼저 말 걸기, 정지·취소 | R1·R3 |
| [NEW] `unity/Assets/Scripts/World/BuddyLifeMotion.cs.meta` | Unity 자동 생성, 직접 편집 금지 | 소스와 쌍으로 보관 | R8 |
| [NEW] `unity/Assets/Scripts/World/AtelierPastimes.cs` | CREATE | 일곱 가지 수집 활동과 반응 | R2 |
| [NEW] `unity/Assets/Scripts/World/AtelierPastimes.cs.meta` | Unity 자동 생성, 직접 편집 금지 | 소스와 쌍으로 보관 | R8 |
| [NEW] `unity/Assets/Scripts/World/AtelierAnnex.cs` | CREATE | 2층, 다락, 정원, 작물과 상호작용 | R6 |
| [NEW] `unity/Assets/Scripts/World/AtelierAnnex.cs.meta` | Unity 자동 생성, 직접 편집 금지 | 소스와 쌍으로 보관 | R8 |
| [NEW] `unity/Assets/Scripts/World/LifeModels.cs` | CREATE | 절차적 입체 소품과 재사용·정리 | R1–R6 |
| [NEW] `unity/Assets/Scripts/World/LifeModels.cs.meta` | Unity 자동 생성, 직접 편집 금지 | 소스와 쌍으로 보관 | R8 |
| `unity/Assets/Scripts/UI/BirthHudChecks.cs` | MODIFY | 기존 HUD 자동화의 실제 표시 문구 수와 생활 점검 진입점 | R8 |
| `unity/Assets/Scripts/UI/BirthScreen.cs` | MODIFY | 초기화, 전환, 클릭 차단, 정리 | R1–R7 |
| `unity/Assets/Scripts/UI/BirthReview.cs` | MODIFY | 일상 수첩 진입점 | R1–R6 |
| `unity/Assets/Scripts/UI/BirthAdventure.cs` | MODIFY | 가용 상태, 주민과 영업 시간, 의뢰 화면 | R1–R6 |
| `unity/Assets/Scripts/UI/BirthCare.cs` | MODIFY | 행동과 말풍선 연계 | R1·R3 |
| `unity/Assets/Scripts/UI/BirthHousing.cs` | MODIFY | 별관 이동 중 기존 편집 경계 | R6 |
| `unity/Assets/Scripts/UI/BirthDesktop.cs` | MODIFY | 바탕화면 복원 | R1·R6 |
| `unity/Assets/Scripts/UI/BirthAiSettings.cs` | MODIFY | 설정 패널 닫기와 상태 확인 | R7 |
| `unity/Assets/Scripts/UI/SettingsModalUI.cs` | MODIFY | 버전과 업데이트 화면 진입 | R7 |
| `unity/Assets/Scripts/UI/BirthMemories.cs` | MODIFY | 기존 추억 노트에서 일기 접근 | R5 |
| [NEW] `unity/Assets/Scripts/UI/BirthLife.cs` | CREATE | 생활 상태 동기화와 행동 조율, 스냅사진 | R1–R6 |
| [NEW] `unity/Assets/Scripts/UI/BirthLife.cs.meta` | Unity 자동 생성, 직접 편집 금지 | 소스와 쌍으로 보관 | R8 |
| [NEW] `unity/Assets/Scripts/UI/LifeJournalUI.cs` | CREATE | 생활·축제·일기·공간 안내와 한영 화면 | R1–R6 |
| [NEW] `unity/Assets/Scripts/UI/LifeJournalUI.cs.meta` | Unity 자동 생성, 직접 편집 금지 | 소스와 쌍으로 보관 | R8 |
| [NEW] `unity/Assets/Scripts/UI/AtelierUpdates.cs` | CREATE | 업데이트 확인, 안내와 명시적인 다운로드 | R7 |
| [NEW] `unity/Assets/Scripts/UI/AtelierUpdates.cs.meta` | Unity 자동 생성, 직접 편집 금지 | 소스와 쌍으로 보관 | R8 |
| [NEW] `unity/Assets/Scripts/UI/LifeChecks.cs` | CREATE | 전용 테스트 공책의 런타임 반복 시나리오 | R8 |
| [NEW] `unity/Assets/Scripts/UI/LifeChecks.cs.meta` | Unity 자동 생성, 직접 편집 금지 | 소스와 쌍으로 보관 | R8 |
| [NEW] `unity/Tools/Smoke-Life.py` | CREATE | 한국어·영어 설치본 비교와 저장 검증 | R8 |
| `README.md` | MODIFY | 영어 사용자 안내 | R8 |
| `README.en.md` | MODIFY | 영어 요약 | R8 |
| `README.ko.md` | MODIFY | 한국어 사용자 안내 | R8 |
| `unity/README.md` | MODIFY | 조작, 출시 점검 | R8 |
| `unity/service/README.md` | MODIFY | 기본 모드와 데이터 경계 | R8 |
| [NEW] `specs/2026-12-14-atelier-living-world.md` | CREATE | SpecForge 업무 지시서와 진행 기록 | R0–R8 |
| [NEW] `docs/ATELIER_LIFE_REPORT.md` | CREATE | 확인 결과, 한계와 로컬 재현 방법 | R8 |

| [NEW] `unity/Captures/living-world/creek-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/creek-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/home-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/home-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/today-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/today-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/library-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/library-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/attic-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/attic-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/garden-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/garden-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/diary-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/diary-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/village-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/village-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/snowman-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/snowman-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/updates-en.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |
| [NEW] `unity/Captures/living-world/updates-ko.png` | CREATE | 전용 공책에서 다시 찍은 설치본 화면 | R8 |

## 5. 구현 순서 (Milestones)

1. PC 기준점을 고정한다. 공식 0.9.0 릴리스 체크섬을 비교하고 기본 설치를 갱신한다. 기존 공책은 테스트 대상으로 열지 않는다.
2. Python 규칙부터 검증한다. 요청은 현재 공책·도안·한국 표준일·리비전·요청 ID에 묶고 트랜잭션 안에서 정산한다. 새 기능을 한 번도 쓰지 않은 이전 공책도 동일하게 열린다. 사용자 이름·그림·확정 외형·기존 대화는 보존한다. 날짜·사진·보상 테스트를 먼저 실패시킨 뒤 통과시킨다.
3. 기존 3D 이동에 자율 행동을 연결한다. 휴식 둥지·실제 배치의 책장과 책상·창문을 목적지로 삼고 길이 막히면 접근 가능한 대안을 택한다. 사용자 조작은 즉시 우선한다. 첫 만남과 오랜 기다림에만 짧은 현지화 말풍선을 쓴다.
4. 일상 수첩에서 오늘, 일기, 공간과 마을 정보를 읽고 해당 행동을 시작한다. 활동 시작·중단·완료를 화면으로 알린다. 기본 공책은 종이 조각, 고요한 밤은 별똥별, 지옥문은 불씨, 얼음왕국은 눈사람, 몽환의 숲은 나비, 침몰한 왕궁은 진주, 잊혀진 태엽도시는 톱니바퀴를 사용한다. 테마 변경 중에는 진행 중인 연출을 정리한다.
5. 기존 방과 마당에서 2층 서재, 다락의 관측 공간, 정원으로 갈 수 있게 한다. 임시 방문 위치는 기존 공책 좌표와 분리한다. 상호작용과 정원 성장 단계, 방문 종료를 실사용 경로로 검증한다. 축제와 주민 일과를 말풍선과 장소에 반영한다.
6. 설정에서 정식 Windows 버전과 변경점을 확인한다. 통신은 사용자 선택으로 시작한다. 허용한 저장소의 설치 파일만 검증 후 보관한다. 네트워크 문제로 플레이를 막지 않는다.
7. 빌드와 설치 검증은 별도 공책에서 완료한다. 로그·화면·반복 실행 결과와 출시 전 남은 일을 기록한다.

## 6. 보호 규칙

- Never hand-edit dependency lockfiles. Regenerate them with the project's package manager instead.
- Treat binary and generated assets as read-only unless the task explicitly targets them.
- Prefer additive changes; do not delete or rewrite files outside the task's stated scope.
- Binary assets detected (.dll x9524, .png x5974, .mat x681, .asset x450, .prefab x445, .obj x393): do not patch them; regenerate or replace through their source tool.
- Unity project: never edit .unity, .prefab, .mat, .asset, or .meta YAML files directly. Serialized YAML carries fileIDs/guids that corrupt the project when hand-patched.
- Implement behaviour through runtime C# scripts injected or attached at runtime (e.g. a bootstrap component under unity/Assets/Scripts) instead of editing scene or prefab YAML.
- Scenes, prefabs, and materials should only be changed through the Unity Editor or a dedicated Editor script.
- Respect .meta files: they must stay paired 1:1 with their assets; never delete or regenerate them by hand.
- Protected patterns: `*.unity`, `*.prefab`, `*.mat`, `*.asset`, `*.meta` — read-only, 직접 편집 금지
- Lockfiles: `anna/package-lock.json`, `tests/pyodide/package-lock.json`, `unity/Packages/packages-lock.json` — read-only, 직접 편집 금지

## 7. 반복·중단 기준

각 단계는 범위 확인, 작은 수정, 관련 검사, 기록 순으로 진행한다. 같은 실패를 원인 분석 없이 반복하지 않는다. 직렬화 파일이나 사용자 기록의 손실 위험이 발견되면 해당 동작을 중지하고 다른 검증을 계속한다. 범위가 더 필요하면 근거와 파일을 표에 추가하고 다시 검사한다. 성공 기준을 모두 확인하거나 실제 차단 사유가 남을 때까지 진행한다.

## 8. 검증 명령

작업 디렉터리는 저장소 루트다. Python은 의존성이 준비된 3.11 이상 실행 파일, Unity는 고정된 에디터의 전체 경로로 실행한다. 모든 설치·이동·배치 검사에는 각기 다른 테스트 경로를 사용한다.

- `python -m unittest discover -s tests -v`, `python -m unittest discover -s unity/service/tests -v`, `python -m unittest discover -s unity/Tools/tests -v`에서 실패와 오류 0건, 실행·건너뜀 개수 기록.
- `python tools/check_docs.py`와 `node unity/service/export_catalog.mjs --check`에서 잘못된 링크와 카탈로그 차이 0건.
- `Unity -batchmode -nographics -quit -projectPath unity -logFile -`에서 오류 0건. Direct3D 11로 HideoutMovementChecks.Run, VillageChecks.Run, DungeonEncounterChecks.Run, WildEncounterChecks.Run을 각각 별도 프로세스로 실행하고 종료값 0을 확인한다. 마디 동작 점검과 AtelierArtChecks.Run의 개울·공방·광장 비교도 기록한다.
- `./tools/release-windows.ps1`로 로컬 빌드를 생성한다. 게시 옵션은 쓰지 않는다. 검증 설치본에서 Verify-Bundle.py, Smoke-Life.py, Smoke-Home.py, Smoke-Onboarding.py, Smoke-Collection.py, Smoke-VillageRelease.py, Smoke-OfflineMode.py, Smoke-HudPhoto.py를 실행해 각 결과를 기록한다. 각 도구에 --player로 전용 설치 경로, 화면이 있는 도구에 --out으로 빈 디렉터리를 준다.
- `git diff --check`에서 공백 오류 0건. 에디터가 만든 메타데이터의 짝을 점검한다.

## 9. 진행 기록

- 001. 스캔 결과 REPO_DOCS, 기존 브랜치와 원격 태그 일치. 기존 테마 지시서 보존. 공식 설치 파일 검증 완료.

- 002. 기본 설치를 검증된 정식 0.9.0으로 갱신했다. 공책 파일 6개의 원본·백업 해시와 SQLite 무결성을 확인했다.
- 003. 생활 규칙, 서비스, 버전 검사에 실패하는 테스트를 추가한 뒤 구현했다. 동일한 요청 ID의 재전송, 공책 복구와 실물 0.9.0 다운로드의 SHA-256을 확인했다.

- 004. 설정, 자율 행동, 추가 구역과 테마별 수집을 나누어 컴파일했다. 메모리 정리 메서드의 인터페이스 접근 범위를 바로잡은 뒤 세 묶음 모두 통과했다.
- 005. 기존 버전에서 인사를 마친 사용자도 당일 축제에 참여하도록 방문 기록을 보완했다. 271개 엔진 검사 중 과거 도안 테스트 두 건의 입력이 실제 설치본과 달라 범위에 포함했다. 실제 생성기는 변경하지 않는다.

- 006. 같은 형태 프로필 입력으로 오프라인 기본 모드의 네 체형과 저정보 도형 분기를 각각 검증했다. 엔진 272개, 서비스 136개, 도구 9개 통과. 생활 수첩·주민 일과·게임 카메라 사진 연동의 Unity 배치 컴파일도 오류 0건이다.

## 10. 결과 보고

목표별 변경, 실제 검사 수, 생략 항목과 원인, 재현 조작, 보관 위치, 후속 과제를 기록한다. 명세 검사 점수를 게임 테스트 수와 구분한다.
