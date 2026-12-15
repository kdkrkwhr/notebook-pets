# 노트버디 아틀리에

Windows용 Unity 3D 게임입니다. 공책에 그린 버디를 탄생시키고, 책 지붕이 있는 오두막의 마당과 방에서 함께 걸을 수 있습니다.

공방이나 마이홈의 **설정 → 일반 → 표시 언어**에서 게임 언어를 바꿀 수 있습니다. 처음에는 Windows 표시 언어를 따르며, 이후에는 마지막 선택을 기억합니다. 버디 이름과 저장한 대화는 작성한 언어로 유지됩니다. [English game guide](../README.md)

**설정 → 일반 → 테마**에서 공책을 고르면 공방과 수첩, 오두막 너머의 하늘, 마당과 마을의 풍경이 함께 바뀝니다. 처음에는 **고요한 밤**으로 열리며 다음 실행부터는 선택한 테마를 기억합니다. [테마 선택 화면](Captures/diorama/themes-ko.png) · [그림 공방](Captures/diorama/birth-ko.png) · [고요한 밤](Captures/world-themes/night-ko.png) · [얼음왕국](Captures/world-themes/icekingdom-ko.png)

[마을 지도와 던전·산책 몬스터 도감](VILLAGE-AND-ENCOUNTERS.md)

## 처음 플레이하기

1. `NoteBuddy-Atelier-Setup.exe`를 실행하고 시작 메뉴에서 **NoteBuddy Atelier**를 엽니다.
2. **직접 그리기**로 512×512 공책에 버디를 그리거나 **이미지 업로드 → 이미지 선택**에서 PNG·JPEG·WebP 한 장을 엽니다. 파일 미리보기를 확인하고 그대로 생성할 수 있습니다. **공책에 덧그리기**를 누르면 편집용 복사본을 만듭니다.
3. **이 그림으로 버디 만들기**를 누르면 기본 모드가 이 PC에서 그림의 색과 실루엣으로 입체 도안을 만듭니다. **설정 → AI 연결**에서 로그인한 Claude Code 또는 Codex를 선택할 수도 있습니다. 새 도안의 AI 분석에 실패하면 기본 도안이 열립니다. 게임은 검증한 파츠와 원본을 로컬 공책에 저장합니다.
4. 턴테이블을 드래그해 앞·뒤를 확인하고, 이름·종족·속성을 확정하세요. 0.5.3 미확정 AI 도안은 **AI로 SD 만들기**, 초기 로컬 도안은 AI 모드에서 **AI로 다시 그리기**로 같은 원본을 다시 해석할 수 있습니다. 이미 탄생한 버디는 기존 외형과 진행 상태로 열립니다.
5. 바닥을 클릭해 걷고 드래그로 시점을 돌립니다. 휠은 확대·축소, WASD와 방향키를 누르고 있으면 연속 이동입니다. 현관을 클릭하거나 오른쪽 위 버튼을 누르면 버디가 문으로 걸어가 방과 마당을 오갑니다. 방 액자에서 처음 그린 그림을 볼 수 있습니다. 채팅 입력 중 Esc를 누르면 다시 이동할 수 있습니다.

### 0.9.0에서 외형 비교하기

미리보기에서 **원본 비교**를 누르고 오른쪽의 버디를 드래그해 옆과 뒤도 확인하세요. 동료 정보에서 **기본 도안 다듬기** 또는 **AI 도안 다듬기**를 열면 느낌·눈 크기·체형·머리·등·꼬리·무늬·색감을 바꿀 수 있습니다. 조절 중 **원래대로**는 자동 도안을 복원하고 **미리보기 완료**는 동료 정보로 돌아갑니다. 보정 내용은 **탄생 확정하기**에서 저장되며, 확정 전에 게임을 닫으면 자동 도안으로 다시 열립니다. 비교와 보정은 오프라인으로 동작합니다.

[0.8.1과 0.9.0의 비교](Captures/fitting/README.md) · [Windows 설치판에서 본 한국어 비교 화면](Captures/fitting/compare-ko.png) · [English comparison](Captures/fitting/compare-en.png)

새 기본 도안은 종족별 평균 윤곽과 내부 선을 참고합니다. 배경이 단순하고 한 마리가 정면을 향하는 그림에서 특징을 읽기 쉽습니다. 선만 그린 그림은 가슴 문양으로 남길 수 있습니다. 풍경이 많은 사진, 겹친 인물, 옆모습에서는 추정이 달라질 수 있습니다. 이전 기본 도안은 탄생 확정 전에만 **새 도안 적용**을 선택해 바꿀 수 있습니다.

기본 모드와 AI 모드는 같은 네 체형과 머리·등·꼬리 소켓별 장식을 사용합니다. 종족 화살표는 9종 프리셋, 속성 화살표는 8종 배지를 미리 봅니다. 원래 종족으로 돌아가면 저장된 원래 조합을 복원합니다. 다리가 있는 버디는 관절을 움직여 걷고 공중형 버디는 떠서 이동합니다. 한 장에서 보이지 않는 뒷면과 세밀한 손그림 무늬는 추정되며 모양 재현에는 차이가 있습니다. 탄생한 버디와 집은 오프라인으로 열 수 있습니다. [설치본에서 본 손그림과 사진의 정면·측면·후면](Captures/basic-mode/turntable-ko.jpg)

비교 화면의 고양이 사진은 Stefan van der Walt가 CC0로 제공한 Chelsea입니다. [scikit-image 원본 설명](https://scikit-image.org/docs/stable/api/skimage.data.html#skimage.data.cat)

게임은 개인 Windows 계정의 `%USERPROFILE%\AppData\LocalLow\NotebookPets\NoteBuddy Atelier\notebook`에 원본 그림, 3D 구성, 탄생 기록, 구역과 위치를 저장합니다. 개발·테스트에서는 `NOTEBUDDY_UNITY_STORE`로 별도 폴더를 지정할 수 있습니다.

이미지 업로드는 최대 16MiB, 한 변 4096픽셀 이하의 정지 이미지를 지원합니다. 사진의 회전 방향, 가로세로 비율과 투명도를 반영해 최대 2048픽셀·4MiB PNG를 만들고 이 이미지를 분석과 액자에 사용합니다. 활성 AI와 도구별 모델·경로도 같은 공책에 저장하며, 공방과 아지트에서 변경할 수 있습니다.

## 실제 플레이 화면

[한국어 홈](Captures/diorama/home-ko.png) · [아틀리에 설정](Captures/diorama/settings-ko.png) · [English HUD](Captures/diorama/home-en.png) · [기본 모드 안내](Captures/diorama/basic-ko.png) · [연출 및 검사 결과](../DIORAMA_POLISH_REPORT.md)

실내·앞마당·마을에서 **H** 또는 **설정 → 사진 모드**로 UI를 숨깁니다. 드래그·휠로 구도를 잡고 **Q/E**로 카메라를 기울입니다. **R**로 수평을 맞추고 **F9**로 사진 폴더의 NoteBuddy Atelier에 PNG를 저장합니다. **H/Esc**는 원래 카메라와 UI를 복원합니다.

오두막·마당·마을·던전·포토 모드 사이를 오가면 음악이 부드럽게 바뀝니다. **설정 → 소리**에서 배경 음악과 효과음의 음량을 각각 조절할 수 있습니다. 발소리는 잔디·나무 바닥·다리에 맞춰 바뀝니다. [오디오 파일과 재생 설정](Assets/Audio/README.md)

### 공책에 따라 달라지는 풍경

| 공책 | 마당에서 찾아볼 것 | 마을 광장에서 찾아볼 것 |
|---|---|---|
| 기본 공책 | 종이처럼 포개진 언덕, 초록 잔디 위를 구르는 잎 | 돌길과 초록 화단 |
| 고요한 밤 | 초승달, 별자리, 현관등과 개울의 달빛 | 가로등 아래 퍼지는 불빛과 은빛 분수 |
| 지옥문 | 일식과 화산 능선, 둔덕의 갈라진 검은 바위 | 붉은 등불과 피어오르는 불씨 |
| 얼음왕국 | 오로라와 설산, 지붕과 소나무의 눈 | 분수 턱의 눈과 길가의 얼음 결정 |
| 몽환의 숲 | 보랏빛 숲 아래 빛나는 버섯과 포자 | 화단의 연보라 꽃과 반딧불 |
| 침몰한 왕궁 | 수면에서 비치는 빛, 산호와 기포 | 분수 가장자리의 진주와 바닥의 물결빛 |
| 잊혀진 태엽도시 | 시계탑과 다리 옆에서 도는 황동 톱니 | 분수를 감싼 시계 눈금과 증기 |

**F6**은 마이홈과 포토 모드에서 아침(07:00) → 낮(12:00) → 노을(18:15) → 밤(23:00) → 테마 기본 시간 순으로 빛을 바꿉니다. 고요한 밤의 기본 시간은 23시이고 나머지 여섯 테마는 PC 시각을 따릅니다. 같은 테마를 다시 누르거나 문을 오가도 미리보기는 이어집니다. 다른 테마를 고르면 약 0.85초에 걸쳐 새 테마의 기본 조명으로 바뀝니다. 미리보기 시각은 저장하지 않습니다.

실내에는 창빛과 바깥 배경만 들어옵니다. 눈과 기포는 마당과 마을에서만 보이며 **H**로 포토 모드를 열고 **F9**로 찍은 사진에도 담깁니다. 쌓인 눈은 처음부터 보이는 장식입니다. 테마를 바꿔도 걸어갈 수 있는 길과 가구 배치는 같습니다.

조작을 쉬면 버디가 아지트 안에서 짧게 산책합니다. 아래의 **밥 주기**나 **간식 주기**를 누르면 산책을 멈추고 그릇 앞으로 걸어가 먹습니다. 몸을 클릭하거나 문지르면 쓰다듬고, **놀아주기**와 **재우기** 버튼으로도 돌볼 수 있습니다. 왼쪽 위에 포만감과 친밀도가 표시됩니다. 사료 수량과 행동 쿨타임은 공용 Python 엔진이 계산합니다.

입력창에 쓴 말은 **보내기** 또는 Enter로 전송합니다. 기본 모드는 현재 포만감·친밀도·진화 단계와 탐험 기록에 맞춰 이 PC에서 답합니다. AI 모드는 활성 CLI를 사용하며 응답에 실패하면 말풍선에 기본 모드 대사를 표시합니다. 최근 대화와 상태는 같은 로컬 공책에 저장합니다.

Windows에서 **밖으로 부르기**를 누르면 같은 버디가 작업 표시줄 위를 걷습니다. 빈 공간에서는 다른 앱을 조작할 수 있습니다. 왼쪽 클릭으로 쓰다듬고, 왼쪽 드래그로 옮기고, 우클릭으로 급식·간식·대화·귀가 메뉴를 엽니다. 에디터 Play 모드에서는 **바탕화면 미리보기**로 Game 뷰 안에서 같은 조작을 확인할 수 있습니다. 창 투명도와 다른 앱으로의 클릭 전달은 Windows 플레이어에서 확인합니다.

호흡, 걸음, 눈 깜빡임과 접촉 그림자는 로컬에서 재생됩니다. 개발자는 [RecipeBuddy 프리팹](Assets/Resources/RecipeBuddy.prefab)의 Inspector에서 호흡 주기, 부유 모션, 도약 높이, 착지 탄성, 진행 방향 기울기와 그림자 농도를 조절할 수 있습니다.

| 컴포넌트 | 프리팹 기본값 |
| --- | --- |
| [PetProceduralAnimator](Assets/Scripts/World/PetProceduralAnimator.cs) | 호흡 초당 0.48회, Y축 ±4.5%. 걸음 높이 0.11, 접지 압축 11%, 정점 신장 9%, 전방 기울기 4°. 부유형의 기본 높이 0.13, 대기 진폭 0.035. 기쁨은 1.1초 동안 높이 0.42로 두 번, 놀람은 0.75초 동안 웅크렸다 흔들립니다. |
| [PetSegmentWaveAnimator](Assets/Scripts/World/PetSegmentWaveAnimator.cs) | 대기 0.65 Hz, 이동 1.7 Hz. 꼬리 끝의 좌우 진폭은 10°/24°, 상하 진폭은 4°/9°입니다. 마디당 위상차 0.6 rad, 추종 지연 0.075초를 프리팹 Inspector에서 조절합니다. |
| [PetBlinkController](Assets/Scripts/World/PetBlinkController.cs) | 2.5~5초 간격에 0.12초 동안 눈을 감았다 뜹니다. 감았을 때 높이는 원래 눈 높이의 10%입니다. |
| [PetVisualEnhancer](Assets/Scripts/World/PetVisualEnhancer.cs) | 광택 0.20, 그림자는 지면 위 0.01에 표시합니다. 높이 0.45에서 그림자 폭과 농도가 착지 때의 70%, 40%에 이릅니다. |

Windows판은 URP에서 버디에 부드러운 2단 명암, 가장자리 역광, 갈색 외곽선을 그립니다. 유년기 버디는 하나의 곡면에 몸·목·볼을 이어 만들고 도안에 저장한 무늬를 표면에 입힙니다. 탄생 화면에서는 세 방향의 조명 아래 피규어를 드래그해 한 바퀴 돌려 볼 수 있습니다.

[같은 아기 용의 옆모습](Captures/figurine-turned.png) · [탄생 후 마당에서](Captures/figurine-home.png)

마디가 있는 도안은 머리에서 목·몸통·꼬리 끝 순으로 연결합니다. 이름에 있는 마디 번호를 우선하고, 번호가 없으면 인접한 볼륨을 따릅니다. 눈·주둥이와 머리 장식은 머리에 붙어 있습니다. 눈이나 주둥이의 위치로 정면을 보정하며, 대기 중에는 카메라를 향합니다. 쓰다듬거나 말풍선이 뜨면 1.5초 동안 파동 속도와 진폭이 두 배가 됩니다. 기존 공책은 다음 실행부터 이 모션을 사용합니다.

| 한국어 공방 | 아틀리에 설정 |
| --- | --- |
| ![빈 공책에 그림을 그리는 공방](Captures/diorama/birth-ko.png) | ![언어와 AI, 공책 데이터 관리](Captures/diorama/settings-ko.png) |
| **책마당** | **오두막 실내** |
| ![돌봄과 대화 버튼이 있는 책마당](Captures/diorama/home-ko.png) | ![책상에 조명을 켠 밤의 작업실](Captures/workshop-light/ko-night.png) |

[작업실의 낮과 밤, 글 쓰는 책상과 작업대에서 찍은 Windows 화면](Captures/workshop-light/README.md)

[새싹이의 필기와 기어 조립 영상](Captures/work-motion/README.md)은 설치본에서 같은 카메라로 녹화했다. `Smoke-HudPhoto.py`에 `--work-reel`을 추가하고 비어 있는 출력 폴더를 지정하면 이동부터 소개까지의 원본 JPEG와 `times.csv`가 언어와 작업 장소별로 남는다. 각 행은 녹화 경과 시간(ms), 작업 상태, 작업 위치에 도착한 뒤 흐른 시간(ms) 순서다. 검사 중에는 여행자 모자를 씌워 자세를 확인하고 동작 도중에 중단한 뒤 액자와 문을 바로 조작한다.

아래 화면은 Windows 테스트 창 위에 버디를 불러낸 모습입니다. 체크무늬는 뒤에 열린 창에 그려져 있고, 빈 타일을 클릭하면 그 창이 입력을 받습니다.

![투명 바탕화면 버디와 우클릭 돌봄 메뉴](Captures/desktop-menu.png)

## 성장·탐험 수첩

아지트에서 **성장·탐험 수첩**을 열면 현재 버디의 다섯 가지 성장 기록을 볼 수 있습니다. **훈련하기**와 **산책하기**로 경험을 쌓고, 산책에서 만난 이야기의 선택지를 끝까지 진행하면 완결 횟수가 올라갑니다. 엔진이 세는 돌봄은 밥·간식·놀이·수면입니다.

| 다음 단계 | 레벨 | 돌봄 | 훈련 | 산책 | 이야기 완결 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 성장기 | 10 | 10 | — | 3 | — |
| 성숙기 | 30 | 30 | 10 | 15 | — |
| 완전체 | 50 | 60 | 25 | 30 | 3 |

조건을 채우고 진행 중인 선택을 마치면 **진화하기**가 열립니다. 기존 속성 유지와 다른 속성 두 가지 중 하나를 확정하면 3D 변신이 시작됩니다. **성장 앨범**에서 도달한 단계를 골라 당시 속성과 기록을 읽고, 모델을 좌우로 드래그해 돌려 보세요. 새싹기에서는 부화 알도 미리 볼 수 있습니다.

저장소의 `notebook.example.json`은 공책 경로를 지정하는 설정 예시입니다. 설치판의 실제 세이브는 `notebook/buddy-unity-v1.sqlite3`입니다. 서비스가 그 안의 `companion.core` JSON을 공용 Python 엔진에 전달하고 진화 경로, 원정 진행, 보상을 트랜잭션으로 저장합니다. 앨범은 최초 그림의 3D 도안과 단계별 속성 기록으로 당시 모습을 재구성합니다.

산책에서 입구를 발견하면 **던전 지도**에서 탐험을 시작합니다. 버디가 3~6개 방을 걸어가고, 이벤트에 도착하면 경로를 선택합니다. 위쪽 버튼으로 일시정지, 1배·3배속, 현재 연출 건너뛰기를 조절합니다. 각 방은 산책 에너지 1회를 사용합니다. 도중에 마이홈으로 돌아오면 지도에서 이어갈 수 있습니다. 수호자를 이긴 뒤 보물상자에서 실제 획득한 코인과 지역 아이템을 확인하세요. **획득 장비 보기**를 누르면 그 장비의 도감 페이지가 열립니다. **버디에게 착용**을 눌러야 옷차림이 바뀝니다.

- **숲의 유적**은 세 방을 지나는 입문 코스입니다. 두 번째 방에서 충분히 쉰 뒤 돌부엉이를 만나세요.
- **버려진 연구소**는 네 방을 지나는 중급 코스입니다. 표본함을 열어 보급품을 얻거나 비상 전원을 켜 체력과 공격력을 맞바꿀 수 있습니다.
- **고대 용의 둥지**는 다섯 방을 지나는 희귀 고난도 코스입니다. 마지막 시험을 수락하면 고룡이 25% 강해집니다. 이때 이기면 맛있는 사료 하나를 더 받습니다. 시험을 거절해도 승리하면 장비를 받을 수 있습니다.

탐험 중인 곳이나 열린 입구가 없을 때 산책에서 입구를 발견할 확률은 25%입니다. 아직 여덟 곳을 모두 발견할 수 있다면 입구 29개 중 평균 한 개가 고대 용의 둥지입니다. 입장은 발견 후 24시간 동안 가능합니다.

#### 플레이 화면

[진화 방향 세 가지](Captures/evolution-options.png) · [3D 변신](Captures/evolution.png) · [완전체 앨범](Captures/growth-album.png) · [보물상자와 실제 보상](Captures/dungeon-results/ko-victory.png)

탐험이 끝나면 버디가 이쪽을 바라봅니다. 수호자를 이기면 열린 상자 옆에서 장비와 보상을 확인할 수 있습니다. [무승부 화면](Captures/dungeon-results/ko-draw.png)에서는 양쪽의 남은 체력을 함께 볼 수 있습니다. 입장 시간이 지나도 이미 들어간 방에서 이기면 **방 클리어**로 표시됩니다. [한국어·영어 결과 화면과 장비 착용 비교](Captures/dungeon-results/README.md)

| 테마 | 조명과 안개 | 환경 입자 | 수호자의 방 |
| --- | --- | --- | --- |
| 지옥문 | 주황 조명 · 잿빛 자주 안개 | 떠오르는 불씨 | [잿불의 문지기](Captures/guardian-hellgate.png) |
| 얼음왕국 | 얼음빛 조명 · 옅은 푸른 안개 | 떨어지는 눈송이 | [서리 왕관의 수호자](Captures/guardian-icekingdom.png) |
| 몽환의 숲 | 연두 조명 · 보랏빛 안개 | 빛나는 반딧불이 | [꿈을 먹는 사슴](Captures/guardian-dreamforest.png) |
| 침몰한 왕궁 | 청록 조명 · 바닷빛 안개 | 떠오르는 물방울 | [심해의 왕관지기](Captures/guardian-sunkenpalace.png) |
| 잊혀진 태엽도시 | 황동빛 조명 · 회갈색 안개 | 회전하는 톱니바퀴 | [거대 태엽 골렘](Captures/guardian-clockworkcity.png) |
| 숲의 유적 | 해시계와 이끼 덮인 석조 아치 | 흩날리는 잎 | [유적의 돌부엉이](Captures/guardian-forestruins.png) |
| 버려진 연구소 | 푸른 배양조와 끊어진 배선 | 떠오르는 기포 | [프리즘 관측자](Captures/guardian-abandonedlab.png) |
| 고대 용의 둥지 | 보랏빛 바위와 별자리 | 깜박이는 별 | [별을 품은 고룡](Captures/guardian-dragonnest.png) |

### 테스트 공책

Windows 시작 메뉴에서 **NoteBuddy - 성장·던전 실험실**을 실행하세요. 에디터에서는 **NoteBuddy → 성장·던전 테스트 공책**에 체크하고 `Assets/Scenes/Notebook.unity`를 Play합니다. 일반 공책 아래 `adventure-lab` 폴더에 저장된 버디의 사본을 만들고, 탄생한 버디가 없는 PC에서는 샘플 버디로 시작합니다.

1. 수첩의 **다음 진화 조건 채우기**를 누른 뒤 세 카드 중 하나를 선택해 변신을 확인합니다. 완전체에서는 테스트 공책을 새싹기부터 다시 시작할 수 있습니다.
2. **던전 지도**에서 원하는 테마의 **테스트 입장**을 누릅니다. 실험실에서는 다음 방의 에너지 충전을 기다릴 필요가 없습니다.
3. 별도 저장 폴더에서 Windows 설치본의 진화·앨범·여덟 던전을 자동 검증하려면 아래 명령을 실행합니다. `--out`은 새 경로를 사용합니다.

```powershell
python -X utf8 unity/Tools/Smoke-Adventure.py --player "$env:LOCALAPPDATA/Programs/NoteBuddy Atelier/NoteBuddy Atelier.exe" --out .local/adventure-smoke
```

## 아이템 도감과 오늘의 일과

아지트의 **성장·탐험 수첩 → 아이템 도감**에서 지역을 고르거나 **보유 아이템**만 볼 수 있습니다. 항목을 고르면 버디에게 입힌 모습이 보입니다. **버디에게 착용**을 누르면 저장되며, 같은 부위의 이전 장식은 보관함에 남습니다. 아지트·바탕화면·던전은 현재 옷차림을 공유합니다.

| 지역 | 머리 · HeadSocket | 목 · NeckSocket | 등 · BackSocket | 주변 · AuraSocket |
| --- | --- | --- | --- | --- |
| 공용 | 작은 여행자 모자 | 빨간 목도리 | 초보 탐험가 망토 | 작은 별빛 |
| 지옥문 | 잿불 뿔 장식 | 봉인석 펜던트 | 타오르는 망토 | 떠도는 잿불 |
| 얼음왕국 | 서리 왕관 | 눈꽃 목도리 | 오로라 망토 | 흩날리는 눈송이 |
| 몽환의 숲 | 달빛 화관 | 이슬방울 목걸이 | 나비 망토 | 반딧불 무리 |
| 침몰한 왕궁 | 산호 진주 왕관 | 진주 조개 펜던트 | 물결 망토 | 심해 물방울 |
| 잊혀진 태엽도시 | 태엽 고글 | 회중시계 목걸이 | 황동 톱니 망토 | 작은 태엽 무리 |
| 숲의 유적 | 도토리 탐험모 | 해시계 목걸이 | 돌부엉이 망토 | 맴도는 담쟁이 |
| 버려진 연구소 | 프리즘 고글 | 표본병 목걸이 | 회로 가운 | 이온 궤도 |
| 고대 용의 둥지 | 고룡의 별관 | 달빛 용알 목걸이 | 별날개 망토 | 혜성 무리 |

여행자 모자는 새 버디와 기존 버디 모두에게 주는 선물입니다. 루나의 상점에서 일반 장신구는 50코인, 희귀 장신구는 150코인으로 구입합니다. 지역 장신구는 던전 수호자에게서도 얻을 수 있고 이미 산 장신구는 보상 후보에서 제외됩니다. 실제 도안에서 확인한 머리와 몸통 위치에 장식을 맞춥니다. 손이나 몸통이 없는 버디도 아이템을 보관하고 주변 효과를 착용할 수 있습니다.

[신규 세 지역의 장식 12종](Assets/Resources/ExpeditionItems.png) · [기존 24종의 3D 착용 모습](Captures/equipment-24.jpg) · [아홉 종족 샘플 비교](Captures/equipment-species.jpg) · [서리 왕관 미리보기](Captures/catalog-crown.png) · [아지트에서 네 부위 착용](Captures/home-equipped.png)

**산책하기**는 에너지 1회를 씁니다. 최대 5회까지 5분에 1회 충전됩니다. 산길·정원·쉼터·강가·공방·시장의 이야기는 각각 3장으로 이어집니다. 선택 전 게임을 닫았다면 **산책 이야기 이어가기**에서 같은 선택지를 이어갑니다. 결과에는 실제로 획득한 경험치와 친밀도, 변화한 성격 수치, 마지막 장의 코인이 표시됩니다. 네 성격 수치는 누적된 행동에 따라 서서히 변합니다.

**오늘의 일과**에서는 한국 시간 기준으로 하루 한 번 출석 선물(기본 경험치 50·사료 3개)을 받습니다. 밥 주기·훈련·산책을 한 번씩 마치면 퀘스트 보상(기본 경험치 30·희귀 사료 1개·3코인)을 수령할 수 있습니다.

[산책 중 만난 선택지](Captures/walk-choice.png) · [선택 결과와 성격 수치](Captures/walk-ending.png) · [오늘의 일과 보상 화면](Captures/daily-rewards.png)

## 업무 노트

바탕화면 버디를 우클릭해 **업무 노트**를 누르거나, 마이홈의 **수첩 → 업무 → 업무 노트**로 들어갑니다. 기록에는 게임 재화·평가·AI 연결이 필요하지 않습니다.

### 오늘의 업무와 알림

노트를 열면 **오늘**에 확인할 업무가 나옵니다. **기한 지남**과 **오늘 마감**은 할 일을, **회신 확인**은 기한이 없거나 기한이 된 회신 대기를 보여 줍니다. 한 업무는 한 곳에만 표시합니다. 분류를 누르면 해당 항목만 남고 다시 누르면 전체가 보입니다. **완료**를 누르면 오늘 목록에서 빠지고 보고서에는 실적으로 남습니다. 다음 날짜의 일과 기한 없는 할 일은 **기록**에 있습니다. **오늘 → 새 기록**의 기본 기한은 오늘입니다.

**오늘 → 알림 설정**에서 PC의 시각을 24시간제로 입력하고 **알림 켜기**를 누르세요. 처음에는 꺼져 있습니다. 마이홈이나 바탕화면에서 버디가 할 일과 회신 건수만 조용히 알려 줍니다. AI 연결은 필요 없습니다. 대화, 사진 촬영, 업무 노트 등 다른 화면을 사용 중이면 기다립니다. 확인할 일이 없으면 알리지 않습니다. 앱이 꺼져 있으면 그날 다시 열 때 확인합니다. 같은 날 재시작하거나 시각을 변경해도 이미 받은 알림은 반복하지 않습니다. **30분 뒤 다시**를 누르면 남은 업무를 다시 확인합니다. 자정을 넘겨 미룬 경우에는 다음 날의 알림으로 계산합니다. **알림 설정 → 알림 끄기**로 중단합니다.

[오늘 화면](Captures/office/today-ko.png) · [알림 설정](Captures/office/clock-ko.png) · [버디 말풍선](Captures/office/reminder-ko.png)

### 프로젝트 체크리스트와 반복 업무

1. **체크리스트 → 새 목록**에서 이름과 할 일을 적으세요. 한 줄에 하나씩 최대 30개입니다. 한 줄만 입력하면 반복 업무 한 건을 관리할 수 있습니다. **한 번**을 고르면 즉시 등록하며 기한을 비울 수 있습니다.
2. 매일, 평일(월~금), 매주, 매월, 월말 중 하나를 고르고 시작일을 입력하세요. 매주는 시작일의 요일을 따릅니다. 예를 들어 금요일에 주간보고를 준비하려면 첫 금요일을 지정하세요. 매월 31일은 2월에 말일로 조정하고 3월에는 다시 31일에 등록합니다. 월말은 달력의 마지막 날입니다.
3. **목록 저장**을 누르세요. PC의 현재 날짜에 맞춰 업무 노트를 열거나 알림을 확인할 때 등록됩니다. 앱을 며칠 쉬어도 항목마다 가장 먼저 놓친 기한 한 건만 남습니다. 아직 진행 중인 일은 기한을 유지합니다. 완료한 일은 다음 기한에 새로 등록됩니다.
4. 목록에서 진행률과 다음 등록일을 확인하고 **완료** 또는 **되돌리기**를 누르세요. **기록**과 **보고서**에도 반영됩니다. **일시정지**하면 새 업무 등록만 멈춥니다. **반복 재개**는 오늘부터 일정을 계산합니다. 목록을 수정하거나 삭제해도 이미 등록한 업무는 기록에 남습니다. 기존 업무의 제목이나 기한은 **기록 → 열기**에서 별도로 바꿉니다.

[반복 설정](Captures/office/schedule-ko.png) · [체크리스트](Captures/office/checklist-ko.png)

### 여러 파일 비교와 보고서 작성

1. **업무 맡기기 → 파일 비교 → 파일 추가**에서 문서 2~5개를 선택하거나 바탕화면 버디에게 함께 놓으세요. 아래 단일 문서와 같은 형식과 읽기 제한을 적용합니다. 파일당 최대 8 MiB, 합계 16 MiB입니다.
2. 첫 파일 A와 나머지를 각각 비교합니다. 지난달과 이번 달의 순서가 반대라면 지난달 파일에서 **기준 지정**을 누르세요. **비교하기**를 눌러야 파일 내용을 읽습니다. 파일명과 경로는 PC의 화면에서만 사용합니다.
3. **변경 비교**에서 CSV와 XLSX의 첫 행에 있는 열 이름이 일치하면 열 순서를 맞춥니다. A의 첫 열에서 각 항목을 찾고 추가·삭제·변경 내역을 보여 줍니다. 중복되거나 빈 항목은 줄 단위로 비교합니다. 숫자 열의 단순 합계와 증감은 단위나 소계가 섞여 있는지 원본과 대조해 주세요. 증감률은 기준값의 절댓값으로 나누며 0이면 생략합니다. 문서는 추출한 텍스트의 줄 단위로 비교합니다. 서식이나 스캔 이미지는 비교하지 않습니다.
4. **자료 취합**에서 같은 열 이름을 가진 단일 표는 출처가 붙은 탭 구분 표로 복사할 수 있습니다. 그 외 자료는 A, B 등 출처 순서대로 모읍니다. 비교와 취합은 각각 최대 16,000자입니다. 일부 생략이 표시되면 원본을 확인하거나 자료를 나눠 주세요.
5. **업무로 가져오기**를 눌러 비교 보고서나 여러 회의록을 참고 자료로 옮깁니다. **할 일 찾기**, **복사**, **메모로 저장**을 사용할 수 있습니다. AI 보고서가 필요하면 요청과 참고 내용을 검토한 뒤 별도로 전송하세요. 원본 파일과 파일 경로는 보내지 않습니다.

[견적 비교](Captures/office/comparison-ko.png) · [Compare estimates](Captures/office/comparison-en.png)

### 회의록에서 할 일 찾기

1. **업무 맡기기** 아래쪽 자료 칸에 회의록을 붙여 넣거나 파일을 선택합니다. 한 줄에 한 항목을 적으면 가장 정확합니다. 예를 들어 ‘할 일: 제안서 초안 공유 (내일까지)’와 ‘회신 대기: 협력사 일정 확인’을 각각 한 줄에 넣어 보세요.
2. **할 일 찾기**를 누르면 이 PC에서 할 일, 체크박스, 회신 대기 같은 표시와 문장을 읽습니다. AI 초안에서도 같은 방법을 쓸 수 있습니다. 이 단계에서는 AI를 호출하거나 공책에 업무를 추가하지 않습니다.
3. 원문과 비교해 제목, 할 일·회신 대기 구분, 기한을 고치세요. 오늘·내일·모레, 이번 주와 다음 주 요일은 PC의 오늘 날짜가 기준입니다. 연도를 생략한 ‘12월 20일’은 올해로 해석합니다. 날짜가 여러 개이거나 잘못된 날짜는 직접 확인해 주세요. 회의 날짜와 실제 마감일이 다를 수 있습니다.
4. **선택** 또는 **새 항목 선택**을 누르고 **선택 N건 등록**으로 저장합니다. 등록 전에 **취소**하면 자료는 그대로 남습니다. 선택한 제목과 기한, 상태만 저장됩니다. 보고서에 제목이 들어가므로 민감한 정보가 없는지 확인하세요.

한 번에 최대 40건까지 검토합니다. 제목이 180자를 넘어 축약됐거나 같은 제목·기한·상태의 업무가 이미 진행 중이면 일괄 선택에서 제외합니다. 저장할 때도 진행 중인 중복 업무는 건너뜁니다. 기한은 YYYY-MM-DD 형식이며 비워 두어도 됩니다.

[한국어 회의록 검토](Captures/office/meeting-ko.png) · [English task review](Captures/office/meeting-en.png)

### 기록과 보고서

1. **기록 → 새 기록**에서 할 일, 회신 대기, 완료, 메모를 선택합니다. 할 일과 회신 대기에는 기한을 입력할 수 있습니다. 기한이 지난 항목은 목록에 표시됩니다. **열기**로 수정하거나 삭제할 수 있습니다. 기록 화면 위의 화살표를 누르면 다른 주의 이전 기록과 상세 메모도 확인할 수 있습니다. 삭제하면 해당 항목의 과거 보고 내용도 사라집니다.
2. **보고서**는 PC 날짜에 맞춰 하루 또는 월요일부터 일요일까지의 기록을 정리합니다. 미완료 항목은 다음 기간으로 넘어가며 지난 보고서는 당시의 상태를 보여 줍니다. 제목과 미완료 항목의 기한만 포함하고 상세 메모는 제외합니다. **보고서 복사**로 회사 문서에 붙여 넣으세요.
3. **업무 맡기기**에 텍스트를 붙여 넣거나 파일을 고릅니다. 바탕화면에서는 버디 위로 한 파일을 놓아도 됩니다. 8 MiB 이하 TXT, MD, CSV, XLSX, DOCX, PPTX, 텍스트 PDF를 읽습니다. 텍스트는 최대 16,000자, PDF는 앞 30쪽, 표는 시트마다 앞 200행·40열 및 셀당 500자까지 미리 봅니다. 워크시트의 저장된 값과 문서 본문 위주로 읽으며 수식 실행, 스캔 OCR과 그림 해석은 지원하지 않습니다. 숨긴 셀이나 내부 정보가 있을 수 있으므로 전송 전 내용을 확인하세요.
4. 기본 모드에서 자료를 검토·복사하거나 **메모로 저장 → 기록 저장**을 누릅니다. 메모 한 건은 8,000자까지입니다. AI 모드에서 요약·회의록·메일·분석을 선택한 뒤 문장을 편집하고 **AI 전송 검토**를 누릅니다. 표시한 제공자에게 전송을 눌러야 요청과 참고 내용이 전달됩니다. 메일 발송은 하지 않습니다. 답변은 복사하거나 **기록에 추가**로 저장할 수 있습니다.
5. 저장한 업무와 수정 이력은 해당 공책의 SQLite와 로컬 백업에 남습니다. 공유 PC라면 민감한 정보에 주의하세요. 참고 자료와 AI 초안은 저장을 누르기 전까지 앱 메모리에만 유지됩니다. 창을 닫아도 다시 열 수 있지만 앱 종료 시 사라집니다. 기존 백업에 남은 기록은 공책의 백업 보관 정책을 따릅니다.

[기록 화면](Captures/office/entries-ko.png) · [주간보고](Captures/office/weekly-ko.png) · [바탕화면 파일 놓기](Captures/office/README.md)

## 버디에게 개발 지시서 맡기기

[작은 창과 1080p에서 공책을 펼친 모습](Captures/spec-book/README.md)에서 검토와 실행 승인 화면을 비교할 수 있습니다. 원문을 스크롤하면 책갈피 옆에 읽은 위치가 표시됩니다. 저장 경로가 길면 버튼 아래에는 끝부분만 표시하고 첫 페이지의 **저장 위치**에 전체 경로를 보여 줍니다.

1. **설정 → 개발 폴더**에서 프로젝트와 지시서를 저장할 폴더의 전체 경로를 입력합니다. 저장 위치를 비우면 프로젝트 안의 `.specs`를 사용합니다. **저장**을 누를 때 폴더와 지시서 파일을 만듭니다. 공책을 바꾸면 새로 설정합니다.
2. 설정에서 로그인한 Codex 또는 Claude Code를 선택합니다. **성장·탐험 수첩 → 업무 → 개발 지시서**에서 원하는 변경을 적습니다. 예를 들어 “calc.py에서 add가 음수도 더하도록 고쳐 줘. 테스트 파일은 그대로 둬.”라고 요청할 수 있습니다. 버디가 책상에서 글을 쓰는 동안 요청과 코드 파일명·심볼·검사 방법을 선택한 AI에 보냅니다.
3. 왼쪽에서 수정할 파일과 새로 만들 파일, 검증 도장을 확인합니다. 오른쪽에는 지시서 원문이 있습니다. **저장**은 날짜가 붙은 Markdown 파일을 만들고 **폴더 열기**로 바뀝니다. 같은 이름의 파일이 있으면 번호를 붙입니다. 검토가 필요한 지시서도 저장할 수 있습니다.
4. **바로 실행**을 누르면 대상 프로젝트와 CLI, 검사 명령을 다시 보여 줍니다. **변경 승인 및 실행**을 눌러야 선택한 AI에 지시서와 표시된 소스 파일의 내용을 보내고 실제 구현을 요청합니다. 취소하거나 닫으면 프로젝트를 변경하지 않습니다. 실행 전에 중요한 변경을 버전 관리에 남겨 두세요.
5. 버디가 작업대로 이동하고 서비스가 제안된 변경을 격리된 복사본에서 확인합니다. 검사가 끝나면 실제로 바뀐 줄 수, 검사 명령과 종료 코드, 코인·XP를 공책에서 확인할 수 있습니다. 공백 검사만 수행한 경우에는 **테스트 미실행**으로 표시합니다. 같은 결과를 다시 열어도 작업이나 보상이 반복되지 않습니다.

직접 실행은 Git 프로젝트의 최상위 폴더를 대상으로 합니다. Python 표준 라이브러리 `unittest`와 Node 내장 테스트는 해당 런타임을 설치한 Windows에서 지원합니다. 전체 빌드나 프로젝트의 임의 스크립트는 실행하지 않습니다. [서비스의 검사 범위와 실행 조건](service/README.md#specforge)을 확인하세요.

## 방 꾸미기와 추억 노트

은신처에서 **방 꾸미기**를 누르면 현재 구역의 바닥 격자와 보관함이 열립니다. 실내 가구 16종과 마당 가구 36종을 구역별 상점에서 구매할 수 있습니다. 실내 가구 중 네 도안은 올리버·루나·토리·브람 각자의 호감도 5점에서 열립니다. 새 버디는 휴식 둥지를 갖고 시작합니다. 가구를 잡아 끌거나 보관함에서 고른 뒤 바닥을 클릭하세요. **R** 또는 **회전**은 90도씩 돌리고, **보관하기**는 소유권을 유지한 채 바닥에서 치웁니다. 빨간 미리보기는 다른 가구·고정 시설·출입 동선에 걸린 자리입니다. 손을 놓아 저장하면 다음 실행에도 배치가 이어집니다.

오두막 벽의 원본 그림 액자를 클릭하면 **추억 노트**가 열립니다. 첫 그림, 진화 이력, 지역별 첫 수호자 승리, 보관한 대사를 탭으로 확인합니다. 대화 기록에서 원하는 문장을 골라 최대 20개까지 보관할 수 있습니다.

처음 여는 빈 공책에는 **그림 준비 → 대화 설정(선택) → 첫 돌봄과 바탕화면** 안내가 보입니다. 건너뛰거나 완료한 뒤에는 **설정 → 일반 → 안내 다시 보기**로 다시 열 수 있습니다.

[가구 회전](Captures/housing-rotation.png) · [배치 충돌](Captures/housing-blocked.png) · [액자의 첫 그림](Captures/memory-first-drawing.png) · [간직한 대사](Captures/memory-quote.png) · [첫 실행 안내](Captures/first-run-guide.png)

## 일곱 테마 화면 검사

저장소 루트에서 편집기를 닫고 PowerShell을 엽니다. `$env:UNITY_EDITOR`에는 프로젝트에 맞는 Unity.exe의 전체 경로를 지정합니다. 각 검사는 임시 공책으로 실행하며 직접 종료하므로 `-quit`를 붙이지 않습니다.

```powershell
$qa = (New-Item -ItemType Directory -Path ("unity/Artifacts/Themes-" + [guid]::NewGuid().ToString("N"))).FullName
$prior = @{}
foreach ($key in "NOTEBUDDY_UNITY_STORE","NOTEBUDDY_ART_OUTPUT","NOTEBUDDY_POLISH_CAPTURES") {
    $prior[$key] = [Environment]::GetEnvironmentVariable($key)
}
try {
    $env:NOTEBUDDY_ART_OUTPUT = "$qa/art"
    $env:NOTEBUDDY_POLISH_CAPTURES = "$qa/polish"
    foreach ($name in "AtelierArtChecks","AtelierPolishChecks") {
        $env:NOTEBUDDY_UNITY_STORE = "$qa/store-$name"
        $argsUnity = @("-batchmode","-force-d3d11","-projectPath",('"' + (Resolve-Path unity).Path + '"'),
            "-executeMethod","NoteBuddy.UnityGame.$name.Run","-logFile",('"' + $qa + '/' + $name + '.log"'))
        if ($name -eq "AtelierArtChecks") { $argsUnity += "-notebuddy-art-check" }
        $job = Start-Process -FilePath $env:UNITY_EDITOR -ArgumentList $argsUnity -WindowStyle Hidden -Wait -PassThru
        if ($job.ExitCode -ne 0) { throw "$name failed" }
    }
} finally {
    foreach ($key in $prior.Keys) { [Environment]::SetEnvironmentVariable($key, $prior[$key]) }
}
```

`art` 폴더에는 기존 시각·사진 비교 20장과 정오 입력으로 찍은 테마별 개울·실내·광장·포탈 28장이 생깁니다. `timing.csv`에서 1920×1080 렌더 시간의 중앙값과 95백분위수를, `themes.csv`에서 야간 조명과 실외 입자 수를 확인합니다. 월드 반복 검사는 F6, 문과 바탕화면 왕복, 빠른 선택, 예열 뒤 10바퀴의 리소스 수와 장면 해제를 확인합니다.

아래 빌드 절차를 거친 뒤 설치한 플레이어로 한국어와 영어를 검사합니다. 별도 설치 경로를 썼다면 플레이어 경로를 맞춥니다.

```powershell
$player = "$env:LOCALAPPDATA/Programs/NoteBuddy Atelier/NoteBuddy Atelier.exe"
& "unity/Artifacts/service-venv/Scripts/python.exe" -X utf8 unity/Tools/Smoke-HudPhoto.py --player $player --out "$qa/player"
if ($LASTEXITCODE -ne 0) { throw "HUD and theme checks failed" }
```

설정에서 일곱 테마를 차례로 누르고 같은 마당에서 찍은 14장을 비교합니다. 하늘과 잔디를 따로 확인하고 재실행 시 선택 복원과 알 수 없는 테마의 고요한 밤 복귀도 검사합니다.

## 빌드

Unity 버전은 `ProjectSettings/ProjectVersion.txt`에 고정했습니다. Windows에 해당 에디터와 Windows Standalone(Mono), Inno Setup 6, Python 3.11 이상을 설치하고 활성화된 Unity 라이선스로 실행합니다. 아래 명령은 저장소 루트 기준입니다.

```powershell
.\tools\release-windows.ps1
```

Unity를 다른 위치에 설치했으면 `-UnityEditor "D:\경로\Editor\Unity.exe"`를 전달합니다. 스크립트가 Python 도구를 게임에 번들하고 `unity/Builds/Win64/NoteBuddy Atelier.exe`와 `dist/NoteBuddy-Atelier-Setup.exe`를 만듭니다. 설치한 플레이어에는 Python 또는 Unity 에디터가 필요하지 않습니다.

플레이어만 빌드하려면 에디터의 **Build > Build Windows x64 Release**를 사용합니다. 같은 메서드를 에디터 CLI로 호출할 수도 있습니다.

```powershell
& $env:UNITY_EDITOR -batchmode -nographics -quit -projectPath (Resolve-Path unity) -buildTarget Win64 -executeMethod BuildPipelineWin64.Build -logFile (Join-Path $env:TEMP 'notebuddy-unity-build.log')
```

에디터와 CLI 모두 Python 서비스를 빌드해 `NoteBuddy Atelier_Data/StreamingAssets`에 넣습니다. 원클릭 스크립트는 고정된 버전의 Unity, ISCC와 Python을 찾아 패키징하며 `-UnityEditor`, `-InnoSetup`, `-Python`으로 경로를 지정할 수도 있습니다. 개발 PC에는 [Unity Personal](https://unity.com/products/unity-personal)의 이용 조건에 맞는 라이선스, Windows Build Support (Mono), [Python x64](https://www.python.org/downloads/windows/) 3.11 이상, [Inno Setup](https://jrsoftware.org/inno-setup)이 필요합니다. Inno Setup은 `winget install JRSoftware.InnoSetup`으로 설치할 수 있습니다.

### GitHub Releases 게시

이 브랜치의 루트 `VERSION`을 배포할 버전으로 기록하고 커밋·푸시합니다. 게시 PC에는 Git과 [GitHub CLI](https://cli.github.com/)가 필요합니다. `winget install GitHub.cli`로 설치하고 쓰기 권한이 있는 계정으로 `gh auth login`을 마친 뒤 다음 명령을 실행합니다.

```powershell
.\tools\release-windows.ps1 -Publish
```

이 명령은 같은 소스로 설치 파일을 빌드하고 `v{VERSION}` 태그에 EXE와 `NoteBuddy-Atelier-Setup.exe.sha256`을 첨부합니다. GitHub의 Latest로 게시되면 두 README의 고정 다운로드 주소가 새 파일을 가리킵니다. 같은 버전의 기존 정식 릴리스는 덮어쓰지 않습니다. 로컬 빌드는 스위치를 생략하세요.

다운로드한 두 파일을 같은 폴더에 둔 뒤 PowerShell에서 지문을 대조할 수 있습니다.

```powershell
(Get-FileHash .\NoteBuddy-Atelier-Setup.exe -Algorithm SHA256).Hash -eq ((Get-Content .\NoteBuddy-Atelier-Setup.exe.sha256) -split '\s+')[0]
```

설치 파일 생성 전 플레이어와 번들 서비스의 x64 형식, 데이터 파일, 한글과 공백이 포함된 저장 경로, 장비 저장 후 재실행을 검사합니다. 게임은 설치 폴더의 `NoteBuddy Atelier_Data/StreamingAssets`에서 서비스를 실행하고 개인 공책은 `Application.persistentDataPath/notebook`에 기록합니다.

설치 후 아래 명령으로 번들과 실제 도감·착용·산책·일과 UI를 확인할 수 있습니다. 두 번째 명령은 새 검증 폴더에 샘플 버디와 첫 이야기, 아이템 구매용 코인을 준비합니다.

```powershell
$player = "$env:LOCALAPPDATA/Programs/NoteBuddy Atelier/NoteBuddy Atelier.exe"
python -X utf8 unity/Tools/Verify-Bundle.py --player $player
python -X utf8 unity/Tools/Smoke-Collection.py --player $player --out ".local/옷장 테스트"
python -X utf8 unity/Tools/Smoke-Audio.py --player $player --out ".local/오디오 테스트"
```

영어·한국어 화면, 그리던 그림, 기존 버디 이름과 언어 선택의 재실행 복원은 격리된 공책으로 검사합니다.

```powershell
python -X utf8 unity/Tools/Smoke-Language.py --player $player --out ".local/언어 설치 검사"
```

### 설치본 인수 검사

1. `dist/NoteBuddy-Atelier-Setup.exe`로 설치하거나 기존 버전을 업데이트합니다. 시작 메뉴의 **NoteBuddy Atelier**와 **성장·던전 실험실**이 새 실행 파일을 가리키는지 확인합니다.
2. 위 `Verify-Bundle.py` 검사는 설치된 서비스로 방 배치, 추억 조회, 재실행, 격리한 실험 DB의 손상 복구까지 확인합니다. 복구 후 원본 그림과 배치가 일치해야 합니다.
3. 아래 두 명령을 차례로 실행합니다. `--out`에는 각각 새로운 폴더를 사용합니다. 첫 명령은 가구 구매·드래그·회전·충돌 거부와 액자 탭을, 다음 명령은 신규·기존 공책의 안내와 다시 보기를 실제 창에서 검사합니다. 캡처는 결과 폴더 아래에 생성됩니다.

```powershell
python -X utf8 unity/Tools/Smoke-Home.py --player $player --out ".local/하우징 설치 검사"
python -X utf8 unity/Tools/Smoke-Onboarding.py --player $player --out ".local/첫 실행 설치 검사"
python -X utf8 unity/Tools/Smoke-OfflineMode.py --player $player --photo "<테스트용 사진 경로>" --out ".local/기본 모드 설치 검사"
```

4. 설치본의 **밖으로 부르기**를 누릅니다. 투명한 곳을 클릭해 밑의 창에 입력이 전달되는지, 버디를 끌어 옮길 수 있는지 확인합니다. 버디를 우클릭해 메뉴를 열고 **마이홈으로 돌아가기**로 창 크기와 아지트 배치가 복원되는지 확인합니다.
5. 공책 복구 회귀 검사는 저장소 루트에서 `python -m unittest discover -s unity/service/tests -p test_save_guard.py -v`로 실행합니다. 테스트는 임시 폴더에 공책을 만듭니다.

Unity 에디터에서 작업할 때는 `unity`를 프로젝트로 열고 `Assets/Scenes/Notebook.unity`를 실행합니다. 로컬 서비스의 별도 빌드·테스트 방법과 저장 규약은 [서비스 문서](service/README.md)에 있습니다.

새 카탈로그 검사는 `python unity/Tools/Render-ModularSamples.py --editor "<Unity.exe>" --out .local/catalog-check`로 실행합니다. 임시 공책을 사용해 네 체형과 모든 소켓 옵션, 종족 전환, 속성, 성장을 확인하고 정면·측면·후면 PNG를 기록합니다. `--record <JSON>`으로 실제 서비스 응답을 추가할 수 있습니다.

0.5.3의 좌표 도안을 화면이나 마우스를 사용하지 않고 검사하려면 Unity 배치 모드에서 `-batchmode -force-d3d11 -executeMethod NoteBuddy.UnityGame.DrawingIdentityChecks.Run`을 실행합니다. 환경 변수 `BUDDY_CHECK_RECIPE`는 검증한 `recipe` 객체와 `species`, `element`가 든 JSON 파일, `BUDDY_CHECK_SPECIES`는 기대 종족, `BUDDY_CHECK_RENDER`는 PNG 출력 경로입니다. 검사는 저장된 도안으로 턴테이블을 렌더링하고 메시 이름과 색상을 비교합니다.

플레이어 검증 도구는 빈 테스트 저장소에서 실제 마우스와 키보드로 그림을 그리고 선택한 AI에 실제 3D 도안을 한 번 요청합니다. `--out`에는 새 폴더를 지정합니다. 이미 분석한 테스트를 이어갈 때는 같은 경로에 `--resume`을 추가해 저장된 결과로 검증합니다.

```powershell
python unity/Tools/Smoke-Player.py --player "$env:LOCALAPPDATA/Programs/NoteBuddy Atelier/NoteBuddy Atelier.exe" --out .local/atelier-smoke --provider codex
```

파일 입력을 검사할 때는 Pillow가 있는 Python으로 같은 명령에 `--upload <이미지 경로>`를 추가합니다. 검증 도구가 파일 선택 창을 열고, 업로드한 그림에서 활성 AI의 피규어를 만든 뒤 저장된 이미지 픽셀을 비교합니다.

유년기 피규어와 연속 입력을 검사하려면 다음 두 명령을 차례로 실행합니다. 첫 검사는 새 공책에서 PNG를 불러와 피규어를 회전하고 탄생 기록을 다시 엽니다. 두 번째 검사는 실제 키를 누른 채 이동 거리와 채팅 포커스를 기록합니다. 각각 새 결과 폴더를 사용합니다.

```powershell
$player = "$env:LOCALAPPDATA/Programs/NoteBuddy Atelier/NoteBuddy Atelier.exe"
python unity/Tools/Smoke-Figurine.py --player $player --out .local/figurine-test --provider codex
python unity/Tools/Smoke-Movement.py --player $player --out .local/movement-test
```

마당과 방은 이 프로젝트의 책 오두막 원본 3D 모델을 변환한 리소스입니다. 에셋을 다시 만들려면 원본의 GLB 내보내기를 실행한 뒤 `python unity/Tools/World/convert_hideout.py <GLB 폴더>`를 실행합니다. [오두막 원본과 내보내기 도구](https://github.com/kdkrkwhr/notebook-pets/tree/ac1eb74/prototypes/buddy-3d/hideout)
