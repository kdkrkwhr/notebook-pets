# 노트버디 아틀리에 — BGM · SFX

아지트(마당·작업실)와 버디 돌봄 동작에 쓰는 오디오 에셋이다. 전부 보컬 없는 합성음이고, 피크는 -1.5 ~ -2.0 dBFS로 정규화되어 있다.

## BGM

| 파일 | 용도 | 길이 | 포맷 | 피크 |
|---|---|---|---|---|
| `BGM/bgm_yard_loop.mp3` | 마당(야외) 테마 — 무한 루프용 | 76.9초 | 44.1 kHz 스테레오 MP3 192 kbps | -1.8 dBFS |
| `BGM/bgm_room_loop.mp3` | 작업실(실내) 테마 — 무한 루프용 | 74.8초 | 위와 같음 | -1.8 dBFS |
| `BGM/bgm_yard.mp3` | 마당 테마 — 원곡(앞뒤 페이드아웃본) | 78.9초 | 위와 같음 | -1.8 dBFS |
| `BGM/bgm_room.mp3` | 작업실 테마 — 원곡(앞뒤 페이드아웃본) | 76.8초 | 위와 같음 | -1.8 dBFS |

- 장면 전환에는 `*_loop.mp3`를, 한 번만 틀고 끝내는 연출(엔딩·컷신 등)에는 원곡을 쓴다.
- `*_loop.mp3`는 마지막 2초를 처음 2초에 이퀄파워 크로스페이드한 루프본이다(이음매 샘플 차이 0.003~0.004).
- MP3는 디코더 패딩 때문에 루프 경계에서 수십 ms 틈이 생길 수 있다. 완전 무결 루프가 필요하면 같은 구간을 WAV로 다시 뽑아 임포트한다.

## SFX

| 파일 | 상황 | 길이 | 피크 |
|---|---|---|---|
| `SFX/sfx_ui_click.wav` | 공책·나무 버튼 클릭 | 0.075초 | -2.0 dBFS |
| `SFX/sfx_bubble_pop.wav` | 버디 말풍선 등장 | 0.155초 | -2.0 dBFS |
| `SFX/sfx_footstep_1.wav` | 마당 걷기 A | 0.115초 | -2.0 dBFS |
| `SFX/sfx_footstep_2.wav` | 마당 걷기 B | 0.125초 | -2.0 dBFS |
| `SFX/sfx_feed.wav` | 밥·간식 주기 | 0.620초 | -2.0 dBFS |
| `SFX/sfx_pet.wav` | 쓰다듬기 | 0.600초 | -2.0 dBFS |
| `SFX/sfx_play.wav` | 놀아주기 | 0.520초 | -2.0 dBFS |
| `SFX/sfx_sleep.wav` | 재우기 | 0.900초 | -2.0 dBFS |
| `SFX/sfx_birth.wav` | 그림이 3D 버디로 탄생 | 1.650초 | -1.5 dBFS |

- 전부 48 kHz / 16-bit PCM / 모노 WAV. 0에서 시작해 0으로 끝나는 페이드가 걸려 있고 DC 오프셋·클리핑은 0이다.
- 발소리는 1·2를 번갈아 재생하면 같은 소리가 반복되는 느낌을 줄일 수 있다.

## Unity 임포트 설정

| 대상 | Load Type | Compression Format | 기타 |
|---|---|---|---|
| BGM (`BGM/*.mp3`) | Streaming | Vorbis | `Loop` 켬, `Preload Audio Data` 끔, Force To Mono 끔 |
| SFX (`SFX/*.wav`) | Decompress On Load | PCM (길이 긴 `sfx_birth`는 ADPCM도 무방) | Force To Mono 켬, `Preload Audio Data` 켬 |

- 임포트 설정은 Inspector의 AudioClip 항목에서 파일별로 지정한다. 기본값은 SFX 기준(Decompress On Load)이므로 BGM 4개만 Streaming/Vorbis로 바꾸면 된다.
- BGM은 `AudioSource.loop = true`, 볼륨은 -6 dB 정도에서 시작해 SFX와 균형을 맞춘다.

## `.meta` 파일

Unity 에디터에서 이 폴더를 처음 열면 `.meta` 파일이 자동으로 생성된다. 생성된 `.meta`(위 임포트 설정 포함)는 프로젝트 규칙대로 소스와 함께 커밋한다. 에셋 파일만 있고 `.meta`가 없으면 다른 기기에서 GUID가 새로 발급되므로, 씬·프리팹에서 이 클립을 참조하기 전에 `.meta`를 먼저 커밋해 두는 편이 안전하다.
