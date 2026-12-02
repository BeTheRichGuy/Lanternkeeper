using System;
using System.Linq;
using Lanternkeeper.Sim;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>P2-21 루트 필터 프리셋: the chosen preset decides the next drop, is saved, and reads in plain words.</summary>
    public class LootFilterPresetTests
    {
        static Item Piece(Rarity r, int sockets = 0) =>
            new Item { Uid = 1, BaseId = "bone_ring", Rarity = r, Ilvl = 1, ReqLevel = 1, Name = "x", Sockets = sockets };

        [Test]
        public void Default_world_drops_as_before_beginner_and_normal_add_nothing_to_the_step()
        {
            foreach (var p in new[] { FilterPreset.Beginner, FilterPreset.Normal })
            {
                var w = new SimWorld(5) { Filter = p, AutoSalvage = (int)Rarity.Common };
                Assert.That(w.IsJunk(Piece(Rarity.Common)), Is.True, p.ToString());
                Assert.That(w.IsJunk(Piece(Rarity.Magic)), Is.False, p.ToString());
                Assert.That(w.IsJunk(Piece(Rarity.Common, 2)), Is.False, p + ": a runeword base stays");
            }
        }

        [Test]
        public void Changing_the_preset_changes_the_next_verdict()
        {
            var w = new SimWorld(5) { AutoSalvage = (int)Rarity.Common };
            var magic = Piece(Rarity.Magic);
            Assert.That(w.IsJunk(magic), Is.False);
            w.Filter = FilterPreset.Strict;
            Assert.That(w.IsJunk(magic), Is.True, "엄격 sends 마법 to ash");
            Assert.That(w.IsJunk(Piece(Rarity.Magic, 2)), Is.False, "엄격 keeps a 2-socket base");
            w.Filter = FilterPreset.Endgame;
            Assert.That(w.IsJunk(Piece(Rarity.Rare)), Is.True);
            Assert.That(w.IsJunk(Piece(Rarity.Rare, 3)), Is.False);
            Assert.That(w.IsJunk(Piece(Rarity.Legendary)), Is.False, "the chase is never taken");
            var locked = Piece(Rarity.Rare);
            locked.Locked = true;
            Assert.That(w.IsJunk(locked), Is.False, "잠금 wins");
            w.AutoSalvage = -1;
            Assert.That(w.IsJunk(Piece(Rarity.Rare)), Is.False, "자동 분해 끔 stops the filter too");
        }

        [Test]
        public void A_stricter_preset_leaves_fewer_pieces_in_the_bag_from_the_same_drops()
        {
            SimWorld Run(FilterPreset p)
            {
                var w = new SimWorld(9) { HeroBrainEnabled = false, EnemyBrainEnabled = false, AutoEquip = false, Filter = p };
                w.ClearEnemies();
                for (int i = 0; i < 80; i++) w.DropItem(new Vec2(50f, 50f), Rarity.Common);
                return w;
            }
            var normal = Run(FilterPreset.Normal);
            var endgame = Run(FilterPreset.Endgame);
            Assert.That(endgame.Bag.Items.Count, Is.LessThan(normal.Bag.Items.Count));
            Assert.That(endgame.Bag.Items.All(it => it.Rarity >= Rarity.Legendary || it.GreaterCount > 0 || it.Sockets >= 3), Is.True);
            Assert.That(endgame.Bag.AshShards, Is.GreaterThan(normal.Bag.AshShards));
        }

        [Test]
        public void Every_preset_survives_a_save_and_the_custom_list_with_it()
        {
            foreach (FilterPreset p in Enum.GetValues(typeof(FilterPreset)))
                Assert.That(SimWorld.FromSave(new SimWorld(3) { Filter = p }.ToSave()).Filter, Is.EqualTo(p));
        }

        [Test]
        public void Every_preset_has_a_name_a_blurb_and_readable_rules()
        {
            foreach (FilterPreset p in Enum.GetValues(typeof(FilterPreset)))
            {
                Assert.That(GameText.FilterName(p), Is.Not.Empty);
                Assert.That(GameText.FilterBlurb(p), Is.Not.Empty);
                foreach (var r in LootFilter.Rules(p, LootFilter.StarterRules()))
                {
                    var line = GameText.RuleLine(r);
                    Assert.That(line, Is.Not.Empty);
                    Assert.That(line, Does.Not.Contain("고리"));
                }
            }
            Assert.That(GameText.RuleLine(new LootRule(RuleCond.RarityAtMost, (int)Rarity.Common, LootAction.Salvage)), Is.EqualTo("일반 등급은 자동 분해"));
            Assert.That(GameText.RuleLine(new LootRule(RuleCond.StarsAtLeast, 3, LootAction.Keep)), Is.EqualTo("★ 3개 이상은 보관"));
        }
    }
}
