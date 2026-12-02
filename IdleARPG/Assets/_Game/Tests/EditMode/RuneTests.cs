using System.Collections.Generic;
using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>GDD §8.7 sockets, runes and runewords.</summary>
    public class RuneTests
    {
        static Item Socketed(int sockets) =>
            new Item { Uid = 9000 + sockets, BaseId = "rusted_greatsword", Rarity = Rarity.Rare, Ilvl = 5, ReqLevel = 1, Name = "socketed", Sockets = sockets };

        [Test]
        public void Runewords_need_the_right_runes_in_the_right_order()
        {
            Assert.That(Runes.Match(new List<int> { (int)Rune.Ash, (int)Rune.Frost, (int)Rune.Thunder })?.Id, Is.EqualTo("rw_cycle"));
            Assert.That(Runes.Match(new List<int> { (int)Rune.Thunder, (int)Rune.Frost, (int)Rune.Ash }), Is.Null);
            Assert.That(Runes.Match(new List<int> { (int)Rune.Ash }), Is.Null);
        }

        [Test]
        public void Runes_add_their_stat_to_the_item()
        {
            var it = Socketed(2);
            it.RuneSlots.Add((int)Rune.Bone);
            // 11-25 룬 등급: 뼈 is rank 11 of 12, 전설: 15 × (1 + 0.06 × 10) × 1.15
            Assert.That(it.Sum(Stat.MaxHp), Is.EqualTo(15f * 1.6f * 1.15f).Within(1e-3f));
        }

        [Test]
        public void A_rune_goes_into_a_free_socket_by_hand_and_stops_when_full()
        {
            var w = new SimWorld(92) { HeroBrainEnabled = false, EnemyBrainEnabled = false };
            var helm = Socketed(1);
            w.Bag.RuneCounts[(int)Rune.Bone] = 2;
            Assert.That(w.SocketRune(helm, Rune.Bone), Is.True);
            Assert.That(helm.RuneSlots, Is.EqualTo(new[] { (int)Rune.Bone }));
            Assert.That(w.Bag.RuneCounts[(int)Rune.Bone], Is.EqualTo(1));
            Assert.That(w.SocketRune(helm, Rune.Bone), Is.False, "one socket, already filled");
            Assert.That(w.SocketRune(Socketed(2), Rune.Ash), Is.False, "no ash rune in the hoard");
            Assert.That(w.Bag.RuneCounts[(int)Rune.Bone], Is.EqualTo(1));
        }

        [Test]
        public void Auto_socketing_completes_a_runeword_and_its_effect_turns_on()
        {
            var w = new SimWorld(91) { HeroBrainEnabled = false, EnemyBrainEnabled = false };
            var sword = Socketed(3);
            w.Hero.Gear.Equip(sword, EquipSpot.Weapon);
            HeroStats.Recompute(w.Hero);
            float dr0 = w.Hero.Derived.DamageReduction;
            w.GainRune(Rune.Bone, w.Hero.Pos);
            w.GainRune(Rune.Oath, w.Hero.Pos);
            Assert.That(sword.RuneSlots.Count, Is.EqualTo(0), "never a partial fill");
            w.GainRune(Rune.Bone, w.Hero.Pos);
            Assert.That(sword.Runeword?.Id, Is.EqualTo("rw_bonecitadel"));
            Assert.That(w.Bag.RuneCounts.Sum(), Is.EqualTo(0));
            Assert.That(w.Events.Any(e => e.Type == SimEventType.Runeword), Is.True);
            // +10% before the melee guard, which multiplies on top (the default hero is melee).
            Assert.That(w.Hero.Derived.DamageReduction, Is.GreaterThanOrEqualTo(dr0 + 0.1f * (1f - HeroStats.MeleeGuardPct / 100f) - 1e-4f));
        }

        [Test]
        public void Lanternkeeper_runeword_adds_a_chain_hop()
        {
            var w = new SimWorld(92) { HeroBrainEnabled = false };
            int cap0 = w.EffectiveChainCap;
            var sword = Socketed(3);
            sword.RuneSlots.AddRange(new[] { (int)Rune.Lantern, (int)Rune.Oath, (int)Rune.Lantern });
            w.Hero.Gear.Equip(sword, EquipSpot.Weapon);
            HeroStats.Recompute(w.Hero);
            Assert.That(w.EffectiveChainCap, Is.EqualTo(cap0 + 1));
        }

        [Test]
        public void Some_gear_rolls_sockets()
        {
            var rng = new SimRng(3);
            int socketed = 0;
            for (int i = 0; i < 400; i++) if (ItemGen.Roll(rng, i, 10, Rarity.Rare).Sockets > 0) socketed++;
            Assert.That(socketed, Is.GreaterThan(20));
        }

        [Test]
        public void Runes_and_sockets_survive_a_save()
        {
            var w = new SimWorld(93) { HeroBrainEnabled = false };
            var sword = Socketed(2);
            sword.RuneSlots.AddRange(new[] { (int)Rune.Ash, (int)Rune.Ash });
            w.Hero.Gear.Equip(sword, EquipSpot.Weapon);
            w.Bag.RuneCounts[(int)Rune.Star] = 3;
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            var b = SimWorld.FromSave(d);
            Assert.That(b.Hero.Gear[EquipSpot.Weapon].Runeword?.Id, Is.EqualTo("rw_firering"));
            Assert.That(b.Bag.RuneCounts[(int)Rune.Star], Is.EqualTo(3));
        }

        // ---------- 11-25 룬 등급 (docs/design/1125_sockets_runes.md §1) ----------

        [Test]
        public void Twelve_runes_are_four_grades_of_three_in_rank_order()
        {
            var want = new[] { 0, 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4 };
            for (int i = 0; i < Runes.Count; i++)
            {
                Assert.That(Runes.Rank((Rune)i), Is.EqualTo(i), ((Rune)i).ToString());
                Assert.That(Runes.Grade((Rune)i), Is.EqualTo(want[i]), ((Rune)i).ToString());
            }
            Assert.That(new[] { Runes.GradeName(1), Runes.GradeName(2), Runes.GradeName(3), Runes.GradeName(4) }, Is.EqualTo(new[] { "일반", "고급", "희귀", "전설" }));
            for (int g = 1; g <= Runes.Grades; g++)
                Assert.That(ItemStyle.RuneGradeColor(g), Is.Not.EqualTo(ItemStyle.RuneGradeColor(g == 4 ? 1 : g + 1)));
        }

        [Test]
        public void A_rune_is_worth_its_own_value_times_its_rank_and_grade_step()
        {
            Assert.That(Runes.Scale(Rune.None), Is.EqualTo(0f));
            Assert.That(Runes.Scale(Rune.Ash), Is.EqualTo(1f));
            Assert.That(Runes.Scale(Rune.Thunder), Is.EqualTo(1.12f).Within(1e-5f));
            Assert.That(Runes.Scale(Rune.Rot), Is.EqualTo(1.18f * 1.05f).Within(1e-5f));
            Assert.That(Runes.Scale(Rune.Oath), Is.EqualTo(1.36f * 1.10f).Within(1e-5f));
            Assert.That(Runes.Scale(Rune.Gate), Is.EqualTo(1.66f * 1.15f).Within(1e-5f), "문 about ×1.9");
            float last = 0f;
            for (int i = 1; i < Runes.Count; i++)
            {
                var r = (Rune)i;
                Assert.That(Runes.Scale(r), Is.GreaterThan(last), "every rank is worth more than the one under it: " + r);
                last = Runes.Scale(r);
                var (stat, value) = Runes.StatOf(r);
                var (stat0, value0) = Runes.BaseStatOf(r);
                Assert.That(stat, Is.EqualTo(stat0));
                Assert.That(value, Is.EqualTo(value0 * Runes.Scale(r)).Within(1e-5f));
            }
        }

        [Test]
        public void The_altar_upgrade_crosses_a_grade_only_at_the_three_lines()
        {
            var crossing = new List<Rune>();
            for (int i = 1; i < Runes.Count - 1; i++)
                if (Runes.Grade((Rune)i + 1) > Runes.Grade((Rune)i)) crossing.Add((Rune)i);
            Assert.That(crossing, Is.EqualTo(new[] { Rune.Thunder, Rune.Lantern, Rune.Star }));

            var w = new SimWorld(94) { HeroBrainEnabled = false, EnemyBrainEnabled = false };
            w.CampUnlocked = true;
            w.Bag.AshShards = 100;
            w.Bag.RuneCounts[(int)Rune.Thunder] = 3;
            Assert.That(w.TransmuteFrom, Is.EqualTo(Rune.Thunder));
            Assert.That(w.TransmuteRune(), Is.True);
            Assert.That(w.Bag.RuneCounts[(int)Rune.Rot], Is.EqualTo(1), "천둥 ×3 → 부패: 일반 → 고급");
            Assert.That(Runes.Grade(Rune.Rot), Is.EqualTo(Runes.Grade(Rune.Thunder) + 1));
        }

        [Test]
        public void Old_saved_rune_numbers_read_as_the_same_runes_and_grades()
        {
            // A piece saved before grades: its runes are the same plain numbers (1 잿 … 12 문).
            var it = UnityEngine.JsonUtility.FromJson<Item>("{\"Uid\":5,\"BaseId\":\"rusted_greatsword\",\"Rarity\":2,\"Sockets\":3,\"RuneSlots\":[1,2,3]}");
            Assert.That(it.Runeword?.Id, Is.EqualTo("rw_cycle"));
            Assert.That(it.RuneSlots.Select(r => Runes.Grade((Rune)r)), Is.EqualTo(new[] { 1, 1, 1 }));
            Assert.That(it.Sum(Stat.EmberPct), Is.EqualTo(5f).Within(1e-4f), "잿 is rank 1: its old value");
            Assert.That(it.Sum(Stat.ShockPct), Is.EqualTo(5f * 1.12f).Within(1e-4f));

            var w = new SimWorld(95) { HeroBrainEnabled = false };
            var helm = Socketed(2);
            helm.RuneSlots.AddRange(new[] { 12, 10 }); // 문, 바람
            w.Hero.Gear.Equip(helm, EquipSpot.Weapon);
            w.Bag.RuneCounts[11] = 4; // 뼈
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            var b = SimWorld.FromSave(d);
            var back = b.Hero.Gear[EquipSpot.Weapon];
            Assert.That(back.RuneSlots, Is.EqualTo(new[] { (int)Rune.Gate, (int)Rune.Wind }));
            Assert.That(back.RuneSlots.Select(r => Runes.Grade((Rune)r)), Is.EqualTo(new[] { 4, 4 }));
            Assert.That(b.Bag.RuneCounts[(int)Rune.Bone], Is.EqualTo(4));
        }
    }
}
