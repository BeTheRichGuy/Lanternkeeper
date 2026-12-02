using System.Linq;
using Lanternkeeper.Sim;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>
    /// 11-25 E3 몬스터 AI (docs/design/1125_nightmare_dungeon.md §4, §7.5): drawn blows and their lengths, the hero stepping
    /// out, elite signatures and the enrage, pack tactics in tough play, boss phases and the 120 s enrage, nemeses, walls.
    /// </summary>
    public class MonsterAITests
    {
        static readonly Vec2 Centre = new Vec2(60.5f, 60.5f);

        /// <summary>An open arena on <paramref name="floor"/> (act VI loop: <see cref="LoopFloor"/>), the hero standing still.</summary>
        static SimWorld Arena(int floor = 0, bool heroThinks = false)
        {
            var w = new SimWorld(77) { HeroBrainEnabled = heroThinks };
            if (floor > 0) w.GoToFloor(floor);
            w.UseOpenFloor();
            w.Hero.Pos = w.Hero.PrevPos = Centre;
            w.Hero.Facing = new Vec2(1f, 0f);
            w.Hero.Stats.MaxHp = w.Hero.Stats.Hp = 1e9f;
            return w;
        }

        /// <summary>Past the last act: the act VI loops play the full kit.</summary>
        static int LoopFloor => SimWorld.ActLength * EnemyRoster.Acts.Length;

        static Enemy Spawn(SimWorld w, EnemyDef def, Vec2 at, bool elite = false, bool boss = false)
        {
            var e = w.SpawnEnemy(def, at);
            e.Elite = elite;
            e.Boss = boss;
            e.Aggro = true;
            e.Stats.MaxHp = e.Stats.Hp = 1e7f;
            return e;
        }

        static EnemyDef ActDef(int act, string id) => EnemyRoster.Acts[act].Ranks.First(d => d.Id == id);

        /// <summary>
        /// An elite whose signature is the ground mark: 집행의 망치 in the campaign; in tough play the signature goes by the
        /// elite, so spawn until one marks the ground (the others are put away).
        /// </summary>
        static Enemy GroundElite(SimWorld w, Vec2 at, bool tough)
        {
            for (int i = 0; ; i++)
            {
                var e = Spawn(w, EnemyRoster.Acts[4].Elite, at, elite: true);
                if (SimWorld.EliteSkillOf(e, tough) == EliteSkill.Ground) return e;
                e.Alive = false;
                Assert.That(i, Is.LessThan(30));
            }
        }

        [Test]
        public void Telegraph_lengths_follow_the_rules()
        {
            Assert.That(SimWorld.TeleLight, Is.EqualTo(0.5));
            Assert.That(SimWorld.TeleMedium, Is.EqualTo(0.8));
            Assert.That(SimWorld.TeleArea, Is.EqualTo(1.2));
            Assert.That(SimWorld.TeleWide, Is.EqualTo(1.5));
            // A heavy body's crushing blow is light, a caster's hex an area (tough play).
            var w = Arena(LoopFloor);
            Spawn(w, ActDef(5, "husk_titan"), Centre + new Vec2(0.8f, 0f));
            Spawn(w, ActDef(5, "starless_seer"), Centre + new Vec2(0f, 4f));
            int crush = -1, hex = -1;
            for (int i = 0; i < 300 && (crush < 0 || hex < 0); i++)
            {
                w.Tick();
                foreach (var ev in w.Events.Where(ev => ev.Type == SimEventType.Telegraph))
                {
                    if (ev.SkillId == "mob_crush") crush = ev.Depth;
                    if (ev.SkillId == "mob_hex") hex = ev.Depth;
                }
            }
            Assert.That(crush, Is.EqualTo(5), "0.5 s");
            Assert.That(hex, Is.EqualTo(12), "1.2 s");
        }

        [Test]
        public void An_elite_enrages_once_at_half_life()
        {
            var w = Arena();
            var def = EnemyRoster.Acts[4].Elite;
            var e = Spawn(w, def, Centre + new Vec2(6f, 0f), elite: true);
            w.Tick();
            Assert.That(e.Stats.MoveSpeed, Is.EqualTo(def.MoveSpeed).Within(1e-5f));
            e.Stats.Hp = e.Stats.MaxHp * 0.49f;
            int callouts = 0;
            for (int i = 0; i < 20; i++) { w.Tick(); callouts += w.Events.Count(ev => ev.SkillId == "mob_enrage"); }
            Assert.That(callouts, Is.EqualTo(1));
            Assert.That(e.Stats.MoveSpeed, Is.EqualTo(def.MoveSpeed * 1.3f).Within(1e-4f));
            Assert.That(e.Stats.AttackSpeed, Is.EqualTo(def.AttackSpeed * 1.3f).Within(1e-4f));
        }

        [Test]
        public void Elite_charge_is_drawn_0_8_s_ahead_and_lands_where_the_hero_stood()
        {
            var w = Arena();
            var e = Spawn(w, EnemyRoster.Acts[0].Elite, Centre + new Vec2(5f, 0f), elite: true); // 청동 돌격
            e.Stats.MoveSpeed = 0f; // waits at 5 cells for its skill (the charge itself does not walk)
            int drawn = -1, depth = -1;
            Vec2 at = default;
            for (int i = 0; i < 80 && drawn < 0; i++)
            {
                w.Tick();
                foreach (var ev in w.Events)
                    if (ev.Type == SimEventType.Telegraph && ev.SkillId == "mob_charge") { drawn = i; depth = ev.Depth; at = ev.Pos; }
            }
            Assert.That(drawn, Is.GreaterThanOrEqualTo(0), "the general charges a hero 5 cells away");
            Assert.That(depth, Is.EqualTo(8));
            int landed = -1;
            for (int i = 1; i <= 12 && landed < 0; i++)
            {
                w.Tick();
                if (w.Events.Any(ev => ev.Type == SimEventType.Slam && ev.SkillId == "mob_charge")) landed = i;
            }
            Assert.That(landed, Is.EqualTo(8));
            Assert.That(Vec2.Dist(e.Pos, at), Is.LessThan(0.3f), "it arrives as the circle lands");
        }

        [Test]
        public void A_careful_hero_steps_out_of_an_elites_ground_mark()
        {
            foreach (int floor in new[] { 0, LoopFloor }) // the campaign's dodge and the loops' smarter one
                StepsOut(floor);
        }

        static void StepsOut(int floor)
        {
            var w = Arena(floor, heroThinks: true);
            w.Stance = Stance.Careful;
            w.Hero.Stats.MaxHp = w.Hero.Stats.Hp = 100000f; // the mark (5,400) is worth stepping out of (≥ 4% of life)
            var e = GroundElite(w, Centre + new Vec2(2.5f, 0f), floor > 0); // 집행의 망치
            e.Stats.Damage = 3000f;
            bool marked = false;
            float caught = 0f;
            for (int i = 0; i < 200; i++)
            {
                w.Tick();
                if (w.Events.Any(ev => ev.Type == SimEventType.Telegraph && ev.SkillId == "mob_ground")) marked = true;
                foreach (var ev in w.Events)
                    if (ev.Type == SimEventType.Hit && ev.TargetId == w.Hero.Id && ev.Value > 4000f) caught += ev.Value; // a mark, not a swing
            }
            Assert.That(marked, Is.True, "floor " + floor);
            Assert.That(caught, Is.EqualTo(0f), "every mark was stepped out of (floor " + floor + ")");
        }

        [Test]
        public void A_sturdy_hero_fights_on_through_a_weak_mark()
        {
            var w = Arena(LoopFloor, heroThinks: true); // the smarter dodge plays in the loops and nightmare dungeons
            w.Stance = Stance.Careful;
            w.Hero.Stats.MaxHp = w.Hero.Stats.Hp = 1e9f; // a 4% stake is far above what the mark could take
            var e = GroundElite(w, Centre + new Vec2(2.5f, 0f), true);
            e.Stats.Damage = 10f;
            var stood = w.Hero.Pos;
            bool marked = false;
            float moved = 0f;
            for (int i = 0; i < 120; i++)
            {
                w.Tick();
                if (w.Events.Any(ev => ev.Type == SimEventType.Telegraph && ev.SkillId == "mob_ground")) { marked = true; stood = w.Hero.Pos; }
                else if (marked) moved = System.Math.Max(moved, Vec2.Dist(stood, w.Hero.Pos));
                if (w.Events.Any(ev => ev.Type == SimEventType.Slam && ev.SkillId == "mob_ground")) break;
            }
            Assert.That(marked, Is.True);
            Assert.That(moved, Is.LessThan(1.5f), "it kept swinging instead of running out of a scratch");
        }

        [Test]
        public void Flankers_circle_round_to_the_heros_side_or_back()
        {
            var w = Arena(LoopFloor);
            var e = Spawn(w, ActDef(5, "abyss_stalker"), Centre + new Vec2(3f, 0f)); // straight in front of the hero
            e.AttackReadyAt = 1e9;
            for (int i = 0; i < 40 && Vec2.Dist(e.Pos, w.Hero.Pos) > 1.0f; i++) w.Tick();
            var rel = (e.Pos - w.Hero.Pos).Normalized;
            Assert.That(rel.X, Is.LessThan(0.3f), "it reaches the hero from the side or behind, not the front");
        }

        [Test]
        public void Campaign_packs_come_straight()
        {
            var w = Arena(); // act I: the light kit
            var e = Spawn(w, ActDef(0, "sand_wolf"), Centre + new Vec2(3f, 0f));
            e.AttackReadyAt = 1e9;
            for (int i = 0; i < 40 && Vec2.Dist(e.Pos, w.Hero.Pos) > 1.0f; i++) w.Tick();
            Assert.That((e.Pos - w.Hero.Pos).Normalized.X, Is.GreaterThan(0.9f));
        }

        [Test]
        public void Ranged_enemies_fall_back_when_the_hero_comes_close()
        {
            var w = Arena(LoopFloor);
            var archer = new EnemyDef { Id = "test_archer", MaxHp = 10, Damage = 1, MoveSpeed = 1.3f, AttackSpeed = 0.8f, Range = 4.5f };
            var e = Spawn(w, archer, Centre + new Vec2(1.5f, 0f));
            for (int i = 0; i < 6; i++) w.Tick();
            Assert.That(Vec2.Dist(e.Pos, w.Hero.Pos), Is.GreaterThan(2f));
        }

        [Test]
        public void Casters_mend_the_elite_they_stand_behind_and_are_shot_first()
        {
            var w = Arena(LoopFloor);
            var elite = Spawn(w, EnemyRoster.Acts[5].Elite, Centre + new Vec2(4f, 0f), elite: true);
            elite.Stats.MoveSpeed = 0f;
            elite.Stats.Hp = elite.Stats.MaxHp * 0.6f;
            var seer = Spawn(w, ActDef(5, "starless_seer"), Centre + new Vec2(5.5f, 0f));
            float before = elite.Stats.Hp;
            for (int i = 0; i < 20; i++) w.Tick();
            Assert.That(elite.Stats.Hp, Is.GreaterThan(before), "a mending pulse");
            Assert.That(SimWorld.FocusPriority(seer), Is.EqualTo(3));
        }

        [Test]
        public void Bosses_change_phase_at_two_thirds_and_one_third_and_call_minions_behind_the_hero()
        {
            var w = Arena(LoopFloor);
            var boss = Spawn(w, EnemyRoster.Acts[5].Boss, Centre + new Vec2(4f, 0f), boss: true);
            boss.Stats.MoveSpeed = 0f;
            boss.AttackReadyAt = 1e9;
            w.Tick();
            Assert.That(boss.BossPhase, Is.EqualTo(0));
            boss.Stats.Hp = boss.Stats.MaxHp * 0.6f;
            w.Tick();
            w.Tick(); // summons join the list a tick later
            Assert.That(boss.BossPhase, Is.EqualTo(1));
            var minions = w.Enemies.Where(e => e.Summoned && e.Alive).ToList();
            Assert.That(minions.Count, Is.EqualTo(1), "a floor boss calls one, then two (an act boss two, then three)");
            foreach (var m in minions) Assert.That(m.Pos.X, Is.LessThan(w.Hero.Pos.X), "behind the hero, away from the boss");
            boss.Stats.Hp = boss.Stats.MaxHp * 0.3f;
            w.Tick();
            w.Tick();
            Assert.That(boss.BossPhase, Is.EqualTo(2));
            Assert.That(w.Enemies.Count(e => e.Summoned && e.Alive), Is.EqualTo(3));
            Assert.That(minions.All(m => m.Hollow), Is.True, "hollow shades: their deaths pop no chain");
        }

        [Test]
        public void Bosses_enrage_after_120_s_and_campaign_bosses_keep_the_light_rules()
        {
            var w = Arena(LoopFloor);
            var boss = Spawn(w, EnemyRoster.Acts[5].Boss, Centre + new Vec2(4f, 0f), boss: true);
            boss.Stats.MoveSpeed = 0f;
            float dmg = boss.Stats.Damage;
            for (int i = 0; i < 1195; i++) w.Tick();
            Assert.That(boss.Stats.Damage, Is.EqualTo(dmg));
            for (int i = 0; i < 10; i++) w.Tick();
            Assert.That(boss.Stats.Damage, Is.EqualTo(dmg * 1.5f).Within(1e-3f));

            var act1 = Arena();
            var b1 = Spawn(act1, EnemyRoster.Acts[0].Boss, Centre + new Vec2(4f, 0f), boss: true);
            b1.Stats.Hp = b1.Stats.MaxHp * 0.3f;
            for (int i = 0; i < 20; i++) act1.Tick();
            Assert.That(b1.BossPhase, Is.EqualTo(0), "no phases before the act VI loops");
        }

        [Test]
        public void Nemeses_wait_at_tiers_25_50_75_100()
        {
            Assert.That(Nightmare.NemesisFor(25).Name, Is.EqualTo("어머니의 얼굴"));
            Assert.That(Nightmare.NemesisFor(50).Name, Is.EqualTo("지키지 못한 약속"));
            Assert.That(Nightmare.NemesisFor(75).Name, Is.EqualTo("마지막 별의 노래"));
            Assert.That(Nightmare.NemesisFor(100).Name, Is.EqualTo("등불을 삼킨 자"));
            Assert.That(Nightmare.NemesisFor(24), Is.Null);
            Assert.That(Nightmare.NemesisFor(26), Is.Null);
            Assert.That(Nightmare.Omen(OmenId.Waller).Implemented, Is.True);
        }

        [Test]
        public void Walls_cut_the_way_and_fall_after_4_s()
        {
            int seed = Enumerable.Range(0, 500).First(s => Nightmare.RollOmens(5, s).Contains(OmenId.Waller));
            var w0 = new SimWorld(31, "oathknight");
            w0.ApplyLatePreview();
            var run = SimWorld.StartNightmare(w0.ToSave(), null, 5, seed);
            var w = run.World;
            Vec2 cell = default;
            int raised = -1;
            for (int i = 0; i < 6000 && raised < 0 && run.State == NightmareState.Running; i++)
            {
                w.Tick();
                foreach (var ev in w.Events) if (ev.Type == SimEventType.Ground && ev.SkillId == "nm_wall") { cell = ev.Pos; raised = i; }
            }
            Assert.That(raised, Is.GreaterThanOrEqualTo(0), "a 벽 세우기 elite raised a wall");
            Assert.That(w.Floor.IsWalkable(cell), Is.False);
            var floor = w.Floor;
            for (int i = 0; i < 41; i++) w.Tick();
            if (w.Floor == floor) Assert.That(floor.IsWalkable(cell), Is.True, "gone after 4 s");
        }

        /// <summary>
        /// Proof for the golden hash (SimDeterminismTests): with the E3 switch off, the 5-minute run gives the hash from
        /// before E3 (12074420756810710317).
        /// </summary>
        [Explicit, Test]
        public void Off_switch_gives_the_run_from_before_E3()
        {
            SimWorld.MonsterAi = false;
            try
            {
                var w = new SimWorld(2026);
                for (int i = 0; i < 3000; i++) w.Tick();
                Assert.That(w.StateHash(), Is.EqualTo(12074420756810710317UL));
            }
            finally { SimWorld.MonsterAi = true; }
        }
    }
}
