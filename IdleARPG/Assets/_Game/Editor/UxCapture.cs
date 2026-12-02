using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.EditorTools
{
    /// <summary>
    /// F6 캡처 도우미 (UX plan F6, backlog P1-4). One menu item takes the fixed set of UX audit screenshots, so no later
    /// UX check needs hand-made captures.
    ///
    /// HOW TO USE
    ///   1. Leave play mode (the tool starts its own play session; it refuses to run inside someone else's).
    ///   2. Menu <c>Lanternkeeper/UX Capture</c>. Do not touch the editor for about two minutes; keep the Game tab visible.
    ///   3. The pictures land in <c>docs/progress/ux_audit/iterN/</c> (N = the next free number); the console says where.
    ///   4. The tool stops its own play session and puts the Game view size back.
    ///
    /// WHAT IT TAKES (2560x1440 each; the Game view is switched to that fixed size while it runs)
    ///   class_{id}_0_start / 1_firstdrop / 2_lv2 / 3_lv5   x 4 classes: a new hero, the sim fast-forwarded from Lv 1 to Lv 5.
    ///   scene_01 .. scene_22: a Lv 14 Ashknight with the windows open one by one: HUD only, 가방, 가방 tooltip, 능력치,
    ///   스킬 배치 (4 tabs), 스킬 트리 (갈래, 특성), 야영지, 도감 (5 tabs), 이야기, 알림 기록, 설정, 도움말, 게임 메뉴 (Esc),
    ///   and a skill tooltip on the HUD. First-open cards, first-time tips and toasts are held back for the scene shots.
    ///
    /// SAVES AND STATE
    ///   GameBootstrap.NoSaves blocks every write (autosave, backups, account files) from before the first scene Awake until
    ///   play mode ends, and the heroes are built in memory (GameBootstrap.FreshClass), so the player's saves are never read
    ///   or written. PlayerPrefs "first_tips_seen" is cleared for the run (so the tips show) and put back afterwards.
    ///   Over a shot the sim is fast-forwarded through the real tick path (GameBootstrap.CaptureStep), audio is muted.
    ///
    /// If a shot looks wrong (a card over a window, a blank frame), fix the cause here: this tool is the UX check's eyes.
    /// </summary>
    public static class UxCapture
    {
        const string MenuPath = "Lanternkeeper/UX Capture";
        const string PendingKey = "UxCapture.Pending";
        const string LateKey = "UxCapture.Late"; // the late-game set (統合 100 hunt, town, nightmare dungeon) instead of the Lv 14 set
        const string FlowKey = "UxCapture.Flow"; // the first-run flow set (critique 15)
        const string TipsKey = "first_tips_seen"; // FirstTips.Key (private there)
        const int Width = 2560, Height = 1440;
        const int TicksPerFrame = 10, MaxTicks = 20000, SceneLevel = 14;
        const float WashedOut = 0.22f; // a normal frame of this game sits far below it (dark dungeon, dark windows)

        static readonly Stack<IEnumerator> Stack = new Stack<IEnumerator>();
        static bool _running;
        static string _dir;
        static GameBootstrap _boot;
        static int _shots;
        static double _startedAt;
        static int _oldSizeIndex = -1;
        static bool _hadTips;
        static string _oldTips;
        static float _oldVolume = 1f;
        static readonly List<string> Problems = new List<string>();

        // ---------- start / stop ----------

        [InitializeOnLoadMethod]
        static void Resume()
        {
            // After the domain reload that entering play mode brings: block saving before any scene Awake, then take over.
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(PendingKey, false))
            {
                GameBootstrap.NoSaves = true;
                if (!_running) Begin();
            }
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                GameBootstrap.NoSaves = false;
                GameBootstrap.FreshClass = null;
                if (SessionState.GetBool(PendingKey, false)) EditorSceneManager.playModeStartScene = null;
                SessionState.SetBool(PendingKey, false);
                SessionState.SetBool(LateKey, false);
                SessionState.SetBool(FlowKey, false);
                NightmarePanel.CapturePartySaves = null;
            }
        }

        [MenuItem(MenuPath)]
        static void Run()
        {
            if (_running) { Debug.LogWarning("[UxCapture] already running"); return; }
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[UxCapture] leave play mode first: it starts its own play session so the player's hero is never touched.");
                return;
            }
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneBuilder.ScenePath);
            if (scene == null) { Debug.LogError("[UxCapture] the game scene is missing: " + SceneBuilder.ScenePath); return; }
            // Always play the game scene, whatever scene the editor has open (a test run leaves an empty one behind).
            EditorSceneManager.playModeStartScene = scene;
            SessionState.SetBool(PendingKey, true);
            GameBootstrap.NoSaves = true; // also covers a project with domain reload off
            Begin();
            EditorApplication.isPlaying = true;
        }

        /// <summary>The late-game set (docs/progress/ux_audit/iterN/late_*): see <see cref="LateMain"/>.</summary>
        [MenuItem(MenuPath + " (late game)")]
        static void RunLate()
        {
            SessionState.SetBool(LateKey, true);
            Run();
            if (!SessionState.GetBool(PendingKey, false)) SessionState.SetBool(LateKey, false); // Run refused
        }

        /// <summary>The flow set (critique 15): see <see cref="FlowMain"/> (built with LK_DEMO: <see cref="DemoFlow"/>).</summary>
        [MenuItem(MenuPath + " (flow)")]
        static void RunFlow()
        {
            SessionState.SetBool(FlowKey, true);
            Run();
            if (!SessionState.GetBool(PendingKey, false)) SessionState.SetBool(FlowKey, false); // Run refused
        }

        static void Begin()
        {
            _running = true;
            _boot = null;
            _shots = 0;
            _startedAt = EditorApplication.timeSinceStartup;
            Problems.Clear();
            Stack.Clear();
            Stack.Push(SessionState.GetBool(FlowKey, false) ? (Edition.DemoBuild ? DemoFlow() : FlowMain()) : SessionState.GetBool(LateKey, false) ? LateMain() : Main());
            EditorApplication.update += Step;
        }

        static void Step()
        {
            try
            {
                if (!EditorApplication.isPlaying && Stack.Count > 0 && EditorApplication.timeSinceStartup - _startedAt > 10.0 && !EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new Exception("play mode ended before the capture finished");
                while (Stack.Count > 0)
                {
                    var top = Stack.Peek();
                    if (!top.MoveNext()) { Stack.Pop(); continue; }
                    if (top.Current is IEnumerator nested) { Stack.Push(nested); continue; }
                    return;
                }
                Finish(null);
            }
            catch (Exception e) { Finish(e); }
        }

        static void Finish(Exception error)
        {
            EditorApplication.update -= Step;
            _running = false;
            Stack.Clear();
            try { AudioListener.volume = _oldVolume; } catch { /* not playing */ }
            RestoreGameView();
            if (_hadTips) PlayerPrefs.SetString(TipsKey, _oldTips); else PlayerPrefs.DeleteKey(TipsKey);
            PlayerPrefs.Save();
            GameBootstrap.FreshClass = null;
            double secs = EditorApplication.timeSinceStartup - _startedAt;
            if (error != null) Debug.LogError("[UxCapture] stopped: " + error);
            Debug.Log("[UxCapture] " + _shots + " shots in " + secs.ToString("0") + " s -> " + _dir
                      + (Problems.Count > 0 ? "\n  problems:\n  - " + string.Join("\n  - ", Problems) : ""));
            EditorApplication.isPlaying = false; // GameBootstrap.NoSaves stays on until the edit mode is back (OnPlayMode)
        }

        // ---------- the run ----------

        static IEnumerator Init()
        {
            _dir = NextDir();
            Directory.CreateDirectory(_dir);
            _hadTips = PlayerPrefs.HasKey(TipsKey);
            _oldTips = PlayerPrefs.GetString(TipsKey, "");
            FirstOpenCard.Persist = false;
            _oldVolume = AudioListener.volume;
            SetGameViewSize(Width, Height);
            yield return Frames(20);
            AudioListener.volume = 0f;
        }

        static IEnumerator Main()
        {
            yield return Init();

            foreach (var cls in SkillBook.PlayableClasses)
                yield return ClassShots(cls);

            yield return Reload("ashknight");
            yield return Prepare();
            yield return Scenes();
        }

        static IEnumerator Reload(string freshClass)
        {
            object old = _boot; // reference compare: a destroyed Unity object would equal null under ==
            PlayerPrefs.SetString(TipsKey, ""); // the tips show as they do for a new account
            GameBootstrap.CaptureReload(freshClass);
            yield return Frames(5);
            double until = EditorApplication.timeSinceStartup + 30.0;
            while (true)
            {
                var found = UnityEngine.Object.FindAnyObjectByType<GameBootstrap>();
                if (found != null && !ReferenceEquals(found, old) && found.World != null) { _boot = found; break; }
                if (EditorApplication.timeSinceStartup > until) throw new Exception("no GameBootstrap came up after the scene reload (is " + SceneBuilder.ScenePath + " the scene being played?)");
                yield return null;
            }
            _boot.CaptureQuiet = false;
            yield return Seconds(0.5f);
        }

        static IEnumerator ClassShots(string cls)
        {
            yield return Reload(cls);
            yield return Seconds(2f); // two seconds of the hunt, the opening tips on screen
            yield return Shot("class_" + cls + "_0_start");

            // First drop: stop on the tick that makes one.
            yield return FastForward(w => w.Events.Any(e => e.Type == SimEventType.Drop), "first drop of " + cls);
            yield return Seconds(1.5f); // a level-up or a legendary washes the frame for a moment
            yield return Shot("class_" + cls + "_1_firstdrop");

            yield return FastForward(w => w.Hero.Level >= 2, "Lv 2 of " + cls);
            yield return Seconds(1.5f); // a level-up or a legendary washes the frame for a moment
            yield return Shot("class_" + cls + "_2_lv2");

            yield return FastForward(w => w.Hero.Level >= 5, "Lv 5 of " + cls);
            yield return Seconds(1.5f); // a level-up or a legendary washes the frame for a moment
            yield return Shot("class_" + cls + "_3_lv5");
        }

        /// <summary>Steps the real tick path tick by tick (so a stop lands on the exact tick), a few per frame so the screen follows.</summary>
        static IEnumerator FastForward(Func<SimWorld, bool> until, string what, int maxTicks = MaxTicks)
        {
            var w = _boot.World;
            int ticks = 0;
            while (ticks < maxTicks)
            {
                for (int i = 0; i < TicksPerFrame && ticks < maxTicks; i++, ticks++)
                {
                    _boot.CaptureStep(1);
                    if (until(w)) yield break;
                }
                yield return null;
            }
            Problems.Add("fast-forward gave up after " + maxTicks + " ticks: " + what + " (shot taken anyway)");
        }

        /// <summary>A Lv 14 Ashknight who has hunted a while: bag, codex, letters filled; the camp open.</summary>
        static IEnumerator Prepare()
        {
            var w = _boot.World;
            var h = w.Hero;
            while (h.Level < SceneLevel) w.GrantXpForTest(Mathf.Max(1, h.XpToNext - h.Xp));
            yield return FastForward(x => x.Kills >= 150, "150 kills for the scene hero");
            for (int i = 0; i < 8 && h.AugOffer != null; i++) w.ChooseAugment(0); // the first life's cards wait for the player and cover every shot
            if (!w.CampUnlocked) { w.CampUnlocked = true; Problems.Add("note: the camp was opened by hand (the act boss was not reached)"); }
            _boot.CaptureStep(1); // lets TrackMenus see the new unlocks on the next frame
            yield return Quiet();
        }

        /// <summary>Freezes the sim, hides cards, tips and toasts, and waits until no loot card is still playing.</summary>
        static IEnumerator Quiet()
        {
            _boot.CaptureFrozen = true; // from here no drop, card or flash arrives by itself
            _boot.CaptureQuiet = true;
            // The legendary finds queued so far still play their cards: wait until none has shown for four seconds.
            var reveal = _boot.Ui.Root.Find("Loot Reveal");
            double quietSince = EditorApplication.timeSinceStartup, giveUp = quietSince + 60.0;
            while (EditorApplication.timeSinceStartup - quietSince < 4.0)
            {
                if (reveal != null && reveal.gameObject.activeSelf) quietSince = EditorApplication.timeSinceStartup;
                if (EditorApplication.timeSinceStartup > giveUp) { Problems.Add("a loot card was still showing after 60 s"); break; }
                yield return null;
            }
            yield return Frames(10);
        }

        static IEnumerator Scenes()
        {
            var b = _boot;
            b.CaptureCloseAll();
            yield return Settle();
            yield return Shot("scene_01_hud_only");

            yield return Open(MenuId.Bag, "Gear Panel");
            yield return Shot("scene_02_bag");
            Action off = HoverBagItem();
            yield return Seconds(0.3f);
            yield return Shot("scene_03_bag_tooltip");
            off?.Invoke();

            yield return Open(MenuId.Character, "Character Panel");
            yield return Shot("scene_04_character");

            string[] ring = { "place", "sigil", "resonance", "presets" };
            for (int t = 0; t < ring.Length; t++)
            {
                yield return Open(MenuId.Ring, "Ring Panel");
                ClickTab("Ring Panel", t);
                yield return Settle();
                yield return Shot("scene_" + (5 + t).ToString("00") + "_ring_" + ring[t]);
            }

            yield return Open(MenuId.Tree, "Skill Tree");
            ClickTab("Skill Tree", 0);
            yield return Settle();
            yield return Shot("scene_09_tree_branch");
            ClickTab("Skill Tree", 3);
            yield return Settle();
            yield return Shot("scene_10_tree_traits");

            yield return Open(MenuId.Camp, "Camp Panel");
            yield return Shot("scene_11_camp");

            string[] codex = { "enemies", "evolutions", "resonances", "goals", "gear" };
            for (int t = 0; t < codex.Length; t++)
            {
                yield return Open(MenuId.Codex, "Codex Panel");
                ClickTab("Codex Panel", t);
                yield return Settle();
                yield return Shot("scene_" + (12 + t).ToString("00") + "_codex_" + codex[t]);
            }

            yield return Open(MenuId.Story, "Mailbox Panel");
            yield return Shot("scene_17_story");
            yield return Open(MenuId.Journal, "Journal Panel");
            yield return Shot("scene_18_journal");
            yield return Open(MenuId.Settings, "Settings Panel");
            yield return Shot("scene_19_settings");
            yield return Open(MenuId.Help, "Help Panel");
            yield return Shot("scene_20_help");

            b.CaptureEscMenu();
            yield return Settle();
            if (!Active("Esc Menu")) Problems.Add("scene_21: the game menu is not open");
            yield return Shot("scene_21_esc_menu");

            b.CaptureCloseAll();
            yield return Settle();
            off = HoverHudSkill();
            yield return Seconds(1.5f); // a level-up or a legendary washes the frame for a moment
            yield return Shot("scene_22_hud_skill_tooltip");
            off?.Invoke();
            b.CaptureCloseAll();
        }

        // ---------- the flow set (critique 15) ----------

        static Func<SimWorld, bool> Safe(Func<SimWorld, bool> p) => x =>
        {
            if (x.Hero.Stats.Hp < x.Hero.Stats.MaxHp * 0.5f) x.Hero.Stats.Hp = x.Hero.Stats.MaxHp;
            return p(x);
        };

        static void PickAug(SimWorld w) { for (int i = 0; i < 8 && w.Hero.AugOffer != null; i++) w.ChooseAugment(0); }

        static void GrantTo(SimWorld w, int level)
        {
            while (w.Hero.Level < level) { w.GrantXpForTest(Mathf.Max(1, w.Hero.XpToNext - w.Hero.Xp)); PickAug(w); }
        }

        static void Heal(SimWorld w) { if (w.Hero.Stats.Hp < w.Hero.Stats.MaxHp * 0.3f) w.Hero.Stats.Hp = w.Hero.Stats.MaxHp; }

        /// <summary>
        /// What a new player sees, in order, with the real clock where it matters: the character screen, the first 30 seconds,
        /// the first drop and level-ups with the menus they open, the first death, the act I boss and the first town, Lv 60 and
        /// the rebirth. Built with LK_DEMO it takes <see cref="DemoFlow"/> instead. Nothing is saved.
        /// </summary>
        static IEnumerator FlowMain()
        {
            yield return Init();
            yield return Reload("ashknight");
            var w = _boot.World;
            _boot.CaptureQuiet = false;
            _boot.CaptureClassSelect(true);
            yield return Seconds(1.5f);
            yield return Shot("flow_01_class_select");
            _boot.CaptureClassSelect(false);

            // the first 30 seconds on the real clock
            double t0 = EditorApplication.timeSinceStartup;
            float[] marks = { 1.2f, 5f, 12f, 20f, 30f };
            for (int i = 0; i < marks.Length; i++)
            {
                while (EditorApplication.timeSinceStartup - t0 < marks[i]) { Heal(w); yield return null; }
                yield return Shot("flow_" + (2 + i).ToString("00") + "_first_" + ((int)marks[i]) + "s");
            }
            _boot.CaptureFrozen = true;

            yield return FastForward(Safe(x => x.Events.Any(e => e.Type == SimEventType.Drop)), "a drop");
            yield return Seconds(0.8f);
            yield return Shot("flow_07_first_drop");

            yield return FastForward(Safe(x => x.Hero.Level >= 2), "Lv 2");
            yield return Seconds(0.5f);
            yield return Shot("flow_08_lv2");
            yield return Seconds(2.5f);
            yield return Shot("flow_09_lv2_after");
            yield return Open(MenuId.Ring, "Ring Panel");
            yield return Seconds(0.5f);
            yield return Shot("flow_10_ring_first_open");
            _boot.CaptureCloseAll();

            yield return FastForward(Safe(x => x.Hero.Level >= 4), "Lv 4");
            yield return Seconds(0.5f);
            yield return Shot("flow_11_lv4");
            yield return Open(MenuId.Tree, "Skill Tree");
            yield return Seconds(0.5f);
            yield return Shot("flow_12_tree_first_open");
            _boot.CaptureCloseAll();

            // the first death (no town yet: back to the zone's first floor); the augment cards are answered first so they do not cover it
            PickAug(w);
            yield return Seconds(2f);
            w.Hero.Stats.Hp = 0f;
            _boot.CaptureStep(1);
            yield return Seconds(0.35f);
            yield return Shot("flow_13_first_death");
            yield return Seconds(2.5f);
            yield return Shot("flow_14_death_after");

            // the act I boss
            PickAug(w);
            GrantTo(w, 16);
            w.GoToFloor(SimWorld.ActBossFloorInAct);
            _boot.CaptureStep(5);
            yield return Seconds(1f);
            yield return Shot("flow_15_boss_floor");
            _boot.CaptureFrozen = false;
            double until = EditorApplication.timeSinceStartup + 3.5;
            while (EditorApplication.timeSinceStartup < until) { PickAug(w); w.Hero.Stats.Hp = w.Hero.Stats.MaxHp; yield return null; }
            yield return Shot("flow_16_boss_fight");
            _boot.CaptureFrozen = true;
            SetBossHp(w, 0.0005f);
            yield return FastForward(Safe(x => !x.Enemies.Any(e => e.Alive && e.Boss)), "the act I boss falling", 3000);
            yield return Seconds(0.4f);
            yield return Shot("flow_17_boss_down");
            yield return Seconds(2.5f);
            yield return Shot("flow_18_boss_loot");
            yield return FastForward(Safe(x => x.InTown), "the first town", 3000);
            yield return Seconds(0.5f);
            yield return Shot("flow_19_town_arrival");
            yield return Seconds(3f);
            yield return Shot("flow_20_town_3s");
            _boot.CaptureFrozen = false;
            yield return Seconds(4f);
            yield return Shot("flow_21_town_walk");
            _boot.CaptureFrozen = true;
            yield return Open(MenuId.Camp, "Camp Panel");
            w.HoldTown();
            yield return Shot("flow_22_town_window");
            _boot.CaptureCloseAll();

            // a death with the town open: the hero wakes up there
            w.LeaveTown();
            _boot.CaptureStep(20);
            w.Hero.Stats.Hp = 0f;
            _boot.CaptureStep(1);
            yield return Seconds(0.35f);
            yield return Shot("flow_23_death_town");
            yield return Seconds(2.5f);
            yield return Shot("flow_24_death_town_after");

            // Lv 60 (on a floor, where the banner shows) and the rebirth
            w.LeaveTown();
            _boot.CaptureStep(20);
            PickAug(w);
            GrantTo(w, 59);
            w.GrantXpForTest(Mathf.Max(1, w.Hero.XpToNext - w.Hero.Xp));
            _boot.CaptureStep(1);
            yield return Seconds(0.5f);
            yield return Shot("flow_25_lv60");
            PickAug(w);
            w.RequestTown();
            yield return FastForward(x => { x.HoldTown(); return x.InTown && (x.Hero.Pos - TownMap.Plaza).Length < 1.5f; }, "the hero in the plaza", 400);
            w.HoldTown();
            // some hunting past the cap: the grey ember a rebirth turns on
            int guard = 0;
            while (w.PendingEmber < 3 && guard++ < 60) w.GrantXpForTest((int)Math.Min(int.MaxValue / 4, SimWorld.EmberCost(1)));
            _boot.CaptureStep(1);
            yield return Seconds(3.5f);
            yield return Shot("flow_26_lv60_hud");
            _boot.CaptureStation(3);
            yield return Settle();
            yield return Shot("flow_27_campfire");
            _boot.CaptureRebirth(false);
            yield return Settle();
            yield return Shot("flow_28_rebirth_ask");
            _boot.CaptureRebirth(true);
            _boot.CaptureCloseAll();
            _boot.CaptureStep(1);
            yield return Seconds(0.3f);
            yield return Shot("flow_29_rebirth_now");
            yield return Seconds(0.7f);
            yield return Shot("flow_29b_rebirth_wash");
            _boot.CaptureFrozen = false;
            yield return Seconds(3f);
            yield return Shot("flow_30_rebirth_3s");
            yield return Seconds(6f);
            yield return Shot("flow_31_rebirth_9s");
            _boot.CaptureFrozen = true;
        }

        /// <summary>The demo (built with LK_DEMO): the character screen, Lv 59, the Lv 60 moment, the end card and what stays shut.</summary>
        static IEnumerator DemoFlow()
        {
            yield return Init();
            yield return Reload("ashknight");
            var w = _boot.World;
            _boot.CaptureQuiet = false;
            if (!Edition.Demo) Problems.Add("demo flow without the LK_DEMO define");
            _boot.CaptureClassSelect(true);
            yield return Seconds(1.5f);
            yield return Shot("demo_01_class_select");
            _boot.CaptureClassSelect(false);
            _boot.CaptureFrozen = true;
            w.CampUnlocked = true;
            GrantTo(w, 59);
            _boot.CaptureStep(2);
            yield return Seconds(3f);
            yield return Shot("demo_02_lv59");
            w.GrantXpForTest(Mathf.Max(1, w.Hero.XpToNext - w.Hero.Xp));
            _boot.CaptureStep(1);
            yield return Seconds(0.4f);
            yield return Shot("demo_03_lv60_moment");
            // the end card waits for the augment card and other asks; take them as they come
            double until = EditorApplication.timeSinceStartup + 12.0;
            bool seen = false;
            while (EditorApplication.timeSinceStartup < until)
            {
                PickAug(w);
                _boot.CaptureStep(1);
                if (_boot.DemoEndOpen) { seen = true; break; }
                yield return null;
            }
            if (!seen) Problems.Add("demo end card never opened");
            yield return Seconds(1.0f);
            yield return Shot("demo_04_end_card");
            _boot.CaptureCloseAll();
            yield return Seconds(1.0f);
            yield return Shot("demo_05_after_card");
            _boot.CaptureStation(3);
            yield return Settle();
            yield return Shot("demo_06_campfire");
            _boot.CaptureCloseAll();
            w.RequestTown();
            yield return FastForward(x => { x.HoldTown(); return x.InTown && (x.Hero.Pos - TownMap.Plaza).Length < 1.5f; }, "the hero in the plaza", 400);
            w.HoldTown();
            yield return Seconds(0.8f);
            yield return Shot("demo_07_town");
        }

        // ---------- the late-game set ----------

        const int DungeonTier = 20; // two omens; a preview-geared party cannot clear much more, and the door shows the record tier (50) anyway

        /// <summary>
        /// 통합 100 Ashknight (the F1 후반 미리보기 hero, act VI gear): the hunt, the town with the nightmare door open, the door
        /// with a full party, then a four-hero dungeon: floor HUD, a fall and the revive, the boss floor with its danger zones in
        /// the hero's own effects, the result card; and a second, wiped run for that result. All in memory, nothing saved.
        /// </summary>
        static IEnumerator LateMain()
        {
            yield return Init();
            yield return Reload("ashknight");
            var w = _boot.World;
            w.ApplyLatePreview();
            w.CampUnlocked = true;
            w.NightmareRecord.Unlocked = true;
            w.NightmareRecord.MaxTier = 60;
            w.NightmareRecord.BestTier = 50;
            w.NightmareRecord.RunCount = 31;
            int kills0 = w.Kills;
            yield return FastForward(x => x.Kills >= kills0 + 120, "120 kills at integrated 100");
            for (int i = 0; i < 8 && w.Hero.AugOffer != null; i++) w.ChooseAugment(0);
            yield return Quiet();
            yield return Seconds(5f); // the zone banner of the first floor has gone by now
            yield return Shot("late_01_hunt_hud");

            // the same fight with the real clock running: effects, numbers and the boss bar as a player sees them
            // (a new augment card is picked at once: it would cover the shot, and the town after it)
            _boot.CaptureFrozen = false;
            _boot.CaptureQuiet = false;
            double liveUntil = EditorApplication.timeSinceStartup + 3.5;
            while (EditorApplication.timeSinceStartup < liveUntil) { if (w.Hero.AugOffer != null) w.ChooseAugment(0); yield return null; }
            yield return Shot("late_02_hunt_live");
            _boot.CaptureFrozen = true;
            for (int i = 0; i < 8 && w.Hero.AugOffer != null; i++) w.ChooseAugment(0);
            yield return Seconds(2f);

            // ---- town ----
            _boot.CaptureQuiet = true;
            w.RequestTown();
            _boot.CaptureStep(2);
            yield return FastForward(x => { x.HoldTown(); return x.InTown && (x.Hero.Pos - TownMap.Plaza).Length < 1.5f; }, "the hero in the plaza", 400);
            w.HoldTown();
            yield return Seconds(0.5f);
            yield return Shot("late_03_town");
            yield return Open(MenuId.Camp, "Camp Panel");
            w.HoldTown();
            yield return Shot("late_04_town_window");
            // critique 14 13: the two cards that were half empty (campfire, cartographer)
            _boot.CaptureStation(3);
            yield return Settle();
            yield return Shot("late_04b_town_campfire");
            _boot.CaptureStation(2);
            yield return Settle();
            yield return Shot("late_04c_town_cartographer");
            _boot.CaptureCloseAll();

            // ---- the door ----
            var others = new List<SaveData>();
            NightmarePanel.CapturePartySaves = new Dictionary<string, SaveData>();
            int seed = 90;
            foreach (var cls in SkillBook.PlayableClasses)
            {
                if (cls == "ashknight") continue;
                var m = new SimWorld(seed++, cls);
                m.ApplyLatePreview();
                var save = m.ToSave();
                others.Add(save);
                NightmarePanel.CapturePartySaves[cls] = save;
            }
            NightmarePanel.Open();
            yield return Seconds(0.5f);
            if (!Active("Nightmare Door")) Problems.Add("late_05: the door window did not open");
            yield return Shot("late_05_door_party4");
            _boot.CaptureCloseAll();
            w.HoldTown();

            // ---- the dungeon: a cleared run ----
            yield return EnterDungeon(others);
            var run = _boot.World.Dungeon;
            yield return Seconds(0.6f);
            yield return Shot("late_06_dungeon_start");
            yield return FastForward(x => { HealParty(run); return run.Progress >= 0.55f; }, "55% of the kill rate", 6000);
            HealParty(run);
            yield return Seconds(0.8f);
            yield return Shot("late_07_dungeon_mid");

            // a hero falls (the one at the back), then stands again
            var fallen = run.Members[run.Members.Count - 1];
            fallen.Hero.CheatDeathReady = double.MaxValue; // the 불사 talent would stand it up at once
            fallen.Hero.Stats.Hp = 0f;
            _boot.CaptureStep(2);
            yield return Seconds(0.8f);
            yield return Shot("late_08_party_down");
            yield return FastForward(x => { foreach (var m in run.Members) if (m != fallen && !m.Down) m.Hero.Stats.Hp = m.Hero.Stats.MaxHp; return !fallen.Down; }, "the fallen hero standing again", 400);
            yield return Seconds(0.4f);
            yield return Shot("late_09_party_revived");
            HealParty(run);

            // the boss floor
            typeof(SimWorld).GetMethod("EnterNightmareFloor", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_boot.World, new object[] { Nightmare.Floors });
            _boot.CaptureStep(5);
            yield return Seconds(1.2f);
            yield return Shot("late_10_boss_enter");
            var tel = typeof(SimWorld).GetField("_telegraphs", BindingFlags.NonPublic | BindingFlags.Instance);
            int Count() => ((System.Collections.ICollection)tel.GetValue(_boot.World)).Count;
            SetBossHp(_boot.World, 0.6f); // phase 2: the barrage
            yield return FastForward(x => { HealParty(run); return Count() > 0; }, "a boss danger zone (phase 2)", 600);
            _boot.CaptureStep(1);
            LogTelegraphs(tel);
            yield return Seconds(0.3f);
            yield return Shot("late_11_boss_telegraph");
            _boot.CaptureStep(6);
            yield return Seconds(0.2f);
            yield return Shot("late_11b_boss_telegraph_later");
            HealParty(run);
            SetBossHp(_boot.World, 0.3f); // phase 3: the nova
            yield return FastForward(x => { HealParty(run); return Count() > 1; }, "boss danger zones (phase 3)", 800);
            _boot.CaptureStep(2);
            yield return Seconds(0.3f);
            yield return Shot("late_12_boss_phase3");
            HealParty(run);

            // the result: the boss falls
            SetBossHp(_boot.World, 0.0005f);
            yield return FastForward(x => { HealParty(run); return run.State != NightmareState.Running; }, "the run ending", 3000);
            yield return Seconds(2.5f);
            yield return Shot("late_13_result_cleared");
            yield return GoHome();

            // ---- a wiped run ----
            yield return EnterDungeon(others);
            run = _boot.World.Dungeon;
            _boot.CaptureStep(30);
            foreach (var m in run.Members) { m.Hero.CheatDeathReady = double.MaxValue; m.Hero.Stats.Hp = 0f; }
            _boot.CaptureStep(3);
            yield return Seconds(2.5f);
            yield return Shot("late_14_result_wiped");
            yield return GoHome();
        }

        static IEnumerator EnterDungeon(List<SaveData> others)
        {
            _boot.CaptureCloseAll();
            object old = _boot;
            var idle = _boot.World;
            NightmarePanel.CaptureEnter(idle, idle.ToSave(), others, DungeonTier, 4242);
            yield return WaitBoot(old, true);
            _boot.CaptureQuiet = false;
            _boot.CaptureFrozen = true;
        }

        static IEnumerator GoHome()
        {
            object old = _boot;
            typeof(GameBootstrap).GetMethod("GoHomeFromNightmare", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_boot, null);
            yield return WaitBoot(old, false);
            _boot.CaptureFrozen = true;
        }

        static IEnumerator WaitBoot(object old, bool dungeon)
        {
            yield return Frames(5);
            double until = EditorApplication.timeSinceStartup + 30.0;
            while (true)
            {
                var found = UnityEngine.Object.FindAnyObjectByType<GameBootstrap>();
                if (found != null && !ReferenceEquals(found, old) && found.World != null && found.World.InNightmare == dungeon) { _boot = found; break; }
                if (EditorApplication.timeSinceStartup > until) throw new Exception("no GameBootstrap came up after the dungeon door (dungeon " + dungeon + ")");
                yield return null;
            }
            yield return Seconds(0.5f);
        }

        /// <summary>Where each live danger zone is and where the heroes stand (the log says whether a zone was drawn under the pile of effects).</summary>
        static void LogTelegraphs(FieldInfo tel)
        {
            var sb = new System.Text.StringBuilder("[UxCapture] danger zones:");
            foreach (var o in (System.Collections.IEnumerable)tel.GetValue(_boot.World))
            {
                var t = o.GetType();
                sb.Append(" pos=" + t.GetField("Pos").GetValue(o) + " r=" + t.GetField("Radius").GetValue(o) + " at=" + t.GetField("At").GetValue(o));
            }
            sb.Append(" | time " + _boot.World.Time.ToString("0.0") + " | heroes");
            foreach (var m in _boot.World.Dungeon.Members) sb.Append(" " + m.Hero.ClassId + "@" + m.Hero.Pos);
            Debug.Log(sb.ToString());
        }

        static void HealParty(NightmareRun run)
        {
            foreach (var m in run.Members) if (!m.Down) m.Hero.Stats.Hp = m.Hero.Stats.MaxHp;
        }

        static void SetBossHp(SimWorld w, float fraction)
        {
            foreach (var e in w.Enemies)
                if (e.Alive && e.Boss) e.Stats.Hp = Mathf.Max(1f, e.Stats.MaxHp * fraction);
        }

        // ---------- scene helpers ----------

        static IEnumerator Open(MenuId menu, string windowName)
        {
            _boot.CaptureOpen(menu);
            yield return Settle();
            if (!Active(windowName)) Problems.Add("window '" + windowName + "' did not open for " + menu);
        }

        /// <summary>Frames for a window to lay out, an animation to land and the hover and tab states to refresh.</summary>
        static IEnumerator Settle() => Seconds(0.35f);

        static bool Active(string windowName)
        {
            var t = _boot.Ui.Root.Find(windowName);
            return t != null && t.gameObject.activeInHierarchy;
        }

        /// <summary>The window's tab buttons are the Buttons on its tab row (y 32, 22 tall), left to right.</summary>
        static void ClickTab(string windowName, int index)
        {
            var win = _boot.Ui.Root.Find(windowName);
            if (win == null) { Problems.Add("no window '" + windowName + "' to switch tabs in"); return; }
            var tabs = win.GetComponentsInChildren<Button>(false)
                .Where(b => b.transform.parent == win)
                .Select(b => (btn: b, rt: (RectTransform)b.transform))
                .Where(p => Mathf.Abs(p.rt.anchoredPosition.y + UiKit.TabY) < 0.5f && Mathf.Abs(p.rt.sizeDelta.y - UiKit.TabH) < 0.5f)
                .OrderBy(p => p.rt.anchoredPosition.x).ToList();
            if (index >= tabs.Count) { Problems.Add(windowName + ": tab " + index + " not found (" + tabs.Count + " tabs)"); return; }
            tabs[index].btn.onClick.Invoke();
        }

        /// <summary>Points at the first bag or worn slot that shows an item tooltip. Returns the undo.</summary>
        static Action HoverBagItem()
        {
            var win = _boot.Ui.Root.Find("Gear Panel");
            var tip = _boot.Ui.Root.Find("Item Tooltip");
            // Last to first: the worn sockets come first in the window, and the bag item (with its compare) is the better shot.
            if (win != null && tip != null)
                foreach (var p in win.GetComponentsInChildren<UiPointer>(false).Where(p => p.name == "slot").Reverse())
                {
                    p.Enter?.Invoke();
                    if (tip.gameObject.activeSelf) return () => p.Exit?.Invoke();
                    p.Exit?.Invoke();
                }
            Problems.Add("scene_03: no bag slot produced an item tooltip (empty bag?)");
            return null;
        }

        /// <summary>Points at the first skill slot of the HUD bar.</summary>
        static Action HoverHudSkill()
        {
            var slots = _boot.Ui.Root.GetComponentsInChildren<UiPointer>(false)
                .Where(p => p.name == "ui/ui2_cell_hover")
                .OrderBy(p => ((RectTransform)p.transform).position.x).ToList();
            if (slots.Count == 0) { Problems.Add("scene_22: no HUD skill slot found to hover"); return null; }
            slots[0].Enter?.Invoke();
            return () => slots[0].Exit?.Invoke();
        }

        // ---------- screenshots ----------

        /// <summary>Real seconds (the game's flashes, fades and card animations run on real time; frames are far faster here).</summary>
        static IEnumerator Seconds(float t)
        {
            double until = EditorApplication.timeSinceStartup + t;
            while (EditorApplication.timeSinceStartup < until) yield return null;
        }

        static IEnumerator Frames(int n)
        {
            int target = Time.frameCount + n;
            while (Time.frameCount < target) yield return null;
        }

        static IEnumerator Shot(string name)
        {
            var path = Path.Combine(_dir, name + ".png");
            // A level-up or a big blow washes the whole frame out for a moment: wait it out and take the shot again.
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (File.Exists(path)) File.Delete(path);
                ForceRepaint();
                yield return Frames(2);
                ScreenCapture.CaptureScreenshot(path); // written at the end of the frame
                long last = -1;
                for (int i = 0; i < 600; i++)
                {
                    yield return null;
                    long len = File.Exists(path) ? new FileInfo(path).Length : -1;
                    if (len > 0 && len == last) break;
                    last = len;
                }
                if (!File.Exists(path)) { Problems.Add(name + ": the file was never written"); yield break; }
                float b = Brightness(path);
                if (b <= WashedOut) break;
                if (attempt == 3) Problems.Add(name + ": still washed out after 4 tries (brightness " + b.ToString("0.00") + ")");
                else yield return Seconds(1f);
            }
            _shots++;
            if (Screen.width != Width || Screen.height != Height) Problems.Add(name + ": screen is " + Screen.width + "x" + Screen.height + ", not " + Width + "x" + Height);
        }

        /// <summary>Mean brightness 0..1 from a sparse sample of the picture.</summary>
        static float Brightness(string path)
        {
            var tex = new Texture2D(2, 2);
            try
            {
                tex.LoadImage(File.ReadAllBytes(path));
                var px = tex.GetPixels32();
                double sum = 0;
                int n = 0;
                for (int i = 0; i < px.Length; i += 997, n++) sum += (px[i].r + px[i].g + px[i].b) / 765.0;
                return n == 0 ? 0f : (float)(sum / n);
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        static void ForceRepaint()
        {
            var gv = GameViewWindow(false);
            if (gv != null) gv.Repaint();
        }

        // ---------- Game view size (internal editor API, by reflection) ----------

        static readonly Assembly EditorAsm = typeof(Editor).Assembly;

        static EditorWindow GameViewWindow(bool show)
        {
            var type = EditorAsm.GetType("UnityEditor.GameView");
            if (show) return EditorWindow.GetWindow(type);
            var all = Resources.FindObjectsOfTypeAll(type);
            return all.Length > 0 ? (EditorWindow)all[0] : null;
        }

        static void SetGameViewSize(int w, int h)
        {
            var gv = GameViewWindow(true);
            var gvType = gv.GetType();
            var sizesType = EditorAsm.GetType("UnityEditor.GameViewSizes");
            var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = singleton.GetProperty("instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            var group = sizesType.GetProperty("currentGroup").GetValue(sizes);
            var groupType = group.GetType();
            int count = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
            int index = -1;
            for (int i = 0; i < count; i++)
            {
                var s = groupType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                var st = s.GetType();
                if ((int)st.GetProperty("width").GetValue(s) == w && (int)st.GetProperty("height").GetValue(s) == h
                    && st.GetProperty("sizeType").GetValue(s).ToString() == "FixedResolution") { index = i; break; }
            }
            if (index < 0)
            {
                var sizeType = EditorAsm.GetType("UnityEditor.GameViewSize");
                var kind = Enum.Parse(EditorAsm.GetType("UnityEditor.GameViewSizeType"), "FixedResolution");
                var size = Activator.CreateInstance(sizeType, kind, w, h, "UxCapture " + w + "x" + h);
                groupType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                index = count;
            }
            var prop = gvType.GetProperty("selectedSizeIndex", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            _oldSizeIndex = (int)prop.GetValue(gv);
            prop.SetValue(gv, index);
            gv.Repaint();
        }

        static void RestoreGameView()
        {
            if (_oldSizeIndex < 0) return;
            try
            {
                var gv = GameViewWindow(false);
                if (gv != null)
                    gv.GetType().GetProperty("selectedSizeIndex", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(gv, _oldSizeIndex);
            }
            catch (Exception e) { Debug.LogWarning("[UxCapture] could not restore the Game view size: " + e.Message); }
            _oldSizeIndex = -1;
        }

        // ---------- output folder ----------

        static string NextDir()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "progress", "ux_audit"));
            int n = 1;
            if (Directory.Exists(root))
                foreach (var d in Directory.GetDirectories(root))
                {
                    var name = Path.GetFileName(d);
                    if (name.StartsWith("iter") && int.TryParse(name.Substring(4), out int k)) n = Math.Max(n, k + 1);
                }
            return Path.Combine(root, "iter" + n);
        }
    }
}
