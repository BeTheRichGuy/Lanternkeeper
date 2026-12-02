"""
12-02 sound pass (docs/research/1202_sound_sources.md): puts the chosen free (CC0 / CC-BY) effects into
Resources/Audio/sfx under the game's ids, then brings EVERY effect there to one loudness so the per-event volumes in
AudioView mean what they say (Unity's import-time "normalize" is off for these, see the .meta files).

    python -I tools/audio/sfx_pipeline.py <download root>

<download root> holds the packs exactly as unpacked from their official pages (one folder per pack, see PACKS).
Each effect is decoded to 48 kHz mono, its leading silence cut (a hit must sound on the frame it lands), its length
capped with a fade, then scaled to TARGET_LUFS momentary-max with the true peak kept under PEAK_CEIL.
Writes the before/after table to docs/research/1202_sfx_loudness.md.
"""
import glob
import os
import sys
import uuid

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sndlib import SR, decode, momentary_max, trim, true_peak_db, write_wav  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SFX = os.path.join(ROOT, "IdleARPG", "Assets", "_Game", "Resources", "Audio", "sfx")
TABLE = os.path.join(ROOT, "docs", "research", "1202_sfx_loudness.md")
TARGET_LUFS = -16.0
PEAK_CEIL = -1.0
MAX_BOOST = 24.0  # dB; a near-silent clip (card_pick, -56 LUFS) would otherwise lift its noise floor with it

# pack folder -> (pack name, author, licence, page)
PACKS = {
    "kenney_impact-sounds": ("Impact Sounds", "Kenney", "CC0 1.0", "https://kenney.nl/assets/impact-sounds"),
    "kenney_rpg-audio": ("RPG Audio", "Kenney", "CC0 1.0", "https://kenney.nl/assets/rpg-audio"),
    "oga_rpg_sound_pack": ("RPG Sound Pack", "artisticdude", "CC0 1.0", "https://opengameart.org/content/rpg-sound-pack"),
    "oga_fantasy_sfx_pack_vol_1": ("Fantasy SFX Pack Vol 1", "JC Sounds", "CC-BY 4.0",
                                   "https://opengameart.org/content/jc-sounds-fantasy-sfx-pack-vol-1"),
    "oga_8_rpg_battle_magic_sfx_free_samples": ("8 Magic Attacks", "leohpaz", "CC-BY 4.0",
                                                "https://opengameart.org/content/8-magic-attacks"),
}

JC = "Single_Fantasy SFX Pack Vol 1_"
# game id -> (pack folder, [source file names, one per variant], max length s). Variant n>1 is written as id_n.wav.
CHOICES = {
    "hit_physical": ("kenney_impact-sounds", ["impactPunch_heavy_000.ogg", "impactPunch_heavy_001.ogg", "impactPunch_heavy_002.ogg"], 0.40),
    "hit_ember": ("oga_fantasy_sfx_pack_vol_1", [JC + f"Fireball Impact_0{i}.wav" for i in (1, 2, 3)], 0.60),
    "hit_frost": ("oga_fantasy_sfx_pack_vol_1", [JC + f"Ice Shard  Projectile_Impact_0{i}.wav" for i in (1, 2, 3)], 0.60),
    "hit_shock": ("oga_fantasy_sfx_pack_vol_1", [JC + f"Electric Spell_Hit_0{i}.wav" for i in (1, 2, 3)], 0.60),
    "hit_rot": ("kenney_impact-sounds", ["impactSoft_medium_000.ogg", "impactSoft_medium_001.ogg", "impactSoft_medium_002.ogg"], 0.30),
    "swing": ("oga_fantasy_sfx_pack_vol_1", [JC + f"Sword_Swing_0{i}.wav" for i in (1, 2, 3)], 0.45),
    "bow_shot": ("oga_fantasy_sfx_pack_vol_1", [JC + f"Bow_Arrow_Shoot_0{i}.wav" for i in (1, 2)], 0.35),
    "shield_block": ("oga_fantasy_sfx_pack_vol_1", [JC + f"Heavy Sword_Hit_Metal_0{i}.wav" for i in (1, 2, 3)], 0.60),
    "enemy_death_flesh": ("kenney_impact-sounds", ["impactSoft_heavy_000.ogg", "impactSoft_heavy_001.ogg", "impactSoft_heavy_002.ogg"], 0.50),
    "meteor_impact": ("oga_8_rpg_battle_magic_sfx_free_samples", ["04_Fire_explosion_04_medium.wav"], 1.50),
    "res_shatter": ("oga_8_rpg_battle_magic_sfx_free_samples", ["13_Ice_explosion_01.wav"], 1.20),
    "res_overload": ("oga_8_rpg_battle_magic_sfx_free_samples", ["18_Thunder_02.wav"], 1.20),
    "res_plague": ("oga_8_rpg_battle_magic_sfx_free_samples", ["46_Poison_01.wav"], 1.20),
    "ignite": ("oga_fantasy_sfx_pack_vol_1", [JC + "Fireball Launch_01.wav"], 1.30),
    "ui_open": ("kenney_rpg-audio", ["bookFlip1.ogg"], 0.60),
    # new ids (no sound before 12-02)
    "boss_appear": ("oga_rpg_sound_pack", ["giant2.wav"], 1.00),
    "town_bell": ("kenney_impact-sounds", ["impactBell_heavy_001.ogg"], 1.80),
    "equip": ("oga_rpg_sound_pack", ["chainmail1.wav", "chainmail2.wav", "armor-light.wav"], 0.60),
    "revive": ("oga_fantasy_sfx_pack_vol_1", [JC + "Healing Chime_01.wav"], 2.50),
    "nightmare_gate": ("oga_fantasy_sfx_pack_vol_1", [JC + "Teleport_In.wav"], 1.60),
}

META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 0.7
    conversionMode: 0
    preloadAudioData: 0
  platformSettingOverrides: {{}}
  forceToMono: 1
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def find(root, pack, name):
    hits = glob.glob(os.path.join(root, pack, "**", name), recursive=True)
    if len(hits) != 1:
        sys.exit(f"{pack}/{name}: {len(hits)} matches")
    return hits[0]


def master(x, max_len):
    """Trim, then one gain: up to TARGET_LUFS, down so the true peak stays under PEAK_CEIL."""
    y = trim(x, max_len)
    gain_db = min(TARGET_LUFS - momentary_max(y), PEAK_CEIL - true_peak_db(y), MAX_BOOST)
    return y * 10 ** (gain_db / 20)


def write(name, y):
    path = os.path.join(SFX, name + ".wav")
    write_wav(path, y)
    meta = path + ".meta"
    if os.path.exists(meta):  # keep the GUID, turn Unity's peak normalize off
        text = open(meta, encoding="utf-8").read().replace("normalize: 1", "normalize: 0")
    else:
        text = META.format(guid=uuid.uuid4().hex)
    with open(meta, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def row(name, src, before, y):
    return (name, src, len(before) / SR, true_peak_db(before), momentary_max(before), len(y) / SR, true_peak_db(y),
            momentary_max(y))


def main(root):
    rows = []
    chosen = set()
    for gid, (pack, files, max_len) in CHOICES.items():
        for i, f in enumerate(files):
            name = gid if i == 0 else f"{gid}_{i + 1}"
            chosen.add(name)
            x = decode(find(root, pack, f))
            y = master(x, max_len)
            write(name, y)
            rows.append(row(name, f"{PACKS[pack][1]} — {f.replace(JC, '')}", x, y))
    # Every other effect already in the game (PixelLab) gets the same loudness, no length cap.
    for path in sorted(glob.glob(os.path.join(SFX, "*.wav"))):
        name = os.path.splitext(os.path.basename(path))[0]
        if name in chosen:
            continue
        x = decode(path)
        y = master(x, None)
        write(name, y)
        rows.append(row(name, "PixelLab (기존)", x, y))
    rows.sort()
    with open(TABLE, "w", encoding="utf-8", newline="\n") as f:
        f.write("# 12-02 효과음 음량 정규화 표\n\n")
        f.write(f"`tools/audio/sfx_pipeline.py`가 만든 표. 기준: 모멘터리 최대(400 ms, BS.1770-4 K-가중) **{TARGET_LUFS:.0f} LUFS**, "
                f"트루 피크 **{PEAK_CEIL:.0f} dBTP** 이하(4배 오버샘플). 둘 중 먼저 걸리는 쪽에서 멈추므로, 순간음이 강한 클립은 "
                "목표보다 조용하게 남는다. 앞 무음은 잘랐고(3 ms 남김), 새로 넣은 클립은 길이 상한에서 30 ms 페이드.\n\n")
        f.write("| id | 원본 | 길이 전 s | 피크 전 dBTP | LUFS 전 | 길이 후 s | 피크 후 dBTP | LUFS 후 |\n")
        f.write("|---|---|---:|---:|---:|---:|---:|---:|\n")
        for r in rows:
            f.write("| {} | {} | {:.2f} | {:.1f} | {:.1f} | {:.2f} | {:.1f} | {:.1f} |\n".format(*r))
    print(f"{len(rows)} effects written; table: {TABLE}")


if __name__ == "__main__":
    main(sys.argv[1])
