# 노트버디 아틀리에

Windows용 Unity 3D 게임입니다. 공책에 그린 버디를 탄생시키고, 책 지붕이 있는 오두막의 마당과 방에서 함께 걸을 수 있습니다.

## 처음 플레이하기

1. `NoteBuddy-Atelier-Setup.exe`를 실행하고 시작 메뉴에서 **NoteBuddy Atelier**를 엽니다.
2. **직접 그리기**로 512×512 공책에 버디를 그리거나 **이미지 업로드 → 이미지 선택**에서 PNG·JPEG·WebP 한 장을 엽니다. 파일 미리보기를 확인하고 그대로 생성할 수 있습니다. **공책에 덧그리기**를 누르면 편집용 복사본을 만듭니다.
3. **활성 AI 설정**에서 설치된 Claude Code 또는 Codex, 모델 ID와 실행 경로를 저장합니다. 모델과 경로를 비우면 CLI 기본 모델과 자동 탐색을 사용합니다. **연결 확인**은 설치와 로그인을 검사합니다. 공방에서 **이 그림으로 버디 만들기**를 누르면 저장된 활성 AI로 분석합니다. 이 단계에 인터넷과 해당 계정의 사용량이 필요합니다.
4. 원본과 3D 미리보기를 보고 이름, 종족, 속성을 확정합니다. 분석 결과는 먼저 공책에 저장되어 다음 실행에서 이어갈 수 있습니다.
5. 바닥을 클릭해 걷고 드래그로 시점을 돌립니다. 휠은 확대·축소, 방향키는 직접 이동입니다. 현관을 클릭하거나 오른쪽 위 버튼을 누르면 버디가 문으로 걸어가 방과 마당을 오갑니다. 방 액자에서 처음 그린 그림을 볼 수 있습니다.

모델이 그림에서 읽은 색, 몸통, 팔다리, 귀, 꼬리 등을 입체 부품으로 조합합니다. 다리가 있는 버디는 관절을 움직여 걷고 공중형 버디는 떠서 이동합니다. 한 장에서 보이지 않는 뒷면과 세밀한 손그림 무늬는 추정되며 모양 재현에는 차이가 있습니다. 탄생한 버디와 집은 오프라인으로 열 수 있습니다.

게임은 개인 Windows 계정의 `%USERPROFILE%\AppData\LocalLow\NotebookPets\NoteBuddy Atelier\notebook`에 원본 그림, 3D 구성, 탄생 기록, 구역과 위치를 저장합니다. 개발·테스트에서는 `NOTEBUDDY_UNITY_STORE`로 별도 폴더를 지정할 수 있습니다.

이미지 업로드는 최대 16MiB, 한 변 4096픽셀 이하의 정지 이미지를 지원합니다. 사진의 회전 방향, 가로세로 비율과 투명도를 반영해 최대 2048픽셀·4MiB PNG를 만들고 이 이미지를 분석과 액자에 사용합니다. 활성 AI와 도구별 모델·경로도 같은 공책에 저장하며, 공방과 아지트에서 변경할 수 있습니다.

## 실제 플레이 화면

조작을 쉬면 버디가 아지트 안에서 짧게 산책합니다. 아래의 **밥 주기**나 **간식 주기**를 누르면 산책을 멈추고 그릇 앞으로 걸어가 먹습니다. 몸을 클릭하거나 문지르면 쓰다듬고, **놀아주기**와 **재우기** 버튼으로도 돌볼 수 있습니다. 왼쪽 위에 포만감과 친밀도가 표시됩니다. 사료 수량과 행동 쿨타임은 공용 Python 엔진이 계산합니다.

입력창에 쓴 말은 **보내기** 또는 Enter로 활성 AI에 전송됩니다. 버디가 생각하는 동안 머리 위에 점이 나타나고 답장이 도착하면 한 글자씩 펼쳐집니다. 최근 대화와 상태를 같은 로컬 공책에 저장합니다. 돌봄은 오프라인에서도 이용할 수 있습니다.

Windows에서 **밖으로 부르기**를 누르면 같은 버디가 작업 표시줄 위를 걷습니다. 빈 공간에서는 다른 앱을 조작할 수 있습니다. 왼쪽 클릭으로 쓰다듬고, 왼쪽 드래그로 옮기고, 우클릭으로 급식·간식·대화·귀가 메뉴를 엽니다. 에디터 Play 모드에서는 **바탕화면 미리보기**로 Game 뷰 안에서 같은 조작을 확인할 수 있습니다. 창 투명도와 다른 앱으로의 클릭 전달은 Windows 플레이어에서 확인합니다.

호흡, 걸음, 눈 깜빡임과 접촉 그림자는 로컬에서 재생됩니다. 개발자는 [RecipeBuddy 프리팹](Assets/Resources/RecipeBuddy.prefab)의 Inspector에서 호흡 주기, 부유 모션, 도약 높이, 착지 탄성, 진행 방향 기울기와 그림자 농도를 조절할 수 있습니다.

| 컴포넌트 | 프리팹 기본값 |
| --- | --- |
| [PetProceduralAnimator](Assets/Scripts/World/PetProceduralAnimator.cs) | 호흡 초당 0.48회, Y축 ±4.5%. 걸음 높이 0.11, 접지 압축 11%, 정점 신장 9%, 전방 기울기 12°. 부유형의 기본 높이 0.13, 대기 진폭 0.035. 기쁨은 1.1초 동안 높이 0.42로 두 번, 놀람은 0.75초 동안 웅크렸다 흔들립니다. |
| [PetBlinkController](Assets/Scripts/World/PetBlinkController.cs) | 2.5~5초 간격에 0.12초 동안 눈을 감았다 뜹니다. 감았을 때 높이는 원래 눈 높이의 10%입니다. |
| [PetVisualEnhancer](Assets/Scripts/World/PetVisualEnhancer.cs) | 광택 0.20, 그림자는 지면 위 0.01에 표시합니다. 높이 0.45에서 그림자 폭과 농도가 착지 때의 70%, 40%에 이릅니다. |

현재 Windows판은 Built-in 렌더러를 사용합니다. URP가 설정된 프로젝트에서 아래 Windows 빌드 스크립트를 실행하면 런타임 버디에 필요한 URP Lit 재질도 플레이어에 포함합니다.

| 그림 공방 | 탄생 미리보기 |
| --- | --- |
| ![그린 버디와 공책](Captures/drawing.png) | ![원본 그림과 3D 버디의 모습](Captures/birth.png) |
| **이미지 업로드** | **활성 AI 설정** |
| ![이미지 파일로 버디 만들기](Captures/upload.png) | ![AI 연결과 모델 설정](Captures/settings.png) |
| **책마당** | **오두막 실내** |
| ![책 지붕 집 앞의 버디](Captures/yard.png) | ![원본 그림이 걸린 방의 버디](Captures/room.png) |
| **실내 보행과 도약** | **새 버디 만들기** |
| ![러그 위에서 뛰고 방향을 바꾸는 버디](Captures/movement.gif) | ![초기화 전 백업 보관 한도를 보여 주는 확인창](Captures/reset.png) |
| **밥그릇 앞에서 식사** | **실제 AI 답장** |
| ![3D 그릇에서 밥을 먹으며 하트를 띄운 버디](Captures/feeding.png) | ![설치된 플레이어에서 활성 AI의 답장이 표시되는 모습](Captures/chat.png) |

아래 화면은 Windows 테스트 창 위에 버디를 불러낸 모습입니다. 체크무늬는 뒤에 열린 창에 그려져 있고, 빈 타일을 클릭하면 그 창이 입력을 받습니다.

![투명 바탕화면 버디와 우클릭 돌봄 메뉴](Captures/desktop-menu.png)

## 빌드

Unity 버전은 `ProjectSettings/ProjectVersion.txt`에 고정했습니다. Windows에 해당 에디터와 Windows Standalone(Mono), Inno Setup 6, Python 3.11 이상을 설치하고 활성화된 Unity 라이선스로 실행합니다. 아래 명령은 저장소 루트 기준입니다.

```powershell
.\unity\Tools\Build-Windows.ps1
```

Unity를 다른 위치에 설치했으면 `-UnityEditor "D:\경로\Editor\Unity.exe"`를 전달합니다. 스크립트가 Python 도구를 게임에 번들하고 `unity/Builds/Windows/NoteBuddy.exe`와 `unity/Artifacts/NoteBuddy-Atelier-Setup.exe`를 만듭니다. 설치한 플레이어에는 Python 또는 Unity 에디터가 필요하지 않습니다.

Unity 에디터에서 작업할 때는 `unity`를 프로젝트로 열고 `Assets/Scenes/Notebook.unity`를 실행합니다. 로컬 서비스의 별도 빌드·테스트 방법과 저장 규약은 [서비스 문서](service/README.md)에 있습니다.

플레이어 검증 도구는 빈 테스트 저장소에서 실제 마우스와 키보드로 그림을 그리고 모델 분석을 한 번 요청합니다. `--out`에는 새 폴더를 지정합니다. 이미 분석한 테스트를 이어갈 때는 같은 경로에 `--resume`을 추가해 저장된 결과로 검증합니다.

```powershell
python unity/Tools/Smoke-Player.py --player "$env:LOCALAPPDATA/Programs/NoteBuddy Atelier/NoteBuddy.exe" --out .local/atelier-smoke --provider codex
```

파일 입력을 검사할 때는 Pillow가 있는 Python으로 같은 명령에 `--upload <이미지 경로>`를 추가합니다. 검증 도구가 파일 선택 창을 열고, 펜 입력 없이 활성 AI로 생성한 뒤 저장된 이미지 픽셀을 비교합니다.

마당과 방은 이 프로젝트의 책 오두막 원본 3D 모델을 변환한 리소스입니다. 에셋을 다시 만들려면 원본의 GLB 내보내기를 실행한 뒤 `python unity/Tools/World/convert_hideout.py <GLB 폴더>`를 실행합니다. [오두막 원본과 내보내기 도구](https://github.com/kdkrkwhr/notebook-pets/tree/ac1eb74/prototypes/buddy-3d/hideout)
