using System.Collections.Generic;
using System.Linq;
using Lanternkeeper.Sim;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>UX plan B6 ① (자동 분배 기록) and F5 (추천 배치 소개 · 공명이 나는 기본 배치).</summary>
    public class TreeAutoLogPresetTests
    {
        [Test]
        public void Auto_log_records_each_new_pick_in_order()
        {
            var w = new SimWorld(5, "ashknight");
            w.Hero.Level = 2;
            w.RefreshRing();
            w.TreeAutoLog.Clear();
            w.Hero.Level = 3;
            w.RefreshRing();
            Assert.That(w.TreeAutoLog, Is.EqualTo(new[] { "p:2:0" }), "Lv3's one point, and only it");

            // Each pass drops what the regrown tree gave back and appends what it added, in the tree's order.
            var expected = new List<string>(w.TreeAutoLog);
            for (int lv = 4; lv <= 6; lv++)
            {
                var prev = new HashSet<string>(w.Hero.TreeNodes);
                w.Hero.Level = lv;
                w.RefreshRing();
                expected.RemoveAll(id => !w.Hero.TreeNodes.Contains(id));
                foreach (var id in w.Hero.TreeOrder) if (!prev.Contains(id)) expected.Add(id);
            }
            Assert.That(expected.Distinct().Count(), Is.EqualTo(expected.Count), "a node is listed once");
            if (expected.Count > SkillTree.AutoLogCap) expected.RemoveRange(0, expected.Count - SkillTree.AutoLogCap);
            Assert.That(w.TreeAutoLog, Is.EqualTo(expected));
        }

        [Test]
        public void Auto_log_keeps_only_the_last_ten()
        {
            var w = new SimWorld(5, "starseer");
            for (int lv = 2; lv <= 40; lv++)
            {
                w.Hero.Level = lv;
                w.RefreshRing();
                Assert.That(w.TreeAutoLog.Count, Is.LessThanOrEqualTo(SkillTree.AutoLogCap), "Lv" + lv);
            }
            Assert.That(w.TreeAutoLog.Count, Is.EqualTo(SkillTree.AutoLogCap));
            // The newest pick is last, and every logged id is a node the tree holds.
            foreach (var id in w.TreeAutoLog) Assert.That(w.Hero.TreeNodes, Does.Contain(id));
        }

        [Test]
        public void Auto_log_stays_quiet_in_hand_mode_and_changes_nothing()
        {
            var a = new SimWorld(5, "windhunter");
            var b = new SimWorld(5, "windhunter");
            a.Hero.Level = b.Hero.Level = 20;
            a.RefreshRing();
            SkillTree.AutoAllocate(b.Hero, new[] { "chain_arrow", "gale_volley" });            // no log
            var log = new List<string>();
            var c = new SimWorld(5, "windhunter"); c.Hero.Level = 20;
            SkillTree.AutoAllocate(c.Hero, new[] { "chain_arrow", "gale_volley" }, log);      // with a log
            Assert.That(c.Hero.TreeOrder, Is.EqualTo(b.Hero.TreeOrder), "the log only watches");

            a.SetTreeAuto(false);
            int before = a.TreeAutoLog.Count;
            a.Hero.Level = 25;
            a.RefreshRing();
            Assert.That(a.TreeAutoLog.Count, Is.EqualTo(before), "hand mode logs nothing");
        }

        [TestCase("ashknight")]
        [TestCase("oathknight")]
        [TestCase("windhunter")]
        [TestCase("starseer")]
        public void Every_class_has_a_set_that_sets_off_a_resonance_and_starts_on_one(string cls)
        {
            var presets = SkillBook.PresetsFor(cls);
            Assert.That(Enumerable.Range(0, presets.Length).Any(i => SkillBook.ForwardResonances(cls, i) > 0), Is.True, cls);
            int def = SkillBook.DefaultPreset(cls);
            Assert.That(SkillBook.ForwardResonances(cls, def), Is.GreaterThan(0), cls + " default 「" + presets[def].Name + "」");
            foreach (var p in presets) Assert.That(p.Blurb, Is.Not.Null.And.Not.Empty, cls + " 「" + p.Name + "」 has no blurb");
        }

        [TestCase("ashknight")]
        [TestCase("oathknight")]
        [TestCase("windhunter")]
        [TestCase("starseer")]
        public void A_new_hero_starts_on_the_default_set(string cls)
        {
            var w = new SimWorld(5, cls);
            Assert.That(w.Hero.Preset, Is.EqualTo(SkillBook.DefaultPreset(cls)));
            Assert.That(w.Hero.UseCustomRing, Is.False);
        }

        [Test]
        public void Undo_puts_back_the_players_own_ring()
        {
            var w = new SimWorld(5, "ashknight");
            w.Hero.Level = 12;
            w.RefreshRing();
            w.SetCustomSkill(0, "ember_whirl");
            var mine = w.Hero.CustomSkills.ToArray();
            var glyphs = w.Hero.CustomSigils.ToArray();
            int preset = w.Hero.Preset;

            w.ChoosePreset((preset + 1) % SkillBook.PresetsFor("ashknight").Length);
            Assert.That(w.Hero.UseCustomRing, Is.False);
            Assert.That(w.CanUndoPreset, Is.True);
            w.UndoPreset();
            Assert.That(w.Hero.UseCustomRing, Is.True);
            Assert.That(w.Hero.Preset, Is.EqualTo(preset));
            Assert.That(w.Hero.CustomSkills, Is.EqualTo(mine));
            Assert.That(w.Hero.CustomSigils, Is.EqualTo(glyphs));
            Assert.That(w.CanUndoPreset, Is.False, "one step back only");

            w.ChoosePreset(preset);
            w.ChoosePreset(preset); // the set already in use: nothing to take back
            Assert.That(w.CanUndoPreset, Is.True, "the first pick (from the custom ring) is still the one to undo");
        }

        [Test]
        public void Resonance_count_follows_the_ring_order()
        {
            // 파쇄 순환: 잿불 베기 → 서리 낙인 (파쇄) → 폭풍 가르기 (과부하) → 휠윈드 → back: 2 forward links.
            Assert.That(SkillBook.ForwardResonances("ashknight", 1), Is.EqualTo(2));
            // 휠윈드: four 잿불 skills, none.
            Assert.That(SkillBook.ForwardResonances("ashknight", 0), Is.EqualTo(0));
        }
    }
}
