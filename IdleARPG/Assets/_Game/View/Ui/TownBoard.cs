using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 11-25 P1-2 오늘의 게시판: the day's five jobs, each worth 20–40 points; any mix that reaches 100 opens the chest. The
    /// jobs fill from the hunt alone; a new date puts up a new board and yesterday's comes down — no streak, no loss, no
    /// clock on screen.
    /// </summary>
    public sealed class TownBoard
    {
        const float W = UiKit.MediumW, H = 380f;
        readonly UiKit _ui;
        readonly SimWorld _world;
        readonly RectTransform _win;
        readonly List<GameObject> _bits = new List<GameObject>();
        int _stamp = -1;
        string _note = "";
        public bool Visible { get; private set; }

        public TownBoard(UiKit ui, SimWorld world)
        {
            _ui = ui;
            _world = world;
            _win = ui.Window("Town Board", UiKit.WindowSize.Medium, "오늘의 게시판", Toggle, out _,
                help: "사냥하며 채워지는 오늘의 일감입니다. 아무 일감이나 골라 100점을 채우면 상자를 엽니다. 날짜가 바뀌면 새 일감이 붙고, 지난 일감은 그냥 내려갑니다. 잃는 것도 연속 보너스도 없습니다.",
                height: H);
            _win.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            Visible = !Visible;
            _win.gameObject.SetActive(Visible);
            if (Visible) { _win.SetAsLastSibling(); _world.MarkBoardSeen(); _note = ""; }
            _stamp = -1;
        }

        public void Render()
        {
            if (!Visible) return;
            int stamp = 7;
            unchecked
            {
                stamp = stamp * 31 + _world.BoardDay;
                stamp = stamp * 31 + (_world.BoardClaimed ? 1 : 0);
                stamp = stamp * 31 + _note.Length;
                foreach (var t in _world.BoardTasks) stamp = stamp * 31 + (t?.Progress ?? 0);
            }
            if (stamp == _stamp) return;
            _stamp = stamp;
            Rebuild();
        }

        Text Text(string s, float x, float y, float w, float h, int size = 12, TextAnchor a = TextAnchor.UpperLeft, Color? c = null)
        {
            var t = UiKit.Label(_win, s, x, y, w, h, size, a, c);
            _bits.Add(t.gameObject);
            return t;
        }

        Image Fill(float x, float y, float w, float h, Color c)
        {
            var f = UiKit.Fill(_win, "bit", x, y, w, h, c);
            _bits.Add(f.gameObject);
            return f;
        }

        void Rebuild()
        {
            foreach (var g in _bits) Object.Destroy(g);
            _bits.Clear();
            var w = _world;
            int day = w.BoardDay;
            if (day == 0)
            {
                // 12-02: an ember in the dark, not one grey line at the top of an empty board.
                _bits.Add(RecordStyle.EmptyState(_ui, _win, 16f, 40f, W - 32f, H - 80f, out var line));
                line.text = "오늘의 일감이 아직 걸리지 않았습니다.";
                return;
            }
            Text($"{day / 100 % 100}월 {day % 100}일", W - 160f, 9f, 100f, 14f, 12, TextAnchor.UpperRight, UiKit.Dim);

            // The day's score: a bar to 100 with the chest at its end.
            int pts = w.BoardPoints;
            float bx = 16f, by = 62f, bw = W - 32f - 56f;
            Text($"오늘의 점수  <color=#ffcf5a>{Mathf.Min(pts, SimWorld.BoardGoal)}</color> / {SimWorld.BoardGoal}"
                + (pts > SimWorld.BoardGoal ? $"  <color=#8a8178>(+{pts - SimWorld.BoardGoal})</color>" : ""), bx, 40f, 300f, 16f, 13);
            Fill(bx, by, bw, 12f, new Color(0f, 0f, 0f, 0.6f));
            Fill(bx + 1f, by + 1f, Mathf.Round((bw - 2f) * Mathf.Clamp01(pts / (float)SimWorld.BoardGoal)), 10f,
                pts >= SimWorld.BoardGoal ? new Color(1f, 0.72f, 0.3f) : new Color(0.85f, 0.6f, 0.28f, 0.9f));
            for (int k = 20; k < SimWorld.BoardGoal; k += 20) Fill(bx + Mathf.Round(bw * k / SimWorld.BoardGoal), by, 1f, 12f, new Color(0f, 0f, 0f, 0.7f));
            var chest = _ui.Sprite(_win, _ui.Catalog.Has("prop/chest") ? "prop/chest" : "ui/ui2_chest", W - 16f - 52f, 30f, 52f, 52f);
            _bits.Add(chest.gameObject);
            chest.color = w.BoardClaimed ? new Color(0.45f, 0.42f, 0.4f) : w.BoardReady ? Color.white : new Color(0.75f, 0.72f, 0.68f);

            // The five jobs.
            float y = 90f;
            foreach (var t in w.BoardTasks)
            {
                if (t == null) continue;
                bool done = t.Done;
                Fill(16f, y, W - 32f, 38f, done ? new Color(0.35f, 0.55f, 0.25f, 0.18f) : new Color(1f, 0.85f, 0.6f, 0.05f));
                // The points as a badge on the left.
                Fill(24f, y + 7f, 46f, 24f, done ? new Color(0.36f, 0.6f, 0.3f, 0.9f) : new Color(0.2f, 0.15f, 0.09f, 1f));
                Text($"{t.Points}점", 24f, y + 12f, 46f, 14f, 12, TextAnchor.UpperCenter, done ? Color.white : UiKit.Gold);
                Text((done ? "<color=#9fd28a>✓</color>  " : "") + TownText.BoardTaskText(t), 84f, y + 5f, 300f, 14f, 12, TextAnchor.UpperLeft, done ? new Color(0.78f, 0.9f, 0.72f) : UiKit.Ink);
                Text(done ? "완료" : "사냥으로 채워집니다", 84f, y + 21f, 300f, 12f, 11, TextAnchor.UpperLeft, UiKit.Dim);
                float pw = 180f, px = W - 32f - pw;
                Fill(px, y + 11f, pw, 8f, new Color(0f, 0f, 0f, 0.6f));
                Fill(px + 1f, y + 12f, Mathf.Round((pw - 2f) * Mathf.Clamp01(t.Progress / (float)t.Target)), 6f, done ? new Color(0.55f, 0.85f, 0.45f) : new Color(1f, 0.7f, 0.32f));
                Text(t.Progress.ToString("N0") + " / " + t.Target.ToString("N0"), px, y + 21f, pw, 12f, 11, TextAnchor.UpperRight, UiKit.Dim);
                y += 42f;
            }

            // The chest.
            int ash = SimWorld.MilestoneAsh(w.AreaLevel) * 4;
            string reward = $"전설 장비 1 · 잿 파편 {ash} · 등불 기름 2";
            if (w.BoardClaimed)
                Text("오늘의 상자를 열었습니다. 내일 새 일감이 걸립니다.", 16f, y + 10f, W - 32f, 16f, 12, TextAnchor.UpperCenter, UiKit.Dim);
            else
            {
                var b = _ui.Button(_win, w.BoardReady ? $"상자 열기  ·  {reward}" : $"100점이 되면 상자가 열립니다  ·  {reward}", 16f, y + 6f, W - 32f, 24f, Claim);
                b.interactable = w.BoardReady;
                var cb = b.colors; // shut: a dark bar with light words (grey on grey was unreadable, as in the town window)
                cb.disabledColor = new Color(0.102f, 0.102f, 0.102f, 1f);
                b.colors = cb;
                var label = b.GetComponentInChildren<Text>();
                label.color = w.BoardReady ? UiKit.Gold : new Color(0.69f, 0.69f, 0.69f);
                _bits.Add(b.gameObject);
            }
            if (_note.Length > 0) Text(_note, 16f, H - 24f, W - 32f, 14f, 12, TextAnchor.UpperCenter);
            else Text("놓쳐도 잃는 것은 없습니다 · 연속 보너스 없음 · 일감은 사냥으로만 찹니다", 16f, H - 24f, W - 32f, 14f, 11, TextAnchor.UpperCenter, new Color(0.5f, 0.47f, 0.43f));
        }

        void Claim()
        {
            var item = _world.ClaimBoard(out int ash, out int oil);
            if (item == null) { UiKit.Play(UiKit.UiSound.Error); return; }
            UiKit.Play(UiKit.UiSound.Reward);
            _note = $"<color={ItemStyle.Hex(item.Rarity)}>{item.Name}</color> · 잿 파편 +{ash} · 등불 기름 +{oil}";
            _stamp = -1;
        }
    }
}
