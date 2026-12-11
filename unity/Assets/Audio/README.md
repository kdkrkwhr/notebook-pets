# 노트버디 아틀리에 — BGM · SFX

아지트, 마을, 던전, 포토 모드와 버디 행동에 사용하는 보컬 없는 합성음이다.

## BGM

| 파일 | 용도 | 길이 | 포맷 | 피크 |
|---|---|---|---|---|
| `BGM/bgm_yard_loop.mp3` | 마당(야외) 테마 — 무한 루프용 | 76.9초 | 44.1 kHz 스테레오 MP3 192 kbps | -1.8 dBFS |
| `BGM/bgm_room_loop.mp3` | 작업실(실내) 테마 — 무한 루프용 | 74.8초 | 위와 같음 | -1.8 dBFS |
| `BGM/bgm_yard.mp3` | 마당 테마 — 원곡(앞뒤 페이드아웃본) | 78.9초 | 위와 같음 | -1.8 dBFS |
| `BGM/bgm_room.mp3` | 작업실 테마 — 원곡(앞뒤 페이드아웃본) | 76.8초 | 위와 같음 | -1.8 dBFS |
| `BGM/bgm_village_loop.wav` | 마을 현악·발현음 | 20.87초 | 24 kHz 스테레오 PCM | -3.27 dBFS |
| `BGM/bgm_dungeon_loop.wav` | 던전 저음 현악 | 25.26초 | 24 kHz 스테레오 PCM | -3.27 dBFS |
| `BGM/bgm_photo_loop.wav` | 포토 모드 유리 종 | 28.24초 | 24 kHz 스테레오 PCM | -3.27 dBFS |

- 장면 전환에는 루프 트랙을, 한 번만 틀고 끝내는 연출(엔딩·컷신 등)에는 원곡을 쓴다.
- `*_loop.mp3`는 마지막 2초를 처음 2초에 이퀄파워 크로스페이드한 루프본이다(이음매 샘플 차이 0.003~0.004).
- MP3는 디코더 패딩 때문에 루프 경계에서 수십 ms 틈이 생길 수 있다. 완전 무결 루프가 필요하면 같은 구간을 WAV로 다시 뽑아 임포트한다.

## SFX

| 파일 | 상황 | 길이 | 피크 |
|---|---|---|---|
| `SFX/sfx_ui_click.wav` | 공책·나무 버튼 클릭 | 0.075초 | -2.0 dBFS |
| `SFX/sfx_bubble_pop.wav` | 버디 말풍선 등장 | 0.155초 | -2.0 dBFS |
| `SFX/sfx_footstep_1.wav` | 마당 걷기 A | 0.115초 | -2.0 dBFS |
| `SFX/sfx_footstep_2.wav` | 마당 걷기 B | 0.125초 | -2.0 dBFS |
| `SFX/sfx_feed.wav` | 밥 주기 | 0.620초 | -2.0 dBFS |
| `SFX/sfx_pet.wav` | 쓰다듬기 | 0.600초 | -2.0 dBFS |
| `SFX/sfx_play.wav` | 놀아주기 | 0.520초 | -2.0 dBFS |
| `SFX/sfx_sleep.wav` | 재우기 | 0.900초 | -2.0 dBFS |
| `SFX/sfx_birth.wav` | 그림이 3D 버디로 탄생 | 1.650초 | -1.5 dBFS |
| `SFX/sfx_footstep_wood_{1,2}.wav` | 오두막 나무 바닥 | 0.22초 | -3.27 dBFS |
| `SFX/sfx_footstep_bridge_{1,2}.wav` | 다리 위 발걸음 | 0.32초 | -3.27 dBFS |
| `SFX/sfx_snack.wav` | 간식 주기 | 0.28초 | -3.27 dBFS |
| `SFX/sfx_furniture_place.wav` | 가구 배치 확정 | 0.32초 | -3.27 dBFS |
| `SFX/sfx_furniture_turn.wav` | 가구 회전 | 0.21초 | -3.27 dBFS |

- 효과음은 16비트 모노 PCM이다. 기존 9개는 48 kHz, 새로 합성한 7개는 24 kHz다.
- 발소리는 1·2를 번갈아 재생하면 같은 소리가 반복되는 느낌을 줄일 수 있다.

## Unity 임포트 설정

| 대상 | Load Type | Compression Format | 기타 |
|---|---|---|---|
| BGM (MP3·WAV 루프) | Streaming | Vorbis | `Loop` 켬, `Preload Audio Data` 끔, Force To Mono 끔 |
| SFX (`SFX/*.wav`) | Decompress On Load | PCM (길이 긴 `sfx_birth`는 ADPCM도 무방) | Force To Mono 켬, `Preload Audio Data` 켬 |

- `Notebook.unity`의 `AtelierAudio`는 루프 5개와 효과음 16개를 참조한다. 마을·던전·포토 모드 음악과 추가 효과음 7개는 Python 표준 라이브러리로 [다시 렌더링할 수 있다](../../Tools/Compose-AtelierAudio.py).
- 장소 간 크로스페이드는 0.85초다. 설정의 **소리**에서 음악과 효과음을 개별 조절한다. 포토 모드를 닫으면 현재 장소의 트랙으로 돌아간다. 바탕화면 펫에서는 음악이 잦아든다.
- 지상 보행은 잔디·나무 바닥·다리에서 각각 두 발소리를 번갈아 재생한다. 간식, 가구 배치 확정, 가구 회전에도 전용 효과음이 있다. 부유형과 바탕화면 이동은 조용하다. 탄생음은 새 버디를 확정했을 때 한 번, 돌봄 소리는 각 동작이 시작될 때 한 번 난다. 말풍선 효과음은 글자가 찍히는 동안 반복되지 않는다.

## `.meta` 파일

씬은 클립의 GUID를 사용한다. 파일의 이름이나 위치를 바꿀 때는 해당 `.meta`도 함께 옮긴다.
