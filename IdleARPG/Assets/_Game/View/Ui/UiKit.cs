using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Screen-space GUI (2026-11-21 비주얼 개편 1단계): one overlay canvas laid out in 960×540 UI pixels and scaled by a
    /// whole number so the pixel frames and the Galmuri font stay crisp. Panels build themselves from these helpers:
    /// rects anchored top-left (y grows downward), sliced frames, icons and text.
    /// </summary>
    public sealed class UiKit
    {
        /// <summary>The panel area every window is laid out for (the Diablo II windows are up to 880×590).</summary>
        public const float RefWidth = 1280f, RefHeight = 720f;
        public readonly Canvas Canvas;
        public readonly RectTransform Root;
        public readonly SpriteCatalog Catalog;
        readonly CanvasScaler _scaler;

        public UiKit(SpriteCatalog catalog)
        {
            Catalog = catalog;
            var go = new GameObject("GUI", typeof(RectTransform));
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 100;
            Canvas.pixelPerfect = true;
            _scaler = go.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            // The pixel art imports at 64 pixels per unit: matching it keeps 9-slice borders at their drawn size.
            _scaler.referencePixelsPerUnit = 64f;
            go.AddComponent<GraphicRaycaster>();
            Root = (RectTransform)go.transform;
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                // Added at run time the module can start without actions on some Input System versions: give it the
                // defaults explicitly so clicks and the wheel always reach the GUI (review 11-21).
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            UpdateScale();
        }

        /// <summary>
        /// Scale in half steps from the window size: 720p → ×1, 1080p → ×1.5, 1440p → ×2, 2160p → ×3, so the panel area
        /// is never under 1280×720. 점검 11-22: whole steps from 960×540 gave a 1080p full screen ×2 and a 960×540 area,
        /// and the inventory and character windows (590 tall) ran off it.
        /// </summary>
        public float Scale => _scaler.scaleFactor;

        public void UpdateScale()
        {
            float s = Mathf.Max(1f, Mathf.Floor(2f * Mathf.Min(Screen.height / RefHeight, Screen.width / RefWidth)) / 2f);
            if (!Mathf.Approximately(_scaler.scaleFactor, s)) _scaler.scaleFactor = s;
        }

        /// <summary>Raised by every GUI button press (GameBootstrap plays the click sound).</summary>
        public static Action Clicked;

        /// <summary>P2-23: hover &lt; click &lt; reward, plus tab and error. Buttons and tabs raise them here; AudioView plays them.</summary>
        public enum UiSound { Hover, Click, Tab, Reward, Error }

        public static Action<UiSound> Sound;

        /// <summary>Raise a GUI sound from anywhere (a locked menu, not enough currency, a claimed reward).</summary>
        public static void Play(UiSound s) => Sound?.Invoke(s);

        static float _hoverAt = -1f;
        static Button _hoverBtn;

        /// <summary>
        /// A hover tick is the quietest sound and the one heard most, so it is rationed: not within 60 ms of the last, and
        /// not again for the button just left (the pointer jittering over an edge) within 0.6 s.
        /// </summary>
        static void Hover(Button b)
        {
            float now = Time.unscaledTime;
            if (now - _hoverAt < 0.06f || (b == _hoverBtn && now - _hoverAt < 0.6f)) return;
            _hoverAt = now;
            _hoverBtn = b;
            Play(UiSound.Hover);
        }

        sealed class ButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
        {
            public Button Button;
            public void OnPointerEnter(PointerEventData e) { if (Button != null && Button.interactable) Hover(Button); }
            public void OnPointerClick(PointerEventData e)
            {
                if (Button != null && !Button.interactable && e.button == PointerEventData.InputButton.Left) Play(UiSound.Error);
            }
        }

        /// <summary>True while the pointer is over any GUI element (the world ignores clicks there).</summary>
        public static bool PointerOverGui => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>The panel area in UI pixels (the canvas size divided by the scale).</summary>
        public Vector2 Size => Root.rect.size;

        // ---------- builders ----------

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>A rect centred in its parent.</summary>
        public static RectTransform Centered(Transform parent, string name, float w, float h)
        {
            var rt = Rect(parent, name, 0f, 0f, w, h);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        public Image Sprite(Transform parent, string key, float x, float y, float w, float h, bool sliced = false)
        {
            var img = Rect(parent, key, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = Catalog.Get(key);
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = !sliced;
            img.raycastTarget = false;
            return img;
        }

        public static Image Fill(Transform parent, string name, float x, float y, float w, float h, Color c)
        {
            var img = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Galmuri text. <paramref name="size"/> 12 is body, 16 the bold title size.</summary>
        /// <summary>Steam Deck's smallest legible line at 1280×800 (its compatibility review), where the UI scale is ×1.</summary>
        public const int MinFontPx = 9;

        public static Text Label(Transform parent, string text, float x, float y, float w, float h, int size = 12,
            TextAnchor align = TextAnchor.UpperLeft, Color? color = null, bool title = false)
        {
            var t = Rect(parent, "text", x, y, w, h).gameObject.AddComponent<LText>(); // 12-01: shown through Loc (다국어)
            t.font = title ? UiFont.Title : UiFont.Body;
            t.fontSize = Mathf.Max(size, MinFontPx); // 12-02 Steam Deck: no line under 9 px at 1280×800 (UI scale ×1)
            t.alignment = align;
            t.color = color ?? Ink;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.05f;
            t.raycastTarget = false;
            t.text = text;
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        /// <summary>A framed window: sliced ornate frame, dark body, title, close X (calls <paramref name="onClose"/>).</summary>
        /// <param name="frameKey">A drawn 9-slice frame (e.g. ui/ui2_window_iron); the ornate stone frame if null or missing.</param>
        public const string BoneFrame = "ui/ui4_window_bone";

        /// <summary>
        /// E3 / critique 8 §1: three window sizes on one top edge. 큰 창 (스킬 배치, 스킬 트리, 야영지, 도감, 도움말),
        /// 중간 (알림 기록, 이야기, 돌아온 요약), 패널 (가방, 능력치, 설정, 게임 메뉴) — the panel pair stands side by side.
        /// </summary>
        public enum WindowSize { Large, Medium, Panel }

        public const float LargeW = 880f, MediumW = 640f, PanelW = 440f;

        /// <summary>
        /// Every window's body starts here (y from the top) and is at most <see cref="WindowH"/> tall. The bone frame's wax
        /// stands 16 px over the body and hangs 8 px under it: at 68 the spikes stay under the 다음: line (it ends at 46), and
        /// at 68 + 504 + 8 = 580 the foot stays over the HUD's numbers and the skill bar (critique 8 P0 #4).
        /// </summary>
        public const float WindowTop = 68f, WindowH = 504f;

        readonly System.Collections.Generic.List<RectTransform> _windows = new System.Collections.Generic.List<RectTransform>();

        /// <summary>Some window is open: the lines that hang under the top HUD (first tips, boss bar, loot banner) wait, since
        /// a window's top edge would cut them in half (critique 9 P0).</summary>
        public bool AnyWindowOpen
        {
            get
            {
                foreach (var w in _windows) if (w != null && w.gameObject.activeSelf) return true;
                return false;
            }
        }

        public static float WidthOf(WindowSize s) => s == WindowSize.Large ? LargeW : s == WindowSize.Medium ? MediumW : PanelW;

        /// <param name="height">0 for the shared height; a dialog (the 게임 메뉴, the return summary) may be shorter.</param>
        /// <param name="help">The window's "?" (E3): one short paragraph about this screen, shown under the title band.</param>
        /// <param name="onHelp">When the window has a fuller help of its own (가방's legend, 스킬 트리's), "?" opens that instead.</param>
        public RectTransform Window(string name, WindowSize size, string title, Action onClose, out Text titleText,
            string help = null, Action onHelp = null, float height = 0f, string frameKey = "ui/ui2_window_iron")
        {
            float w = WidthOf(size), h = height > 0f ? Mathf.Min(height, WindowH) : WindowH;
            var win = Rect(Root, name, 0f, 0f, w, h);
            _windows.Add(win);
            // Hung from the top edge of the screen, centred across it: the same top on every screen height.
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(0.5f, 1f);
            win.anchoredPosition = new Vector2(0f, -WindowTop);
            var body = win.gameObject.AddComponent<Image>();
            body.color = new Color(0.035f, 0.032f, 0.045f, 1f); // opaque: HDR-bright damage numbers showed through even 2%
            body.raycastTarget = true; // the window swallows clicks meant for the world under it
            // 희승 11-22 (시안 7): every window in the bone-and-wax frame once it is drawn; the older frames stay as fallbacks.
            string key = Catalog.Has(BoneFrame) ? BoneFrame : frameKey != null && Catalog.Has(frameKey) ? frameKey : UiFrame.Window;
            bool bone = key == BoneFrame;
            // The bone frame's wax hangs from its top edge: it sits higher, so the drips fall over the window's rim rather
            // than over the title, and its edges repeat (stretched, the drips smeared into blocks).
            var frame = bone ? Sprite(win, key, -8f, -16f, w + 16f, h + 24f, sliced: true) : Sprite(win, key, -4f, -4f, w + 8f, h + 8f, sliced: true);
            frame.preserveAspect = false;
            if (bone)
            {
                frame.type = Image.Type.Tiled; frame.fillCenter = false; // the art's inside is not quite empty
                // Critique 8/9 P2: the tiled right edge left a stray tick every tile, 14 px inside the window. Body colour
                // over that column; anything the window draws later covers it.
                Fill(win, "seam cover", w - 16f, 30f, 6f, h - 36f, body.color);
            }
            Fill(win, "title band", 4f, 4f, w - 8f, 26f, new Color(1f, 0.85f, 0.55f, 0.06f));
            // Inside its band (critique 7 P0: the 고운바탕 title's taller glyphs ran past the band into the body).
            titleText = Label(win, title, 12f, 7f, w - 84f, 22f, 16, TextAnchor.UpperLeft, Gold, title: true); // clear of ? and ×
            var close = Button(win, "×", w - 28f, 5f, 20f, 18f, onClose);
            close.GetComponentInChildren<Text>().fontSize = 12;
            if (help != null || onHelp != null)
            {
                // "?" left of the ×, the same place on every window.
                var ask = Button(win, "?", w - 52f, 5f, 20f, 18f, null);
                ask.GetComponentInChildren<Text>().fontSize = 12;
                if (onHelp != null) ask.onClick.AddListener(() => onHelp());
                else
                {
                    var box = HelpBox(win, w, help);
                    ask.onClick.AddListener(() => { box.gameObject.SetActive(!box.gameObject.activeSelf); if (box.gameObject.activeSelf) box.SetAsLastSibling(); });
                }
            }
            return win;
        }

        /// <summary>The "?" paragraph: a framed box under the title band, at the window's right; a click on it closes it.</summary>
        static RectTransform HelpBox(RectTransform win, float w, string text)
        {
            float bw = Mathf.Min(380f, w - 24f);
            var box = Rect(win, "help box", w - 12f - bw, 28f, bw, 40f);
            var back = box.gameObject.AddComponent<Image>();
            back.color = new Color(0.035f, 0.032f, 0.045f, 1f); // opaque, and it takes the clicks meant for what is under it
            var t = Label(box, text, 12f, 10f, bw - 24f, 20f, 12, TextAnchor.UpperLeft, Ink);
            t.lineSpacing = 1.15f;
            float h = Mathf.Ceil(t.preferredHeight) + 20f;
            t.rectTransform.sizeDelta = new Vector2(bw - 24f, h - 20f);
            box.sizeDelta = new Vector2(bw, h);
            Edge(box, bw, h, new Color(1f, 0.83f, 0.5f, 0.45f));
            box.gameObject.AddComponent<UiPointer>().LeftClick = () => box.gameObject.SetActive(false);
            box.gameObject.SetActive(false);
            return box;
        }

        /// <summary>A 1 px edge round a box of this size.</summary>
        public static void Edge(Transform box, float w, float h, Color c)
        {
            Fill(box, "edge", 0f, 0f, w, 1f, c);
            Fill(box, "edge", 0f, h - 1f, w, 1f, c);
            Fill(box, "edge", 0f, 0f, 1f, h, c);
            Fill(box, "edge", w - 1f, 0f, 1f, h, c);
        }

        // ---------- the one tab part (E3): a row of Tab buttons at y 32, a gold bar under the open one, a rule at 54 ----------

        public const float TabY = 32f, TabH = 22f;

        /// <summary>A tab button on the shared row (it flicks instead of knocking).</summary>
        public Button Tab(Transform parent, string text, float x, float w, Action onClick) => Tab(parent, text, x, TabY, w, TabH, onClick);

        /// <summary>The gold bar under a tab; enable it on the open one.</summary>
        public static Image TabUnderline(Transform parent, float x, float w) => Fill(parent, "tab bar", x, TabY + 20f, w, 3f, Gold);

        /// <summary>The rule across the window under the tab row.</summary>
        public static Image TabRule(Transform parent, float w) => Fill(parent, "tab rule", 12f, TabY + 22f, w - 24f, 1f, Line);

        // ---------- the one confirm box (E3: 일괄 분해, 트리 초기화, 환생 all ask here) ----------

        RectTransform _confirm, _confirmVeil;
        Text _confirmText, _confirmYes;
        Action _confirmAction;
        readonly RectTransform[] _confirmButtons = new RectTransform[3];
        const float ConfirmW = 360f;

        /// <summary>True while the confirm box is up: the game's keys wait (Esc or a right click cancels it).</summary>
        public bool ConfirmOpen => _confirm != null && _confirm.gameObject.activeSelf;

        /// <summary>
        /// Asks once before something that cannot be taken back. <paramref name="text"/> may run several lines (rich text);
        /// <paramref name="onYes"/> runs on the first button (edged red when <paramref name="danger"/>). An optional middle
        /// button (<paramref name="altLabel"/>) offers a second answer, e.g. 일괄 분해's "전설도 포함". A click outside the box,
        /// Esc or a right click is the last button (<paramref name="noLabel"/>).
        /// </summary>
        public void Confirm(string text, string yesLabel, Action onYes, string altLabel = null, Action onAlt = null,
            string noLabel = "취소", bool danger = true)
        {
            if (_confirm == null) BuildConfirm();
            _checksView = null;
            _confirmText.text = text;
            _confirmYes.text = yesLabel;
            _confirmAction = onYes;
            _confirmAlt = onAlt;
            _confirmAltText.text = altLabel ?? "";
            _confirmNoText.text = noLabel ?? "";
            _confirmButtons[1].gameObject.SetActive(altLabel != null);
            _confirmButtons[2].gameObject.SetActive(noLabel != null); // no label: one button (the demo's end card)
            SetYesDanger(danger);
            Layout(altLabel != null, null);
            ShowConfirm();
        }

        /// <summary>What a tick-box confirm shows right now: a head, one row per choice, a tail line, the yes button.</summary>
        public sealed class ConfirmView
        {
            public string Head, Tail, Yes;
            public string[] Rows;
            public bool[] On;
            public bool Danger;
        }

        Func<ConfirmView> _checksView;
        Action<int> _checksToggle;

        /// <summary>
        /// The confirm box with tick rows between its text and buttons (일괄 분해's groups). <paramref name="view"/> is asked
        /// again after every tick, so counts and the warning line follow the choice; the yes button runs
        /// <paramref name="onYes"/>.
        /// </summary>
        public void ConfirmChecks(Func<ConfirmView> view, Action<int> toggle, Action onYes, string noLabel = "취소")
        {
            if (_confirm == null) BuildConfirm();
            _checksView = view;
            _checksToggle = toggle;
            _confirmAction = onYes;
            _confirmAlt = null;
            _confirmNoText.text = noLabel;
            _confirmButtons[1].gameObject.SetActive(false);
            _confirmButtons[2].gameObject.SetActive(true);
            RenderChecks();
            ShowConfirm();
        }

        void RenderChecks()
        {
            var v = _checksView();
            _confirmText.text = v.Head;
            _confirmYes.text = v.Yes;
            SetYesDanger(v.Danger);
            Layout(false, v);
        }

        void SetYesDanger(bool danger)
        {
            foreach (var e in _confirmYesEdges) e.color = danger ? new Color(0.9f, 0.32f, 0.28f, 0.95f) : new Color(0.62f, 0.5f, 0.34f, 0.55f);
        }

        void ShowConfirm()
        {
            _confirmVeil.gameObject.SetActive(true);
            _confirmVeil.SetAsLastSibling();
            _confirm.gameObject.SetActive(true);
            _confirm.SetAsLastSibling();
        }

        const float CheckRowH = 22f;

        void Layout(bool alt, ConfirmView v)
        {
            var oldRows = _confirm.Find("checks");
            if (oldRows != null) UnityEngine.Object.Destroy(oldRows.gameObject);
            float textH = Mathf.Ceil(_confirmText.preferredHeight);
            _confirmText.rectTransform.sizeDelta = new Vector2(ConfirmW - 28f, textH);
            float y = 14f + textH;
            if (v != null)
            {
                y += 8f;
                var host = Rect(_confirm, "checks", 14f, y, ConfirmW - 28f, v.Rows.Length * CheckRowH);
                for (int i = 0; i < v.Rows.Length; i++)
                {
                    int idx = i;
                    var row = Button(host, "", 0f, i * CheckRowH, ConfirmW - 28f, CheckRowH - 2f, () => { _checksToggle(idx); RenderChecks(); });
                    Fill(row.transform, "box", 7f, 4f, 12f, 12f, new Color(0.62f, 0.5f, 0.34f, 0.9f));
                    Fill(row.transform, "box in", 8f, 5f, 10f, 10f, new Color(0.035f, 0.032f, 0.045f, 1f));
                    if (v.On[i]) Fill(row.transform, "tick", 10f, 7f, 6f, 6f, Gold);
                    Label(row.transform, v.Rows[i], 26f, 3f, ConfirmW - 28f - 30f, 16f, 12, TextAnchor.UpperLeft);
                }
                y += v.Rows.Length * CheckRowH;
                _confirmTail.text = v.Tail ?? "";
                if (!string.IsNullOrEmpty(v.Tail))
                {
                    float tailH = Mathf.Ceil(_confirmTail.preferredHeight);
                    _confirmTail.rectTransform.anchoredPosition = new Vector2(14f, -(y + 4f));
                    _confirmTail.rectTransform.sizeDelta = new Vector2(ConfirmW - 28f, tailH);
                    y += 4f + tailH;
                }
            }
            else _confirmTail.text = "";
            _confirmTail.gameObject.SetActive(!string.IsNullOrEmpty(_confirmTail.text));
            float btnY = y + 12f;
            float boxH = btnY + 22f + 14f;
            // One to three buttons across the box, 8 px apart.
            int n = 1 + (alt ? 1 : 0) + (_confirmButtons[2].gameObject.activeSelf ? 1 : 0);
            float bw = (ConfirmW - 28f - 8f * (n - 1)) / n;
            for (int i = 0, k = 0; i < 3; i++)
            {
                var b = _confirmButtons[i];
                if (!b.gameObject.activeSelf) continue;
                b.anchoredPosition = new Vector2(14f + k * (bw + 8f), -btnY);
                b.sizeDelta = new Vector2(bw, 22f);
                SizeEdges(b, bw, 22f);
                b.GetComponentInChildren<Text>().rectTransform.sizeDelta = new Vector2(bw, 22f);
                k++;
            }
            _confirm.sizeDelta = new Vector2(ConfirmW, boxH);
            var old = _confirm.Find("edges");
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);
            var edges = Rect(_confirm, "edges", 0f, 0f, ConfirmW, boxH);
            edges.SetAsFirstSibling();
            Edge(edges, ConfirmW, boxH, new Color(1f, 0.83f, 0.5f, 0.7f));
        }

        Text _confirmTail;

        /// <summary>A flat button's four 1 px edges (top, bottom, left, right as built), set again for a new size.</summary>
        static void SizeEdges(RectTransform b, float w, float h)
        {
            int i = 0;
            foreach (Transform c in b)
            {
                if (c.name != "edge") continue;
                var r = (RectTransform)c;
                switch (i++)
                {
                    case 0: r.anchoredPosition = new Vector2(0f, 0f); r.sizeDelta = new Vector2(w, 1f); break;
                    case 1: r.anchoredPosition = new Vector2(0f, -(h - 1f)); r.sizeDelta = new Vector2(w, 1f); break;
                    case 2: r.anchoredPosition = new Vector2(0f, 0f); r.sizeDelta = new Vector2(1f, h); break;
                    default: r.anchoredPosition = new Vector2(w - 1f, 0f); r.sizeDelta = new Vector2(1f, h); break;
                }
            }
        }

        /// <summary>The yes button's click (the capture tool answers the rebirth question with it).</summary>
        public void AcceptConfirm()
        {
            var a = _confirmAction;
            CloseConfirm();
            a?.Invoke();
        }

        public void CloseConfirm()
        {
            if (_confirm == null) return;
            _confirm.gameObject.SetActive(false);
            _confirmVeil.gameObject.SetActive(false);
            _confirmAction = null;
            _confirmAlt = null;
            _checksView = null;
        }

        Action _confirmAlt;
        Text _confirmAltText, _confirmNoText;
        Image[] _confirmYesEdges;

        void BuildConfirm()
        {
            // A veil over everything: the box is the one thing to answer, and a click beside it says no.
            _confirmVeil = Rect(Root, "Confirm Veil", 0f, 0f, 0f, 0f);
            _confirmVeil.anchorMin = Vector2.zero; _confirmVeil.anchorMax = Vector2.one;
            _confirmVeil.offsetMin = _confirmVeil.offsetMax = Vector2.zero;
            var veil = _confirmVeil.gameObject.AddComponent<Image>();
            veil.color = new Color(0f, 0f, 0f, 0.6f); // blended in linear space: 0.35 hardly showed
            _confirmVeil.gameObject.AddComponent<UiPointer>().LeftClick = CloseConfirm;
            _confirm = Centered(Root, "Confirm", ConfirmW, 120f);
            _confirm.anchoredPosition = new Vector2(0f, 60f);
            var back = _confirm.gameObject.AddComponent<Image>();
            back.color = new Color(0.035f, 0.032f, 0.045f, 1f);
            _confirmText = Label(_confirm, "", 14f, 14f, ConfirmW - 28f, 40f, 12, TextAnchor.UpperLeft, Ink);
            _confirmText.lineSpacing = 1.15f;
            _confirmTail = Label(_confirm, "", 14f, 0f, ConfirmW - 28f, 20f, 12, TextAnchor.UpperLeft, Ink);
            _confirmTail.lineSpacing = 1.15f;
            var yes = Button(_confirm, "", 14f, 0f, 136f, 22f, () => { var a = _confirmAction; CloseConfirm(); a?.Invoke(); });
            _confirmYes = yes.GetComponentInChildren<Text>();
            _confirmYes.color = Gold;
            var yesEdges = new System.Collections.Generic.List<Image>();
            foreach (Transform c in yes.transform) if (c.name == "edge") yesEdges.Add(c.GetComponent<Image>());
            _confirmYesEdges = yesEdges.ToArray();
            var alt = Button(_confirm, "", 14f, 0f, 136f, 22f, () => { var a = _confirmAlt; CloseConfirm(); a?.Invoke(); });
            _confirmAltText = alt.GetComponentInChildren<Text>();
            var no = Button(_confirm, "취소", ConfirmW - 150f, 0f, 136f, 22f, CloseConfirm);
            _confirmNoText = no.GetComponentInChildren<Text>();
            _confirmButtons[0] = (RectTransform)yes.transform;
            _confirmButtons[1] = (RectTransform)alt.transform;
            _confirmButtons[2] = (RectTransform)no.transform;
            CloseConfirm();
        }

        /// <summary>
        /// A flat button: dark body, 1px bronze edge, hover lights it, press darkens it. The drawn ornate button art
        /// (18px end caps) only fits buttons 32px tall or more; under that its caps cover the label.
        /// </summary>
        public Button Button(Transform parent, string text, float x, float y, float w, float h, Action onClick) =>
            Build(parent, text, x, y, w, h, onClick, false);

        /// <summary>A tab: a button that flicks instead of knocking when pressed (P2-23).</summary>
        public Button Tab(Transform parent, string text, float x, float y, float w, float h, Action onClick) =>
            Build(parent, text, x, y, w, h, onClick, true);

        Button Build(Transform parent, string text, float x, float y, float w, float h, Action onClick, bool tab)
        {
            var rt = Rect(parent, "button " + text, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            bool ornate = h >= 32f;
            if (ornate)
            {
                img.sprite = Catalog.Get("ui/ui_button_normal");
                img.type = Image.Type.Sliced;
            }
            else
            {
                img.color = Color.white; // tinted by the button's colour states below
                var edge = new Color(0.62f, 0.5f, 0.34f, 0.55f);
                Fill(rt, "edge", 0f, 0f, w, 1f, edge);
                Fill(rt, "edge", 0f, h - 1f, w, 1f, edge);
                Fill(rt, "edge", 0f, 0f, 1f, h, edge);
                Fill(rt, "edge", w - 1f, 0f, 1f, h, edge);
            }
            var b = rt.gameObject.AddComponent<Button>();
            if (ornate)
            {
                b.transition = Selectable.Transition.SpriteSwap;
                var st = b.spriteState;
                st.pressedSprite = Catalog.Get("ui/ui_button_pressed");
                st.highlightedSprite = Catalog.Get("ui/ui_button_normal");
                b.spriteState = st;
            }
            else
            {
                b.transition = Selectable.Transition.ColorTint;
                var cb = b.colors;
                cb.normalColor = new Color(0.09f, 0.08f, 0.075f, 0.95f);
                cb.highlightedColor = new Color(0.2f, 0.16f, 0.11f, 0.98f);
                cb.selectedColor = cb.normalColor;
                cb.pressedColor = new Color(0.05f, 0.045f, 0.04f, 1f);
                cb.fadeDuration = 0.06f;
                b.colors = cb;
            }
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            if (tab) b.onClick.AddListener(() => Play(UiSound.Tab));
            else b.onClick.AddListener(() => Clicked?.Invoke()); // the GUI's click sound
            rt.gameObject.AddComponent<ButtonSound>().Button = b; // hover tick, and the thud on a disabled button
            if (onClick != null) b.onClick.AddListener(() => onClick());
            Label(rt, text, 0f, 0f, w, h, 12, TextAnchor.MiddleCenter);
            return b;
        }

        // ---------- palette ----------
        public static readonly Color Ink = new Color(0.9f, 0.87f, 0.8f);
        public static readonly Color Dim = new Color(0.58f, 0.55f, 0.5f);
        public static readonly Color Gold = new Color(1f, 0.83f, 0.5f);
        public static readonly Color Good = new Color(0.45f, 0.95f, 0.5f);
        public static readonly Color Bad = new Color(1f, 0.42f, 0.38f);
        public static readonly Color Line = new Color(1f, 0.85f, 0.6f, 0.16f);
        /// <summary>
        /// Critique 11 (NEW three ways, two dot colours on one icon): the one mark for "new here / something to do" — the
        /// HUD menu, the town's name plates, bag cells and the trophy hall all use this dot.
        /// </summary>
        public static readonly Color Dot = new Color(1f, 0.32f, 0.18f, 1f);

        // ---------- procedural pixel shapes (stand-ins until drawn frames exist) ----------

        static readonly System.Collections.Generic.Dictionary<string, UnityEngine.Sprite> _shapes =
            new System.Collections.Generic.Dictionary<string, UnityEngine.Sprite>();

        /// <summary>A soft radial glow (bright centre fading to nothing at the edge, squared falloff): light pools and
        /// rarity glows. A flat disc stretched big read as a brown coin.</summary>
        public static UnityEngine.Sprite Glow(UiKit ui, int size = 64) =>
            Shape("glow" + size, size, (x, y, c) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) / c;
                float a = Mathf.Clamp01(1f - d);
                return a * a;
            }, FilterMode.Bilinear);

        /// <summary>A white disc of <paramref name="size"/> px; <paramref name="ring"/> &gt; 0 hollows it to a ring that
        /// thick, with a faint fill inside. Tinted by the Image colour.</summary>
        public static UnityEngine.Sprite Disc(UiKit ui, int size, int ring) =>
            Shape("disc" + size + "_" + ring, size, (x, y, c) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                if (d > c) return 0f;
                if (ring <= 0) return 1f;
                return d > c - ring ? 1f : 0.18f;
            });

        /// <summary>
        /// 12-02 (전설 획득 연출): <paramref name="count"/> soft rays out of a bright centre, fading to the edge — the light a
        /// legendary turns in front of, on the floor (DropView) and on its card (LootReveal). Turned by its transform.
        /// </summary>
        public static UnityEngine.Sprite Rays(UiKit ui, int size = 64, int count = 10) =>
            Shape("rays" + size + "_" + count, size, (x, y, c) =>
            {
                float dx = x + 0.5f - c, dy = y + 0.5f - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / c;
                if (d >= 1f) return 0f;
                float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(Mathf.Atan2(dy, dx) * count * 0.5f)), 6f); // count bright spokes
                float fall = (1f - d) * (1f - d);
                return Mathf.Clamp01(ray * fall * 1.4f + Mathf.Clamp01(1f - d * 2.5f) * 0.6f);
            }, FilterMode.Bilinear);

        public static UnityEngine.Sprite Diamond(UiKit ui, int size) =>
            Shape("diamond" + size, size, (x, y, c) => Mathf.Abs(x + 0.5f - c) + Mathf.Abs(y + 0.5f - c) <= c ? 1f : 0f);

        /// <summary>A four-point star (keystones).</summary>
        public static UnityEngine.Sprite Star(UiKit ui, int size) =>
            Shape("star" + size, size, (x, y, c) =>
            {
                float dx = Mathf.Abs(x + 0.5f - c) / c, dy = Mathf.Abs(y + 0.5f - c) / c;
                // A diamond pinched in on its sides: |x|^0.5 + |y|^0.5 <= 1.
                return Mathf.Sqrt(dx) + Mathf.Sqrt(dy) <= 1f ? 1f : 0f;
            });

        static UnityEngine.Sprite Shape(string key, int size, Func<int, int, float, float> alpha, FilterMode filter = FilterMode.Point)
        {
            if (_shapes.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = TextureWrapMode.Clamp };
            float c = size / 2f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * alpha(x, y, c)));
            tex.SetPixels32(px);
            tex.Apply();
            s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
            _shapes[key] = s;
            return s;
        }
    }

    /// <summary>Pointer callbacks for a GUI element without writing a MonoBehaviour per use.</summary>
    public sealed class UiPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Action Enter, Exit, LeftClick, RightClick;
        public void OnPointerEnter(PointerEventData e) => Enter?.Invoke();
        public void OnPointerExit(PointerEventData e) => Exit?.Invoke();
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) LeftClick?.Invoke();
            else if (e.button == PointerEventData.InputButton.Right) RightClick?.Invoke();
        }
    }
}
