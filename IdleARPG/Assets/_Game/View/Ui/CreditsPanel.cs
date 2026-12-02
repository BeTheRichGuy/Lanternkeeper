using System;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-01 크레딧 (docs/specs/2026-12-01-full-journey.md §2): who made the game, the tools and the AI disclosure (GDD §17.4),
    /// the fonts and their licence, the version. Opened from the title and the game menu, and played after the story's ends.
    /// It rolls up slowly over a dark veil; the wheel moves it, Esc, a right click or 닫기 closes it.
    /// </summary>
    public static class Credits
    {
        /// <summary>(text, size, colour) from the top; a null text is a gap. Font names match the files in Resources/Fonts.</summary>
        public static (string text, int size, Color color)[] Lines(string version) => new (string, int, Color)[]
        {
            (Title, 34, UiKit.Gold),
            (null, 0, default),
            ("제작", 12, UiKit.Dim),
            ("Heeseung Goh", 16, UiKit.Ink),
            (null, 0, default),
            ("기획 · 개발 · 아트 디렉션", 12, UiKit.Dim),
            ("Heeseung Goh", 14, UiKit.Ink),
            (null, 0, default),
            ("개발 도움", 12, UiKit.Dim),
            ("Claude (Anthropic)", 14, UiKit.Ink),
            (null, 0, default),
            ("그림 · 효과 · 소리", 12, UiKit.Dim),
            ("PixelLab으로 생성하고 Aseprite로 손질", 14, UiKit.Ink),
            (null, 0, default),
            // 12-02: the free sound libraries (Resources/Audio/CREDITS.md). CC BY 4.0 asks for the author, the licence and
            // whether it was changed; the CC0 ones need nothing but get a line anyway.
            ("효과음 라이브러리", 12, UiKit.Dim),
            ("Fantasy SFX Pack Vol 1 — JC Sounds (CC BY 4.0)", 12, UiKit.Ink),
            ("8 Magic Attacks — leohpaz (CC BY 4.0)", 12, UiKit.Ink),
            ("Impact Sounds · RPG Audio — Kenney (CC0)", 12, UiKit.Ink),
            ("RPG Sound Pack — artisticdude (CC0)", 12, UiKit.Ink),
            ("길이와 음량을 다듬어 사용 · creativecommons.org/licenses/by/4.0", 12, UiKit.Dim),
            (null, 0, default),
            ("엔진", 12, UiKit.Dim),
            ("Unity", 14, UiKit.Ink),
            (null, 0, default),
            ("글꼴", 12, UiKit.Dim),
            ("Galmuri — Copyright (c) 2019–2025 Lee Minseo", 12, UiKit.Ink),
            ("Gowun Batang — Copyright 2021 The Gowun Batang Project Authors", 12, UiKit.Ink),
            ("Gowun Dodum — Copyright 2021 The Gowun Dodum Project Authors", 12, UiKit.Ink),
            ("Nanum Myeongjo — Copyright (c) 2010, NHN Corporation", 12, UiKit.Ink),
            ("Fusion Pixel Font — Copyright (c) 2022, TakWolf", 12, UiKit.Ink),
            ("Ark Pixel Font — Copyright (c) 2021, TakWolf", 12, UiKit.Ink),
            ("Cubic11 — Copyright (c) 2005 M+ FONTS PROJECT, (C) 2002-2004 COZ", 12, UiKit.Ink),
            ("SIL Open Font License 1.1 · 전문은 게임 폴더의 Licenses", 12, UiKit.Dim),
            (null, 0, default),
            ("AI 사용 안내", 12, UiKit.Dim),
            ("이 게임의 그림·효과와 소리 일부는 생성형 AI(PixelLab)로 만든 뒤 손으로 다듬었고,", 12, UiKit.Ink),
            ("코드와 문장 일부는 AI(Claude)의 도움을 받아 썼습니다. 게임 안에서 AI가 새로 만드는 것은 없습니다.", 12, UiKit.Ink),
            (null, 0, default),
            (null, 0, default),
            ("모든 등불지기에게. 플레이해 주셔서 고맙습니다.", 14, UiKit.Gold),
            (null, 0, default),
            (version, 12, UiKit.Dim),
        };

        /// <summary>"v0.9.0" or "v0.9.0 · 데모".</summary>
        public static string Version => "v" + Application.version + (Edition.Demo ? " · 데모" : "");

        /// <summary>12-01 (희승): the game's name, the same in every language.</summary>
        public const string Title = "Emberlast";
    }

    public sealed class CreditsPanel
    {
        const float ColW = 760f, ViewH = 560f, Speed = 26f; // UI px per second
        readonly RectTransform _veil, _content;
        readonly float _height;
        float _y, _hold;
        Action _onClosed;
        public bool Visible { get; private set; }

        public CreditsPanel(UiKit ui)
        {
            _veil = UiKit.Rect(ui.Root, "Credits", 0f, 0f, 0f, 0f);
            _veil.anchorMin = Vector2.zero; _veil.anchorMax = Vector2.one;
            _veil.offsetMin = _veil.offsetMax = Vector2.zero;
            _veil.gameObject.AddComponent<Image>().color = new Color(0.01f, 0.008f, 0.015f, 1f); // opaque: the title showed through
            _veil.gameObject.AddComponent<UiPointer>().RightClick += Close;
            // The rolling column, clipped to the screen's middle band.
            var view = UiKit.Centered(_veil, "credits view", ColW, ViewH);
            view.gameObject.AddComponent<RectMask2D>();
            _content = UiKit.Rect(view, "credits roll", 0f, 0f, ColW, 10f);
            float y = 0f;
            foreach (var (text, size, color) in Credits.Lines(Credits.Version))
            {
                if (text == null) { y += 18f; continue; }
                float h = size + 10f;
                UiKit.Label(_content, text, 0f, y, ColW, h, size, TextAnchor.UpperCenter, color, title: size >= 16);
                y += h;
            }
            _height = y;
            _content.sizeDelta = new Vector2(ColW, _height);
            var close = ui.Button(_veil, "닫기", 0f, 0f, 120f, 32f, Close);
            var cr = (RectTransform)close.transform;
            cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(0.5f, 0f);
            cr.anchoredPosition = new Vector2(0f, 24f);
            _veil.gameObject.SetActive(false);
        }

        /// <summary>Starts the roll from below the view; <paramref name="onClosed"/> runs once when it is closed.</summary>
        public void Open(Action onClosed = null)
        {
            _onClosed = onClosed;
            _y = -ViewH; // the first line rises from the bottom edge
            _hold = 0f;
            Visible = true;
            _veil.gameObject.SetActive(true);
            _veil.SetAsLastSibling();
            Place();
        }

        public void Close()
        {
            if (!Visible) return;
            Visible = false;
            _veil.gameObject.SetActive(false);
            var done = _onClosed;
            _onClosed = null;
            done?.Invoke();
        }

        /// <summary>Each frame while open: rolls, and takes the wheel (one notch about three lines).</summary>
        public void Update(float dt, float wheel)
        {
            if (!Visible) return;
            float end = Mathf.Max(0f, _height - ViewH / 2f); // stops with the last lines in the middle of the view
            _y = Mathf.Clamp(_y + Speed * dt - wheel * 0.5f, -ViewH, end);
            if (_y >= end) _hold += dt;
            Place();
        }

        /// <summary>True once the roll has stood at its end for a moment (an ending's roll may then close by itself).</summary>
        public bool Finished => _hold > 6f;

        void Place() => _content.anchoredPosition = new Vector2(0f, _y);
    }
}
