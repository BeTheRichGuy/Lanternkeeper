using Lanternkeeper.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 시스템 (P2-36): the settings' second page, opened by the 시스템 button in the settings footer and drawn over it in the
    /// same place. Sound when the window is not in front, the two Windows habits (start with the PC, minimize to the tray),
    /// and what the save folder does (cloud, trash). Rows are clicked; nothing here needs GameBootstrap but the loop that polls
    /// the tray. The Windows rows only work in a built player and say so elsewhere.
    /// </summary>
    public sealed class SystemPanel
    {
        const float W = UiKit.PanelW, RowH = 21f;
        enum Kind { Stepper, Toggle, Info }

        static readonly (string group, string label, string note, Kind kind)[] Rows =
        {
            ("소리", "전체 음량", "M으로 음소거", Kind.Stepper), // 12-01 음량 (rows 0..2)
            (null, "배경음 음량", "N으로 배경음 켜기·끄기", Kind.Stepper),
            (null, "효과음 음량", "주변 소리 포함", Kind.Stepper),
            (null, "창이 뒤로 가면 소리", "다른 창을 쓰는 동안", Kind.Stepper),
            ("Windows", "컴퓨터를 켜면 같이 실행", "로그인할 때 최소화로 시작", Kind.Toggle),
            (null, "최소화하면 트레이로", "트레이 아이콘을 누르면 다시 열림", Kind.Toggle),
            ("저장", "클라우드 저장", null, Kind.Info),
            (null, "삭제한 캐릭터", "캐릭터 선택 화면의 휴지통에서 복원", Kind.Info),
            ("언어 · Language", "언어 · Language", "다시 시작하면 적용됩니다", Kind.Stepper), // 12-01 다국어 (row 8)
        };

        readonly RectTransform _win;
        readonly Image[] _track = new Image[Rows.Length], _knob = new Image[Rows.Length];
        readonly Text[] _value = new Text[Rows.Length], _word = new Text[Rows.Length];
        public bool Visible { get; private set; }

        public SystemPanel(UiKit ui)
        {
            _win = ui.Window("System Panel", UiKit.WindowSize.Panel, "시스템", () => Show(false), out _,
                help: "음량, 창이 비활성화될 때의 소리, Windows 연동입니다. 바꾼 값은 즉시 적용되고 다음 접속에도 유지됩니다.");
            float y = 36f;
            for (int i = 0; i < Rows.Length; i++)
            {
                int index = i;
                var r = Rows[i];
                if (r.group != null)
                {
                    if (i > 0) y += 4f;
                    UiKit.Label(_win, r.group, 20f, y, 200f, 14f, 12, TextAnchor.UpperLeft, UiKit.Gold, title: true);
                    UiKit.Fill(_win, "rule", 20f, y + 16f, W - 40f, 1f, UiKit.Line);
                    y += 20f;
                }
                string text = r.label + (r.note != null ? "  <color=#6f6860>" + r.note + "</color>" : "");
                Transform host;
                if (r.kind == Kind.Info)
                {
                    host = UiKit.Rect(_win, "info", 16f, y, W - 32f, RowH - 2f);
                }
                else host = ui.Button(_win, "", 16f, y, W - 32f, RowH - 2f, () => Pick(index)).transform;
                UiKit.Label(host, "     " + text, 8f, -1f, W - 140f, RowH - 2f, 12, TextAnchor.MiddleLeft, r.kind == Kind.Info ? UiKit.Dim : UiKit.Ink);
                if (r.kind == Kind.Toggle)
                {
                    (_track[i], _knob[i], _word[i]) = EmberSwitch.Build(ui, host, W - 32f, RowH - 2f); // 12-02: the settings' ember switch
                }
                _value[i] = UiKit.Label(host, "", W - 32f - 132f, -1f, 124f, RowH - 2f, 12, TextAnchor.MiddleRight, UiKit.Gold);
                y += RowH;
            }
            y += 14f;
            UiKit.Label(_win, "컴퓨터를 켜면 같이 실행: 이 계정의 Windows 시작 목록(작업 관리자 → 시작 앱)에 한 줄을 추가하고, 끄면 지웁니다.",
                20f, y, W - 40f, 60f, 12, TextAnchor.UpperLeft, UiKit.Dim);
            Show(false);
        }

        void Pick(int i)
        {
            switch (i)
            {
                case 0: case 1: case 2: SystemSettings.StepVolume(i); break; // Master, Music, Effects
                case 3: SystemSettings.CycleFocusAudio(); break;
                case 4: if (WindowsStartup.Supported) WindowsStartup.SetEnabled(!WindowsStartup.IsEnabled()); break;
                case 5: if (WindowsStartup.Supported) SystemSettings.ToggleTray(); break;
                case 8: Loc.CycleNext(); break;
            }
            Refresh();
        }

        void Refresh()
        {
            bool win = WindowsStartup.Supported;
            bool[] on = { false, false, false, false, win && WindowsStartup.IsEnabled(), win && SystemSettings.Tray, false, false, false };
            for (int i = 0; i < Rows.Length; i++)
            {
                if (Rows[i].kind != Kind.Toggle) continue;
                EmberSwitch.Set(_track[i], _knob[i], _word[i], on[i], W - 32f, RowH - 2f);
                _track[i].gameObject.SetActive(win);
                _knob[i].gameObject.SetActive(win);
                _word[i].gameObject.SetActive(win);
                _value[i].text = win ? "" : "<color=#6f6860>지원하지 않음</color>";
            }
            for (int v = 0; v < 3; v++) _value[v].text = "‹ " + SystemSettings.VolumeName(v) + " ›";
            _value[3].text = "‹ " + SystemSettings.FocusAudioName + " ›";
            _value[6].text = PlatformServices.Cloud.Status;
            _value[7].text = $"{SaveTrash.KeepDays}일 보관";
            _value[8].text = "‹ " + Loc.NameOf(Loc.Next) + " ›" + (Loc.Next != Loc.Lang ? " *" : "");
        }

        public void Show(bool v)
        {
            Visible = v;
            _win.gameObject.SetActive(v);
            if (v) { _win.SetAsLastSibling(); Refresh(); }
        }
    }
}
