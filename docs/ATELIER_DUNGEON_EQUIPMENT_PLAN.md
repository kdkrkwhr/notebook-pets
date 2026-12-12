# 아틀리에의 세 탐험지와 장비 제작 지시서

대상은 Windows용 NoteBuddy Atelier의 `feat/atelier-specforge` 브랜치다. 캐릭터와 작업실을 다듬은 `69680a6`에서 출발한다. 이번 작업의 끝은 산책으로 발견한 곳에 들어가 수호자를 이기고, 얻은 장식을 단 버디와 다음 실행에서도 만나는 것이다. 기존 다섯 던전, 공책, 아틀리에와 지옥문 연출을 유지한다.

## 1. 확인한 경로와 작업 경계

| 사용자 행동 | 현재 구현과 유지할 계약 |
| --- | --- |
| 산책과 입장 | [공용 엔진](../engine/engine.py)의 산책이 [던전 카탈로그](../engine/dungeons.py)를 호출한다. 미완료 입구나 원정이 없을 때 발견 확률은 25%다. 유효기간은 발견 후 24시간이다. 날짜와 일일 완료는 한국 시간 기준이다. |
| 방 선택 | `explore_<지역>`은 방마다 산책 에너지 1을 쓴다. `choice_id`로 안전한 길이나 제안을 선택한다. 정산된 방은 `next`, 에너지를 쓴 뒤 선택을 기다리는 방은 `choice`에서 재개한다. 이미 들어간 방은 시간이 지나도 선택할 수 있다. |
| 보상과 추억 | [수집품](../engine/collectibles.py)의 지역 순서대로 보유하지 않은 첫 장식을 한 개 지급한다. [추억](../engine/memories.py)의 지역별 첫 승리와 10코인, [서비스](../unity/service/buddy_adventure.py)의 브람 친밀도 2, 방 결과와 요청 영수증이 하나의 SQLite 트랜잭션으로 확정된다. |
| 소유와 착용 | [옷장](../engine/wardrobe.py)과 [착용 판정](../unity/service/buddy_collection.py)은 `collectibles`와 `unity_wardrobe.equipped`를 사용한다. 3D 장비는 비소모성 외형이다. 기존 2D 초상화용 `equipment.py`를 호출하지 않는다. |
| 사용자가 여는 화면 | 성장 수첩의 던전 지도와 마을 포털은 [같은 화면](../unity/Assets/Scripts/UI/DungeonJournalUI.cs)으로 연결된다. [도감](../unity/Assets/Scripts/UI/ItemCatalogUI.cs)과 루나 상점은 같은 미리보기와 착용 기능을 쓴다. |
| 실제 3D | [방 생성기](../unity/Assets/Scripts/World/DungeonGenerator3D.cs), [상대 모델](../unity/Assets/Scripts/World/DungeonEnemyCatalog.cs), [재생기](../unity/Assets/Scripts/World/DungeonAutoExplorer.cs)는 저장된 턴을 시각화한다. 장비는 [기존 소켓](../unity/Assets/Scripts/World/PetEquipmentManager.cs)에 고정한다. |

기존 지역의 ID, 일자에 따른 3~6개 방의 배치, 수호자 속성, 전투 배율과 드롭 순서는 변경하지 않는다. 새 던전도 동일한 저장 형식과 선택 토큰을 쓴다. 새로운 통화, 능력치, 과금, 유료 추첨, 외부 모델과 런타임 다운로드를 도입하지 않는다. 개인 공책, 기존 설치본, 다른 플랫폼의 화면, SpecForge, Steam과 릴리스는 범위 밖이다.

## 2. 발견과 플레이

일반 지역은 각각 가중치 4, 고대 용의 둥지는 1로 남아 있는 후보 중에서 선택한다. 여덟 곳 모두 후보라면 입구 발견 시 둥지는 1/29이다. 레벨 제한은 없다. 발견 즉시 지역과 난이도, 방 수, 수호자 속성을 확인할 수 있어야 한다. 실험 공책의 테스트 입장은 기존 격리 검사를 그대로 통과해야 한다.

| 지역과 ID | 방 순서와 도전 | 모습과 움직임 |
| --- | --- | --- |
| 숲의 유적 · Forest Ruins · `forestruins` | 입문 3방. 갈림길에서 시작해 회복의 샘을 거쳐 돌부엉이와 만난다. 자연·땅 속성 중 발견일에 정한다. 식물·새·요정에 기존 서식지 보너스를 준다. | 햇빛을 받은 석회암 아치, 이끼, 잎과 해시계. 나선 껍질의 이끼달팽이와 날개를 펼친 유적의 돌부엉이. |
| 버려진 연구소 · Abandoned Lab · `abandonedlab` | 중급 4방. 잠긴 표본함, 회복의 샘, 비상 전원, 프리즘 관측자 순서다. 표본함은 가시 보물함 규칙을 쓰고 전원은 체력 15%를 내어 이번 전투 공격력 25%를 얻는 제단 규칙을 쓴다. 번개·물 속성, 기계·유령 보너스를 쓴다. | 청록빛 배양관과 끊긴 배선, 도체가 박힌 타일. 떠다니는 코일해파리와 렌즈 둘레의 고리가 회전하는 프리즘 관측자. |
| 고대 용의 둥지 · Ancient Dragon’s Nest · `dragonnest` | 희귀 고난도 5방. 두 전투와 회복의 샘, 마지막 길목을 지나 별을 품은 고룡에게 도전한다. 마지막 방에서 수호자의 시험을 받으면 상대가 25% 더 강해지고 승리 시 맛있는 사료 1개를 더 받는다. 거절할 수도 있다. 불·어둠 속성, 드래곤·파충류 보너스를 쓴다. | 별빛 위에 솟은 암석, 둥지를 감싼 뼈대와 알, 별자리 문양. 알 껍질을 쓴 새끼용과 금빛 뿔과 큰 날개의 고룡. 지옥문의 용암 거신과 구별한다. |

보통 상대와 수호자 강도는 기존 `_dungeon_scale`을 사용한다. 숲은 0.26과 0.72, 연구소는 기존 일반식과 0.96, 둥지는 일반식에 0.08을 더하고 수호자는 1.12로 시작한다. 기본 수치, 8턴 상한, 회피·속성 상성, 체력 이월과 회복 규칙은 보존한다. 고정 난수로 승패 분포와 숙련에 따른 변화도 확인한다. 관찰에 따라 수치를 조정하면 근거를 남긴다.

## 3. 획득 순서와 착용

각 표에서 위에서 아래로 첫 미보유품을 받는다. 네 번째 장비만 희귀하다. 모두 소유한 경우 기존 완료 보상만 받는다. 루나 상점의 기존 일반 50코인, 희귀 150코인 규칙을 유지하고 구매품은 보상에서 건너뛴다. 미리보기와 회전은 무료이며 저장을 변경하지 않는다. 착용은 같은 슬롯만 교체하고 해제해도 장비는 남는다. 오라는 모든 체형에서 허용하고 나머지는 실제 소켓을 확인한다.

| 지역 | 장비와 고정 ID | 부위 | 알아볼 수 있는 형태 |
| --- | --- | --- | --- |
| 숲 | 도토리 탐험모 · Acorn Cap · `acorn-cap` | 머리 | 겹친 갈색 깍정이와 비스듬한 참나무 잎 |
| 숲 | 해시계 목걸이 · Sundial Pendant · `sundial-pendant` | 목 | 모래색 눈금판과 삼각 그림자침 |
| 숲 | 맴도는 담쟁이 · Ivy Orbit · `ivy-orbit` | 오라 | 줄기와 짝잎이 맴도는 고리 |
| 숲 | 돌부엉이 망토 · Owl Mantle · `owl-mantle` | 등 | 층층이 겹친 깃과 눈 무늬 |
| 연구소 | 이온 궤도 · Ion Orbit · `ion-orbit` | 오라 | 푸른 전자와 기울어진 궤도 |
| 연구소 | 표본병 목걸이 · Sample Vial · `sample-vial` | 목 | 금속 마개와 청록 액체층 |
| 연구소 | 회로 가운 · Circuit Coat · `circuit-coat` | 등 | 갈라지는 흰 자락과 분기하는 회로 |
| 연구소 | 프리즘 고글 · Prism Goggles · `prism-goggles` | 머리 | 투톤 렌즈와 관측기 다이얼 |
| 둥지 | 별날개 망토 · Starwing Mantle · `starwing-mantle` | 등 | 펼친 남빛 날개막과 금빛 날개뼈 |
| 둥지 | 달빛 용알 목걸이 · Moon Egg Locket · `moon-egg-locket` | 목 | 초승달 받침에 안긴 용의 알 |
| 둥지 | 혜성 무리 · Comet Orbit · `comet-orbit` | 오라 | 꼬리가 휘는 작은 별똥별 |
| 둥지 | 고룡의 별관 · Astral Diadem · `astral-diadem` | 머리 | 뒤로 휘는 두 뿔과 중앙의 별 |

## 4. 구현 순서와 호환성

1. 기존 5곳의 예전 탐험 기록과 장비를 고정한 회귀 테스트부터 추가한다. 공용 카탈로그와 보상 순서, 난이도와 지역별 제안을 추가한다. 추억 상한 9개는 첫 만남 1개, 진화 3개, 지역별 첫 승리 8개를 담도록 카탈로그에서 계산한다. 중복·형식·소속 검증은 유지한다.
2. [카탈로그 내보내기](../unity/service/export_catalog.mjs)에서 기존 24개 뒤에 Windows 장식 12개를 추가한다. 두 언어의 ID·순서·희귀도·부위를 검사한다. 제목·도전 설명·상태·보상·추억과 상점 안내까지 한영으로 표시한다.
3. 지도와 도감에서 여덟 지역을 선택할 수 있게 하고 결과에서 획득한 장비를 찾기 쉽게 연결한다. 이름표, 색 이외의 실루엣, 지형, 입자, 소켓에 부착한 장비와 아이콘을 직접 만든다. 재생 속도, 일시정지, 건너뛰기와 재접속은 정산을 호출하지 않는다.
4. 격리된 Windows 설치본에서 이전 빌드로 만든 실험 공책과 새 공책을 모두 확인한다. 즉시 입장만 실험 공책에 한정하고, 일반 공책의 해금과 유효기간은 실제 공용 엔진 경로에서도 검증한다.

## 5. 수락 기준

- 만료 전 재개, 입장한 방에서의 만료, 일일 중복 차단, 실패·무승부·일반 방의 장비 미지급, 요청 ID 재전송과 오래된 선택 거절, 동시 요청, 4종 완성 후 무중복, 구매 선점과 실제 저장 호환을 검사한다.
- `python -B -X utf8 tools/check_docs.py`와 `node unity/service/export_catalog.mjs --check`, `python -m unittest discover -s tests -p "test_*.py" -v`, `python -m unittest discover -s unity/service/tests -v`, `python -m unittest discover -s unity/Tools/tests -v`가 실패·건너뜀 없이 끝나야 한다.
- [Windows 장면 검증](../unity/VILLAGE-AND-ENCOUNTERS.md#checking-a-windows-build)에 따라 `HideoutMovementChecks`, `VillageChecks`, `DungeonEncounterChecks`, `WildEncounterChecks`를 D3D11 PlayMode에서 각각 실행한다. C# 오류와 새 경고는 0이어야 한다. 기존 다섯 지역과 신규 세 지역의 일반 상대·수호자 16종, 체력과 충돌 시점, 기존 소켓을 확인한다.
- `BuildPipelineWin64.Build`로 만든 번들과 격리 설치본에서 `Verify-Bundle.py`를 실행한다. `Smoke-VillageRelease.py`, `Smoke-Adventure.py`, `Smoke-Collection.py`와 새 탐험 검사를 실행한다. 한·영 모두 실제 지도 → 방 선택 → 수호자 → 보물상자 → 도감 → 착용 → 종료 후 다시 실행을 세 곳에서 각각 캡처한다. 두 번째 실행의 저장 장비 ID, 코인, 추억, 착용 상태와 중복 지급 여부를 비교한다.
- 개인 설치본과 공책은 열지 않는다. 검증 로그와 장면은 `unity/Artifacts/SpecForge/dungeon-art/` 아래에 보관한다. 실패·미실행과 통과를 구분하고 확인한 변경만 기능 브랜치에 올린다.
