using UnityEngine;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 시스템 설정 (P2-36): what the game does when its window is not in front. Kept in PlayerPrefs like <see cref="GameSettings"/>
    /// (a file of its own so the effect settings and these never edit the same lines). "컴퓨터를 켜면 같이 실행" is not stored here:
    /// the Run key itself is the truth (<see cref="Lanternkeeper.Platform.WindowsStartup"/>).
    /// </summary>
    public static class SystemSettings
    {
        /// <summary>What sound does while the window is not focused: 0 keep playing, 1 off, 2 at <see cref="QuietGain"/>.</summary>
        public const int FocusKeep = 0, FocusOff = 1, FocusQuiet = 2;
        public const float QuietGain = 0.3f;

        static bool _loaded;
        static int _focusAudio = FocusOff;
        static bool _tray;

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                _focusAudio = Mathf.Clamp(PlayerPrefs.GetInt("set_focus_audio", FocusOff), FocusKeep, FocusQuiet);
                _tray = PlayerPrefs.GetInt("set_tray", 0) == 1;
                for (int i = 0; i < 3; i++) _vol[i] = Mathf.Clamp(PlayerPrefs.GetInt(VolKeys[i], 10), 0, 10);
            }
            catch { }
        }

        // ---------- 12-01 음량 (docs/specs/2026-12-01-full-journey.md §3): 0..10 tenths, on top of M (mute) and N (music) ----------

        public const int Master = 0, Music = 1, Effects = 2;
        static readonly string[] VolKeys = { "snd_vol_master", "snd_vol_music", "snd_vol_sfx" };
        static readonly int[] _vol = { 10, 10, 10 };

        /// <summary>The sound picks this up at once (AudioView sets it; one listener at a time, so a scene reload replaces it).</summary>
        public static System.Action SoundChanged;

        /// <summary>0..1 for <see cref="Master"/>, <see cref="Music"/> or <see cref="Effects"/>.</summary>
        public static float Volume(int which) { Load(); return _vol[which] / 10f; }

        /// <summary>+10%, and after 100% back to 0.</summary>
        public static void StepVolume(int which)
        {
            Load();
            _vol[which] = (_vol[which] + 1) % 11;
            if (!GameBootstrap.NoSaves) Store(VolKeys[which], _vol[which]);
            SoundChanged?.Invoke();
        }

        public static string VolumeName(int which) { Load(); return _vol[which] == 0 ? "끄기" : _vol[which] * 10 + "%"; }

        static void Store(string key, int v) { try { PlayerPrefs.SetInt(key, v); } catch { } }

        public static int FocusAudio { get { Load(); return _focusAudio; } }
        public static void CycleFocusAudio() { Load(); _focusAudio = (_focusAudio + 1) % 3; Store("set_focus_audio", _focusAudio); }
        public static string FocusAudioName => FocusAudio == FocusKeep ? "그대로" : FocusAudio == FocusOff ? "끄기" : "30%";

        /// <summary>The listener's volume for a window that is (not) in front.</summary>
        public static float FocusGain(bool focused, int mode) => focused ? 1f : mode == FocusOff ? 0f : mode == FocusQuiet ? QuietGain : 1f;

        /// <summary>최소화하면 트레이로: off by default (it hides the taskbar button).</summary>
        public static bool Tray { get { Load(); return _tray; } }
        public static void ToggleTray() { Load(); _tray = !_tray; Store("set_tray", _tray ? 1 : 0); }
    }
}
