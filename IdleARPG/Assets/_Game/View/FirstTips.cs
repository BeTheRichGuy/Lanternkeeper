using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 첫 안내 (UX plan D4; 희승 11-23 "이제 막 게임 시작하는 사람들은 어떻겠어"): one line under the top HUD the first time
    /// something happens — the first magic, rare, legendary, unique and ★ drop, the first ⇄ trade, the first resonance, the
    /// levels that open a system, the first death (and a second one in the same zone), a heart left unlit, the shrine,
    /// augment card, evolution, a nearly full bag, and one line about the class itself. Each is shown once per account
    /// (kept in PlayerPrefs), eight seconds, one at a time with a pause between, queued. It never stops the hunt.
    /// The Esc settings can turn them off; the 도움말 lists the ones already shown.
    /// </summary>
    public sealed class FirstTips
    {
        const float W = 600f, H = 24f, H2 = 40f, MaxW = 760f, Show = 8f, Pause = 12f;
        const string Key = "first_tips_seen";

        /// <summary>Every tip, in the order of the UX plan's table (the four class lines follow the welcome line).</summary>
        public static readonly (string id, string text)[] Catalog = BuildCatalog();

        static (string, string)[] BuildCatalog()
        {
            var list = new List<(string, string)>
            {
                ("welcome", "상단의 '다음:' 줄이 현재 목표입니다. 스킬 배치(R)는 Lv 2부터 쓸 수 있습니다."), // critique 15: the corner notices already say the hero hunts alone, and R is still shut at Lv 1
            };
            foreach (var c in new[] { "ashknight", "oathknight", "windhunter", "starseer" }) list.Add(("class_" + c, GameText.ClassTip(c)));
            list.AddRange(new (string, string)[]
            {
                ("equip", "더 좋은 장비(▲)는 자동으로 장착합니다. 가방(I)에서 확인할 수 있습니다."),
                ("trade", "⇄ 교환: 공격과 생존 중 한쪽은 오르고 한쪽은 내려갑니다. 자동 장착되지 않으니 가방(I)에서 직접 선택하세요."),
                ("lv2", "스킬이 둘이 되었습니다. 스킬 창(R)에서 시전 순서를 정합니다."),
                ("magic", "푸른 이름은 마법 등급입니다. ◆ 개수가 등급을 나타내며, 성능 비교는 ▲▼ 화살표로 확인합니다."),
                ("rare", "노란 이름은 희귀 등급입니다. 옵션이 3~4줄 붙습니다."),
                ("legendary", "주황 이름은 전설 등급입니다. 빌드를 바꾸는 전설 효과가 붙습니다."),
                ("unique", "금색 이름은 고유 등급입니다. 가장 드문 등급입니다."),
                ("star", "★는 대옵션(수치 1.5배)입니다. 자동 분해되지 않습니다."),
                ("resonance", "공명! 원소 각인이 남은 적을 순환 순서의 다음 원소로 공격하면 발동합니다. 스킬 창(R)의 공명표를 확인하세요."),
                ("lv8", "스킬 4칸이 모두 찼습니다. 스킬 배치(R) 추천 배치 탭의 [최적 순서 찾기]로 더 강한 순서를 찾아보세요."),
                ("copy", "숙련 10: 분신 +1. 같은 스킬이 다른 적에게 한 번 더 시전됩니다."),
                ("evolved", "스킬이 진화했습니다. 스킬 트리(T)에서 변경된 효과를 확인할 수 있습니다."),
                ("lv12", "보조 문양이 개방되었습니다. 장착한 칸과 다음 칸이 강해집니다(스킬 창 R)."),
                ("bag", "가방이 거의 찼습니다. 가득 차면 가장 약한 장비부터 분해됩니다. 남길 장비는 Shift+클릭으로 잠그세요."),
                ("death", "쓰러지면 구역 첫 층으로 돌아갑니다(마을이 열린 뒤에는 마을에서 깨어나 내려갑니다). 잃는 것은 없습니다. 자주 쓰러지면 태세(S)를 '신중'으로 바꾸세요."),
                ("death2", "같은 구역에서 다시 쓰러졌습니다. 막혔다면 가방의 ⇄ 장비, 스킬 트리의 남은 포인트, 마을 대장간 강화를 확인하세요."),
                ("ignite", "심장을 누르거나 Space: 30초 동안 피해 +15%. 3분마다 사용할 수 있습니다."),
                ("shrine", "이벤트방: 1·2·3 중 하나를 선택합니다. 제한 시간이 지나면 기본값을 선택합니다."),
                ("augment", "증강 카드는 영구 강화 효과입니다. 첫 삶의 세 장은 시간 제한이 없습니다."),
                ("lv30", "궁극기가 개방되었습니다. 스킬 트리(T)에서 둘 중 하나를 선택합니다."),
                ("town", "잿빛 마을입니다. 건물을 누르면 기능을 이용하고, 주인이 한마디씩 건넵니다. 손을 떼면 8초 뒤 포털로 내려가며, Y로 언제든 돌아옵니다."),
                ("rebirth", "환생할 수 있습니다. 레벨은 1로 돌아가고 장비는 유지되며, 쌓인 경험치는 영구 잔불 레벨이 됩니다(마을 모닥불, Y)."),
            });
            return list.ToArray();
        }

        static readonly Dictionary<string, string> Texts = MakeTexts();
        static Dictionary<string, string> MakeTexts()
        {
            var d = new Dictionary<string, string>();
            foreach (var (id, text) in Catalog) d[id] = text;
            return d;
        }

        static HashSet<string> LoadSeen()
        {
            var set = new HashSet<string>();
            if (GameBootstrap.FreshLaunch) return set; // -freshstart: as a new player's PC
            try
            {
                foreach (var id in PlayerPrefs.GetString(Key, "").Split(','))
                    if (id.Length > 0) set.Add(id);
            }
            catch { /* no prefs: show them again, nothing breaks */ }
            return set;
        }

        /// <summary>The tips already shown on this account, in catalog order (the 도움말's 지난 안내 다시 보기).</summary>
        public static List<(string id, string text)> Seen()
        {
            var set = LoadSeen();
            var list = new List<(string, string)>();
            foreach (var t in Catalog) if (set.Contains(t.id)) list.Add(t);
            return list;
        }

        readonly RectTransform _box;
        readonly Text _text;
        readonly CanvasGroup _group;
        readonly Queue<string> _queue = new Queue<string>();
        readonly HashSet<string> _seen;
        float _left, _pause = 4f, _alive;
        bool _welcomed;
        double _igniteMark = -1.0; // when the heart was last lit, or when Lv 3 was first seen
        /// <summary>F2, the return summary and the class screen keep it hidden (the queue waits).</summary>
        public bool Hidden;

        readonly UiKit _ui;

        public FirstTips(UiKit ui)
        {
            _ui = ui;
            _box = UiKit.Rect(ui.Root, "First Tips", 0f, 0f, W, H);
            _box.anchorMin = _box.anchorMax = new Vector2(0.5f, 1f);
            _box.pivot = new Vector2(0.5f, 1f);
            _box.anchoredPosition = new Vector2(0f, -46f); // under the level, ETA and next-goal lines
            var back = _box.gameObject.AddComponent<Image>();
            back.color = new Color(0.03f, 0.05f, 0.09f, 0.92f);
            back.raycastTarget = false;
            NoticeFrame.Dress(_box, new Color(0.45f, 0.7f, 1f)); // 12-02: a pixel frame, not a left stripe
            UiKit.Label(_box, "?", 8f, 5f, 12f, 16f, 12, TextAnchor.UpperLeft, new Color(0.55f, 0.78f, 1f));
            _text = UiKit.Label(_box, "", 22f, 5f, W - 30f, 16f, 12, TextAnchor.UpperLeft, new Color(0.86f, 0.92f, 1f));
            _group = _box.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _seen = LoadSeen();
            _box.gameObject.SetActive(false);
        }

        void Offer(string id)
        {
            if (!GameSettings.Tips || _seen.Contains(id) || _queue.Contains(id) || !Texts.ContainsKey(id)) return;
            _queue.Enqueue(id);
        }

        /// <summary>After each sim tick: what happened for the first time.</summary>
        public void OnTick(SimWorld w)
        {
            var h = w.Hero;
            if (!_welcomed)
            {
                _welcomed = true;
                if (h.Level <= 1) { Offer("welcome"); Offer("class_" + h.ClassId); }
            }
            foreach (var ev in w.Events)
            {
                switch (ev.Type)
                {
                    case SimEventType.Drop when ev.Item != null:
                        switch (ev.Item.Rarity)
                        {
                            case Rarity.Magic: Offer("magic"); break;
                            case Rarity.Rare: Offer("rare"); break;
                            case Rarity.Legendary: Offer("legendary"); break;
                            case Rarity.Unique: Offer("unique"); break;
                        }
                        if (ev.Item.GreaterCount > 0) Offer("star");
                        if (w.Bag.Items.Contains(ev.Item) && HeroStats.Compare(h, ev.Item).Arrow == GearArrow.Trade) Offer("trade");
                        break;
                    case SimEventType.Equip: Offer("equip"); break;
                    case SimEventType.Resonance when ev.Res != Resonance.Stack: Offer("resonance"); break;
                    case SimEventType.SkillLevelUp when ev.Value >= 10: Offer("copy"); break;
                    case SimEventType.Evolved: Offer("evolved"); break;
                    case SimEventType.HeroDied: Offer(ev.Value > 0 ? "death2" : "death"); break; // Value 1: a second death in the zone, stepped back
                    case SimEventType.Ignited: _igniteMark = w.Time; break;
                    case SimEventType.EventOffered: Offer("shrine"); break;
                    case SimEventType.AugmentOffered: Offer("augment"); break;
                    case SimEventType.LevelUp:
                        int lv = h.IntegratedLevel;
                        if (lv == 2) Offer("lv2");
                        else if (lv == 8) Offer("lv8");
                        else if (lv == SkillBook.SigilLevel) Offer("lv12");
                        else if (lv == SkillBook.UltimateLevel) Offer("lv30");
                        break;
                }
            }
            if (w.Bag.Items.Count >= 36) Offer("bag");
            if (w.CanRebirth) Offer("rebirth");
            if (w.InTown) Offer("town"); // 11-25
            // 18: three minutes past Lv 3 with the heart never pressed (and not lit by itself).
            if (h.IntegratedLevel >= 3 && !w.AutoIgnite)
            {
                if (_igniteMark < 0.0) _igniteMark = w.Time;
                else if (w.IgniteCooldownLeft <= 0f && w.Time - _igniteMark >= 180.0) Offer("ignite");
            }
        }

        public void Render(float dt)
        {
            if (!GameSettings.Tips) { _queue.Clear(); _left = 0f; }
            // A window's top edge would cut the line in half (critique 9 P0): it waits, the shown one paused, until the
            // windows close.
            if (Hidden || !GameSettings.Tips || _ui.AnyWindowOpen) { if (_box.gameObject.activeSelf) _box.gameObject.SetActive(false); return; }
            if (_left > 0f)
            {
                _left -= dt;
                _alive += dt;
                float a = Mathf.Min(1f, _alive / 0.25f) * Mathf.Clamp01(_left / 0.5f);
                _group.alpha = Mathf.Round(a * 8f) / 8f;
                if (!_box.gameObject.activeSelf) _box.gameObject.SetActive(true);
                if (_left <= 0f) { _box.gameObject.SetActive(false); _pause = Pause; }
                return;
            }
            _pause -= dt;
            if (_pause > 0f || _queue.Count == 0) return;
            var id = _queue.Dequeue();
            _seen.Add(id);
            if (!GameBootstrap.NoSaves) try { PlayerPrefs.SetString(Key, string.Join(",", _seen)); PlayerPrefs.Save(); } catch { } // NoSaves writes nothing
            _text.text = Texts[id];
            // 12-02: a tip longer than the box (the death line, most English) wrapped under the frame; it now gets two
            // lines inside it, and the time to read them (about 15 characters a second, 8 to 13 s).
            float pref = _text.preferredWidth + 34f;
            bool two = pref > MaxW;
            float w = two ? MaxW : pref, h = two ? H2 : H;
            _box.sizeDelta = new Vector2(w, h);
            _text.rectTransform.sizeDelta = new Vector2(w - 30f, h - 8f);
            _left = Mathf.Clamp(3f + _text.text.Length / 15f, Show, 13f);
            _alive = 0f;
            _box.SetAsLastSibling(); // over an open window: a tip under the bag's edge was cut in half (loop 1)
        }
    }
}
