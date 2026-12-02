using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Esc: comfort and display options on the GUI canvas (재기획 §5.9), grouped — screen and effects, sound, idle —
    /// each row a switch or a stepper. A click or the row's number key changes it (GameBootstrap applies the change
    /// through <see cref="OnPick"/> and calls <see cref="Refresh"/>).
    /// </summary>
    public sealed class SettingsPanel
    {
        const float W = UiKit.PanelW, H = UiKit.WindowH, RowH = 20f; // 17 rows, 5 headings, the footer line (P2-35: 21 → 18 to fit 효과 세부; 12-02: five headings, 18 → 20)
        const int TipsRow = 12, HudRow = 13; // handled here: GameBootstrap.ChangeSetting has no case for them
        const int FlashRow = 14, PartyRow = 15, EnemyRow = 16; // P2-35 효과 세부, handled here as well
        readonly RectTransform _win;
        SystemPanel _system; // P2-36
        readonly Image[] _track = new Image[Rows.Length], _knob = new Image[Rows.Length];
        readonly Text[] _value = new Text[Rows.Length], _word = new Text[Rows.Length];
        public bool Visible { get; private set; }
        public Action<int> OnPick;
        /// <summary>캐릭터 선택 (Diablo's character screen).</summary>
        public Action OnCharacters;

        /// <summary>Rows: group heading (or null), label, note, a switch (true) or a stepper (false).</summary>
        static readonly (string group, string label, string note, bool toggle)[] Rows =
        {
            ("화면 및 효과", "화면 흔들림", null, false), // P2-35: a strength step (100% · 50% · 끄기)
            (null, "피격 섬광", null, true),
            (null, "스킬 효과 강도", null, false),
            (null, "피해 숫자", null, false),
            (null, "분신 효과", "직접 시전은 유지", false),
            ("소리", "배경음", "음량은 시스템 ›", true),
            (null, "효과음", "끄면 배경음까지 모두 꺼집니다", true),
            ("창 · 자동 · 알림","전체 화면", null, true),
            (null, "자동 점화", "정예·보스·대규모 무리, 20초", true),
            (null, "화면 상단 알림", "꺼도 알림 기록(G)에 남습니다", true),
            ("표시 · 안내", "피 표현", "쓰러질 때 피·바닥 핏자국", true),
            (null, "글꼴", "다시 시작하면 적용됩니다", false),
            (null, "첫 안내", "처음 겪는 일을 한 줄로 · 끄면 새 안내 없음", true),
            (null, "HUD 크기", "바·구슬·스킬 줄·메뉴 · F2로 숨김", false),
            // P2-35 (docs/research/1125_effect_settings.md): kept after the other rows so their indices stay put.
            ("효과 세부", "번쩍임 줄이기", "화면 섬광·번개 깜빡임 줄임", true),
            (null, "파티원 효과", "다른 영웅의 스킬", false),
            (null, "적 효과", "공격 예고는 그대로", false),
        };

        public SettingsPanel(UiKit ui)
        {
            _win = ui.Window("Settings Panel", UiKit.WindowSize.Panel, "설정", Toggle, out _,
                help: "줄을 누르거나 해당 줄의 숫자 키를 누르면 바뀝니다. 변경 사항은 즉시 적용되며 다음 접속에도 유지됩니다.");
            float y = 36f;
            for (int i = 0; i < Rows.Length; i++)
            {
                int index = i;
                var r = Rows[i];
                if (r.group != null)
                {
                    if (i > 0) y += 2f;
                    UiKit.Label(_win, r.group, 20f, y, 200f, 14f, 12, TextAnchor.UpperLeft, UiKit.Gold, title: true);
                    UiKit.Fill(_win, "rule", 20f, y + 15f, W - 40f, 1f, UiKit.Line);
                    y += 17f;
                }
                // The whole row is the button (hover lights it).
                var row = ui.Button(_win, "", 16f, y, W - 32f, RowH - 2f, () => { if (index == TipsRow) GameSettings.ToggleTips(); else if (index == HudRow) GameSettings.CycleHud(); else if (index == FlashRow) GameSettings.ToggleCalmFlash(); else if (index == PartyRow) GameSettings.CycleParty(); else if (index == EnemyRow) GameSettings.CycleEnemy(); OnPick?.Invoke(index); });
                UiKit.Label(row.transform, (i < 9 ? "<color=#8a8178>" + (i + 1) + "</color>  " : "     ") + r.label /* rows 10 and 11 have no number key */ + (r.note != null ? "  <color=#8a8178>" + r.note + "</color>" : ""),
                    8f, -1f, W - 140f, RowH - 2f, 12, TextAnchor.MiddleLeft, UiKit.Ink); // centred in its row (critique 8 #6); the font sits 1 px low
                if (r.toggle)
                {
                    (_track[i], _knob[i], _word[i]) = EmberSwitch.Build(ui, row.transform, W - 32f, RowH - 2f); // 12-02: an ember, with 켬/끔
                }
                else _value[i] = UiKit.Label(row.transform, "", W - 32f - 132f, -1f, 124f, RowH - 2f, 12, TextAnchor.MiddleRight, UiKit.Gold);
                y += RowH;
            }
            // 캐릭터 선택 lives in the Esc game menu now (critique 8 #7: it hid at the foot of the settings).
            UiKit.Label(_win, "클릭 또는 숫자 키 1~9로 변경", 16f, H - 22f, W - 32f, 14f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            // P2-36: the second page (sound off-focus, start with Windows, tray, save trash) lives in its own window drawn over this one.
            _system = new SystemPanel(ui);
            ui.Button(_win, "시스템 ›", W - 16f - 96f, H - 25f, 96f, 18f, () => _system.Show(true));
            Show(false);
        }

        /// <summary>A rounded bar for the switch track (sliced so it stretches without bending its ends).</summary>
        static Sprite _pill;
        internal static Sprite Pill(UiKit ui)
        {
            if (_pill != null) return _pill;
            const int s = 12;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(6f, 6f));
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(d <= 6f ? 255 : 0));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _pill = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect, new Vector4(5, 5, 5, 5));
            return _pill;
        }

        public void Refresh(bool music, bool muted, string numbers, bool fullscreen, bool autoIgnite)
        {
            bool[] on = { false, GameSettings.HitFlash, false, false, false, music, !muted, fullscreen, autoIgnite, GameSettings.Notices, GameSettings.Blood, false, GameSettings.Tips, false, GameSettings.CalmFlash, false, false };
            for (int i = 0; i < Rows.Length; i++)
            {
                if (!Rows[i].toggle) continue;
                EmberSwitch.Set(_track[i], _knob[i], _word[i], on[i], W - 32f, RowH - 2f); // the knob sits at the right end when on
            }
            _value[0].text = "‹ " + GameSettings.ShakeName + " ›";
            _value[2].text = "‹ " + GameSettings.FxName + " ›";
            _value[3].text = "‹ " + numbers + " ›";
            _value[4].text = "‹ " + GameSettings.EchoName + " ›";
            int next = UiFont.NextSet;
            _value[11].text = "‹ " + UiFont.SetNames[next] + " ›" + (next != UiFont.Set ? " *" : "");
            _value[HudRow].text = "‹ " + GameSettings.HudName + " ›";
            _value[PartyRow].text = "‹ " + GameSettings.PartyName + " ›";
            _value[EnemyRow].text = "‹ " + GameSettings.EnemyName + " ›";
        }

        public void Toggle() => Show(!Visible);

        /// <summary>The 시스템 page is open over the settings.</summary>
        public bool SystemOpen => _system.Visible;

        /// <summary>Esc: closes the 시스템 page and leaves the settings open. False when it was not open.</summary>
        public bool CloseSystem()
        {
            if (!_system.Visible) return false;
            _system.Show(false);
            return true;
        }

        public void Show(bool v)
        {
            Visible = v;
            _win.gameObject.SetActive(v);
            if (v) _win.SetAsLastSibling();
            else _system.Show(false);
        }
    }
}
