using System;
using System.Collections.Generic;

namespace Lanternkeeper.Sim
{
    public sealed partial class SimWorld
    {
        /// <summary>What opens at which integrated level (the HUD's next-goal line and the unlock notices).</summary>
        static readonly (int level, string what)[] Unlocks =
        {
            (2, "스킬 2칸"), (4, "스킬 3칸"), (8, "스킬 4칸"), (SkillBook.SigilLevel, "보조 문양"),
            (20, "증강 카드 2칸"), (SkillBook.UltimateLevel, "궁극기"), (40, "증강 카드 3칸"),
        };

        /// <summary>
        /// The one line under the level ETA (UX plan D1; Nomad Idle's reviews: "13시간 했는데 목적을 모르겠다"): the
        /// most useful next thing - rebirth when it is there, the act boss while the camp is shut, an unlock a few levels
        /// off, else the act boss and how many floors away it waits. Plain words, no hidden state.
        /// </summary>
        public string NextGoal()
        {
            var h = Hero;
            if (Edition.Demo && h.Level >= LevelCap) return Edition.EndTitle; // the demo ends at Lv60
            if (CanRebirth) return "다음: 마을(Y) 모닥불에서 환생 → 잔불 레벨";
            int floorsLeft = ActBossFloorInAct - FloorInAct;
            string boss = ActNow.Boss != null ? ActNow.Boss.Name : "막 보스";
            string where = floorsLeft > 0 ? $"{floorsLeft}층 남음" : "이 층";
            if (!CampUnlocked) return $"다음: {boss} 처치 → 마을 개방 ({where})";
            int lv = h.IntegratedLevel;
            foreach (var (at, what) in Unlocks)
            {
                if (lv >= at) continue;
                if (at - lv <= 3) return $"다음: Lv {at} → {what} 개방 ({at - lv}레벨 남음)";
                break;
            }
            return $"다음: {boss} 처치 ({where})";
        }

        // ---------- 이정표 달력 (재기획 §7.4, P2-33): a small moment every 30 min of hunting, a big one every 3 h ----------

        /// <summary>
        /// Hunting time between marks. The 11-24 20h sims had progress moments (codex, medals, goals, unlocks, bosses)
        /// come in clumps at act changes with up to 94 min of nothing but stat swaps between them; 30 min keeps every gap
        /// under the plan's 40.
        /// </summary>
        public const double MilestoneEvery = 1800.0;
        /// <summary>Every sixth mark (3 h) is a big one: a legendary drops at the hero's feet.</summary>
        public const int BigMilestoneEvery = 6;
        public const int BigMilestoneOil = 3;

        double _huntBase;
        int _milestoneKills;
        /// <summary>Marks reached (saved).</summary>
        public int Milestones { get; private set; }
        /// <summary>Time the game has hunted with this hero, across sessions (saved; offline time is not in it).</summary>
        public double HuntSeconds => _huntBase + Time;
        /// <summary>Seconds of hunting until the next mark.</summary>
        public double NextMilestoneIn => Math.Max(0.0, MilestoneAt(Milestones + 1) - HuntSeconds);
        public bool NextMilestoneBig => IsBigMilestone(Milestones + 1);

        public static double MilestoneAt(int n) => n * MilestoneEvery;
        public static bool IsBigMilestone(int n) => n > 0 && n % BigMilestoneEvery == 0;
        /// <summary>A small mark's ash: about two rare salvages at this depth.</summary>
        public static int MilestoneAsh(int areaLevel) => 10 * (1 + Math.Max(0, areaLevel) / 10);

        /// <summary>Once a second, off the goals' and letters' beats. Value = mark number, TargetId = kills since the last.</summary>
        void TickMilestones()
        {
            if (TickCount % 10 != 3 || HuntSeconds < MilestoneAt(Milestones + 1)) return;
            Milestones++;
            int kills = Kills - _milestoneKills;
            _milestoneKills = Kills;
            bool big = IsBigMilestone(Milestones);
            string reward;
            if (big)
            {
                Bag.LanternOil += BigMilestoneOil;
                reward = $"전설 장비 · 등불 기름 +{BigMilestoneOil}";
            }
            else
            {
                int ash = MilestoneAsh(AreaLevel);
                Bag.AshShards += ash;
                reward = $"잿 파편 +{ash}";
            }
            Events.Add(new SimEvent { Type = SimEventType.Milestone, Pos = Hero.Pos, Value = Milestones, TargetId = kills, Depth = big ? 1 : 0, SkillId = reward });
            if (big) DropItem(Hero.Pos, Rarity.Legendary); // after the mark's own event, so the notice reads mark → drop
        }

        void WriteMilestones(SaveData s)
        {
            s.HuntSeconds = HuntSeconds;
            s.Milestones = Milestones;
            s.MilestoneKills = _milestoneKills;
        }

        /// <summary>Old saves have no calendar: it starts at their load, counting kills from there.</summary>
        void ReadMilestones(SaveData s)
        {
            _huntBase = Math.Max(0.0, s.HuntSeconds);
            Milestones = Math.Max(0, s.Milestones);
            // A save made past a mark it had not reached yet cannot happen; one edited by hand just catches up once.
            _milestoneKills = s.MilestoneKills >= 0 ? s.MilestoneKills : Kills;
        }

        // ---------- 오프라인 복귀 D9: what opened while away ----------

        /// <summary>What reaching <paramref name="level"/> opens: new skills, ring slots, the glyph, the ultimate.</summary>
        public List<string> UnlocksAt(int level)
        {
            var list = new List<string>();
            foreach (var s in SkillBook.For(Hero.ClassId)) if (s.Unlock == level) list.Add($"새 스킬: {s.Name}");
            if (SkillBook.SlotsAt(level) > SkillBook.SlotsAt(level - 1)) list.Add($"스킬 칸 {SkillBook.SlotsAt(level)}개");
            if (level == SkillBook.SigilLevel) list.Add("보조 문양 개방");
            if (level == SkillBook.UltimateLevel) list.Add("궁극기 개방");
            return list;
        }
    }
}
