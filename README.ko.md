# 노트버디 아틀리에

**Windows x64 · 게임 0.5.4 · Unity 6000.3.30f1**　[English](README.md)

공책에 그린 버디가 입체 캐릭터로 태어납니다. 마당 바닥을 클릭하면 버디가 개울을 건너고, 책 지붕 오두막의 현관을 누르면 처음 그린 그림이 걸린 방으로 들어갑니다.

![책 지붕 오두막, 개울과 다리가 있는 마당에 서 있는 버디](unity/Captures/yard.png)

**방 꾸미기**에서 실내·마당 가구를 끌어 옮기고 회전할 수 있습니다. 오두막 벽의 그림 액자를 눌러 첫 그림, 진화, 던전 첫 승리와 보관한 대사를 다시 보세요. [조작과 공책 안내](unity/README.md#방-꾸미기와-추억-노트)

0.5.1부터 게임 안에서 한국어와 영어를 선택할 수 있습니다. 설정은 다음 실행에도 유지됩니다.

## 처음 시작하기

[전체 릴리스](https://github.com/kdkrkwhr/notebook-pets/releases) · [최신 설치 파일의 SHA-256](https://github.com/kdkrkwhr/notebook-pets/releases/latest/download/NoteBuddy-Atelier-Setup.exe.sha256)

1. [Windows x64 설치 파일 다운로드](https://github.com/kdkrkwhr/notebook-pets/releases/latest/download/NoteBuddy-Atelier-Setup.exe) 후 설치하고 Windows 시작 메뉴에서 **NoteBuddy Atelier**를 엽니다. 소스에서 설치 파일을 만드는 방법은 [Windows 빌드 안내](unity/README.md#빌드)에 있습니다.
2. **직접 그리기**로 스케치하거나 **이미지 업로드**에서 그림 파일을 선택합니다. PNG·JPEG·WebP 정지 이미지를 지원하며, 파일은 최대 16 MiB, 가로·세로 각각 최대 4096픽셀입니다. 가져온 그림은 비율을 유지해 최대 2048픽셀·4 MiB의 PNG로 저장합니다.
3. **활성 AI 설정**에서 로그인한 Claude Code 또는 Codex를 연결하세요. **이 그림으로 버디 만들기**를 누르면 해당 AI가 원본 그림을 보고 네 체형에서 하나를 고르고 머리·등·꼬리 장식, 무늬와 두 색을 정합니다.
4. 미리보기를 드래그해 뒤쪽까지 살펴보고 이름·종족·속성을 확정하세요. 종족을 바꾸면 체형과 파츠가 바뀌며, 처음 종족으로 돌아가면 AI가 고른 조합이 복원됩니다. 속성은 가슴 배지를 바꿉니다. 0.5.3 미확정 기록은 **AI로 SD 만들기**에서 저장된 원본을 사용할 수 있습니다.

| 그림 그리기 | 파일 불러오기 |
| --- | --- |
| ![색과 펜 굵기를 고를 수 있는 공책 그림판](unity/Captures/drawing.png) | ![파일에서 불러온 그림을 확인하는 화면](unity/Captures/upload.png) |
| **AI 설정** | **탄생 확인** |
| ![사용할 CLI와 모델을 선택하는 AI 설정](unity/Captures/settings.png) | ![원본 그림과 3D 버디를 함께 보는 탄생 화면](unity/Captures/figurine-birth.png) |

## 오두막에서

바닥을 **클릭**하면 버디가 가구와 개울을 피해 걸어갑니다. **드래그**로 시점을 돌리고 **마우스 휠**로 확대·축소할 수 있습니다. 현관이나 이동 버튼을 누르면 마당과 방을 오갑니다. 그림, 버디의 3D 모습과 마지막 위치는 Windows 사용자별로 저장되며, 다음에는 오프라인에서도 같은 버디를 만날 수 있습니다.

![그림을 걸어 둔 작업실에서 러그 위에 서 있는 버디](unity/Captures/room.png)

아래 돌봄 버튼으로 식사를 차려 주고, 놀아 주거나 재울 수 있습니다. 몸을 클릭하거나 문지르면 쓰다듬습니다. 입력창에서 **보내기**를 누르면 활성 AI가 버디의 최근 대화를 참고해 답하고, 머리 위에 말풍선이 뜹니다.

**밖으로 부르기**를 누르면 버디가 Windows 작업 표시줄 위를 걷습니다. 버디를 드래그해 옮기거나 우클릭해서 밥·간식·대화를 선택하세요. **마이홈으로 돌아가기**를 누르면 원래 있던 곳으로 돌아갑니다.

**새 버디 만들기**를 누르고 초기화를 확인하면 빈 공방에서 생성을 다시 테스트할 수 있습니다. 활성 AI 설정은 이어지고, 기존 공책은 최근 3개까지 자동 백업됩니다.

[버디 움직임 보기](unity/Captures/movement.gif) · [초기화 화면](unity/Captures/reset.png)

아지트의 **성장·탐험 수첩**에서 24종 장식을 입혀 보고, 산책에서 만난 3장 이야기를 이어가며, **오늘의 일과**에서 출석 선물과 퀘스트 보상을 받을 수 있습니다. [착용 부위와 보상 안내](unity/README.md#아이템-도감과-오늘의-일과)

**성장·탐험 수첩**에서 훈련과 산책을 하고, 세 번의 진화와 단계별 3D 성장 앨범을 확인할 수 있습니다. 산책에서 발견한 던전의 마지막 방에는 테마별 수호자가 기다립니다. Windows 시작 메뉴의 **성장·던전 실험실**에서는 별도 공책으로 다섯 던전과 진화를 바로 테스트할 수 있습니다. [성장 조건과 테스트 방법](unity/README.md#성장탐험-수첩)

## 소스와 개발

`release-unity`는 이 Windows 게임의 배포 브랜치입니다. Unity 프로젝트는 [unity](unity)에 있으며, C# 플레이어가 AI 도안에 지정된 파츠 조립, 화면과 이동을 맡습니다. 번들된 Python 도구가 도안을 검증하고 공용 엔진에 탄생 기록을 저장합니다.

### Windows 설치 파일 만들기

저장소 루트의 PowerShell에서 다음 명령을 실행합니다. 설치 파일과 체크섬은 `dist/`에 생성됩니다.

```powershell
.\tools\release-windows.ps1
```

GitHub에 현재 커밋을 푸시하고 `gh auth login`을 마친 뒤, 정식 릴리스를 게시할 때만 다음 명령을 실행합니다.

```powershell
.\tools\release-windows.ps1 -Publish
```

[Unity 설치·조작·빌드 안내](unity/README.md) · [로컬 서비스와 저장 규약](unity/service/README.md) · [프로젝트 문서](docs/README.md) · [MIT 라이선스](LICENSE)
