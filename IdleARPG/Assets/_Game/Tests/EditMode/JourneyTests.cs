using System.IO;
using System.Linq;
using Lanternkeeper.View;
using NUnit.Framework;
using UnityEngine;

namespace Lanternkeeper.Tests
{
    /// <summary>12-01 처음부터 끝까지 (docs/specs/2026-12-01-full-journey.md): credits, licences, the story's lines, volume.</summary>
    public class JourneyTests
    {
        [Test]
        public void Every_shipped_font_licence_has_a_credits_line()
        {
            string dir = Path.Combine(Application.dataPath, "_Game", "Resources", "Fonts");
            var credits = string.Join("\n", Credits.Lines("v").Select(l => l.text ?? ""));
            var files = Directory.GetFiles(dir, "*-OFL.txt");
            Assert.That(files.Length, Is.GreaterThan(0));
            foreach (var f in files)
            {
                // "GowunBatang-OFL.txt" → "Gowun Batang"
                string stem = Path.GetFileName(f).Replace("-OFL.txt", "");
                string spaced = System.Text.RegularExpressions.Regex.Replace(stem, "(?<=[a-z])(?=[A-Z])", " ");
                Assert.That(credits, Does.Contain(spaced), "no credits line for " + stem);
            }
            Assert.That(credits, Does.Contain("Open Font License"));
        }

        [Test]
        public void Credits_disclose_the_ai_tools_and_show_the_version()
        {
            var credits = string.Join("\n", Credits.Lines("v9.9.9").Select(l => l.text ?? ""));
            Assert.That(credits, Does.Contain("PixelLab"));
            Assert.That(credits, Does.Contain("AI 사용 안내"));
            Assert.That(credits, Does.Contain("v9.9.9"));
        }

        [Test]
        public void The_story_lines_are_short_enough_for_one_line_each()
        {
            foreach (var set in new[] { StoryText.Opening, StoryText.ActEnd, StoryText.Last })
            {
                Assert.That(set.Length, Is.InRange(3, 5));
                foreach (var line in set) Assert.That(line.Length, Is.LessThanOrEqualTo(60), line);
            }
        }

        [Test]
        public void A_volume_steps_by_tenths_and_wraps_from_full_to_off()
        {
            bool saved = GameBootstrap.NoSaves;
            var listener = SystemSettings.SoundChanged;
            GameBootstrap.NoSaves = true; // the editor's own prefs stay as they are
            SystemSettings.SoundChanged = null; // another test's sound may be gone
            try
            {
                float start = SystemSettings.Volume(SystemSettings.Music);
                int steps = 0;
                while (SystemSettings.Volume(SystemSettings.Music) < 1f && steps < 11) { SystemSettings.StepVolume(SystemSettings.Music); steps++; }
                Assert.That(SystemSettings.VolumeName(SystemSettings.Music), Is.EqualTo("100%"));
                SystemSettings.StepVolume(SystemSettings.Music);
                Assert.That(SystemSettings.Volume(SystemSettings.Music), Is.EqualTo(0f));
                Assert.That(SystemSettings.VolumeName(SystemSettings.Music), Is.EqualTo("끄기"));
                SystemSettings.StepVolume(SystemSettings.Music);
                Assert.That(SystemSettings.Volume(SystemSettings.Music), Is.EqualTo(0.1f).Within(1e-5));
                // back to where it was
                for (int i = 0; i < 11 && Mathf.Abs(SystemSettings.Volume(SystemSettings.Music) - start) > 1e-4f; i++) SystemSettings.StepVolume(SystemSettings.Music);
            }
            finally { GameBootstrap.NoSaves = saved; SystemSettings.SoundChanged = listener; }
        }
    }
}
