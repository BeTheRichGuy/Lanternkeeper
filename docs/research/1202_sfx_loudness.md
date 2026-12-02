# 12-02 효과음 음량 정규화 표

`tools/audio/sfx_pipeline.py`가 만든 표. 기준: 모멘터리 최대(400 ms, BS.1770-4 K-가중) **-16 LUFS**, 트루 피크 **-1 dBTP** 이하(4배 오버샘플). 둘 중 먼저 걸리는 쪽에서 멈추므로, 순간음이 강한 클립은 목표보다 조용하게 남는다. 앞 무음은 잘랐고(3 ms 남김), 새로 넣은 클립은 길이 상한에서 30 ms 페이드.

| id | 원본 | 길이 전 s | 피크 전 dBTP | LUFS 전 | 길이 후 s | 피크 후 dBTP | LUFS 후 |
|---|---|---:|---:|---:|---:|---:|---:|
| black_hole | PixelLab (기존) | 2.00 | -1.0 | -13.2 | 1.99 | -3.8 | -16.0 |
| boss_appear | artisticdude — giant2.wav | 0.93 | 2.0 | -10.6 | 0.63 | -3.5 | -16.0 |
| boss_halo | PixelLab (기존) | 1.08 | 2.0 | -8.4 | 1.04 | -5.6 | -16.0 |
| boss_ice | PixelLab (기존) | 1.36 | 2.3 | -8.5 | 1.32 | -5.2 | -16.0 |
| boss_molten | PixelLab (기존) | 1.38 | 2.0 | -8.0 | 1.34 | -6.0 | -16.0 |
| boss_prayer | PixelLab (기존) | 2.50 | -1.0 | -12.3 | 2.49 | -4.7 | -16.0 |
| boss_pulse | PixelLab (기존) | 1.09 | 2.2 | -14.4 | 1.07 | -1.0 | -17.6 |
| boss_roots | PixelLab (기존) | 1.39 | 2.0 | -10.0 | 1.36 | -4.0 | -16.0 |
| boss_sand | PixelLab (기존) | 1.23 | 2.0 | -9.4 | 1.20 | -4.6 | -16.0 |
| boss_slam | PixelLab (기존) | 1.13 | 1.9 | -10.2 | 1.10 | -3.9 | -16.0 |
| boss_spores | PixelLab (기존) | 1.12 | 2.0 | -10.4 | 1.10 | -3.6 | -16.0 |
| boss_starfall | PixelLab (기존) | 1.27 | 2.2 | -10.3 | 1.23 | -3.5 | -16.0 |
| boss_summon | PixelLab (기존) | 1.63 | 2.0 | -8.2 | 1.61 | -5.8 | -16.0 |
| boss_tide | PixelLab (기존) | 1.48 | 2.0 | -9.3 | 1.45 | -4.7 | -16.0 |
| bow_shot | JC Sounds — Bow_Arrow_Shoot_01.wav | 0.33 | -0.2 | -20.0 | 0.31 | -1.0 | -20.8 |
| bow_shot_2 | JC Sounds — Bow_Arrow_Shoot_02.wav | 0.33 | -0.2 | -19.8 | 0.30 | -1.0 | -20.6 |
| camp_open | PixelLab (기존) | 1.50 | -0.6 | -19.3 | 1.49 | -1.0 | -19.7 |
| card_deal | PixelLab (기존) | 0.56 | -6.2 | -23.8 | 0.45 | -1.0 | -18.5 |
| card_flip | PixelLab (기존) | 0.46 | -5.1 | -29.4 | 0.21 | -1.0 | -25.4 |
| card_gold | PixelLab (기존) | 1.02 | 3.1 | -10.5 | 1.02 | -2.4 | -16.0 |
| card_pick | PixelLab (기존) | 0.46 | -36.1 | -55.9 | 0.32 | -12.7 | -28.7 |
| card_prism | PixelLab (기존) | 1.49 | 3.5 | -9.8 | 1.49 | -2.7 | -16.0 |
| card_silver | PixelLab (기존) | 0.84 | 0.4 | -17.0 | 0.84 | -1.0 | -18.4 |
| chain_pop | PixelLab (기존) | 0.27 | -1.0 | -15.7 | 0.26 | -1.3 | -16.0 |
| chest_open | PixelLab (기존) | 1.70 | -0.9 | -16.9 | 1.68 | -1.0 | -17.0 |
| enemy_arrow | PixelLab (기존) | 0.38 | 2.0 | -12.6 | 0.37 | -1.4 | -16.0 |
| enemy_death_bone | PixelLab (기존) | 0.77 | 2.2 | -12.8 | 0.75 | -1.0 | -16.0 |
| enemy_death_flesh | Kenney — impactSoft_heavy_000.ogg | 0.53 | 2.1 | -15.8 | 0.50 | -1.0 | -18.9 |
| enemy_death_flesh_2 | Kenney — impactSoft_heavy_001.ogg | 0.57 | 2.0 | -15.7 | 0.50 | -1.0 | -18.7 |
| enemy_death_flesh_3 | Kenney — impactSoft_heavy_002.ogg | 0.57 | 2.1 | -15.4 | 0.50 | -1.0 | -18.5 |
| equip | artisticdude — chainmail1.wav | 0.58 | 1.8 | -17.5 | 0.44 | -1.0 | -20.3 |
| equip_2 | artisticdude — chainmail2.wav | 0.75 | 1.8 | -15.2 | 0.47 | -1.0 | -18.0 |
| equip_3 | artisticdude — armor-light.wav | 0.50 | 2.5 | -15.2 | 0.39 | -1.0 | -18.7 |
| evolve | PixelLab (기존) | 1.40 | -0.8 | -13.0 | 1.39 | -3.8 | -16.0 |
| grand_resonance | PixelLab (기존) | 1.50 | -0.9 | -14.3 | 1.50 | -2.6 | -16.0 |
| hero_death | PixelLab (기존) | 2.00 | -0.9 | -15.7 | 1.94 | -1.3 | -16.0 |
| hero_hurt | PixelLab (기존) | 0.46 | 2.0 | -12.2 | 0.44 | -1.8 | -16.0 |
| hit_ember | JC Sounds — Fireball Impact_01.wav | 1.23 | -2.7 | -15.5 | 0.60 | -3.2 | -16.0 |
| hit_ember_2 | JC Sounds — Fireball Impact_02.wav | 1.23 | -3.2 | -15.6 | 0.60 | -3.7 | -16.0 |
| hit_ember_3 | JC Sounds — Fireball Impact_03.wav | 1.23 | -2.3 | -16.7 | 0.60 | -1.7 | -16.0 |
| hit_frost | JC Sounds — Ice Shard  Projectile_Impact_01.wav | 1.57 | -0.1 | -14.6 | 0.60 | -1.5 | -16.0 |
| hit_frost_2 | JC Sounds — Ice Shard  Projectile_Impact_02.wav | 1.57 | -0.1 | -14.4 | 0.60 | -1.7 | -16.0 |
| hit_frost_3 | JC Sounds — Ice Shard  Projectile_Impact_03.wav | 1.57 | -0.2 | -14.3 | 0.60 | -1.9 | -16.0 |
| hit_physical | Kenney — impactPunch_heavy_000.ogg | 0.65 | 2.0 | -15.3 | 0.40 | -1.0 | -18.4 |
| hit_physical_2 | Kenney — impactPunch_heavy_001.ogg | 0.54 | 1.8 | -15.3 | 0.40 | -1.0 | -18.1 |
| hit_physical_3 | Kenney — impactPunch_heavy_002.ogg | 0.46 | 2.0 | -15.1 | 0.40 | -1.0 | -18.1 |
| hit_rot | Kenney — impactSoft_medium_000.ogg | 0.12 | 2.0 | -19.2 | 0.12 | -1.0 | -22.3 |
| hit_rot_2 | Kenney — impactSoft_medium_001.ogg | 0.18 | 2.1 | -18.4 | 0.18 | -1.0 | -21.5 |
| hit_rot_3 | Kenney — impactSoft_medium_002.ogg | 0.13 | 2.0 | -19.1 | 0.13 | -1.0 | -22.1 |
| hit_shock | JC Sounds — Electric Spell_Hit_01.wav | 0.83 | -0.1 | -14.7 | 0.60 | -1.4 | -16.0 |
| hit_shock_2 | JC Sounds — Electric Spell_Hit_02.wav | 0.87 | -2.2 | -15.3 | 0.60 | -2.9 | -16.0 |
| hit_shock_3 | JC Sounds — Electric Spell_Hit_03.wav | 0.87 | -1.8 | -13.6 | 0.60 | -4.2 | -16.0 |
| hit_void | PixelLab (기존) | 0.36 | 2.0 | -9.4 | 0.34 | -4.6 | -16.0 |
| holy_bell | PixelLab (기존) | 1.50 | 2.0 | -9.4 | 1.47 | -4.6 | -16.0 |
| ignite | JC Sounds — Fireball Launch_01.wav | 1.57 | -2.0 | -15.5 | 1.30 | -2.6 | -16.0 |
| legendary_drop | PixelLab (기존) | 2.60 | -1.0 | -10.9 | 2.57 | -6.1 | -16.0 |
| level_up | PixelLab (기존) | 1.97 | 1.3 | -8.4 | 1.92 | -6.3 | -16.0 |
| meteor_impact | leohpaz — 04_Fire_explosion_04_medium.wav | 2.00 | -10.0 | -21.9 | 1.50 | -4.1 | -16.0 |
| nightmare_gate | JC Sounds — Teleport_In.wav | 1.63 | -5.5 | -18.2 | 1.60 | -3.4 | -16.0 |
| orb_cast | PixelLab (기존) | 0.68 | 2.0 | -7.5 | 0.65 | -6.5 | -16.0 |
| rare_drop | PixelLab (기존) | 0.60 | -1.0 | -15.3 | 0.59 | -1.6 | -16.0 |
| res_collapse | PixelLab (기존) | 0.86 | 2.0 | -11.4 | 0.84 | -2.6 | -16.0 |
| res_devour | PixelLab (기존) | 0.67 | 1.9 | -9.6 | 0.67 | -4.5 | -16.0 |
| res_overload | leohpaz — 18_Thunder_02.wav | 2.67 | -11.3 | -20.8 | 1.20 | -6.6 | -16.0 |
| res_plague | leohpaz — 46_Poison_01.wav | 2.00 | -9.4 | -21.4 | 1.20 | -3.9 | -16.0 |
| res_shatter | leohpaz — 13_Ice_explosion_01.wav | 2.67 | -5.4 | -19.4 | 1.20 | -2.0 | -16.0 |
| revive | JC Sounds — Healing Chime_01.wav | 4.70 | -13.7 | -24.8 | 2.50 | -5.0 | -16.0 |
| rune_drop | PixelLab (기존) | 0.70 | -0.8 | -22.1 | 0.67 | -1.0 | -22.4 |
| runeword | PixelLab (기존) | 1.50 | -1.0 | -20.5 | 1.49 | -1.0 | -20.5 |
| shield_block | JC Sounds — Heavy Sword_Hit_Metal_01.wav | 0.67 | -0.1 | -16.5 | 0.60 | -1.0 | -17.4 |
| shield_block_2 | JC Sounds — Heavy Sword_Hit_Metal_02.wav | 0.70 | -0.1 | -16.9 | 0.60 | -1.0 | -17.8 |
| shield_block_3 | JC Sounds — Heavy Sword_Hit_Metal_03.wav | 0.70 | -0.1 | -16.9 | 0.60 | -1.0 | -17.8 |
| swing | JC Sounds — Sword_Swing_01.wav | 0.47 | -2.0 | -17.3 | 0.43 | -1.0 | -16.3 |
| swing_2 | JC Sounds — Sword_Swing_02.wav | 0.47 | -1.7 | -17.5 | 0.42 | -1.0 | -16.8 |
| swing_3 | JC Sounds — Sword_Swing_03.wav | 0.47 | -2.3 | -18.0 | 0.42 | -1.0 | -16.7 |
| telegraph_warn | PixelLab (기존) | 1.40 | -1.0 | -12.9 | 1.36 | -4.5 | -16.0 |
| time_stop | PixelLab (기존) | 1.50 | -1.0 | -14.9 | 1.48 | -2.0 | -16.0 |
| town_bell | Kenney — impactBell_heavy_001.ogg | 1.74 | 1.8 | -16.8 | 1.74 | -1.0 | -19.6 |
| trap_snap | PixelLab (기존) | 0.35 | -0.7 | -25.6 | 0.32 | -1.0 | -25.9 |
| ui_click | PixelLab (기존) | 0.46 | -5.4 | -27.8 | 0.42 | -1.0 | -23.4 |
| ui_error | PixelLab (기존) | 0.50 | 1.1 | -17.5 | 0.50 | -1.0 | -19.6 |
| ui_hover | PixelLab (기존) | 0.06 | 1.0 | -29.2 | 0.02 | -1.0 | -31.2 |
| ui_open | Kenney — bookFlip1.ogg | 0.77 | 3.7 | -21.1 | 0.60 | -1.0 | -25.6 |
| ui_reward | PixelLab (기존) | 0.90 | -6.6 | -14.7 | 0.88 | -7.9 | -16.0 |
| ui_tab | PixelLab (기존) | 0.32 | -0.1 | -17.4 | 0.32 | -1.0 | -18.2 |
| unique_drop | PixelLab (기존) | 1.20 | -0.4 | -11.1 | 1.20 | -5.3 | -16.0 |
| unlock | PixelLab (기존) | 0.90 | -0.5 | -13.3 | 0.88 | -3.2 | -16.0 |
