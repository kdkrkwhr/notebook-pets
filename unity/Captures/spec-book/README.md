# 버디가 건넨 개발 지시서

[English](#english) · Windows 개발판 · 사진을 누르면 원본 크기로 볼 수 있습니다.

왼쪽에서 **어떤 파일을 고치고 새로 만들지** 확인하고 오른쪽에서 **어떤 순서로 작업할지** 읽습니다. 공책을 묶은 실과 종이가 접힌 그늘이 양쪽을 나눕니다. 책갈피 옆 숫자와 초록색 선은 원문을 어디까지 내렸는지 보여 줍니다.

**저장**을 누르면 지시서를 파일로 남기고 버튼이 **폴더 열기**로 바뀝니다. **바로 실행**을 누르면 대상 프로젝트와 선택한 CLI가 표시됩니다. 초록색 도장은 지시서 검증 결과입니다. 프로젝트 변경은 **변경 승인 및 실행**을 눌러야 시작됩니다.

| 장면 | 이전 · `74b9be2` | 이번 변경 |
| --- | --- | --- |
| **첫 화면**<br>960 × 600 | [![기존 공책의 제목과 대상 파일](ko-960-first-before.png)](ko-960-first-before.png) | [![요약, 수정할 파일과 새 파일, 첫 단계와 저장 버튼](ko-960-first.png)](ko-960-first.png) |
| **문서 끝**<br>960 × 600 | [![기존 공책의 마지막 단계와 완료 조건](ko-960-bottom-before.png)](ko-960-bottom-before.png) | [![100% 표시, 마지막 번호와 완료 조건](ko-960-bottom.png)](ko-960-bottom.png) |
| **첫 화면**<br>1920 × 1080 | [![기존 두 페이지와 하단 버튼](ko-1920-first-before.png)](ko-1920-first-before.png) | [![공책의 접힌 면과 실 제본, 검증 도장과 단계 번호](ko-1920-first.png)](ko-1920-first.png) |
| **문서 끝**<br>1920 × 1080 | [![기존 긴 문서의 마지막 검증 항목](ko-1920-bottom-before.png)](ko-1920-bottom-before.png) | [![고정된 검증 도장과 스크롤 끝의 테스트 명령](ko-1920-bottom.png)](ko-1920-bottom.png) |
| **실행 전 확인**<br>640 × 800 | [![경고문 양 끝이 잘린 기존 승인 화면](ko-640-approve-before.png)](ko-640-approve-before.png) | [![대상 프로젝트와 Codex, 승인 대기 표시와 두 줄 경고문](ko-640-approve.png)](ko-640-approve.png) |

같은 Windows PC에 두 빌드를 각각 격리 설치했습니다. 게임의 F6 키로 밤 조명을 맞추고 같은 카메라와 창 크기에서 촬영했습니다. 임시 등불 프로젝트에 맞춰 언어별로 같은 10단계 원고를 제공하고 실제 서비스로 검증했습니다. 사진 속 승인은 취소했습니다. 이 페이지의 PNG는 플레이어가 기록한 원본입니다.

### 공책 다시 열기

[Windows 측정값 보기](reopens.csv) · `snapped`는 `020c05f`의 공책을 펼치는 0.4초 동안만 배율을 1/1024 단위로 맞춥니다. 다 펼치면 원래 크기로 돌아옵니다.

같은 PC에서 언어별로 같은 완료 기록을 열었습니다. Windows x64 비개발 빌드, 1280 × 800, 밤 조명에서 매 3.6초마다 **수첩 → 업무 → 개발 지시서 → 닫기**를 0.00, 0.51, 1.24, 2.61초에 입력했습니다. 3.18초에 플레이어 프로세스의 커밋 크기(MiB)를 읽었습니다.

처음 두 열은 `read` 네 쌍(C·E·F·G, 423–491 fps)에서 `020c05f` 대비 `snapped`의 차이를 구한 뒤 낸 중앙값입니다. 마지막 두 열은 60회 연속으로 연 G에서 각 버전의 24회차 이후 변화량입니다. 단위는 MiB이며 차이를 계산한 뒤 반올림했습니다.

| 언어 | 3회차 차이 | 12회차 차이 | 기존 24→60회 | 수정 24→60회 |
| --- | ---: | ---: | ---: | ---: |
| 한국어 | −51.0 | **−48.5** | +6.2 | +6.3 |
| 영어 | −40.7 | **−40.7** | +11.4 | +18.9 |

C만 시작 전 홈 화면을 한 번 캡처했습니다. J는 별도 Low 설정(58–59 fps)에서 측정해 중앙값에서 제외했습니다. 초반 사용량은 낮아졌지만 후반 증가폭은 줄지 않았습니다. 이 측정으로 장기 누수 여부를 판단할 수 없습니다.

`resume`은 새 지시서와 이전 지시서 사이만 오갑니다. 영어 수정본의 첫 I 측정은 13회차에 초안 화면을 확인하지 못해 제외하고 같은 조건으로 다시 실행했습니다. `hold`는 한 번 펼친 채 기다리고, `work`는 업무까지만, `idle`은 홈에서 대기합니다. `rest6s`는 마지막 주기가 끝난 뒤 6초 후, `managed12_MiB`는 12회차 관리 메모리 추정값입니다.

## English

**Read the left page for scope and the right page for steps.** The stitched fold divides the spread. A green line and a percentage next to the ribbon mark your place as you scroll. Select any screenshot to open it at full resolution.

**Save** writes the document and changes to **Open folder**. **Execute now** opens a review of the target project and selected CLI. The green seal shows that the spec passed verification. Changes require a separate click on **Approve changes and run**.

| Scene | Before · `74b9be2` | After |
| --- | --- | --- |
| **Review**<br>960 × 600 | [![Title and target files in the original notebook](en-960-first-before.png)](en-960-first-before.png) | [![Summary, Edit and New labels, first steps and Save key](en-960-first.png)](en-960-first.png) |
| **Last page**<br>960 × 600 | [![Original final steps and acceptance criteria](en-960-bottom-before.png)](en-960-bottom-before.png) | [![100% marker, final numbered steps and acceptance criteria](en-960-bottom.png)](en-960-bottom.png) |
| **Review**<br>1920 × 1080 | [![Original two-page review with footer](en-1920-first-before.png)](en-1920-first-before.png) | [![Stitched gutter, verification stamp and numbered steps](en-1920-first.png)](en-1920-first.png) |
| **Last page**<br>1920 × 1080 | [![Original end of the long document](en-1920-bottom-before.png)](en-1920-bottom-before.png) | [![Fixed verification seal and test command at the end](en-1920-bottom.png)](en-1920-bottom.png) |
| **Approval**<br>640 × 800 | [![Original approval text clipped on both sides](en-640-approve-before.png)](en-640-approve-before.png) | [![Target project, Codex, approval status and two-line warning](en-640-approve.png)](en-640-approve.png) |

Both builds ran in separate installations on the same Windows PC. We used F6 to set both scenes to night, keeping the camera and window size the same for each pair. The game service verified the same ten-step manuscript for each language against a temporary lamp project. We cancelled the approval shown here. All PNG files are original player captures.

### Reopening the book

[Windows measurements](reopens.csv) · The `snapped` build rounds the scale to the nearest 1/1024 during the 0.4-second opening animation in `020c05f`. The book settles at exactly its original size.

We used the same completed record per language on one PC with non-development Windows x64 builds at 1280 × 800 and night lighting. Every 3.6 seconds we selected **Journal → Buddy Work → Project spec → Close** at 0.00, 0.51, 1.24 and 2.61 seconds. We sampled the player's process commit in MiB at 3.18 seconds.

The first two columns show the median difference between `snapped` and `020c05f` across four matched `read` pairs (C, E, F and G, 423–491 fps). The last two show how much each build grew between cycles 24 and 60 in G. All values are in MiB, rounded after calculating differences.

| Language | Cycle 3 difference | Cycle 12 difference | Original 24→60 | Updated 24→60 |
| --- | ---: | ---: | ---: | ---: |
| Korean | −51.0 | **−48.5** | +6.2 | +6.3 |
| English | −40.7 | **−40.7** | +11.4 | +18.9 |

Only C captured the home screen once before the first input. We measured J separately at Low quality (58–59 fps) and excluded it from the median. The updated build used less memory early on. Later growth did not decrease. These measurements cannot establish whether memory leaks during longer sessions.

`resume` alternates between New draft and Last spec. We excluded the first English I run of the updated build after a state mismatch at cycle 13 and repeated the full run under the same conditions. `hold` keeps the book open, `work` stops at Buddy Work and `idle` stays at home. `rest6s` is the reading six seconds after the last cycle. `managed12_MiB` estimates managed memory at cycle 12.
