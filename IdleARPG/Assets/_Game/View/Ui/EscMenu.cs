using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Esc with nothing open (critique 8 #7: there was no way to quit, and 캐릭터 선택 hid at the foot of the settings):
    /// the standard game menu — 계속 · 설정 · 캐릭터 선택 · 도움말 · 크레딧 · 게임 종료 — one big button each, in the middle.
    /// Esc again, × or 계속 closes it. The hunt goes on behind it, as everywhere else in an idle game.
    /// </summary>
    public sealed class EscMenu
    {
        const float W = UiKit.PanelW, H = 314f, BW = 220f, BH = 36f; // the 패널 width on the shared top edge, as short as its buttons
        readonly RectTransform _win;
        public bool Visible { get; private set; }
        public Action OnSettings, OnCharacters, OnHelp, OnCredits, OnQuit;
        /// <summary>11-25 악몽 던전: the third row gives the run up instead of choosing a character (the caller confirms).</summary>
        public Action OnAbandon;
        bool _dungeon;
        Text _thirdRow;

        /// <summary>In a dungeon the character row becomes "포기하고 귀환" (switching characters mid-run is locked).</summary>
        public void SetDungeon(bool inDungeon)
        {
            _dungeon = inDungeon;
            if (_thirdRow != null) _thirdRow.text = inDungeon ? "포기하고 귀환" : "캐릭터 선택";
        }

        public EscMenu(UiKit ui)
        {
            _win = ui.Window("Esc Menu", UiKit.WindowSize.Panel, "게임 메뉴", () => Show(false), out _, height: H);
            (string label, Action act)[] rows =
            {
                ("계속", () => Show(false)),
                ("설정", () => { Show(false); OnSettings?.Invoke(); }),
                ("캐릭터 선택", () => { Show(false); if (_dungeon) OnAbandon?.Invoke(); else OnCharacters?.Invoke(); }),
                ("도움말", () => { Show(false); OnHelp?.Invoke(); }),
                ("크레딧", () => { Show(false); OnCredits?.Invoke(); }), // 12-01
                ("게임 종료", () => OnQuit?.Invoke()),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var (label, act) = rows[i];
                var b = ui.Button(_win, label, (W - BW) / 2f, 44f + i * (BH + 8f), BW, BH, act);
                var t = b.GetComponentInChildren<Text>();
                t.fontSize = 14;
                t.rectTransform.anchoredPosition += new Vector2(0f, 3f); // critique 9 P1: the words sat on the stone's lower lip
                if (i == 0) t.color = UiKit.Gold; // 12-02: 계속 is the lit one, as 이어하기 on the title
                if (i == 2) _thirdRow = t;
            }
            Show(false);
        }

        public void Toggle() => Show(!Visible);

        public void Show(bool v)
        {
            Visible = v;
            _win.gameObject.SetActive(v);
            if (v) _win.SetAsLastSibling();
        }
    }
}
