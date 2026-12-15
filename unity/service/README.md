# Unity 버디 로컬 서비스

Windows 플레이어는 `BuddyService.exe --store "<개인 저장 폴더>"`를 실행합니다. 한 프로세스가 표준 입력에서 UTF-8 JSON 하나를 EOF까지 읽고 표준 출력에 JSON 한 줄을 반환합니다. 저장 폴더를 지정해야 하며, 저장 파일명은 `buddy-unity-v1.sqlite3`입니다.

모든 요청에 표시 언어 `language`(`en` 또는 `ko`)를 지정할 수 있습니다. 생략하면 기존 클라이언트와 같은 한국어로 응답합니다. 언어를 바꾸어 같은 요청을 다시 보내도 보상과 AI 호출을 반복하지 않습니다. 저장한 이름, 개인화한 진화 설명, 대화와 보관한 대사는 원문으로 표시합니다.

| op | 요청 필드 | 동작 |
| --- | --- | --- |
| `load` | 없음 | 저장된 그림, 버디, 좌표와 활성 AI 설정을 읽습니다. 중단된 분석 저장도 로컬에서 복구합니다. |
| `prepare-image` | `image` | PNG·JPEG·WebP의 base64 입력을 받아 회전, 크기와 용량을 맞춘 PNG를 반환합니다. 입력 한도는 16MiB, 한 변 4096픽셀입니다. |
| `set-ai` | `provider`, `cliPath`, `model` | 선택한 도구를 활성화합니다. `mode: basic`만 보내면 도구별 경로와 모델을 보존하고 기본 모드로 돌아갑니다. 빈 경로는 자동 탐색, 빈 모델은 CLI 기본값을 사용합니다. |
| `check-ai` | `provider`, `cliPath`, `model` | `connectionStatus`로 ready, missing, signed-out, error 중 하나를 반환합니다. 그림 전송이나 설정 저장은 발생하지 않습니다. |
| `set-spec-folders` | `notebookId`, `workspacePath`, `specSavePath` | 공책별 개발 폴더를 확인하고 기록합니다. 빈 저장 경로는 `{workspacePath}/.specs`를 뜻합니다. |
| `office-preview` | `extension`, `fileData` | 선택한 파일 한 개의 바이트를 Base64로 받아 텍스트만 반환합니다. 경로, AI, 공책을 사용하지 않습니다. |
| `office-compare` | `officeFiles` | 2–5개 파일의 확장자와 바이트를 받아 `officeText`, `officeCombined`, `officeTruncated`를 반환합니다. 로컬 메모리에서 처리합니다. |
| `office` | `notebookId`, `draftId`, `action` | `list`, `save`, `delete`, `assist`를 처리합니다. 쓰기에는 `requestId`, 기존 항목에는 `itemId`와 `revision`, AI에는 `approved` 및 일치하는 `provider`가 필요합니다. |
| `work` | `notebookId`, `draftId`, `action` 및 작업별 필드 | [글쓰기 의뢰](#buddy-work) 또는 [개발 지시서](#specforge)의 상태를 읽거나 해당 작업을 요청합니다. |
| `analyze` | `image`, `notebookId` | 기본 모드에서는 로컬 매퍼가, AI 모드에서는 선택한 CLI가 도안을 제안합니다. 신규 AI 분석 실패 시 로컬 매퍼를 사용합니다. 같은 공책의 같은 그림은 저장한 도안을 다시 엽니다. |
| `refresh-design` | `draftId`, `notebookId` | 명시적으로 선택한 미확정 기록의 원본으로 새 도안을 만듭니다. AI 다시 그리기에 실패하면 기존 도안을 보존합니다. 성공한 결과는 로컬에서 재사용합니다. |
| `birth` | `draftId`, `name`, `species`, `element` | 플레이어가 확인한 속성으로 공용 게임 엔진의 탄생 전이를 적용합니다. 응답이 유실되면 같은 요청을 다시 보낼 수 있습니다. |
| `position` | `draftId`, `zone`, `x`, `z` | 현재 버디의 마당(`yard`) 또는 실내(`room`) 좌표를 저장합니다. |
| `care` | `draftId`, `notebookId`, `requestId`, `action` | `feed`, `snack`, `play`, `sleep`, `pet` 중 하나를 공용 게임 엔진에 적용하고 결과를 저장합니다. |
| `adventure` | `draftId`, `notebookId`, `action`, 쓰기의 `requestId` | 진화, 앨범, 산책 또는 던전의 현재 상태를 조회하거나 선택을 확정합니다. |
| `housing` | `draftId`, `notebookId`, `action` | `status`로 48종의 목록·소유·배치를 읽습니다. `buy/place/store`는 `revision`, `itemId`, `zone`을 받고, `place`는 `cellX/cellZ/rotation`을 추가로 받습니다. |
| `memories` | `draftId`, `notebookId`, `action` | `status`로 기억을 읽고 `save/remove`는 저장된 대화의 `turnId`와 `speaker`로 대사 보관 여부를 변경합니다. |
| `lab-open` | `sourceStore` | `--lab`로 실행한 서비스가 실험 공책을 엽니다. 처음 열 때 탄생한 버디가 있으면 복사하고, 없으면 오프라인 샘플을 만듭니다. |
| `chat` | `draftId`, `notebookId`, `requestId`, `message` | 1~300자의 메시지에 로컬 대사 또는 선택한 CLI로 답합니다. 답변과 생성 출처를 같은 요청 ID로 한 번 저장합니다. |
| `reset` | `notebookId`, `draftId`, `expectedPhase` | 확인한 탄생 기록(`draft`)이나 은신처(`born`)를 백업하고 빈 공책을 엽니다. 활성 AI와 도구별 프로필은 이어서 사용합니다. |

`image`는 PNG 원본의 base64 문자열이며 최대 4 MiB, 한 변 최대 2048픽셀입니다. `provider`는 `claude` 또는 `codex`입니다. 종족과 속성 키는 저장소의 `data/game_data.json`을 사용합니다. 새 공책은 기본 모드로 열리고 기존 공책에 활성 CLI가 있으면 AI 모드로 열립니다. 기본 도안은 `basic_figurines`에 해시와 매퍼 버전으로 저장하며 기존 모듈러 렌더러를 사용합니다. 모델 응답을 검증한 뒤 도안 ID와 해시를 `ai_drawing_designs`에 저장합니다. 새 선택 ID와 색상은 `modular_figurines`에 해시와 함께 저장합니다. Unity에 돌려주는 `recipeJson`에는 `designSource: modular-v1`과 `modular`가 들어갑니다. 기존 자유 좌표 도안은 `ai-reference-v1`로 복원합니다.

### 0.9.0 도안

기본 도안 버전 2는 누적 게임 상태와 분리해 저장합니다. 기본 모드에서 `engine/reference_fit.py`가 배경과 전경을 구분하고 종족별 평균 윤곽과 내부 선을 비교합니다. `python unity/Tools/Fit-Silhouettes.py`로 72개 프로젝트 그림에서 만든 평균값 파일을 확인하고, 매번 한 장씩 제외한 결과를 확인할 수 있습니다. 기준 그림을 바꿀 때만 `--write`로 평균값을 갱신하세요. 이 검사는 같은 화풍의 그림에 대한 분류 결과만 측정합니다.

AI는 선택적으로 `proportions`에 0.8~1.2 범위의 width, head, depth, eyes, spacing, ears, tail, legs 값과 왼쪽·오른쪽 눈, 귀, 발 색상(leftIris, rightIris, earTint, paws)을 제안합니다. 누락되거나 범위를 벗어난 값에는 로컬 추정치를 사용합니다. 8개 높이의 윤곽 보정값과 40×40 RGB 색 분포는 로컬에서 계산합니다. 서비스가 반환한 `modular.fit`은 Unity가 몸체·눈·장식·표면을 생성할 때 사용합니다.

탄생 시 선택 사항인 `appearanceTuning`은 8개 항목의 JSON 문자열입니다. style, paint는 0~2, eyes, width는 0~4이며 headPart, backPart, tailPart, marking은 카탈로그 순서로 1부터 시작합니다. 0은 자동입니다. 외형 조정은 탄생과 함께 한 트랜잭션으로 저장합니다. 같은 요청은 저장된 결과를 반환하며 이미 탄생한 버디에 다른 선택을 덮어쓸 수 없습니다. 이전 도안은 자동으로 변환하지 않습니다.

새 AI 응답 예시입니다.

```json
{"name":"Moss","species":"plant","element":"nature","baseBody":"RoundMascot","headPart":"SproutLeaf","backPart":"None","tailPart":"None","marking":"BellyPatch","primaryColor":"#86B99A","accentColor":"#E5CB8D"}
```

`ModularBuddyCatalog.json`은 체형, 각 소켓의 허용 ID, 9종 프리셋의 공통 목록입니다. 서비스는 PNG의 불투명한 채색 영역에서 지배색과 두 번째 구별되는 색을 추출해 AI에 참고로 보냅니다. 회색조의 선화에는 색상 힌트가 없을 수 있습니다. 신규 그림에서 AI가 미등록 ID나 잘못된 색을 반환하거나 연결에 실패하면 원본 그림으로 기본 도안을 만듭니다. 기존 도안의 AI 다시 그리기가 실패하면 현재 도안을 유지합니다.

응답 필드는 `ok`, `error`, `phase`, `draftId`, `name`, `species`, `element`, `recipeJson`, `image`, `zone`, `x`, `z`입니다. `phase`는 `empty`, `draft`, `born` 중 하나입니다. `recipeJson`은 3D 부품 배열과 관절을 담은 JSON 문자열입니다. 오류 응답에서는 `error`를 표시하고 현재 화면의 그림을 유지합니다. `load`를 보내면 실제 저장 상태를 확인할 수 있습니다.

좌표 저장 응답은 `image`와 `recipeJson`에 빈 문자열을 반환합니다. 전체 그림과 도안은 `load`로 읽을 수 있습니다. 이동 중에는 저장소에서 그림과 도안을 읽거나 검사할 필요가 없습니다.

탄생한 버디의 `load`·`birth` 응답과 돌봄·대화 응답의 `care`에는 포만감(`fullness`), 친밀도(`bond`), 기분(`mood`), 레벨·경험치(`level`, `xp`, `xpNext`), 보유 사료(`feedCount`), 산책 충전 횟수(`energy`, `energyMax`), 최근 대화 최대 12쌍(`history`의 `message`, `reply`)이 들어 있습니다. 쓰다듬기는 5분마다 친밀도 2를 올리고 경험치는 지급하지 않습니다. 밥·간식·놀기·잠자기는 기존 쿨다운, 일일 한도, 소모품과 경험치 규칙을 사용합니다.

돌봄·대화는 `phase`를 생략합니다. 돌봄 규칙상 거절은 `ok=true`, `accepted=false`이며 `line`에 이유가 담깁니다. 서비스 오류는 `ok=false`와 `error`로 전달합니다. 요청마다 새 `requestId`를 만들고 같은 동작의 결과를 다시 확인할 때만 재사용하세요. 완료된 요청을 재전송하면 저장한 대사와 최신 상태를 반환합니다. Claude Code와 Codex는 저장한 경로와 모델을 사용하며, 대화에는 그림을 전송하지 않습니다. CLI 미설치·로그아웃·시간 초과 등으로 답변이 실패하면 기본 대사를 저장하고 `basicReply=true`를 반환합니다. 모델 전송 중 프로세스가 종료되어 저장된 답변이 없으면 `needsNewRequest=true`를 반환합니다. 사용자가 다시 보내기를 선택하면 새 ID를 발급합니다. 새 공책 백업에는 이전 공책의 돌봄 영수증과 대화 기록도 함께 들어 있습니다.

유효한 분석 결과와 원본 이미지를 로컬 저널에 기록한 뒤 SQLite 트랜잭션을 커밋합니다. 저장 중 프로세스가 종료되면 다음 공책 열기나 탄생 요청이 저널에서 이어서 처리합니다. 확정된 탄생 기록에는 원본 그림 ID와 공용 엔진의 처리 영수증이 함께 남습니다.

### 3D 배치 저장

공용 엔진의 `home.owned`와 코인을 사용합니다. 3D 좌표는 SQLite `companion.core` 안의 JSON `unityHousing = {version, revision, placements}`에 기록합니다. 각 가구 ID에는 `{x, z, rotation}`을 저장하고 구역과 크기는 `engine/home.py`에서 가져옵니다. 좌표는 0.5 Unity 단위 격자에서 가구가 차지하는 영역의 최소 셀입니다. 회전은 0·90·180·270도입니다. 실내 16×12칸과 마당 28×18칸의 고정 장애물은 플레이어와 서비스에 번들된 `HousingGrid.json`이 정의합니다. 구매와 배치는 SQLite 쓰기 트랜잭션에서 소유자와 배치 리비전을 확인합니다.

## 진화와 탐험

탄생한 버디의 `load`, `birth`, `care`, `adventure` 응답에는 `adventure`가 들어 있습니다. `action=status`로 원본 그림 전송 없이 현재 상태를 읽을 수 있습니다. 모든 쓰기는 공책과 그림 ID를 확인한 뒤 SQLite에서 엔진 상태와 요청 영수증을 함께 커밋합니다. 같은 요청을 다시 보내면 저장해 둔 수락 여부와 대사, 최신 상태를 반환합니다. 규칙상 거절은 `ok=true`, `accepted=false`입니다.

| action | 추가 필드 | 엔진 동작 |
| --- | --- | --- |
| `prepare` | 현재 `stage` | 다음 단계의 조건을 확인하고 세 가지 방향을 준비합니다. 개인화된 설명이 이미 있으면 불러오며, 새 기본 설명은 엔진의 한국어 원문을 저장합니다. |
| `evolve` | 현재 `stage`, `choiceId`, `routeId` | 선택한 방향으로 한 단계 성장합니다. 달성 시각은 Unix 초 단위이며 오래된 공책에서 확인할 수 없는 날짜는 0입니다. |
| `train`, `walk` | 없음 | 훈련 또는 선택형 산책을 진행합니다. 산책에서 확률에 따라 던전 한 곳을 발견할 수 있습니다. |
| `collect`, `leave` | `walk.choiceId` | 경험치를 챙기거나 남겨 두고, 이야기에서는 두 갈래 중 하나를 고릅니다. 세 장을 마치면 완료한 이야기로 집계합니다. |
| `battle`, `flee` | `walk.choiceId` | 현재 야생 조우에서 전투하거나 떠납니다. |
| `equip`, `unequip` | `itemId` | 보유한 장식을 해당 부위에 착용하거나 현재 착용 중인 장식을 풉니다. 착용을 바꿔도 이전 아이템은 옷장에 남습니다. |
| `buy` | `itemId` | 공용 장식의 표시 가격만큼 코인을 지불합니다. 구입한 장식은 옷장에서 착용할 수 있습니다. |
| `attendance`, `claimquest` | `day` | 화면에서 읽은 `daily.date`와 현재 한국 날짜가 일치하면 엔진이 출석이나 퀘스트 보상을 판정합니다. |
| `enter` | `dungeonId`, 이어 가기에는 `expedition.choiceId` | 발견한 던전의 첫 방 또는 다음 방에 들어갑니다. 방마다 산책 에너지 1개가 듭니다. |
| `safe`, `risk` | `expedition.choiceId` | 현재 방에서 길을 선택합니다. 엔진이 판정한 피해, 회피, 휴식, 수호자 승리와 보상을 `lastRun`으로 전달합니다. |

Windows 서비스가 실행 규칙의 `dungeon_regions`에 탐험 가능한 지역 8곳을 지정합니다. 이 목록을 제공하지 않는 기존 클라이언트의 산책은 종전의 다섯 입구만 추첨합니다. 모험 수첩은 지역 8곳과 현재 탐험, 마지막 방의 전투를 표시합니다. `dungeons[].nextRewardId`는 다음에 지급할 첫 미보유 장비 ID입니다. 이미 세트를 모았다면 빈 문자열입니다. 상점에서 구매한 장비도 제외합니다. `roomIndex`는 0부터 시작합니다. 전투 턴의 `damage`는 버디가 받은 피해, `enemyDamage`는 적이 받은 피해입니다. `itemId`, `itemName`, `itemRarity`는 실제로 새 장비를 받았을 때만 값이 있습니다. 모든 장비를 이미 소유한 지역에서는 수호자를 다시 이겨도 엔진이 지급한 코인만 표시합니다.

### 장비 도감

`adventure.wardrobe.items`에는 지역 8곳의 수호자 장비 32종과 공용 장식 4종이 있습니다. `owned`, `equipped`, `compatible`, `fitReason`은 현재 버디 기준이며 `equippedIds`는 실제 3D 모델이 복원할 장비 ID입니다. 머리·목·등 장식은 저장 도안의 몸통에 고정하고 오라는 몸 주위에 표시합니다. `hasHand`는 저장한 도안에 날개 이외의 팔 부품이 있는지 나타냅니다.

모든 탄생한 버디는 작은 여행자 모자를 선물로 받습니다. 일반 장신구는 50코인, 희귀 장신구는 150코인입니다. 지역 장신구 구매와 수호자 보상은 같은 `collectibles` 소유 기록을 사용합니다. 서비스가 저장 도안에서 가능한 부위를 추출하면 공용 `game_api.wardrobe_transition`이 가격, 소유권 및 착용 부위를 판정합니다. 서비스는 반환된 `unity_wardrobe`와 코인, 요청 영수증을 같은 SQLite 트랜잭션으로 저장합니다. 도감 조회·미리 보기는 쓰기를 일으키지 않으며 기존 2D 장착 초상화와 원본 3D 도안을 보존합니다.

### 산책 이야기와 오늘 일과

산책은 공용 엔진이 정한 이야기·경험치 발견·야생 조우 중 하나로 이어집니다. `energy.charges`와 `capacity`는 현재와 최대 충전 횟수, `nextInSeconds`는 다음 충전까지 남은 초입니다. 이야기는 6개 장소마다 3장으로 구성되며 `walk`에 장 번호(1~3), 장면과 장소, 실제 두 선택지, 최근 행동이 미친 영향을 표시합니다. `lastStory`는 선택한 문구와 결말, 지급된 경험치·친밀도·코인, 선택 전후의 네 성향 변화량을 담습니다. 기존 저장본에서 완료한 선택에 새 보상을 소급 지급하지 않습니다.

새 이야기 선택의 기본 경험치는 5이며 공용 엔진이 휴식 보너스와 레벨 상한을 적용합니다. 출석의 기본 보상은 경험치 50과 일반 사료 3개, 밥 주기·훈련·산책 목표의 퀘스트 보상은 경험치 30, 맛있는 사료 1개, 코인 3개입니다. `daily`는 오늘의 달성 여부, 목표별 진행 및 기본 보상을 보여 줍니다. 수령 응답의 `line`에는 실제 지급량을 표시합니다. 공책의 날짜가 바뀌면 오늘 일과가 새로 표시되며, 이전 영수증 재전송은 다음 날의 보상을 수령하지 않습니다.

아이템과 이야기의 한국어·영어 원문은 Anna 카탈로그에서 내보내어 로컬 서비스에 함께 배포합니다. 원문을 편집하면 `node unity/service/export_catalog.mjs`로 갱신하고 `node unity/service/export_catalog.mjs --check`로 일치 여부를 확인합니다.

## 0.12.0 생활 수첩과 업데이트

기존 SQLite의 companion.core에 선택 항목 atelierLife가 붙습니다. 이전 공책은 생활 수첩을 처음 읽을 때 변경되지 않습니다. 기록이 추가되면 버전 1, 일자별 사건과 놀이 진행도, 도장, 텃밭, 최근 32건의 전용 쓰기 영수증을 저장합니다. 더 높은 버전의 수첩은 자동 복구가 덮어쓰지 않도록 중단합니다.

- life 요청은 notebookId와 draftId를 확인합니다. status는 사진을 제외한 상태를 읽고 page는 선택 날짜의 JPEG 한 장만 읽습니다. 사진 원본은 Windows의 기존 사진 폴더에 남습니다. 일기에는 320×180 축소본만 들어갑니다.
- read, gaze, find, sow, water, harvest, festival, photo는 일자와 리비전, 요청 ID를 확인해 한 트랜잭션 안에서 처리합니다. 같은 요청을 다시 보내면 지급액은 0입니다. 기존 행동은 수락된 요청의 트랜잭션에서 사건 코드만 남깁니다. 일기에는 원래 대화나 업무 내용을 복제하지 않습니다.
- 하루의 기준은 한국 표준시입니다. F6은 조명만 바꿉니다. 테마 놀이 5코인, 수확 3코인, 축제 8코인과 주최자 호감도 2는 각 항목별 하루 한 번입니다.
- update는 일반 게임 데이터 요청과 분리됩니다. check는 공개 저장소의 최신 정식 태그와 Windows 설치 파일, SHA-256 체크섬 파일의 메타데이터를 확인합니다. download는 확인해 둔 버전과 해시가 일치하는 경우에만 진행합니다. 설치 파일과 체크섬 파일의 해시·크기를 검사한 뒤 활성 공책의 updates 폴더에 완성된 파일만 남깁니다. 통신 오류는 플레이를 중단하지 않으며 설치 파일을 자동 실행하지 않습니다.

## 별도 실험 공책

실험용 서비스 인자는 `--lab --store "<원본 공책>/adventure-lab"`입니다. 먼저 `op=lab-open`에 원본 공책의 절대 경로를 `sourceStore`로 보냅니다. 최초 실행 시 원본 SQLite를 읽기 전용으로 열어 백업 API로 복사합니다. 원본이 비어 있거나 아직 그림을 확정하지 않았으면 기본 버디 새싹이를 만듭니다. 실험 공책에는 고유한 공책 ID와 원본 경로를 기록하며, 다시 열면 그동안의 실험이 이어집니다.

- `debug-ready`는 현재 `stage`의 다음 진화 조건을 채웁니다. 실제 진화 방향은 일반 공책과 똑같이 선택합니다.
- `debug-enter`는 지정한 `dungeonId`를 열어 첫 방에 입장합니다. 실험 중에는 다음 방 입장 에너지가 충전되며 전투와 보상은 공용 엔진이 계산합니다.
- `debug-rebirth`는 같은 그림에서 새 버디로 다시 시작합니다. 새 공책 ID, 원본 그림, 탄생 시 선택한 속성과 1단계 상태를 돌려줍니다. 초기화한 빈 실험 공책에서 호출하면 새싹이로 시작합니다.

## 새 버디와 공책 복구

탄생 기록이나 은신처에서 **새 버디 만들기 → 백업하고 초기화**를 선택하면 원본 그림, 이전 도안, 버디의 진행 상태와 마지막 위치를 개인 저장 폴더의 `backups/`에 SQLite 파일 하나로 보관합니다. 일반 자동 스냅샷은 `save-guard/`, 초기화 직전 사본은 `backups/`에 두며 공책별로 두 종류를 합쳐 최대 3개를 유지합니다. 현재 공책에 연결된 최신 초기화 사본을 보존하고 나머지 자리에는 최근 복구 지점을 둡니다. 시작 및 진행 저장 시 구조·그림 지문·게임 JSON을 검사합니다. 이동만 반복되면 스냅샷 쓰기는 최대 분당 1회로 합칩니다. 손상된 공책은 열 때 같은 공책 세대의 최근 정상 스냅샷으로 자동 복구하고, 손상된 파일은 `save-guard/original.damaged`로 보존합니다. 새 버전 또는 다른 형식은 원본을 유지한 채 오류를 표시합니다. 오래 보관할 공책은 별도 폴더에 복사해 두세요. 빈 공책에서 **최근 백업 보기**를 누르면 탐색기가 이번 백업을 선택합니다.

새 공책에서 생성을 선택하면 활성 AI가 원본을 다시 해석합니다. `load`와 `reset`은 현재 공책의 `notebookId`와 최근 자동 백업의 파일명 `backupName`을 반환합니다. 최초 공책의 ID는 빈 문자열입니다. 초기화 응답이 유실되면 `load`로 실제 상태를 읽습니다.

Windows의 기본 개인 저장 폴더는 `%USERPROFILE%\AppData\LocalLow\NotebookPets\NoteBuddy Atelier\notebook`입니다. `NOTEBUDDY_UNITY_STORE`를 지정한 경우 해당 경로를 사용합니다.

1. 게임을 완전히 종료하고 복구할 백업 파일을 개인 저장 폴더 밖에 복사합니다.
2. 현재 개인 저장 폴더를 다른 이름으로 바꿔 현재 진행 상태, 백업과 임시 기록을 함께 보관합니다.
3. 원래 경로에 빈 폴더를 만들고, 복구할 백업 사본을 그 안에 `buddy-unity-v1.sqlite3`라는 이름으로 넣습니다.
4. 게임을 열어 그림과 버디를 확인합니다. 기존 자동 백업도 이어서 보관하려면 2단계에서 보관한 `backups`의 자동 백업 `.sqlite3` 파일들을 새 폴더 아래 `backups`에 복사합니다.

## Windows 빌드와 오프라인 검증

저장소 루트에서 Python 3.11 이상으로 실행합니다.

```powershell
python -m venv .local/buddy-service-venv
$py = '.local/buddy-service-venv/Scripts/python.exe'
& $py -m pip install -r unity/service/requirements-build.txt
& $py -m unittest discover -v -s unity/service/tests
& $py unity/service/build.py --output .local/buddy-service
$env:BUDDY_SERVICE_TEST_EXE = (Resolve-Path .local/buddy-service/BuddyService.exe).Path
& $py -m unittest discover -v -s unity/service/tests
```

테스트는 임시 저장소와 합성 모델 응답을 사용합니다. 빌드 출력의 `BuddyService.exe`와 `BuddyRuntime/`을 함께 `StreamingAssets/`로 복사합니다. 런타임 폴더에는 공용 Python 게임 엔진, 탄생 어댑터, 종족·속성 데이터 및 이미지 템플릿이 들어 있습니다. 플레이어의 설치 파일에는 별도 Python 환경이 필요하지 않습니다.

The `likeness` object records posture, face depth, fringe, whiskers, and separate iris, detail and marking pigments from the active vision model. New analyses require the complete profile. Loading an older notebook keeps its saved figure. An unfinished older draft can request the profile using the original image.

## 업무 노트 검사

`python -m unittest discover -s unity/service/tests -p "test_office*.py"`로 날짜 경계, 중복 저장, 공책 격리, 전송 승인 및 미리보기를 확인합니다. Windows에서 빌드 의존성과 pywin32를 설치한 환경에서 `python -B -X utf8 unity/Tools/Smoke-Office.py --player "<player.exe>" --out "<captures>"`를 실행하면 별도 데스크톱과 테스트 공책에서 두 언어의 오늘 목록, 마감·회신 알림, 30분 뒤 다시 알림과 재실행, 알림 끄기, 업무 기록, Windows 파일 놓기 메시지 및 보고서를 검사합니다. 테스트용 자료만 생성하며 외부 AI를 호출하지 않습니다.

반복 업무는 `office_lists`에 일정과 항목별 최신 업무 ID를 저장합니다. `list-save`, `list-pause`, `list-resume`, `list-remove`는 요청 ID와 목록 리비전을 검사합니다. `office`에서 목록을 읽거나 알림을 확인할 때 같은 SQLite 쓰기 트랜잭션에서 도래한 항목을 일반 업무로 등록합니다. 새 실험 공책에는 개인 목록을 복사하지 않습니다. 설치판의 두 언어에서 목록 저장, 완료와 되돌리기, 일시정지와 재개, 보고 반영을 확인합니다.

`office-compare`는 `office-preview`와 파서를 공유하며 공책 열기 전에 처리됩니다. 서비스에는 파일 경로가 전달되지 않습니다. 비교 검사에는 XLSX와 CSV의 열 순서 변경, 중복 키, 생략 표시, 문장 비교, 탭 구분 취합과 Windows 복수 파일 드롭이 포함됩니다.

회의록 검사는 `office_tasks.py`의 한국어·영어 날짜 처리와 선택 등록을 다룹니다. `office/extract`는 원문을 저장하지 않고 후보만 반환합니다. `office/import-tasks`는 선택된 제목·기한·상태와 명시적인 승인만 받습니다. 공책의 최신 상태를 다시 확인하며 요청 한 건을 같은 트랜잭션에서 처리합니다. 입력 검증이 실패하면 전체 등록을 취소합니다. 설치판에서는 취소, 페이지 이동, 잘못된 날짜 수정, 선택 등록, 중복과 보고서 반영을 두 언어로 확인합니다.

알림은 공책의 `office_alarms`에 저장합니다. PC 현지 시각을 기준으로 하며 일반 공책에서 실험 공책으로 복사하지 않습니다. 플레이어는 다음 확인 시각이 됐을 때만 로컬 서비스에 `office/ring`을 요청합니다. 서비스는 최신 수정본을 읽고 SQLite 트랜잭션 한 번으로 오늘의 알림을 처리합니다. 백그라운드 응답에는 설정과 기한이 지난 할 일, 오늘 기한인 할 일, 확인할 회신의 건수만 들어갑니다. AI는 사용하지 않습니다.

## SpecForge

[SpecForge v0.1.2](https://github.com/kdkrkwhr/specforge/tree/b07b7f3405195641400db6a510d3079248adde7b)의 `scan_context.py`와 `verify_spec.py` 동작을 [specforge.py](specforge.py)에 맞게 옮겼습니다. 원본의 [MIT 고지](SpecForge-LICENSE.txt)를 런타임에 포함합니다. 서비스는 외부 저장소에서 스크립트를 받아 실행하지 않습니다.

| `work.action` | 계약 |
| --- | --- |
| `generate_spec` | 새 `requestId`와 `message`를 받습니다. 파일명·심볼·프로젝트 종류·검사 후보를 추리고 임시 폴더에서 도구를 비활성화한 CLI에 지시서만 요청합니다. `spec_ready`와 검증 결과를 반환합니다. |
| `spec_status` | 현재 공책·버디의 최신 지시서와 결과를 읽습니다. 모델에 다시 요청하지 않습니다. |
| `save_spec` / `open_spec_folder` | `specId`로 기록을 찾습니다. 저장 요청에는 원문과 두 경로도 필요합니다. 날짜와 제목으로 UTF-8 파일을 배타적으로 만들고, 폴더 열기 전에 파일의 위치와 바이트를 확인합니다. |
| `prepare_spec` | `specId`, `specMarkdown`, `workspacePath`, `specSavePath`, `provider`, `model`을 저장 기록과 다시 비교합니다. 승인 화면에 쓸 `approvalId`와 `resolvedCli`를 돌려줍니다. 유효 시간은 5분입니다. |
| `cancel_spec` | `specId`와 `approvalId`가 일치하는 대기 중인 승인 요청을 폐기합니다. |
| `execute_spec` | 방금 검토한 필드와 두 승인 응답, 새 `requestId`, 불리언 `approved=true`가 필요합니다. 실행 기록을 먼저 저장합니다. 로그인 확인 후 CLI를 시작하기 직전과 파일 적용 직전에 설정·파일 바이트·경로·CLI를 재확인합니다. 결과는 `execution_done` 또는 `execution_failed`입니다. |

검증은 제목, 목표, 대상 파일, 단계, 검사 방법과 관찰 가능한 완료 조건을 요구합니다. `[EDIT]`는 확인한 기존 소스이고 `[NEW]`는 부모 폴더가 존재하는 새 파일입니다. 참조만 하는 파일은 쓰기 대상에서 제외합니다. 지시서 검증은 사용자 승인과 별개입니다. 프로젝트 설정이나 원문이 바뀌면 새 지시서에서 다시 시작합니다. 승인 절차는 로컬 표준 입력으로 받은 요청과 게임 화면에서 검토한 내용이 일치하는지 확인하기 위한 것입니다.

### 실행과 검사 범위

- 경로는 로컬 절대 경로로 검사합니다. Windows 재분석 지점, 하드링크 파일, 개인 공책과 숨김·민감 파일, 중첩 저장소는 제외합니다. 프로젝트 안에 따로 지정한 지시서 폴더는 스캔하지 않습니다. 프로젝트 내부의 CLI는 로그인 확인 전부터 차단합니다. 기존 소스는 파일당 128KiB 이하 UTF-8로 제한합니다. 최대 5천 항목에서 64개 소스를 선정하며 실제 요청 시 필요한 파일이 빠질 수 있습니다. 비밀을 담은 요청은 입력하지 마세요.
- 구현 요청은 해당 Git 프로젝트에서 현재 CLI를 읽기 전용으로 실행합니다. 모델에는 승인한 지시서와 명시된 대상·참조의 코드만 제공합니다. CLI는 교체할 원문과 새 내용의 JSON을 반환합니다. 실행 파일이 바뀌거나 제안이 승인 범위를 벗어나면 멈춥니다. 코드 검토와 별도 프로젝트 테스트는 여전히 필요합니다.
- 지시서 문자열을 셸로 전달하지 않습니다. `python -m unittest discover -s tests -v` 또는 `node --preserve-symlinks --preserve-symlinks-main --test --test-isolation=none`을 선별된 소스와 제안 변경의 복사본에서 실행합니다. Node.js 검사는 저장된 지시서의 검증 명령을 유지하며, 실제 실행에는 Node.js 22와 26에서 모두 지원하는 같은 옵션의 별칭 `--experimental-test-isolation=none`을 씁니다. [Windows AppContainer](https://learn.microsoft.com/en-us/windows/win32/secauthz/appcontainer-isolation)에 별도 네트워크 기능을 부여하지 않고 하위 프로세스 생성을 제한합니다. 패키지 설치·사용자 환경·프로젝트 훅에 의존하는 테스트는 실패할 수 있습니다. 실행 불가, 테스트 0건, 건너뜀, 오류, 시간 초과가 확인되면 변경과 지급을 중단합니다.
- 테스트를 찾지 못한 프로젝트는 임시 Git 인덱스에서 `git diff --check`만 수행합니다. 공백 검사 성공과 실제 테스트 통과는 구분합니다. 표시한 검사에 성공하고 파일을 적용한 경우에만 공용 지갑에 코인과 XP를 한 번 지급합니다. 프로세스 강제 종료로 `executing_spec` 상태가 남으면 자동으로 재실행하지 않습니다. 그때는 프로젝트 변경 내역을 먼저 확인합니다.

### 실제 Windows 검증

로그인한 Codex, Git, Python, pywin32, Pillow가 필요합니다. 아래 검사는 테스트용 새 Git 저장소와 별도 공책만 사용합니다. `--execute`를 생략하면 작성과 저장 단계까지만 확인합니다. 실행 전 에디터용 서비스 또는 Windows 플레이어를 다시 빌드하세요.

```powershell
python -X utf8 unity/Tools/Smoke-SpecForge.py --editor "$editor" --out "$qa/editor" --execute
python -X utf8 unity/Tools/Smoke-SpecForge.py --player "$player" --out "$qa/player" --language both --execute
```

## Buddy Work

`work` accepts `run`, `status`, `rate` and `tip` for the active notebook and draft. `run` requires a fresh request ID. A local commission supplies `jobId` (`sort`, `letter` or `trail`), stores a ready result in the request language and uses the quick reward schedule. A free-form task supplies a text message and either `quick` or `thorough`. A rating may include `feedback` (`insight`, `empathy` or `courage`). The transaction updates the selected aptitude and Oliver’s friendship alongside XP and coins. The service records admission before calling the configured CLI. Reopening a result or settling a reward uses local data. `rate` and `tip` identify the completed work and carry their own request IDs. The service stores job results and receipts in `buddy_work` and settles rewards against the companion core in the same SQLite transaction. `awardedNow`, `awardedCoins` and `awardedXp` describe a new settlement for Unity effects.

기본 모드 설치본 검사는 개인 공책과 CLI 경로를 격리하고 실제 플레이어에서 두 언어의 그림·사진 미리보기, 탄생·돌봄·대화와 재실행을 검증합니다. 두 CLI의 상태를 확인하는 도중 게임을 종료하는 동작도 언어별 세 번 반복합니다.

```powershell
python unity/Tools/Smoke-OfflineMode.py --player "<설치 폴더>/NoteBuddy Atelier.exe" --photo "<사진 파일>" --out unity/Artifacts/OfflineMode/check
```
