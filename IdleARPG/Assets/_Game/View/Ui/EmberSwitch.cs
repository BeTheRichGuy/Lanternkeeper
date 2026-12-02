using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 12-02 시스템 화면 다듬기: the on/off switch shared by 설정 and 시스템. It was a phone's green pill; now an ember
    /// that is lit (amber track, bone knob on the right, "켬") or cold (soot track, ash knob on the left, "끔"), so the state
    /// reads from the word as well as the colour (colour-blind players, and the Deck's small screen).
    /// </summary>
    public static class EmberSwitch
    {
        static readonly Color TrackOn = new Color(0.86f, 0.46f, 0.16f), TrackOff = new Color(0.15f, 0.13f, 0.12f);
        static readonly Color KnobOn = new Color(1f, 0.9f, 0.7f), KnobOff = new Color(0.45f, 0.42f, 0.39f);
        static readonly Color WordOn = new Color(1f, 0.78f, 0.45f), WordOff = new Color(0.5f, 0.47f, 0.43f);

        /// <summary>Track, knob and the state word, right-aligned in a row <paramref name="rowW"/> wide and <paramref name="rowH"/> tall.</summary>
        public static (Image track, Image knob, Text word) Build(UiKit ui, Transform row, float rowW, float rowH)
        {
            var track = UiKit.Fill(row, "track", rowW - 50f, (rowH - 12f) / 2f, 34f, 12f, Color.white);
            track.sprite = SettingsPanel.Pill(ui);
            track.type = Image.Type.Sliced;
            var knob = UiKit.Fill(row, "knob", 0f, 3f, 16f, 16f, Color.white);
            knob.sprite = UiKit.Disc(ui, 16, 0);
            var word = UiKit.Label(row, "", rowW - 50f - 64f, -1f, 58f, rowH, 12, TextAnchor.MiddleRight, WordOff);
            return (track, knob, word);
        }

        public static void Set(Image track, Image knob, Text word, bool on, float rowW, float rowH)
        {
            track.color = on ? TrackOn : TrackOff;
            knob.rectTransform.anchoredPosition = new Vector2(rowW - 50f + (on ? 18f : -2f), -(rowH - 16f) / 2f);
            knob.color = on ? KnobOn : KnobOff;
            if (word == null) return;
            word.text = on ? "켬" : "끔";
            word.color = on ? WordOn : WordOff;
        }
    }
}
