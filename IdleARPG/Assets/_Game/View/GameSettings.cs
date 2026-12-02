using UnityEngine;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Player comfort options (docs/research/d4-visual-techniques.md §6.7, arpg-ui-ux-patterns.md): screen shake, hit
    /// flash, effect strength, fullscreen. Kept in PlayerPrefs; the view reads them every frame.
    /// </summary>
    public static class GameSettings
    {
        static bool _loaded;
        static bool _shake = true, _hitFlash = true, _notices = true, _blood = true, _tips = true;
        static int _fxLevel; // 0 full, 1 70%, 2 40%
        static int _hudStep = 2; // HUD size, index into HudSteps (100% by default)
        static int _echoLevel; // 재기획 §4.7 분신·메아리: 0 100%, 1 60%, 2 30%, 3 hidden

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _shake = PlayerPrefs.GetInt("set_shake", 1) == 1;
            // P2-35: the old on/off becomes a strength step (off stays off).
            _shakeLevel = Mathf.Clamp(PlayerPrefs.GetInt("set_shakelv", _shake ? 0 : 2), 0, 2);
            _shake = _shakeLevel < 2;
            _calmFlash = PlayerPrefs.GetInt("set_calmflash", 0) == 1;
            _partyLevel = Mathf.Clamp(PlayerPrefs.GetInt("set_party", 2), 0, 3);
            _enemyLevel = Mathf.Clamp(PlayerPrefs.GetInt("set_enemyfx", 0), 0, 2);
            _hitFlash = PlayerPrefs.GetInt("set_hitflash", 1) == 1;
            _notices = PlayerPrefs.GetInt("set_notices", 1) == 1;
            _blood = PlayerPrefs.GetInt("set_blood", 1) == 1;
            _tips = PlayerPrefs.GetInt("set_tips", 1) == 1;
            _fxLevel = Mathf.Clamp(PlayerPrefs.GetInt("set_fx", 0), 0, 2);
            _echoLevel = Mathf.Clamp(PlayerPrefs.GetInt("set_echo", 0), 0, 3);
            _hudStep = Mathf.Clamp(PlayerPrefs.GetInt("set_hud", 2), 0, HudSteps.Length - 1);
        }

        public static bool Shake { get { Load(); return _shake; } }
        public static bool HitFlash { get { Load(); return _hitFlash; } }
        /// <summary>Top-left notices on screen (the journal keeps them either way).</summary>
        public static bool Notices { get { Load(); return _notices; } }
        public static void ToggleNotices() { Load(); _notices = !_notices; PlayerPrefs.SetInt("set_notices", _notices ? 1 : 0); }
        /// <summary>첫 안내 (UX plan D4): the one-line first-time tips under the top HUD. Off shows no new ones.</summary>
        public static bool Tips { get { Load(); return _tips; } }
        public static void ToggleTips() { Load(); _tips = !_tips; PlayerPrefs.SetInt("set_tips", _tips ? 1 : 0); }
        public static int FxLevel { get { Load(); return _fxLevel; } }
        /// <summary>고어 (희승 11-22): blood bursting from the fallen and stains on the floor. On by default.</summary>
        public static bool Blood { get { Load(); return _blood; } }
        public static void ToggleBlood() { Load(); _blood = !_blood; PlayerPrefs.SetInt("set_blood", _blood ? 1 : 0); }

        /// <summary>Alpha for ordinary skill effects (important ones — ultimates, evolutions — always stay full).</summary>
        public static float FxAlpha => FxLevel == 0 ? 1f : FxLevel == 1 ? 0.7f : 0.4f;

        public static string FxName => FxLevel == 0 ? "100%" : FxLevel == 1 ? "70%" : "40%";

        public static void ToggleShake() { Load(); _shake = !_shake; PlayerPrefs.SetInt("set_shake", _shake ? 1 : 0); }

        // ---------- P2-35 이펙트 설정 (docs/research/1125_effect_settings.md, 재기획 §4.7) ----------
        static int _shakeLevel; // 0 100%, 1 50%, 2 off
        static bool _calmFlash;
        // 0 100%, 1 50% (the old fixed value), 2 25% (the start since critique 14 10: four heroes' casts filled the dungeon at 50%
        // — own > enemy danger > ally, docs/research/1125_endgame_readability.md), 3 hidden. Only the other heroes' casts: the leader's stay whole.
        static int _partyLevel = 2;
        static int _enemyLevel;     // 0 100%, 1 70%, 2 40% — never off: an enemy's blow must stay visible

        /// <summary>흔들림 세기 (XAG 117: a strength, not only on/off): scales the camera shake, the floor ripple and the zoom punch.</summary>
        public static float ShakeScale { get { Load(); return _shakeLevel == 0 ? 1f : _shakeLevel == 1 ? 0.5f : 0f; } }
        public static string ShakeName { get { Load(); return _shakeLevel == 0 ? "100%" : _shakeLevel == 1 ? "50%" : "끄기"; } }
        public static void CycleShake()
        {
            Load();
            _shakeLevel = (_shakeLevel + 1) % 3;
            _shake = _shakeLevel < 2;
            PlayerPrefs.SetInt("set_shakelv", _shakeLevel);
            PlayerPrefs.SetInt("set_shake", _shake ? 1 : 0);
        }

        /// <summary>번쩍임 줄이기 (D4 Reduce Strobing, XAG 118): no full-screen two-tone frame or cut-in flare, dimmer light
        /// flashes, glows and bloom swells, a bolt strikes once instead of flickering twice.</summary>
        public static bool CalmFlash { get { Load(); return _calmFlash; } }
        public static void ToggleCalmFlash() { Load(); _calmFlash = !_calmFlash; PlayerPrefs.SetInt("set_calmflash", _calmFlash ? 1 : 0); }

        /// <summary>파티원 이펙트: the other heroes' casts (their hits and falls stay whole).</summary>
        public static float PartyAlpha { get { Load(); return _partyLevel == 0 ? 1f : _partyLevel == 1 ? 0.5f : _partyLevel == 2 ? 0.25f : 0f; } }
        public static string PartyName { get { Load(); return _partyLevel == 0 ? "100%" : _partyLevel == 1 ? "50%" : _partyLevel == 2 ? "25%" : "끄기"; } }
        public static void CycleParty() { Load(); _partyLevel = (_partyLevel + 1) % 4; PlayerPrefs.SetInt("set_party", _partyLevel); }

        /// <summary>적 이펙트: monsters' and bosses' cast drawings. Their attack warnings (telegraphs) are never dimmed.</summary>
        public static float EnemyAlpha { get { Load(); return _enemyLevel == 0 ? 1f : _enemyLevel == 1 ? 0.7f : 0.4f; } }
        public static string EnemyName { get { Load(); return _enemyLevel == 0 ? "100%" : _enemyLevel == 1 ? "70%" : "40%"; } }
        public static void CycleEnemy() { Load(); _enemyLevel = (_enemyLevel + 1) % 3; PlayerPrefs.SetInt("set_enemyfx", _enemyLevel); }
        public static void ToggleHitFlash() { Load(); _hitFlash = !_hitFlash; PlayerPrefs.SetInt("set_hitflash", _hitFlash ? 1 : 0); }
        public static void CycleFx() { Load(); _fxLevel = (_fxLevel + 1) % 3; PlayerPrefs.SetInt("set_fx", _fxLevel); }

        /// <summary>Copies' and echoes' effects on their own: a crowded late screen can keep the hero's own casts bright.</summary>
        public static float EchoAlpha { get { Load(); return _echoLevel == 0 ? 1f : _echoLevel == 1 ? 0.6f : _echoLevel == 2 ? 0.3f : 0f; } }
        public static string EchoName { get { Load(); return _echoLevel == 0 ? "100%" : _echoLevel == 1 ? "60%" : _echoLevel == 2 ? "30%" : "끄기"; } }
        public static void CycleEcho() { Load(); _echoLevel = (_echoLevel + 1) % 4; PlayerPrefs.SetInt("set_echo", _echoLevel); }

        /// <summary>일괄 분해's ticked groups (희승 11-25): a <c>SalvageGroups</c> mask, 일반·마법·희귀 at first. 전설 and 고대 start off.</summary>
        public static int SalvageMask
        {
            get { try { return PlayerPrefs.GetInt("set_salvage", 7) & 31; } catch { return 7; } }
            set { try { PlayerPrefs.SetInt("set_salvage", value & 31); } catch { } }
        }

        /// <summary>HUD size steps for the bar, orbs, skill bar, top lines and menu (P2-29).</summary>
        static readonly float[] HudSteps = { 0.8f, 0.9f, 1f, 1.1f, 1.2f };
        public static float HudScale { get { Load(); return HudSteps[_hudStep]; } }
        public static string HudName { get { Load(); return Mathf.RoundToInt(HudSteps[_hudStep] * 100f) + "%"; } }
        public static void CycleHud() { Load(); _hudStep = (_hudStep + 1) % HudSteps.Length; PlayerPrefs.SetInt("set_hud", _hudStep); }
    }
}
