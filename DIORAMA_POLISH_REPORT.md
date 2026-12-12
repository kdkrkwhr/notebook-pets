# 노트버디 아틀리에 · 디오라마 통합 검증 보고서

`feat/diorama-visual-polish`에는 [Unity 연출 U1~U5](UNITY_POLISH_REPORT.md)와 D1~D5가 모두 들어 있다. Unity 6000.3.30f1에서 단계마다 배치 컴파일을 끝내고 해당 변경을 따로 커밋했다. Windows x64 개발 빌드로 확인했다. 루트 `VERSION`은 0.7.0을 유지했고 Steam과 GitHub에 게시하지 않았다.

![한국어 Windows 플레이어의 마이홈](unity/Captures/diorama/home-ko.png)

이 PC에서는 `unity/Artifacts/Polish/DIORAMA_PREVIEW.html`을 브라우저로 열어 61장의 실제 캡처를 비교할 수 있다. **시간대** 탭에서 낮과 비교하거나 **공책 테마**에서 한국어·영어를 전환하고 고요한 밤과 비교한다. **상호작용**에서 루나와의 대화, 돌봄, 가구 배치, 전투와 기본 모드를 확인할 수 있다. 화살표 키로도 이동할 수 있다. 이 HTML은 이 PC에서만 생성한 독립 파일이다.

## 먼저 확인할 장면

Unity Hub에서 `unity/`를 열고 `Assets/Scenes/Notebook.unity`를 재생한다. 키보드 조작은 Game 뷰를 클릭한 뒤 확인한다. 저장과 복구를 시험할 때는 [실험 공책과 테스트 프로필 안내](unity/README.md)를 따른다.

| 조작 | 화면과 소리 |
| --- | --- |
| 설정 → AI 연결 | Claude Code와 Codex CLI의 설치·로그인 상태가 각각 표시된다. **기본 모드 안내**에 마우스를 올리거나 눌러 두 줄 설명을 확인한다. **기본 모드로 바로 시작하기**는 기존 버디와 저장한 AI 설정을 유지한다. |
| 마이홈에서 F6 반복 | 아침 07:00 → 낮 12:00 → 노을 18:15 → 밤 23:00 → PC 현지 시간으로 전환한다. 하늘, 햇빛, 그림자와 안개가 함께 바뀐다. 미리보기 시간은 공책에 저장하지 않는다. |
| WASD·방향키 또는 바닥 클릭 | 버디가 걸을 때 몸이 눌렸다가 늘어난다. 제자리에서는 고개와 눈의 움직임, 발밑 그림자를 살펴본다. 채팅창에서 Esc를 누르면 다시 이동한다. |
| 밥·간식·쓰다듬기·놀기·재우기 | 음표, 반짝임, 하트, Z가 뜬다. 버디를 직접 눌러도 쓰다듬을 수 있다. 채팅 답변을 기다릴 때는 점 세 개가 움직인다. 로컬 응답은 빨라 잠깐만 보일 수 있다. |
| 나무다리와 아치 너머 마을에서 F 또는 주민 클릭 | 나무색 F 키와 주민 이름이 보이는 말풍선이 커진다. 대화를 시작하면 버디와 주민이 함께 보이는 방향으로 다가간다. 인사와 작별은 서로 다른 소리로 구분한다. |
| 드래그·휠, H → Q/E → R → F9 | 시점 회전·줌에 관성이 있다. 사진 모드에서 좌우로 최대 28°까지 기울이고 R로 수평을 맞춘다. F9로 Windows 사진 폴더 아래 `NoteBuddy Atelier`에 PNG를 저장한 뒤 셔터음과 플래시가 나온다. H나 Esc로 복귀한다. |
| 방 꾸미기 → 가구 선택 → R → 배치 | 격자와 외곽선, 배치 가능 여부, 회전 동작, 착지와 먼지를 확인한다. 저장한 배치를 다시 불러올 때는 착지 연출을 반복하지 않는다. |
| 수첩 → 던전 지도 → 전투 | 저장된 피해가 있는 턴에만 45~70ms의 국소 정지, 방향성 흔들림, 흰색 플래시와 피해 숫자를 재생한다. 일시정지, 배속, 건너뛰기로 보상이 바뀌지 않는다. |
| 설정 → 일반 → 테마 또는 설정 → 소리 | 일곱 테마와 음악·효과음 음량을 바꾼 뒤 재실행해 선택이 유지되는지 본다. |

| 노을이 진 개울 | 밤의 작업실 |
| --- | --- |
| ![노을 하늘과 마당](unity/Captures/diorama/creek-dusk.png) | ![창문과 두 등불](unity/Captures/diorama/workshop-night.png) |
| **재봉사 루나에게 접근** | **대화를 시작한 뒤** |
| ![크림색 대화 프롬프트](unity/Captures/diorama/luna-ko.png) | ![두 캐릭터를 함께 잡은 대화 구도](unity/Captures/diorama/tailor-greeting.png) |

[가구 회전](unity/Captures/diorama/desk-rotation.png) · [가디언 적중](unity/Captures/diorama/guardian-hit.png) · [쓰다듬기](unity/Captures/diorama/pet.png) · [광장과 분수](unity/Captures/diorama/square.png) · [밤의 포탈](unity/Captures/diorama/portal-night.png) · [사진 모드](unity/Captures/diorama/photo-ko.png) · [한국어 기본 모드](unity/Captures/diorama/basic-ko.png) · [English Basic Mode](unity/Captures/diorama/basic-en.png)

마이홈, 공방, 테마, 설정과 사진, 가구 회전은 실제 설치본을 캡처했다. 시간대별 경관, 마을 대화, 전투와 돌봄 장면은 에디터 Play Mode의 게임 카메라로 렌더링했다.

## D1~D5 구현 기록

| 단계 | 커밋 | 주요 변경 | 컴파일 |
| --- | --- | --- | --- |
| D1 | `ef50f3a` | [시간대별 하늘](unity/Assets/Scripts/World/DioramaSky.cs)에 세 가지 색과 선택 테마를 섞고, 구름 7개와 별 216개를 배치했다. 섬 아래의 접지 그림자, 분수 물보라, 보라색 포탈, 가로등 주위의 입자를 추가했다. | 오류 0 |
| D2 | `65f9410` | [접지 그림자](unity/Assets/Scripts/World/PetVisualEnhancer.cs)가 바닥·포장석·경사와 점프 높이를 따른다. 버디와 주민 6명의 호흡·시선·걸음에 차이를 주고 감정 효과를 돌봄에 연결했다. | 오류 0 |
| D3 | `841beb9` | 이름과 F 키를 분리해 표시했다. [대화 카메라](unity/Assets/Scripts/World/VillageFraming.cs)는 버디와 주민 앞의 가로등·나무·분수·상점 등을 고려해 66개 후보에서 구도를 고른다. | 오류 0 |
| D4 | `f76502e` | 상단과 하단의 위치를 유지하면서 아이보리·우드 계열로 일곱 테마를 다듬었다. 숫자 보간과 반짝임을 추가하고 [런타임 합성음](unity/Assets/Scripts/Runtime/AtelierSynth.cs)을 11종으로 늘렸다. | 오류 0 |
| D5 | `40c786f` | [AI 연결](unity/Assets/Scripts/UI/SettingsModalUI.cs)에 감지 상태와 기본 모드 안내를 넣었다. 설정창 글자 위치, 플레이어의 금화 메시, 구름이 화면 밖에서 순환하는 위치를 고쳤다. 설치본 글자 표시와 리소스 수를 검사한다. | 오류 0 |

새로운 시각·청각 효과는 기존 캐릭터·공간 초기화 코드에서 동적으로 생성한다. 별도 에셋이나 패키지를 추가하지 않았다. 기존 씬·프리팹·머티리얼·설정·메타데이터 265개를 작업 전후 바이트 단위로 대조했다. 기존 파일은 동일하며 신규 C# 파일의 `.meta` 7개는 Unity가 생성했다. 이동·저장 좌표, 그림, 이전 대화, 보상 판정은 기존 구조를 따른다.

## 검증 범위

| 검사 | 결과 |
| --- | --- |
| 배치 컴파일 | U1~U5와 D1~D5 모두 Unity 종료 코드 0, `error CS` 0건. 최종 플레이어 빌드도 성공했다. |
| Play Mode | `HideoutMovementChecks`, `SegmentMotionChecks`, `VillageChecks`, `DungeonEncounterChecks`, `WildEncounterChecks`, `AtelierArtChecks`, `AtelierPolishChecks` 통과. 마을 경로 12개, 언덕 포탈, 야생 도안 72개와 던전 모델 10개를 포함한다. |
| Windows 설치 | 기존 설치와 공책을 유지하기 위해 같은 Inno 파일 목록으로 별도 경로에 설치했다. 바로가기와 제거 프로그램 등록은 생략했다. 설치된 전체 245개 파일의 SHA-256이 빌드 원본과 같았다. 배포에서 제외한 Burst 디버그 정보 1개는 설치하지 않았다. |
| 입력·복구 | `Verify-Bundle.py`로 빌드와 설치본의 x64 서비스, 한글 경로, 재실행, 손상 복구와 공책 격리를 검사했다. `Smoke-HudPhoto.py`에서 영문 8장과 한글 6장을 저장하고 테마·음량 복원, 사진 저장, 초기화 백업 보존을 확인했다. 별도 공책에서 한국어·영어로 일곱 테마를 모두 적용해 마이홈 14장을 캡처하고 마지막 선택이 재실행 후에도 유지되는 것을 확인했다. |
| CLI 미감지 | 임시 홈과 PATH를 사용해 두 CLI가 감지되지 않는 프로필을 만들었다. 한국어·영어 × 그림·사진 4개 조합에서 버디 생성, 회전, 돌봄, 로컬 대화, 의뢰, 보상 중복 방지, 도안 구매 및 재시작이 통과했다. 실제 사용자 계정의 도구를 제거하거나 로그아웃하지 않았다. |
| 표시·언어 | 1920×1080, 1280×720, 800×1000에서 한국어와 영어 안내를 확인했다. 버튼 위치만으로는 글자 누락을 찾지 못해 실제 캡처의 도구 이름, 상태, 현재 모드, 설명 영역의 픽셀 대비도 검사한다. |
| 게임 진행 | `Smoke-VillageRelease`, `Smoke-Collection`, `Smoke-Adventure`, `Smoke-Language`, `Smoke-Onboarding`으로 지갑·마을 상점, 24종 미리보기, 진화와 앨범 회전, 5개 지역의 전투·정산, 언어 전환, 첫 안내를 확인했다. 던전 검사는 승패와 관계없이 저장 결과를 재생하고 정산이 끝나는지 확인한다. |
| 직접 조작 | `Smoke-Home`으로 실제 마우스 드래그, 가구 회전·충돌 거절, 재실행 후 가구 3개와 잔액, 액자와 추억 탭 4개를 확인했다. 투명 영역을 클릭하자 뒤의 별도 테스트 창이 클릭을 받았다. 바탕화면 버디를 110픽셀 옮기고 우클릭으로 귀가한 뒤 창 위치·스타일·버디·집 좌표가 복원됐다. |
| Python | 공용 테스트 259건, 서비스 78건, 도구 9건 모두 통과. 선택 패키지 MCP가 필요한 테스트도 가상환경에서 실행했다. |

## 성능과 정리

- **렌더링** · GeForce RTX 5070 Laptop GPU, Direct3D 11, 1920×1080에서 개울·작업실·광장·포탈을 각각 아침, 낮, 노을, 밤, 사진 모드로 측정했다. 구도마다 5회 예열 후 24회 측정했다. [20개 구도의 원본 CSV](unity/Captures/diorama/timing.csv)에서 중앙값은 4.44~7.60ms, 가장 높은 95백분위는 9.52ms였다. GPU 완료를 기다리는 동기식 카메라 렌더링에 해당하며 실제 플레이 전체의 프레임 시간과는 차이가 있다.
- **효과와 오디오** · 감정의 모양별로 파티클을 재사용한다. UI 애니메이션은 고정된 클릭 영역과 분리되며 저장 항목 수에 상한이 있다. 마림바 클릭, 팝업, 옹알이 두 가지, 쓰다듬기, 코인, 일반·가디언 타격음, 셔터, 인사·작별을 합성해 재사용한다. 11개 클립의 진폭과 시작·종료 샘플을 점검했다. `Smoke-Audio`는 기존 사운드를 포함한 14개 클립과 교차 재생되는 발소리 4개를 확인했다.
- **씬 해제** · 테스트 씬 3개에서 감정 효과를 총 3,600회 발생시키고 사진 모드에 총 36회 진입했다. 매회 추적한 런타임 참조 97개가 씬을 닫을 때 해제되고 오디오 관리자의 정적 참조가 사라지는지 확인했다.
### Windows 플레이어 반복 검사

분리한 테스트 공책 세 개를 사용했다. 첫 두 검사에서는 방 꾸미기를 열고 닫은 다음 수첩을 열고 닫는 동작을 한 회로 셌다. 첫 화면과 매 5회 뒤 마이홈에서 표본을 얻었다. 대기 검사에서는 마이홈에서 조작 없이 10초 간격으로 측정했다. 각 행의 제목을 누르면 CSV를 볼 수 있다.

| 검사 | 경과 | 표본 수 | 처음 | 두 번째 | 표본 최댓값 | 마지막 | 관리 힙 범위 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| [180회](unity/Captures/diorama/menu-resources.csv) | 340.91초 | 37 | 506.0 | 735.5 | 792.3 | 790.0 | 15.8~27.8 |
| [420회](unity/Captures/diorama/menu-extended.csv) | 778.74초 | 85 | 504.1 | 740.0 | 854.5 | 846.9 | 17.6~43.1 |
| [마이홈 대기](unity/Captures/diorama/home-idle.csv) | 301.24초 | 31 | 504.9 | 504.2 | 504.9 | 503.1 | 5.4~5.9 |

메모리 단위는 MiB다. 처음부터 마지막까지 네 열은 Windows가 집계하는 플레이어 프로세스의 커밋 메모리다. 관리 힙은 첫 표본을 제외한 사용량 범위다. 최댓값은 기록한 표본 중 가장 높은 값이다.

- **메뉴 전환** · 두 실행에서 메뉴를 각각 180회와 420회 여닫았다. 5회차 이후 표본 120개 모두 게임 오브젝트 444개, 메시 117개, 머티리얼 233개, 텍스처 121개, 파티클 시스템 6개, 오디오 소스 6개, 클립 32개, UI 애니메이션 상태 29개로 같았다. 버디의 도안 ID, 현재 구역, 가구 배치 리비전이 바뀌지 않는지도 확인했다.
- **해석** · 대기 중 커밋 메모리는 시작 504.9MiB에서 마지막 503.1MiB로 비슷했다. 420회 검사에서는 5회차 740.0MiB에서 205회차 854.5MiB까지 올라갔고, 280회차에는 802.6MiB로 줄었다가 420회차에 846.9MiB가 됐다. 측정한 리소스의 개수는 일정했다. 프로세스 메모리의 증가분은 이 측정만으로 원인을 특정하기 어렵다. 짧은 검사로 장시간 사용이나 다른 PC에서 발생할 모든 누수를 배제할 수는 없다.

## 같은 검사를 실행하려면

1. 에디터를 닫고 프로젝트 루트에서 새 PowerShell 창으로 실행한다. 검사가 끝나면 창을 닫아 테스트 공책 환경 변수가 남지 않게 한다. 배치 컴파일에는 `-quit`을 쓰고, Play Mode 검사는 스크립트가 직접 종료시킨다. `$editor`와 `$python`은 이 PC에서 확인한 설치 경로다.
2. Windows 플레이어는 [빌드 안내](unity/README.md#빌드)를 따르고, 새 테스트 폴더를 지정한다. [메뉴 반복 검사](unity/Tools/Smoke-Polish.py)는 pywin32가 설치된 Windows Python에서 별도 바탕화면을 사용한다. 420회 검사에는 새 출력 경로를 지정하고 `--rounds 420`을 사용한다.

```powershell
$editor = (Resolve-Path ".local/editor-install/Editor/Unity.exe").Path
$project = (Resolve-Path "unity").Path
$python = (Resolve-Path "unity/Artifacts/service-venv/Scripts/python.exe").Path
$qa = [IO.Directory]::CreateDirectory("$project/Artifacts/Check-$([guid]::NewGuid())").FullName
$env:NOTEBUDDY_UNITY_STORE = "$qa/temporary-notebook"
$env:NOTEBUDDY_POLISH_CAPTURES = "$qa/effects"
$env:NOTEBUDDY_ART_OUTPUT = "$qa/art"
& $editor -batchmode -quit -projectPath $project -logFile "$qa/compile.log" | Out-Null
if ($LASTEXITCODE -or (Select-String -LiteralPath "$qa/compile.log" -SimpleMatch "error CS")) { throw "Compile failed" }
& $editor -batchmode -force-d3d11 -projectPath $project -executeMethod NoteBuddy.UnityGame.AtelierPolishChecks.Run -logFile "$qa/effects.log" | Out-Null
if ($LASTEXITCODE) { throw "Effect checks failed" }
& $editor -batchmode -force-d3d11 -projectPath $project -notebuddy-art-check -executeMethod NoteBuddy.UnityGame.AtelierArtChecks.Run -logFile "$qa/art.log" | Out-Null
if ($LASTEXITCODE) { throw "Art checks failed" }
& $python unity/Tools/Smoke-Polish.py --player "unity/Builds/Win64/NoteBuddy Atelier.exe" --out "$qa/menus" --rounds 180
if ($LASTEXITCODE) { throw "Menu checks failed" }
```

이 PC의 로그는 `unity/Artifacts/Polish/`에 있다. U 단계는 `U1`~`U5`의 `unity_compile.log`, D 단계는 `D1`~`D4`와 `D5Verified`의 `compile.log`를 보면 된다. `D5Verified`에 최종 플레이어와 개별 검사의 로그를 모았다. 구현 중 오류를 재현했던 중간 빌드는 별도 폴더에 보존했다.

로컬 설치 파일 `dist/NoteBuddy-Atelier-Setup.exe`의 SHA-256은 `c565d0b652f927a8f4faa6124c15838ac8ad699e5039dae3ac8353dc72f01acd`이다.
