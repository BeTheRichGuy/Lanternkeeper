using System;
using System.Collections.Generic;
using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// 11-25 엔드게임 장비 (docs/design/1125_endgame_gear.md §1–4): 유물·신화 only from the 악몽 던전 clear chest, the chest's
    /// chances by tier, the nemesis first clears, the account's pity, 신화 조각 and the altar, ★ ×3.5 and its chances by tier,
    /// and the blacksmith's 강화 +10 (chances with a fixed seed, 장인의 기운, costs, the runs, the old 명품화 on load).
    /// </summary>
    public class EndgameGearTests
    {
        static readonly string[] Classes = { "ashknight", "oathknight", "windhunter", "starseer" };

        static SimWorld Smith(string cls = "ashknight", Rarity rarity = Rarity.Rare)
        {
            var w = new SimWorld(77, cls) { HeroBrainEnabled = false, EnemyBrainEnabled = false };
            w.CampUnlocked = true;
            w.Bag.AshShards = 10000000;
            w.Bag.LanternOil = 1000000;
            var it = ItemGen.Roll(new SimRng(5), 9000, 60, rarity, Slot.Weapon, 0f, cls);
            it.ReqLevel = 1;
            w.Hero.Gear.Equip(it, EquipSpot.Weapon);
            HeroStats.Recompute(w.Hero);
            return w;
        }

        // ---------- only in the 악몽 던전 ----------

        [Test]
        public void The_campaign_never_rolls_a_relic_or_a_mythic()
        {
            var rng = new SimRng(1);
            for (int i = 0; i < 200000; i++)
                Assert.That(ItemGen.RollRarity(rng, 100, 1000f), Is.LessThan(Rarity.Relic));
            // A late hero hunting act VI, with the act boss's shower and every chest kind of drop.
            var w = new SimWorld(3, "windhunter");
            w.ApplyLatePreview();
            w.GoToFloor(SimWorld.ActLength * 5 + 4);
            foreach (var min in new[] { Rarity.Common, Rarity.Rare, Rarity.Legendary })
                for (int i = 0; i < 1500; i++)
                    Assert.That(w.DropItem(w.Hero.Pos, min).Rarity, Is.LessThan(Rarity.Relic));
            for (int t = 0; t < 6000; t++)
            {
                w.Tick();
                foreach (var ev in w.Events)
                    if (ev.Type == SimEventType.Drop && ev.Item != null) Assert.That(ev.Item.Rarity, Is.LessThan(Rarity.Relic), "campaign drop");
            }
            Assert.That(w.Bag.Items.Any(it => it.Rarity >= Rarity.Relic || it.FromNightmare), Is.False);
        }

        [Test]
        public void A_drop_inside_the_dungeon_is_nightmare_made_with_the_tiers_star_chance()
        {
            var lead = new SimWorld(4, "oathknight");
            lead.ApplyLatePreview();
            var run = SimWorld.StartNightmare(lead.ToSave(), null, 60, 9);
            var w = run.World;
            int stars = 0, lines = 0;
            for (int i = 0; i < 400; i++)
            {
                var it = w.DropItem(w.Hero.Pos, Rarity.Rare);
                Assert.That(it.FromNightmare, Is.True);
                Assert.That(it.Rarity, Is.LessThan(Rarity.Relic), "relics and mythics come from the clear chest only");
                if (it.Rarity == Rarity.Unique) continue;
                lines += it.Affixes.Count;
                stars += it.GreaterCount;
            }
            Assert.That(stars / (float)lines, Is.EqualTo(Nightmare.StarChance(60, Rarity.Rare)).Within(0.035f));
        }

        // ---------- the chest by tier (§2) ----------

        [Test]
        public void Chest_chances_follow_the_tier_table_and_keep_rising()
        {
            var tiers = new[] { 1, 10, 25, 50, 75, 100 };
            var relic = new[] { 0.01f, 0.039f, 0.088f, 0.169f, 0.244f, 0.30f };
            var mythic = new[] { 0.001f, 0.005f, 0.012f, 0.025f, 0.038f, 0.05f };
            for (int i = 0; i < tiers.Length; i++)
            {
                Assert.That(Nightmare.RelicChance(tiers[i]), Is.EqualTo(relic[i]).Within(1e-5f), "relic t" + tiers[i]);
                Assert.That(Nightmare.MythicChance(tiers[i]), Is.EqualTo(mythic[i]).Within(1e-5f), "mythic t" + tiers[i]);
            }
            for (int t = 2; t <= Nightmare.MaxTier; t++)
            {
                Assert.That(Nightmare.RelicChance(t), Is.GreaterThan(Nightmare.RelicChance(t - 1)), "relic rises at " + t);
                Assert.That(Nightmare.MythicChance(t), Is.GreaterThan(Nightmare.MythicChance(t - 1)), "mythic rises at " + t);
            }
        }

        static NightmareResult Chest(SimRng rng, int tier, int members, NightmareRecord rec, string cls = "starseer")
        {
            var r = new NightmareResult();
            int uid = 1;
            Nightmare.RollChest(rng, ref uid, tier, members, rec, cls, r);
            return r;
        }

        /// <summary>A record past every nemesis first clear, so only the per-member rolls are counted.</summary>
        static NightmareRecord Seasoned() => new NightmareRecord { GearFirstClears = { 25, 50, 75, 100 } };

        [TestCase(1), TestCase(50), TestCase(100)]
        public void Each_member_rolls_a_relic_and_a_mythic_at_the_tiers_chance(int tier)
        {
            var rng = new SimRng(11);
            int n = 12000, relics = 0, mythics = 0;
            for (int i = 0; i < n; i++)
            {
                var r = Chest(rng, tier, 4, Seasoned()); // pity at 0: never reached in one clear
                relics += r.Chest.Count(it => it.Rarity == Rarity.Relic);
                mythics += r.Chest.Count(it => it.Rarity == Rarity.Mythic);
                Assert.That(r.Chest.All(it => it.Ilvl == Nightmare.ChestIlvl && it.FromNightmare), Is.True);
            }
            Assert.That(relics / (4f * n), Is.EqualTo(Nightmare.RelicChance(tier)).Within(0.01f));
            Assert.That(mythics / (4f * n), Is.EqualTo(Nightmare.MythicChance(tier)).Within(0.004f));
        }

        [Test]
        public void A_nemesis_tiers_first_clear_brings_its_sure_piece_once()
        {
            var rng = new SimRng(12);
            foreach (var (tier, want) in new[] { (25, Rarity.Relic), (50, Rarity.Relic), (75, Rarity.Mythic), (100, Rarity.Mythic) })
            {
                var first = Chest(rng, tier, 0, new NightmareRecord());
                Assert.That(first.GearFirstClear, Is.True, "t" + tier);
                Assert.That(first.Chest.Count(it => it.Rarity == want), Is.EqualTo(1), "t" + tier);
                var rec = new NightmareRecord();
                rec.Note(new NightmareResult { Cleared = true, Tier = tier, GearFirstClear = true, NextTier = tier });
                var again = Chest(rng, tier, 0, rec);
                Assert.That(again.GearFirstClear, Is.False);
                Assert.That(again.Chest, Is.Empty, "t" + tier + " only the first clear");
            }
            Assert.That(Chest(rng, 30, 0, new NightmareRecord()).Chest, Is.Empty, "tier 30 has no nemesis");
        }

        [Test]
        public void Pity_gives_a_relic_on_the_30th_dry_clear_and_a_mythic_on_the_80th_from_tier_25()
        {
            var rng = new SimRng(13);
            var r = Chest(rng, 10, 0, new NightmareRecord { RelicDry = 28 });
            Assert.That(r.Chest, Is.Empty);
            Assert.That(r.RelicDry, Is.EqualTo(29));
            r = Chest(rng, 10, 0, new NightmareRecord { RelicDry = 29 });
            Assert.That(r.Chest.Single().Rarity, Is.EqualTo(Rarity.Relic), "the 30th clear without one");
            Assert.That(r.RelicDry, Is.EqualTo(0));

            var below = Chest(rng, 24, 0, new NightmareRecord { MythicDry = 79, GearFirstClears = { 25 } });
            Assert.That(below.Chest.Any(it => it.Rarity == Rarity.Mythic), Is.False, "below tier 25 the mythic pity does not count");
            Assert.That(below.MythicDry, Is.EqualTo(79));
            var at = Chest(rng, 30, 0, new NightmareRecord { MythicDry = 79 });
            Assert.That(at.Chest.Count(it => it.Rarity == Rarity.Mythic), Is.EqualTo(1), "the 80th clear at tier 25+");
            Assert.That(at.MythicDry, Is.EqualTo(0));
            Assert.That(Chest(rng, 30, 0, new NightmareRecord { MythicDry = 10 }).MythicDry, Is.EqualTo(11));

            // The counters are the account's: written by Note, kept by Clone and by a merge (the newer log wins).
            var rec = new NightmareRecord { RunCount = 3 };
            rec.Note(new NightmareResult { Cleared = true, Tier = 30, NextTier = 31, RunNumber = 4, RelicDry = 7, MythicDry = 5 });
            Assert.That((rec.RelicDry, rec.MythicDry), Is.EqualTo((7, 5)));
            var merged = NightmareRecord.Merge(rec, new NightmareRecord { RunCount = 1, RelicDry = 20 });
            Assert.That((merged.RelicDry, merged.MythicDry), Is.EqualTo((7, 5)));
            Assert.That(rec.Clone().RelicDry, Is.EqualTo(7));
        }

        [Test]
        public void A_real_clear_opens_the_chest_into_the_leaders_bag()
        {
            var w0 = new SimWorld(14, "windhunter");
            w0.ApplyLatePreview();
            var lead = w0.ToSave();
            var run = SimWorld.StartNightmare(lead, null, 1, 21, new NightmareRecord { RelicDry = Nightmare.RelicPity - 1 });
            run.Points = run.Required;
            for (int i = 0; i < 20000 && run.State == NightmareState.Running; i++) run.World.Tick();
            Assert.That(run.State, Is.EqualTo(NightmareState.Cleared));
            var r = run.Result;
            Assert.That(r.Chest.Count(it => it.Rarity == Rarity.Relic), Is.GreaterThanOrEqualTo(1), "the pity's relic");
            var real = SimWorld.FromSave(lead);
            real.ApplyNightmareResult(r, true);
            Assert.That(real.Bag.Items.Count(it => it.Rarity == Rarity.Relic), Is.GreaterThanOrEqualTo(1));
            Assert.That(real.NightmareRecord.RelicDry, Is.EqualTo(0));
        }

        // ---------- ★ (§3) ----------

        [Test]
        public void Star_chance_rises_with_the_tier_and_more_on_relics_and_mythics()
        {
            Assert.That(Nightmare.StarChance(1, Rarity.Rare), Is.EqualTo(0.04f).Within(1e-5f));
            Assert.That(Nightmare.StarChance(10, Rarity.Legendary), Is.EqualTo(0.059f).Within(5e-4f));
            Assert.That(Nightmare.StarChance(50, Rarity.Unique), Is.EqualTo(0.144f).Within(5e-4f));
            Assert.That(Nightmare.StarChance(100, Rarity.Rare), Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(Nightmare.StarChance(100, Rarity.Relic), Is.EqualTo(0.375f).Within(1e-5f));
            Assert.That(Nightmare.StarChance(100, Rarity.Mythic), Is.EqualTo(0.50f).Within(1e-5f));
        }

        [Test]
        public void A_nightmare_star_line_is_three_and_a_half_times_a_campaign_one_is_one_and_a_half()
        {
            for (int s = 0; s < 40; s++)
            {
                var plain = ItemGen.Roll(new SimRng((ulong)(100 + s)), 1, 80, Rarity.Rare, null, 0f, "ashknight");
                var camp = ItemGen.Roll(new SimRng((ulong)(100 + s)), 1, 80, Rarity.Rare, null, 1f, "ashknight");
                var nm = ItemGen.Roll(new SimRng((ulong)(100 + s)), 1, 80, Rarity.Rare, null, 1f, "ashknight", nightmare: true);
                Assert.That(nm.FromNightmare && !camp.FromNightmare, Is.True);
                Assert.That(nm.GreaterMul, Is.EqualTo(ItemGen.NightmareGreaterMul));
                for (int i = 0; i < plain.Affixes.Count; i++)
                {
                    if (plain.Affixes[i].Stat == Stat.ProjectileCount) continue;
                    Assert.That(nm.Affixes[i].Value, Is.EqualTo(plain.Affixes[i].Value * ItemGen.NightmareGreaterMul).Within(0.051f));
                    Assert.That(camp.Affixes[i].Value, Is.EqualTo(plain.Affixes[i].Value * 1.5f).Within(0.051f));
                }
            }
        }

        [Test]
        public void Past_tier_25_the_curve_flattens_and_alone_it_is_steeper()
        {
            Assert.That(Nightmare.HpMul(25, 1), Is.EqualTo(Nightmare.HpMul(25, 4)), "tiers up to 25 are the same alone");
            Assert.That(Nightmare.HpMul(26, 4) / Nightmare.HpMul(25, 4), Is.EqualTo(Nightmare.HpPerTierLate).Within(1e-9));
            Assert.That(Nightmare.HpMul(26, 1) / Nightmare.HpMul(25, 1), Is.EqualTo(Nightmare.HpPerTierLate * Nightmare.SoloLateHpPerTier).Within(1e-9));
            Assert.That(Nightmare.DmgMul(26) / Nightmare.DmgMul(25), Is.EqualTo(Nightmare.DmgPerTierLate).Within(1e-9));
            var w = new SimWorld(4, "oathknight");
            w.ApplyLatePreview();
            var solo = SimWorld.StartNightmare(w.ToSave(), null, 40, 9);
            Assert.That(solo.HpMul, Is.EqualTo((float)Nightmare.HpMul(40, 1)), "the run reads its own party size");
        }

        // ---------- 유물·신화 (§1) ----------

        [Test]
        public void A_relic_has_five_lines_and_a_legendary_power_that_works_half_again()
        {
            foreach (var cls in Classes)
            {
                var it = ItemGen.Roll(new SimRng(3), 1, 100, Rarity.Relic, null, 0f, cls, nightmare: true);
                Assert.That(it.Rarity, Is.EqualTo(Rarity.Relic));
                Assert.That(it.Affixes.Count, Is.EqualTo(ItemGen.RelicLines));
                var ess = ItemData.Essence(it.EssenceId);
                Assert.That(ess != null && !ess.UniqueOnly && ess.Fits(cls), Is.True, cls);
                var w = new SimWorld(1, cls);
                it.ReqLevel = 1;
                w.Hero.Gear.Equip(it, Equipment.SpotsFor(it.Slot)[0]);
                HeroStats.Recompute(w.Hero);
                Assert.That(w.Hero.EssMul(it.EssenceId), Is.EqualTo(1.5f));
                it.Rarity = Rarity.Legendary;
                HeroStats.Recompute(w.Hero);
                Assert.That(w.Hero.EssMul(it.EssenceId), Is.EqualTo(1f), "the same power on a legendary works as written");
            }
        }

        [Test]
        public void Twelve_mythics_two_per_class_and_four_shared_each_with_a_power_of_its_own()
        {
            Assert.That(ItemData.Mythics.Length, Is.EqualTo(12));
            Assert.That(ItemData.Mythics.Select(m => m.Id).Distinct().Count(), Is.EqualTo(12));
            Assert.That(ItemData.Mythics.Select(m => m.MythicEssenceId).Distinct().Count(), Is.EqualTo(12));
            foreach (var cls in Classes)
                Assert.That(ItemData.Mythics.Count(m => m.Fits(cls)), Is.EqualTo(6), cls + ": its two and the four shared");
            foreach (var m in ItemData.Mythics)
            {
                Assert.That(m.Unique, Is.Not.Null, m.Id);
                var e = ItemData.Essence(m.MythicEssenceId);
                Assert.That(e != null && e.Mythic && e.UniqueOnly, Is.True, m.Id);
                Assert.That(m.Fixed.Length, Is.EqualTo(5));
            }
        }

        [Test]
        public void A_mythic_wears_its_uniques_power_its_own_and_a_sure_star()
        {
            foreach (var m in ItemData.Mythics)
                for (int s = 0; s < 6; s++)
                {
                    var it = ItemGen.RollMythic(new SimRng((ulong)(s + 1)), 1, 100, null, m, 0f);
                    Assert.That(it.Rarity, Is.EqualTo(Rarity.Mythic));
                    Assert.That(it.Affixes.Count, Is.EqualTo(5));
                    Assert.That(it.GreaterCount, Is.GreaterThanOrEqualTo(1), m.Id + ": one ★ line for sure");
                    Assert.That(it.EssenceId, Is.EqualTo(m.Unique.EssenceId));
                    Assert.That(it.MythicEssenceId, Is.EqualTo(m.MythicEssenceId));
                    Assert.That(it.FromNightmare, Is.True);
                    // its lines stand above the unique's at the same level
                    foreach (var a in it.Affixes)
                        if (!a.Greater && a.Stat != Stat.ProjectileCount)
                        {
                            var f = Array.Find(m.Fixed, x => x.stat == a.Stat);
                            Assert.That(a.Value, Is.GreaterThan(ItemGen.UniqueLineValue(f.stat, f.value, 100) - 0.05f));
                        }
                }
            // Worn: both powers count, and only its classes may wear it.
            var star = ItemData.Mythic("first_star");
            var staff = ItemGen.RollMythic(new SimRng(2), 1, 100, null, star, 0f);
            staff.ReqLevel = 1;
            Assert.That(HeroStats.FitsClass(staff, "starseer"), Is.True);
            Assert.That(HeroStats.FitsClass(staff, "ashknight"), Is.False);
            var w = new SimWorld(1, "starseer");
            w.Hero.Gear.Equip(staff, EquipSpot.Weapon);
            HeroStats.Recompute(w.Hero);
            Assert.That(w.Hero.Has(star.Unique.EssenceId) && w.Hero.Has(star.MythicEssenceId), Is.True);
        }

        // ---------- 신화 조각 and the altar (§2) ----------

        [Test]
        public void Salvaging_relics_and_mythics_pays_shards_and_the_altar_makes_a_mythic_of_them()
        {
            var w = Smith("oathknight");
            var relic = ItemGen.Roll(new SimRng(1), 501, 100, Rarity.Relic, null, 0f, "oathknight", nightmare: true);
            var starRelic = ItemGen.Roll(new SimRng(1), 502, 100, Rarity.Relic, null, 1f, "oathknight", nightmare: true);
            var mythic = ItemGen.RollMythic(new SimRng(1), 503, 100, "oathknight", null, 0f);
            w.Bag.Items.AddRange(new[] { relic, starRelic, mythic });
            Assert.That(w.BulkSalvageable(relic, SalvageGroups.All) || w.BulkSalvageable(mythic, SalvageGroups.All), Is.False, "일괄 분해 never takes them");
            Assert.That(w.SalvageFromBag(relic.Uid), Is.True);
            Assert.That(w.Bag.MythicShards, Is.EqualTo(1));
            Assert.That(w.UndoSalvage(), Is.True);
            Assert.That(w.Bag.MythicShards, Is.EqualTo(0), "Z takes the shard back");
            w.SalvageFromBag(relic.Uid); w.SalvageFromBag(starRelic.Uid); w.SalvageFromBag(mythic.Uid);
            Assert.That(w.Bag.MythicShards, Is.EqualTo(1 + 3 + 5));

            var bell = ItemData.Mythic("bell_bastion");
            Assert.That(w.CraftMythic(bell.Id), Is.Null, "nine shards are not thirty");
            w.Bag.MythicShards = SimWorld.MythicCraftShards;
            Assert.That(w.CraftMythic("star_mantle"), Is.Null, "another class's mythic cannot be made");
            int ash = w.Bag.AshShards;
            var made = w.CraftMythic(bell.Id);
            Assert.That(made, Is.Not.Null);
            Assert.That(made.MythicId, Is.EqualTo(bell.Id));
            Assert.That(w.Bag.Items, Has.Member(made));
            Assert.That(w.Bag.MythicShards, Is.EqualTo(0));
            Assert.That(w.Bag.AshShards, Is.EqualTo(ash - SimWorld.MythicCraftAsh));
            Assert.That(w.SeenMythics, Has.Member(bell.Id));
            Assert.That(w.TrophyCount(TrophyKind.Mythic), Is.EqualTo(1));

            // shards, seen mythics and the new item fields survive a save
            w.Bag.MythicShards = 7;
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(w.ToSave()), out var d), Is.True);
            var b = SimWorld.FromSave(d);
            Assert.That(b.Bag.MythicShards, Is.EqualTo(7));
            Assert.That(b.SeenMythics, Has.Member(bell.Id));
            var back = b.Bag.Items.First(it => it.Rarity == Rarity.Mythic);
            Assert.That((back.MythicId, back.MythicEssenceId, back.FromNightmare), Is.EqualTo((made.MythicId, made.MythicEssenceId, true)));
        }

        // ---------- 강화 +10 (§4) ----------

        [Test]
        public void Enhance_chances_costs_and_steps_follow_the_table()
        {
            var chance = new[] { 1000, 1000, 900, 800, 650, 500, 400, 300, 200, 120 };
            var ash = new[] { 30, 40, 60, 90, 140, 210, 320, 480, 720, 1100 };
            var oil = new[] { 0, 0, 0, 0, 2, 3, 5, 8, 12, 18 };
            var pct = new[] { 0, 4, 8, 12, 16, 28, 32, 36, 40, 44, 60 };
            for (int lv = 0; lv < SimWorld.MaxEnhance; lv++)
            {
                Assert.That(SimWorld.EnhanceChance(lv), Is.EqualTo(chance[lv]));
                Assert.That(SimWorld.EnhanceCost(new Item { Rarity = Rarity.Rare, Enhance = lv }), Is.EqualTo((ash[lv], oil[lv])));
                Assert.That(SimWorld.EnhanceCost(new Item { Rarity = Rarity.Relic, Enhance = lv }),
                    Is.EqualTo(((int)Math.Ceiling(ash[lv] * 1.5), (int)Math.Ceiling(oil[lv] * 1.5))), "relic ×1.5");
                Assert.That(SimWorld.EnhanceCost(new Item { Rarity = Rarity.Mythic, Enhance = lv }), Is.EqualTo((ash[lv] * 2, oil[lv] * 2)), "mythic ×2");
            }
            for (int lv = 0; lv <= SimWorld.MaxEnhance; lv++) Assert.That(SimWorld.EnhancePct(lv), Is.EqualTo(pct[lv]));
            Assert.That(SimWorld.EnhanceChance(SimWorld.MaxEnhance), Is.EqualTo(0));
        }

        [Test]
        public void Enhance_succeeds_at_the_steps_chance_with_a_fixed_seed()
        {
            var w = Smith();
            var item = w.Hero.Gear[EquipSpot.Weapon];
            for (int lv = 2; lv < SimWorld.MaxEnhance; lv++)
            {
                int n = 3000, ok = 0;
                for (int i = 0; i < n; i++)
                {
                    item.Enhance = lv;
                    item.EnhanceMeter = 0;
                    ok += w.Enhance(EquipSpot.Weapon).Successes;
                }
                Assert.That(ok / (float)n, Is.EqualTo(SimWorld.EnhanceChance(lv) / 1000f).Within(0.025f), "+" + (lv + 1));
            }
            // the same seed tries the same way twice
            var a = Smith(); var b = Smith();
            var ra = a.EnhanceTo(EquipSpot.Weapon, 10); var rb = b.EnhanceTo(EquipSpot.Weapon, 10);
            Assert.That((ra.Tries, ra.Ash, ra.Oil), Is.EqualTo((rb.Tries, rb.Ash, rb.Oil)));
        }

        [Test]
        public void A_failure_fills_the_artisans_meter_by_half_the_chance_and_a_full_meter_cannot_fail()
        {
            var w = Smith();
            var item = w.Hero.Gear[EquipSpot.Weapon];
            item.Enhance = 9; // 12%
            SimWorld.EnhanceResult r;
            do { item.EnhanceMeter = 0; r = w.Enhance(EquipSpot.Weapon); if (r.Successes > 0) item.Enhance = 9; } while (r.Successes > 0);
            Assert.That(item.Enhance, Is.EqualTo(9), "a failure never steps down");
            Assert.That(item.EnhanceMeter, Is.EqualTo(60), "50% of 12% = 6%");
            item.EnhanceMeter = SimWorld.EnhanceMeterFull;
            Assert.That(SimWorld.EnhanceSure(item), Is.True);
            r = w.Enhance(EquipSpot.Weapon);
            Assert.That(r.Successes, Is.EqualTo(1));
            Assert.That(item.Enhance, Is.EqualTo(10));
            Assert.That(item.EnhanceMeter, Is.EqualTo(0), "the meter starts again on the next step");

            // No step ever takes more tries than the meter allows, and the piece is never lost or lowered.
            for (int s = 0; s < 30; s++)
            {
                var x = Smith();
                var it = x.Hero.Gear[EquipSpot.Weapon];
                it.Uid = 9000 + s; // a different piece, a different path through the rng
                for (int k = 0; k < s; k++) x.Enhance(EquipSpot.Weapon);
                while (it.Enhance < SimWorld.MaxEnhance)
                {
                    int from = it.Enhance;
                    var step = x.EnhanceNext(EquipSpot.Weapon);
                    Assert.That(it.Enhance, Is.EqualTo(from + 1));
                    Assert.That(step.Tries, Is.LessThanOrEqualTo(SimWorld.EnhanceMaxTries(from)), "+" + (from + 1));
                    Assert.That(x.Hero.Gear[EquipSpot.Weapon], Is.SameAs(it));
                }
            }
            Assert.That(SimWorld.EnhanceMaxTries(9), Is.EqualTo(18));
        }

        [Test]
        public void Runs_stop_at_the_target_or_when_the_purse_is_short()
        {
            var w = Smith();
            var item = w.Hero.Gear[EquipSpot.Weapon];
            var r = w.EnhanceTo(EquipSpot.Weapon, 6);
            Assert.That(item.Enhance, Is.EqualTo(6));
            Assert.That((r.From, r.To, r.Short), Is.EqualTo((0, 6, false)));
            Assert.That(w.EnhanceTo(EquipSpot.Weapon, 6).Tries, Is.EqualTo(0), "already there");

            // a purse for about two tries at +7
            w.Bag.AshShards = 2 * SimWorld.EnhanceCost(item).ash + 10;
            w.Bag.LanternOil = 1000;
            item.EnhanceMeter = 0;
            r = w.EnhanceTo(EquipSpot.Weapon, 10);
            Assert.That(r.Short, Is.True);
            Assert.That(r.Tries, Is.InRange(1, 3));
            Assert.That(w.Bag.AshShards, Is.GreaterThanOrEqualTo(0));
            w.Bag.AshShards = 0;
            var none = w.Enhance(EquipSpot.Weapon);
            Assert.That((none.Tries, none.Short), Is.EqualTo((0, true)), "nothing tried, nothing lost");
        }

        [Test]
        public void An_old_masterwork_moves_to_the_nearest_enhance_level_on_load()
        {
            var want = new[] { 0, 2, 4, 5, 6, 8, 9, 10, 10, 10, 10, 10, 10 }; // 명품화 0..12 (+8% each) → 강화
            for (int mw = 0; mw <= 12; mw++)
            {
                var it = new Item { Masterwork = mw };
                ItemGen.AdoptEnhance(it);
                Assert.That(it.Enhance, Is.EqualTo(want[mw]), "명품화 " + mw);
                Assert.That(it.Masterwork, Is.EqualTo(0));
            }
            var w = Smith();
            var worn = w.Hero.Gear[EquipSpot.Weapon];
            var bagged = ItemGen.Roll(new SimRng(9), 777, 40, Rarity.Rare, Slot.Ring, 0f, "ashknight");
            w.Bag.Items.Add(bagged);
            var s = w.ToSave();
            s.Equipped.First(e => e.Item.Uid == worn.Uid).Item.Masterwork = 3;
            s.Bag.First(it => it.Uid == 777).Masterwork = 1;
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(s), out var d), Is.True);
            var b = SimWorld.FromSave(d);
            Assert.That(b.Hero.Gear[EquipSpot.Weapon].Enhance, Is.EqualTo(5));
            Assert.That(b.Bag.Items.First(it => it.Uid == 777).Enhance, Is.EqualTo(2));
            Assert.That(b.Hero.Gear[EquipSpot.Weapon].Masterwork, Is.EqualTo(0));
        }
    }
}
