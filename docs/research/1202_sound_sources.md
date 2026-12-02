# 12-02 무료 효과음 출처 조사와 적용

희승: "넷상에서 괜찮은 효과음들 무료로 공개된거 많을테니깐, 우리 사운드 부분도 신경을 많이 써야될 것 같아. 어울리는 사운드들 찾아서 넣어주고."

결과물: 새 효과음 39개(20개 id, 변주 포함) · `IdleARPG/Assets/_Game/Resources/Audio/CREDITS.md` · 크레딧 "효과음 라이브러리" ·
음량 표 `docs/research/1202_sfx_loudness.md` · 스크립트 `tools/audio/sfx_pipeline.py`.

## 1. 상업 게임에 쓸 수 있는 무료 효과음 출처

| 출처 | 라이선스 | 조건 | 이번에 | 비고 |
|---|---|---|---|---|
| [Kenney](https://kenney.nl/assets/category:Audio) | CC0 1.0 | 없음(표기는 선택) | **씀**: Impact Sounds, RPG Audio | 팩마다 License.txt 동봉. 받기: 페이지의 "Continue without donating" → 서명된 링크 |
| [OpenGameArt](https://opengameart.org) | 올린이마다 다름(CC0 / CC-BY / CC-BY-SA / GPL) | 파일마다 확인 | **씀**: CC0 1팩, CC-BY 4.0 2팩 | 각 페이지 "License(s)"와 "Copyright/Attribution Notice"로 확인. CC-BY-SA·GPL은 쓰지 않음(게임에 전파 조건) |
| [Freesound](https://freesound.org) | 소리마다 CC0 / CC-BY / CC-BY-NC | NC는 상업 불가 | 안 씀 | 받으려면 계정이 필요하다(계정을 대신 만들지 않았다). 희승이 로그인해 CC0만 고르면 같은 파이프라인으로 넣을 수 있다 |
| [Sonniss GDC Game Audio Bundle](https://sonniss.com/gdc-bundle-license) | 로열티 프리, 상업 사용, 표기 불필요로 보도됨(연도별 약관; 2024년판부터 AI 학습 금지 조항) | 원본 재배포 금지(게임 안에 넣는 것은 허용) | 안 씀 | 해마다 수십 GB라 이번 범위에 맞지 않음. 약관 원문은 받기 전에 그해 것을 직접 확인할 것. 전문 녹음이라 2차 패스(보스·환경음) 1순위 후보 |

판단 기준: CC0 우선 → CC-BY(크레딧 한 줄로 해결) 허용 → CC-BY-SA·NC·GPL·라이선스 불명은 쓰지 않음.
CC BY 4.0의 표기 요건(만든이, 라이선스와 링크, 변경 여부)은 게임 크레딧과 `CREDITS.md` 두 곳에 적었다.

### 받은 팩(전부 공식 페이지에서, 팩마다 새 빈 폴더에 받고 라이선스 확인)

| 팩 | 만든이 | 라이선스 | 파일 | 확인한 곳 |
|---|---|---|---|---|
| Impact Sounds 1.0 | Kenney | CC0 | 130 ogg | 팩 안 License.txt "Creative Commons Zero, CC0" |
| RPG Audio | Kenney | CC0 | 50 ogg | 팩 안 License.txt |
| Interface Sounds, UI Audio | Kenney | CC0 | 100 + 50 ogg | 받아서 검토만, 이번엔 안 씀(아래 §3) |
| [RPG Sound Pack](https://opengameart.org/content/rpg-sound-pack) | artisticdude | CC0 | 95 wav | 페이지 License(s): CC0 |
| [Fantasy SFX Pack Vol 1](https://opengameart.org/content/jc-sounds-fantasy-sfx-pack-vol-1) | JC Sounds | CC BY 4.0 | 58 wav | 페이지 "Copyright/Attribution Notice: CC BY 4.0 - Credit: JC Sounds" |
| [8 Magic Attacks](https://opengameart.org/content/8-magic-attacks) | leohpaz | CC BY 4.0 | 8 wav | 페이지 License(s): CC-BY 4.0 |

## 2. 지금 소리 목록과 빈 곳 (12-02 이전)

`View/AudioView.cs`가 Sim 이벤트를 소리로 바꾼다. 효과음 63개는 모두 PixelLab 생성이었다.

측정(`1202_sfx_loudness.md`의 "전" 열): 모멘터리 최대가 **−7.5 ~ −55.9 LUFS**로 48 dB 벌어져 있었고, 절반 이상이
트루 피크 0 dBTP를 넘었다(+2 dBTP 근처, 재생 중 깨질 수 있음). 런타임에 RMS로 −18 dB에 맞추던 보정(0.35~2.5배로 제한)은
이 폭을 다 메우지 못했다 — `card_pick`(−56 LUFS)은 사실상 들리지 않았다. 또 메타의 `normalize: 1`(가져올 때 피크 정규화)이
켜져 있어 오프라인 보정이 지워지는 구조였다.

| 자리 | 12-02 전 | 문제 |
|---|---|---|
| 타격(물리·화염·냉기·번개·독·공허) | PixelLab 1개씩 | 한 소리가 초당 수십 번 → 도장 찍힌 느낌. 번개는 −20 LUFS로 다른 원소보다 약함 |
| 처치(살·뼈) | 1개씩 | 같은 이유 |
| 스킬(휘두르기·활·방패·운석) | 1개씩 | 휘두르기가 −10 LUFS로 타격보다 큼 |
| 공명(파쇄·과부하·역병) | 1개씩 | 원소 정체성이 약함 |
| 점화(Space) | `ignite` | 화염 계열과 결이 다름 |
| 창 열기 | `ui_open` | −24.5 LUFS |
| 보스 등장 | **없음** | 보스가 덤벼들 때 아무 신호 없음 |
| 마을 도착 | **없음** | |
| 장비 착용 | **없음** | `Equip` 이벤트가 소리 없이 지나감 |
| 부활 · 악몽의 문 · 스킬 레벨업 | **없음** | `HeroRevived`, `NightmareGate`, `SkillLevelUp` |
| 겹침 처리 | 소리별 최소 간격 + 목소리 20개 | 같은 소리 동시 개수 제한 없음, 다 차면 전설 드롭도 묻힘 |

## 3. 고른 소리와 이유

원칙: 다크 판타지 핵앤슬래시(디아블로)의 "묵직하고 짧은 타격, 원소마다 다른 질감, 큰 순간은 확실히". 기존 PixelLab 소리 중
게임 고유의 신호(레벨업, 전설·고유 드롭, 룬워드, 보스 기술, 카드 연출, UI 클릭·호버·탭·오류·보상)는 이미 손본 디자인이라
그대로 두고 음량만 맞췄다(만든 에셋 재활용 원칙). 바꾼 것은 반복이 많은 전투음과 빈 자리다.
들어 보지 못하고 고른 것이므로(이름·팩 설명·길이·음량으로 판단) 희승이 플레이하며 어색한 것을 짚으면 같은 팩 안의 다른 파일로 바로 바꿀 수 있다.

| id | 새 소리 | 이유 |
|---|---|---|
| hit_physical ×3 | Kenney impactPunch_heavy | 살에 닿는 둔탁한 저음, 0.4 s로 짧게 |
| hit_ember ×3 | JC Fireball Impact | 불붙는 폭발 질감 |
| hit_frost ×3 | JC Ice Shard Impact | 얼음 파편 깨짐 |
| hit_shock ×3 | JC Electric Spell Hit | 전기 튀는 소리(기존보다 4 dB 큼) |
| hit_rot ×3 | Kenney impactSoft_medium | 축축한 짧은 타격(독은 공명음이 맡음) |
| swing ×3 | JC Sword Swing | 칼바람 |
| bow_shot ×2 | JC Bow Arrow Shoot | |
| shield_block ×3 | JC Heavy Sword Hit Metal | 쇠와 쇠 |
| enemy_death_flesh ×3 | Kenney impactSoft_heavy | 쓰러지는 무게 |
| meteor_impact | leohpaz Fire explosion | |
| res_shatter / res_overload / res_plague | leohpaz Ice explosion / Thunder / Poison | 공명마다 원소가 귀로 구별됨 |
| ignite (Space) | JC Fireball Launch | 불이 확 붙는 상승음 |
| ui_open | Kenney bookFlip1 | 창 = 책장 넘김(양피지 세계) |
| boss_appear (새) | artisticdude giant2 | 거인의 포효. 보스가 처음 덤벼드는 순간 한 번 |
| town_bell (새) | Kenney impactBell_heavy | 마을에 들어설 때 먼 종 한 번 |
| equip ×3 (새) | artisticdude chainmail1·2, armor-light | 갑옷 철컥 |
| revive (새) | JC Healing Chime | |
| nightmare_gate (새) | JC Teleport In | |
| (SkillLevelUp) | 기존 `unlock`을 작게 | 새 파일 없이 |

남긴 빈 곳(후속 후보): 원소별 처치음(`Death.KillElem`이 이미 있음), 뼈 처치음 변주, 발소리, 금화 줍기, 창 닫기.
Kenney Interface Sounds·UI Audio는 밝은 디지털 톤이라 UI에 쓰지 않았다.

## 4. 섞는 규칙 (`AudioView.Play`)

- **변주**: `id`, `id_2`, `id_3`… 가 있으면 매번 무작위로 하나. 피치는 ±5% 무작위(이전 ±6%; 변주가 생겨 조금 좁힘).
- **소리별 동시 재생 상한**(`MaxCopies`): 타격·처치·연쇄 4, UI 2, 나머지 3. 넘으면 새 것을 버린다.
- **겹침 감쇠**(`CrowdGain`): 같은 소리가 n개 울리는 중이면 다음 것은 1/√(1+n) — 하나 더할 때마다 약 −3 dB, 3개 울릴 때 절반.
- **자리 뺏기**: 목소리 20개가 다 차면, 최소 간격 0.3 s 이상인 큰 소리(드롭·레벨업·보스·마을)는 가장 오래된 작은 소리를 끊고 울린다.
- 기존 규칙 유지: 소리별 최소 간격, 영웅에서 멀면 최대 −12 dB.

## 5. 음량 정규화

빌드로 들어 볼 수 없으므로 수치로 맞췄다. `python -I tools/audio/sfx_pipeline.py <받은 팩 폴더>`:
48 kHz 모노 16-bit wav, 앞 무음 자르기(타격이 맞는 프레임에 울리게), 길이 상한(타격 0.3~0.6 s)과 끝 25% 페이드,
**−16 LUFS 모멘터리 최대**(BS.1770-4 K-가중, 400 ms) · **트루 피크 −1 dBTP**(4배 오버샘플) · 최대 +24 dB까지.
결과: 87개 중 대부분이 −16 LUFS, 순간음이 강한 짧은 소리(UI 호버, 덫, 독 타격 등)는 피크 상한에 먼저 걸려 −20~−31 LUFS.
메타의 `normalize`를 꺼서(0) Unity가 다시 피크 정규화하지 않게 했고, 런타임 RMS 보정(`Loudness`)은 지웠다.
전체 표: `docs/research/1202_sfx_loudness.md`.

출처: [Kenney Impact Sounds](https://kenney.nl/assets/impact-sounds), [Kenney RPG Audio](https://kenney.nl/assets/rpg-audio),
[Kenney Interface Sounds](https://kenney.nl/assets/interface-sounds), [OGA RPG Sound Pack](https://opengameart.org/content/rpg-sound-pack),
[OGA JC Sounds Fantasy SFX Pack Vol 1](https://opengameart.org/content/jc-sounds-fantasy-sfx-pack-vol-1),
[OGA 8 Magic Attacks](https://opengameart.org/content/8-magic-attacks), [Kenney 50 RPG sound effects](https://opengameart.org/content/50-rpg-sound-effects),
[Sonniss GDC 번들 보도(80.lv)](https://80.lv/articles/the-gameaudiogdc-bundle-by-sonniss), [Sonniss GDC 2024(BPB, AI 학습 금지 조항)](https://bedroomproducersblog.com/2024/06/27/sonniss-gdc-2024/),
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).
