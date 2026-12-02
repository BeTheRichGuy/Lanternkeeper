using System;
using System.Text;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// H: 도움말 in three tabs (UX plan C4; 희승 11-23 "진입장벽이 크게 느껴진달까"): 게임 방법 — five short pages on what the
    /// player actually decides (gear, skill order and resonance, practice, the camp and rebirth); 용어집 — the coined
    /// terms from GameText, paged; 조작 — every key. It used to be the key list only, titled 조작.
    /// </summary>
    public sealed class HelpPanel
    {
        public bool Visible { get; private set; }

        const float W = UiKit.LargeW, H = UiKit.WindowH;
        readonly UiKit _ui;
        readonly RectTransform _win;
        readonly Text _left, _right, _pageLabel;
        readonly Button[] _tabs = new Button[4];
        readonly Image[] _tabBars = new Image[4];
        readonly Button _prev, _next;
        int _tab, _page, _section;
        const int TermsPerPage = 14, TipsPerPage = 10;
        readonly Image _rule;
        readonly Text _body;
        readonly string[] _sections;
        readonly System.Collections.Generic.List<Button> _sectionButtons = new System.Collections.Generic.List<Button>();

        const string Keys =
            "<color=#ffd38a>전투·진행</color>\n" +
            "  Space · 심장 클릭   등불 점화 (30초 피해 +15%, 3분마다)\n" +
            "  S   태세 전환: 균형 → 돌격 → 신중\n" +
            "  P   추천 배치 변경        R   스킬 직접 배치\n" +
            "  O   원정 명령 (지도 제작자 Lv1)\n" +
            "  L   층 고정 → 도감 우선 → 최상층 반복 (지도 제작자 Lv2 · Lv3)\n" +
            "  1 · 2 · 3   이벤트방 선택\n" +
            "  K   직업 선택 (직업별 저장 분리)\n\n" +
            "<color=#ffd38a>창</color>\n" +
            "  C   능력치     I · Tab   가방     F   자동 분해 단계\n" +
            "  Y   마을 귀환 · 마을 내에서는 마을 창 (강화 · 룬 · 행상인 · 환생)\n" +
            "  T   스킬 트리      J   도감 (스킬 → 적 → 도전 과제)\n" +
            "  U   이야기 (Q/E 넘기기)      G   알림 기록 (자동 장착·분해·분배 내역 포함)\n" +
            "  Esc   창 닫기 · 게임 메뉴\n" +
            "  우측 하단 버튼   좌클릭으로 창 열기 · 우클릭으로 닫기\n" +
            "  F2   UI 숨기기 (전투 화면만 보기)";

        const string Keys2 =
            "<color=#ffd38a>화면</color>\n" +
            "  F11 · Alt+Enter   전체 화면\n" +
            "  마우스 휠   확대 · 축소\n" +
            "  V   피해 수치 (전부 · 중요 · 끔)        Z   자동 지도\n" +
            "  B   보스 키 (창 즉시 숨기기, 진행 유지)\n" +
            "  X   등불 색상 (도전 과제 달성 시 해금)\n\n" +
            "<color=#ffd38a>소리</color>\n" +
            "  M   전체 음소거        N   배경음\n\n" +
            "<color=#ffd38a>창 안 조작</color>\n" +
            "  스킬 배치: 1~4 칸 · Q/E 스킬 · A/D 문양\n" +
            "  마을: 건물 클릭 · Q/E 부위 · A/D 재굴림 옵션 · 1~8 실행 · 포털 클릭 시 내려가기\n" +
            "  스킬 트리: 칸 클릭으로 습득 · 자동 분배 켜기/끄기";

        public HelpPanel(UiKit ui)
        {
            _ui = ui;
            _win = ui.Window("Help Panel", UiKit.WindowSize.Large, "도움말", Toggle, out _,
                help: "게임 진행 방식, 용어 뜻, 조작법을 확인할 수 있습니다. 최초 안내 문구도 마지막 탭에서 다시 봅니다.");
            // The one tab part (critique 8 §2.15: these were spaced apart with no gold bar and no rule).
            string[] names = { "게임 방법", "용어집", "조작", "지난 안내 다시 보기" };
            for (int i = 0; i < 4; i++)
            {
                int t = i;
                float w = i == 3 ? 160f : 120f;
                _tabs[i] = ui.Tab(_win, names[i], 16f + i * 124f, w, () => { _tab = t; _page = 0; Rebuild(); });
                _tabBars[i] = UiKit.TabUnderline(_win, 16f + i * 124f, w);
            }
            UiKit.TabRule(_win, W);
            _left = UiKit.Label(_win, "", 20f, 70f, W / 2f - 30f, H - 110f, 12, TextAnchor.UpperLeft, UiKit.Ink);
            _right = UiKit.Label(_win, "", W / 2f + 10f, 70f, W / 2f - 30f, H - 110f, 12, TextAnchor.UpperLeft, UiKit.Ink);
            _left.lineSpacing = _right.lineSpacing = 1.2f;
            GlossaryHint.Attach(ui, _left); // P2-34: the 용어집 page's lines and the past tips are read by pointing, too
            GlossaryHint.Attach(ui, _right);
            _rule = UiKit.Fill(_win, "rule", W / 2f - 1f, 72f, 1f, H - 120f, UiKit.Line);
            // 게임 방법 as a list and one page (critique 6 #10: two dense columns): the sections down the left, the one
            // picked on the right in larger type.
            var all = HowLeft() + "\n\n" + HowRight();
            _sections = all.Split(new[] { "<color=#ffd38a>" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < _sections.Length; i++)
            {
                int idx = i;
                string head = _sections[i].Substring(0, Math.Max(0, _sections[i].IndexOf("</color>", StringComparison.Ordinal)));
                var b = ui.Button(_win, head, 20f, 74f + i * 34f, 250f, 28f, () => { _section = idx; Rebuild(); });
                var bt = b.GetComponentInChildren<Text>();
                bt.alignment = TextAnchor.MiddleLeft;
                bt.rectTransform.offsetMin = new Vector2(12f, bt.rectTransform.offsetMin.y);
                _sectionButtons.Add(b);
            }
            _body = UiKit.Label(_win, "", 300f, 78f, W - 330f, H - 120f, 14, TextAnchor.UpperLeft, UiKit.Ink);
            _body.lineSpacing = 1.35f;
            GlossaryHint.Attach(ui, _body); // plan C3: point at the page for its words' meanings
            _prev = ui.Button(_win, "◀ 이전", W - 300f, H - 34f, 90f, 20f, () => { _page--; Rebuild(); });
            _next = ui.Button(_win, "다음 ▶", W - 110f, H - 34f, 90f, 20f, () => { _page++; Rebuild(); });
            _pageLabel = UiKit.Label(_win, "", W - 205f, H - 31f, 90f, 16f, 12, TextAnchor.UpperCenter, UiKit.Dim);
            Rebuild();
            Show(false);
        }

        public void Toggle() => Show(!Visible);

        public void Show(bool v)
        {
            Visible = v;
            _win.gameObject.SetActive(v);
            if (v) { _win.SetAsLastSibling(); Rebuild(); }
        }

        void Rebuild()
        {
            for (int i = 0; i < 4; i++)
            {
                var label = _tabs[i].GetComponentInChildren<Text>();
                if (label != null) label.color = i == _tab ? UiKit.Gold : UiKit.Dim;
                _tabBars[i].enabled = i == _tab;
            }
            bool paged = _tab == 1 || _tab == 3;
            var seen = _tab == 3 ? FirstTips.Seen() : null;
            int pages = _tab == 3 ? Mathf.Max(1, (seen.Count + TipsPerPage - 1) / TipsPerPage)
                : paged ? (GameText.Glossary.Length + TermsPerPage - 1) / TermsPerPage : 1;
            _page = Mathf.Clamp(_page, 0, pages - 1);
            _prev.gameObject.SetActive(paged);
            _next.gameObject.SetActive(paged);
            _pageLabel.text = paged ? (_page + 1) + " / " + pages : "";
            bool how = _tab == 0;
            _left.gameObject.SetActive(!how);
            _right.gameObject.SetActive(!how);
            _rule.gameObject.SetActive(!how);
            _body.gameObject.SetActive(how);
            for (int i = 0; i < _sectionButtons.Count; i++)
            {
                _sectionButtons[i].gameObject.SetActive(how);
                _sectionButtons[i].GetComponentInChildren<Text>().color = i == _section ? UiKit.Gold : UiKit.Dim;
            }
            switch (_tab)
            {
                case 0:
                    var sec = _sections[Mathf.Clamp(_section, 0, _sections.Length - 1)];
                    int cut = sec.IndexOf("</color>", StringComparison.Ordinal);
                    _body.text = "<color=#ffd38a>" + sec.Substring(0, cut) + "</color>\n\n" + GlossaryMarks.Mark(sec.Substring(cut + 8).Trim()); // P2-34: the section's title stays plain
                    break;
                case 1: Glossary(); break;
                case 3: PastTips(seen); break;
                default: _left.text = Keys; _right.text = Keys2 + "\n\n<color=#8a8178>H   도움말 닫기</color>"; break;
            }
        }

        static string HowLeft()
        {
            var sb = new StringBuilder();
            sb.Append("<color=#ffd38a>1  자동 사냥</color>\n")
              .Append("영웅은 혼자 층을 내려가며 싸웁니다. 고르는 것은 두 가지,\n<color=#ffcf5a>착용 장비</color>(가방 I)와 <color=#ffcf5a>스킬 사용 순서</color>(스킬 배치 R)입니다.\n")
              .Append("화면 상단 '다음:' 항목이 현재 목표를 안내합니다.\n\n");
            sb.Append("<color=#ffd38a>2  장비 등급과 화살표</color>\n")
              .Append("<color=#c8c8c0>일반</color> < <color=#6fa0ff>마법</color> < <color=#ffe45c>희귀</color> < <color=#ff8c26>전설</color> < <color=#e0bc74>고유</color>   위로 갈수록 드물고 옵션이 많습니다.\n")
              .Append("내게 더 좋은 장비는 등급 색이 아니라 칸 귀퉁이 표시가 알려 줍니다:\n<color=#5bd66b>▲</color> 더 강함 · <color=#ffd24d>⇄</color> 공격과 생존 맞교환 · 표시 없음: 약하거나 비슷함.\n")
              .Append("더 강한 장비(▲)는 자동으로 장착합니다.\n\n");
            sb.Append("<color=#ffd38a>3  스킬 순서와 공명</color>\n")
              .Append("스킬은 칸 순서대로 돌아가며 나갑니다. 원소 스킬은 맞은 적에게 <color=#cfe6ff>각인</color>을 남깁니다.\n")
              .Append("다음 칸이 순환 순서의 다음 원소면 <color=#cfe9b4>공명</color>이 발동합니다.\n")
              .Append(SkillCard.Elem(Element.Ember)).Append(" → ").Append(SkillCard.Elem(Element.Frost)).Append(" → ").Append(SkillCard.Elem(Element.Shock))
              .Append(" → ").Append(SkillCard.Elem(Element.Rot)).Append(" → ").Append(SkillCard.Elem(Element.Void)).Append(" → 다시 ").Append(SkillCard.Elem(Element.Ember)).Append('\n')
              .Append("스킬 배치(R)의 공명표 탭에서 원소 순환 순서와 현재 배치의 발동 효과를 확인합니다.");
            return sb.ToString();
        }

        static string HowRight()
        {
            var sb = new StringBuilder();
            sb.Append("<color=#ffd38a>4  숙련 · 분신 · 진화</color>\n")
              .Append("스킬을 쓸수록 <color=#a8d0ff>숙련</color>이 오릅니다(위력·범위 증가).\n")
              .Append("숙련 10마다 <color=#cfe6ff>분신</color> +1: 같은 스킬이 다른 적에게 한 번 더 나갑니다.\n")
              .Append("숙련이 차면 스킬 트리(T)의 진화 칸에서 더 강한 형태로 <color=#ffb060>진화</color>합니다.\n\n");
            sb.Append("<color=#ffd38a>5  마을과 환생</color>\n")
              .Append("막 I 보스를 처치하면 잿빛 마을(Y)이 해금됩니다. 막 보스를 쓰러뜨리거나\n사망하면 포털을 통해 마을로 귀환해 정비한 뒤 다시 내려갑니다.\n잿 파편으로 장비를 강화합니다\n(강화 · 재굴림 · 재련 · 룬 승급 · 행상인).\n")
              .Append("Lv 60이 되면 마을 모닥불에서 <color=#ffb060>환생</color>합니다. 레벨은 1로 돌아가지만\n쌓인 경험치가 영구 <color=#cfe6ff>잔불 레벨</color>이 되고 장비는 유지됩니다.\n\n");
            // 점화 had no entry here, only a key line in 조작 (loop 3 P0).
            sb.Append("<color=#ffd38a>6  등불 점화</color>\n")
              .Append("'점화 가능 [Space]'가 표시되면 Space나 심장을 누릅니다.\n30초간 피해 +15% 효과를 얻으며, 3분마다 다시 사용할 수 있습니다.\n\n");
            sb.Append("<color=#ffd38a>막혔다면</color>\n")
              .Append("· 가방의 ⇄ 장비를 직접 비교해 보기\n· 스킬 배치(R) → 추천 배치 탭의 [최적 순서 찾기]로 더 강한 순서 찾기\n· S 키로 태세를 '신중'으로 전환\n· 마을 대장간에서 무기 강화\n\n")
              .Append("<color=#8a8178>단어 뜻은 [용어집], 조작 키는 [조작] 탭에 있습니다.</color>");
            return sb.ToString();
        }

        /// <summary>지난 안내 다시 보기: the first-time tips already shown on this account, with their text.</summary>
        void PastTips(System.Collections.Generic.List<(string id, string text)> seen)
        {
            if (seen.Count == 0) { _left.text = "<color=#8a8178>아직 뜬 안내가 없습니다. 처음 겪는 일이 생기면 화면 위 가운데에 한 줄이 뜨고, 여기에 남습니다.</color>"; _right.text = ""; return; }
            var l = new StringBuilder();
            var r = new StringBuilder();
            int from = _page * TipsPerPage, to = Mathf.Min(seen.Count, from + TipsPerPage);
            for (int i = from; i < to; i++)
                (i - from < TipsPerPage / 2 ? l : r).Append("<color=#7fb4ff>?</color>  ").Append(seen[i].text).Append("\n\n");
            _left.text = GlossaryMarks.Mark(l.ToString().TrimEnd('\n'));
            _right.text = GlossaryMarks.Mark(r.ToString().TrimEnd('\n'));
        }

        void Glossary()
        {
            var l = new StringBuilder();
            var r = new StringBuilder();
            int from = _page * TermsPerPage, to = Mathf.Min(GameText.Glossary.Length, from + TermsPerPage);
            for (int i = from; i < to; i++)
            {
                var (term, meaning) = GameText.Glossary[i];
                var sb = i - from < TermsPerPage / 2 ? l : r;
                // The heading is one shade off the mark colour (d0e6ff): this page explains the word itself, so it is not underlined,
                // while the other words in the line are.
                sb.Append("<color=#d0e6ff>").Append(term).Append("</color>  ").Append(GlossaryMarks.Mark(meaning, term)).Append("\n\n");
            }
            _left.text = l.ToString().TrimEnd('\n');
            _right.text = r.ToString().TrimEnd('\n');
        }
    }
}
