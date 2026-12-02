using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// UX plan D5: the first time a window opens, one line over its title band (<c>스킬 트리: 포인트는 자동으로 찍힙니다…</c>).
    /// A click on it, or closing the window it was shown in, puts it away for good (PlayerPrefs, so every character
    /// shares it). The hunt never stops for it. Placed over any window by name, so no panel has to know about it.
    /// </summary>
    public sealed class FirstOpenCard
    {
        /// <summary>Off while a test or capture runs, so it never spends the player's cards.</summary>
        public static bool Persist = true;

        const string Prefix = "lk_intro_";
        readonly RectTransform _win, _card;
        readonly string _id;
        readonly System.Func<bool> _allowed;
        bool _shown, _done;

        public static bool Dismissed(string id) => !GameBootstrap.FreshLaunch && PlayerPrefs.GetInt(Prefix + id, 0) != 0; // -freshstart: none dismissed yet

        /// <summary>A card on the window named <paramref name="windowName"/> under the GUI root; null when the window is not
        /// there, there is no text, or the card was already put away.</summary>
        /// <param name="top">The card's top inside the window; null lays it over the title band (y 4), clear of the tabs and
        /// of every row of content.</param>
        public static FirstOpenCard Attach(UiKit ui, string windowName, string id, string text, System.Func<bool> allowed = null, float? top = null)
        {
            if (string.IsNullOrEmpty(text) || Dismissed(id)) return null;
            var win = ui.Root.Find(windowName) as RectTransform;
            return win == null ? null : new FirstOpenCard(win, id, text, allowed, top);
        }

        FirstOpenCard(RectTransform win, string id, string text, System.Func<bool> allowed, float? top)
        {
            _win = win;
            _id = id;
            _allowed = allowed;
            // Critique 9 P0: docked on the window's foot it covered the last row of content (the 능력치 explain line, the
            // 도감 장비 last card). It now lies over the title band, the one strip with no content: the line starts with the
            // window's own name, so the title is not lost. In the window's colours with a gold bar (critique 9 P1: the blue
            // strip read as another program's notice), left of the "?" and ×. A narrow window wraps it to two small lines.
            // Stops short of the band's buttons (?, ×, and a window's own: 가방's ⚙, 스킬 트리's 무엇을 찍었나).
            float right = win.rect.width - 56f;
            foreach (Transform c in win)
            {
                var r = (RectTransform)c;
                if (c.name.StartsWith("button ", System.StringComparison.Ordinal) && -r.anchoredPosition.y < 10f && r.anchoredPosition.x > win.rect.width / 3f)
                    right = Mathf.Min(right, r.anchoredPosition.x - 4f);
            }
            float w = right - 4f;
            _card = UiKit.Rect(win, "first open card", 4f, 0f, w, 26f);
            var back = _card.gameObject.AddComponent<Image>();
            back.color = new Color(0.1f, 0.08f, 0.06f, 1f);
            back.raycastTarget = true;
            NoticeFrame.Dress(_card, UiKit.Gold); // 12-02: a pixel frame, not a left stripe
            var line = UiKit.Label(_card, text, 10f, 0f, w - 34f, 26f, 12, TextAnchor.MiddleLeft, new Color(1f, 0.93f, 0.78f));
            if (line.preferredHeight > 18f) { line.fontSize = 11; line.lineSpacing = 0.95f; } // two lines fit the band at 11
            UiKit.Label(_card, "×", w - 22f, 0f, 16f, 26f, 12, TextAnchor.MiddleCenter, UiKit.Gold);
            _card.anchoredPosition = new Vector2(4f, -(top ?? 4f));
            var p = _card.gameObject.AddComponent<UiPointer>();
            p.LeftClick = Dismiss;
            _card.gameObject.SetActive(false);
        }

        /// <summary>Every frame: shows over the open window (above whatever the panel built since), and goes for good once
        /// clicked or once the window it showed in closes.</summary>
        public void Tick()
        {
            if (_done) return;
            bool open = _win.gameObject.activeInHierarchy;
            if (!open)
            {
                if (_shown) Dismiss();
                return;
            }
            if (_allowed != null && !_allowed()) { if (_card.gameObject.activeSelf) _card.gameObject.SetActive(false); return; }
            _shown = true;
            if (!_card.gameObject.activeSelf) _card.gameObject.SetActive(true);
            if (_card.GetSiblingIndex() != _win.childCount - 1) _card.SetAsLastSibling();
        }

        void Dismiss()
        {
            if (_done) return;
            _done = true;
            if (Persist && !GameBootstrap.NoSaves) { PlayerPrefs.SetInt(Prefix + _id, 1); PlayerPrefs.Save(); } // NoSaves writes nothing
            Object.Destroy(_card.gameObject);
        }
    }
}
