# Emberlast — 소리 출처와 라이선스

조사·선정 이유: `docs/research/1202_sound_sources.md` · 음량 표: `docs/research/1202_sfx_loudness.md`
가공: 모든 효과음을 `tools/audio/sfx_pipeline.py`로 48 kHz 모노로 바꾸고, 앞 무음을 자르고, 길이 상한에서 페이드,
−16 LUFS(모멘터리 최대)·−1 dBTP로 음량을 맞췄다. 그 밖의 편집은 없다.

여기 적히지 않은 `sfx/`·`ambient/`·`music/`의 소리는 PixelLab으로 생성한 것이다(게임 크레딧의 AI 사용 안내).

## 팩

| 팩 | 만든이 | 라이선스 | 받은 곳(공식 페이지) | 받은 날 |
|---|---|---|---|---|
| Fantasy SFX Pack Vol 1 | JC Sounds | CC BY 4.0 — 표기 필요("Credit: JC Sounds") | https://opengameart.org/content/jc-sounds-fantasy-sfx-pack-vol-1 | 2026-12-02 |
| 8 Magic Attacks (50 Magic Attacks SFX 무료 샘플) | leohpaz | CC BY 4.0 — 표기 필요 | https://opengameart.org/content/8-magic-attacks | 2026-12-02 |
| Impact Sounds 1.0 | Kenney (www.kenney.nl) | CC0 1.0 (팩 안 License.txt 확인) | https://kenney.nl/assets/impact-sounds | 2026-12-02 |
| RPG Audio | Kenney (www.kenney.nl) | CC0 1.0 (팩 안 License.txt 확인) | https://kenney.nl/assets/rpg-audio | 2026-12-02 |
| RPG Sound Pack | artisticdude | CC0 1.0 | https://opengameart.org/content/rpg-sound-pack | 2026-12-02 |

CC BY 4.0 전문: https://creativecommons.org/licenses/by/4.0/ · CC0 1.0: https://creativecommons.org/publicdomain/zero/1.0/
CC BY 표기는 게임 크레딧(`View/Ui/CreditsPanel.cs`, "효과음 라이브러리")에 만든이·팩·라이선스·변경 여부를 적어 충족한다.

## 파일별 원본

| 게임 파일 (`sfx/`) | 원본 파일 | 팩 |
|---|---|---|
| hit_physical, _2, _3 | impactPunch_heavy_000/001/002.ogg | Kenney Impact Sounds |
| hit_rot, _2, _3 | impactSoft_medium_000/001/002.ogg | Kenney Impact Sounds |
| enemy_death_flesh, _2, _3 | impactSoft_heavy_000/001/002.ogg | Kenney Impact Sounds |
| town_bell | impactBell_heavy_001.ogg | Kenney Impact Sounds |
| ui_open | bookFlip1.ogg | Kenney RPG Audio |
| hit_ember, _2, _3 | Single_Fantasy SFX Pack Vol 1_Fireball Impact_01/02/03.wav | JC Sounds |
| hit_frost, _2, _3 | Single_Fantasy SFX Pack Vol 1_Ice Shard  Projectile_Impact_01/02/03.wav | JC Sounds |
| hit_shock, _2, _3 | Single_Fantasy SFX Pack Vol 1_Electric Spell_Hit_01/02/03.wav | JC Sounds |
| swing, _2, _3 | Single_Fantasy SFX Pack Vol 1_Sword_Swing_01/02/03.wav | JC Sounds |
| bow_shot, _2 | Single_Fantasy SFX Pack Vol 1_Bow_Arrow_Shoot_01/02.wav | JC Sounds |
| shield_block, _2, _3 | Single_Fantasy SFX Pack Vol 1_Heavy Sword_Hit_Metal_01/02/03.wav | JC Sounds |
| ignite | Single_Fantasy SFX Pack Vol 1_Fireball Launch_01.wav | JC Sounds |
| revive | Single_Fantasy SFX Pack Vol 1_Healing Chime_01.wav | JC Sounds |
| nightmare_gate | Single_Fantasy SFX Pack Vol 1_Teleport_In.wav | JC Sounds |
| meteor_impact | 04_Fire_explosion_04_medium.wav | leohpaz |
| res_shatter | 13_Ice_explosion_01.wav | leohpaz |
| res_overload | 18_Thunder_02.wav | leohpaz |
| res_plague | 46_Poison_01.wav | leohpaz |
| boss_appear | giant2.wav | artisticdude RPG Sound Pack |
| equip, _2, _3 | chainmail1.wav, chainmail2.wav, armor-light.wav | artisticdude RPG Sound Pack |
