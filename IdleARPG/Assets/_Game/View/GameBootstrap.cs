using System;
using Lanternkeeper.Platform;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Scene entry point: loads the save (and applies offline progress), owns the SimWorld, drives 10 Hz ticks,
    /// keeps the views in step, and autosaves (GDD §13, §19).
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] SpriteCatalog catalog;
        [SerializeField] Material spriteMaterial;
        [Tooltip("Sprite-Lit-Default: world sprites react to the 2D lights.")]
        [SerializeField] Material litMaterial;
        [SerializeField] int seed = 1;
        [SerializeField, Range(0.25f, 8f)] float simSpeed = 1f;
        [SerializeField] Camera cam;
        [SerializeField] bool useSaves = true;

        const float AutosaveSeconds = 60f, BackupSeconds = 20f * 60f;

        public SimWorld World { get; private set; }
        readonly SimClock _clock = new SimClock();
        WorldView _view;
        HudView _hud;
        UiKit _ui;
        GearPanel _gear;
        CharacterPanel _character;
        CampPanel _camp;
        TownView _town; // 11-25 잿빛 마을
        bool _townCam;
        SkillTreePanel _talents; // 기억의 나무 (11-21) took the talent list's place: T and the menu open it
        CodexPanel _codex;
        RingPanel _ringPanel;
        ClassSelectPanel _classSelect;
        FirstTips _tips;
        EventPrompt _eventPrompt;
        LootReveal _reveal;
        bool _hudHiddenForClass;
        bool _firstRun;
        OfflinePanel _offline;
        DemoEndCard _demoEnd;
        // 12-01 처음부터 끝까지 (docs/specs/2026-12-01-full-journey.md): the title, the lines that open and close the story, the credits.
        TitleScreen _title;
        StoryLines _story;
        CreditsPanel _credits;
        Action _afterTitle; // what a load would have shown at once (the return summary, the zone's name) waits for the title
        static bool _launchDone; // the title belongs to the program's start, not to a scene reload
        float _endingIn = -1f; // seconds until an ending's lines (counted while nothing else is asking)
        bool _endingLast; // the nightmare's last tier, not the act VI boss
        AugmentPanel _augment;
        HuntPanel _hunt;
        LootBanner _banner;
        SaveSystem _saves;
        float _saveTimer, _backupTimer = BackupSeconds; // first save of a session rotates a backup (review 1-1)
        bool _saveSoon;
        Vector3 _camVel;

        void Awake()
        {
            // Pace frames by the display, not a software timer: targetFrameRate alone causes micro-stutter.
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
            if (cam == null) cam = Camera.main;
            if (catalog == null) catalog = ScriptableObject.CreateInstance<SpriteCatalog>();

            OfflineReport report = null;
            string warning = null;
            if (FreshClass != null) _classId = FreshClass; // UxCapture: a new hero in memory, nothing read from disk
            // 11-25 악몽 던전: after the door's reload, the dungeon's world (nothing saved while in it), or the parked idle
            // world coming home exactly as it was left (NightmarePanel).
            bool fromGate = false;
            if (NightmarePanel.TakeWorld(out var gateWorld, out bool inDungeon))
            {
                fromGate = true;
                World = gateWorld;
                _classId = World.Hero.ClassId;
                if (!inDungeon && useSaves && FreshClass == null) _saves = new SaveSystem(ClassDir(_classId));
            }
            else if (useSaves && FreshClass == null && !FreshLaunch)
            {
                try
                {
                    _classId = ReadActiveClass();
                    _saves = new SaveSystem(ClassDir(_classId));
                    var data = _saves.Load(out var source, out var result);
                    if (data != null)
                    {
                        World = SimWorld.FromSave(data);
                        double away = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - data.SavedAtUnix;
                        // GDD §7.1: idle hunting is one character at a time — the one you switched away from did not hunt.
                        report = _switchedClass ? null : World.ApplyOffline(away);
                        _switchedClass = false;
                        Debug.Log($"[Lanternkeeper] loaded {source}: Lv {World.Hero.Level}, floor {World.FloorIndex}, away {away:0}s");
                    }
                    else if (result == SaveSystem.LoadResult.NoSave && !System.IO.File.Exists(ActiveFile)) _firstRun = true; // GDD §7.1: choose a class
                    else if (result == SaveSystem.LoadResult.AllUnreadable)
                    {
                        // Never let a fresh game overwrite progress that only failed to load (review 1-1).
                        var kept = NoSaves ? "(not moved: saving is blocked)" : _saves.Quarantine(DateTime.UtcNow);
                        warning = "저장 데이터를 불러오지 못해 별도 보관 후 새로 시작했습니다";
                        Debug.LogWarning("[Lanternkeeper] no readable save; originals moved to " + kept);
                    }
                }
                catch (Exception e)
                {
                    _saves = null; // saving disabled this session rather than risking an overwrite
                    warning = "저장 폴더에 접근할 수 없어 이번 진행은 저장되지 않습니다";
                    Debug.LogWarning("[Lanternkeeper] save system unavailable: " + e.Message);
                }
            }
            else if (FreshLaunch && FreshClass == null) _firstRun = true; // -freshstart: a first launch, nothing read
            World ??= new SimWorld(seed, _classId);
            if (_saves != null) { AdoptAccountWick(); AdoptAccountUnlocks(); CodexAccount.Adopt(World); AdoptAccountNightmare(); }
            if (NightmarePanel.TakeJustReturned()) _saveSoon = true; // the dungeon's rewards are in: keep them at once

            _view = new WorldView(transform, World, catalog, spriteMaterial, litMaterial);
            _hud = new HudView(cam.transform, World, catalog, spriteMaterial, Diorama.HalfWidth, Diorama.HalfHeight);
            if (cam.GetComponent<AudioListener>() == null && FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            _audio = new AudioView(cam.transform, World);
            _audio.SetFocused(Application.isFocused); // P2-36: a game started by the login may begin behind other windows
            StartPlatform();
            _minimap = new MinimapView(cam.transform, World, catalog, spriteMaterial);
            _menu = new MenuBar(cam.transform, catalog, spriteMaterial);
            _debug = new DebugPanel(cam.transform, World, catalog, spriteMaterial);
            _cutIn = new UltimateCutIn(cam.transform, catalog, spriteMaterial);
            _fade = new ScreenFade(cam.transform, catalog, spriteMaterial);
            _audio.SetAct(Mathf.Min(World.ActLoop, EnemyRoster.Acts.Length - 1));
            ItemStyle.HasSprite = catalog.Has;
            _ui = new UiKit(catalog); // screen-space GUI (2026-11-21 재기획 §5.1); panels move onto it one by one
            _toasts = new ToastView(_ui);
            UiKit.Clicked = () => _audio.Ui("ui_click");
            _settings = new SettingsPanel(_ui) { OnPick = ChangeSetting, OnCharacters = OpenCharacters };
            _help = new HelpPanel(_ui);
            // Esc with nothing open: the game menu (critique 8 #7). Quit saves first.
            _escMenu = new EscMenu(_ui)
            {
                OnSettings = () => { _settings.Toggle(); RefreshSettings(); },
                OnCharacters = OpenCharacters,
                OnHelp = () => _help.Toggle(),
                OnCredits = () => _credits.Open(),
                OnQuit = () => { Save(); Application.Quit(); },
                OnAbandon = AskAbandon, // 11-25 악몽 던전: the character row gives the run up instead
            };
            _escMenu.SetDungeon(World.InNightmare);
            _journal = new JournalPanel(_ui);
            _mailbox = new MailboxPanel(_ui, World);
            _gear = new GearPanel(_ui, World);
            _character = new CharacterPanel(_ui, World);
            _camp = new CampPanel(_ui, World) { OnChanged = () => _saveSoon = true };
            // 11-25: the town in the world, its plates, return card, board and trophy hall (TownView).
            _town = new TownView(transform, World, catalog, litMaterial != null ? litMaterial : spriteMaterial, spriteMaterial, _view.Lights, _ui)
            {
                OpenCamp = i => { CloseAll(_camp); _camp.OpenStation(i); },
                CloseOthers = () => CloseAll(_town),
                Left = () => { if (_camp.Visible) _camp.Toggle(); _saveSoon = true; },
                Sound = id => _audio.Sfx(id),
                OpenNightmare = NightmarePanel.Open, // 악몽의 문 (the same path as W)
            };
            _view.Town = _town;
            _talents = new SkillTreePanel(_ui, World);
            _talents.OnChanged = () => _saveSoon = true;
            _codex = new CodexPanel(_ui, World);
            _ringPanel = new RingPanel(_ui, World);
            _nightmare = new NightmarePanel(_ui, World, LoadClassSave) { OnStart = EnterNightmare }; // 11-25 악몽의 문 (W)
            NightmarePanel.OpenDoor = OpenNightmareDoor; // the town's door calls NightmarePanel.Open()
            _gear.OnChanged = () => _saveSoon = true;
            _gear.OnSalvaged = _toasts.Salvaged;
            _gear.OnNotice = _toasts.Tip;
            _ringPanel.OnChanged = () => _saveSoon = true;
            // 재기획 §5.8: the screen HUD (lantern vial, skill bar, icon menu) replaces the world-space corner and menu.
            _hudBar = new HudBar(_ui, World) { OpenMenu = OpenFromMenu, HideUi = () => SetUiHidden(true) };
            // Critique 11: the town window's three link tabs open their places; no plate prints under the return card or the
            // HUD's skill card.
            _camp.OpenPlace = i => _town.OpenPlace(i);
            _town.Covers.Add(_town.ReturnCardBox);
            _town.Covers.Add(_hudBar.HoverCard);
            _hud.HideCorner();
            _menu.Hidden = true;
            _classSelect = new ClassSelectPanel(_ui) { OnPick = ChooseClass, OnDelete = AskDeleteCharacter, OnTrash = () => OpenTrash(null) };
            // 12-01: the title stands first at a launch (not on the door's or a class switch's reload, nor when the login started
            // the game minimized, nor for the capture tool's fresh hero).
            bool showTitle = !_launchDone && useSaves && FreshClass == null && !fromGate && !WindowsStartup.StartedFromStartup;
            _launchDone = true;
            if (_firstRun) { if (!showTitle) OpenClassSelect(null, false); _hud.SetVisible(false); _hudBar.Visible = false; _minimap.Hide(true); }
            else if (World.Kills == 0 && World.Hero.Level == 1)
            {
                // A brand-new hero: three short tips, then the hunt speaks for itself. They wait for the zone title and the
                // first kill (critique 10 P0-5: at 0 s they stood with the title and the cards as one block): see Update.
                _starterTips = true;
            }
            _offline = new OfflinePanel(_ui) { OnChanged = () => _saveSoon = true };
            _demoEnd = new DemoEndCard(_ui);
            _story = new StoryLines(_ui);
            _credits = new CreditsPanel(_ui);
            _title = new TitleScreen(_ui)
            {
                OnContinue = LeaveTitle,
                OnCharacters = () => { LeaveTitle(); if (!_firstRun) OpenClassSelect(World.Hero.ClassId, true); },
                OnSettings = () => { if (!_settings.Visible) { _settings.Toggle(); RefreshSettings(); } },
                OnCredits = () => _credits.Open(),
                OnQuit = () => { if (!_firstRun) Save(); Application.Quit(); }, // a first launch at the title has nothing to keep
            };
            _augment = new AugmentPanel(_ui, id => _audio.Sfx(id)) { OnChanged = () => _saveSoon = true };
            _hunt = new HuntPanel(_ui);
            _banner = new LootBanner(_ui);
            _hud.BossIntro = (name, lore) => _banner.Boss(name, lore, 4.5f); // critique 11 P0-4: one slot for the boss's words
            _tips = new FirstTips(_ui); // UX plan D4: first-time lines
            _eventPrompt = new EventPrompt(_ui); // UX plan D7: the event's choices as a box over the windows
            _reveal = new LootReveal(_ui); // 11-24: a legendary or unique find gets its own card
            _reveal.OnOpenBag = () => { if (!_gear.Visible) OpenFromMenu(0); };
            _reveal.OnEquipped = () => _saveSoon = true;
            // Its own sting as the card lands, apart from the drop's chime (critique 7 #1): 진화's swell for a unique, the
            // runeword's for a legendary.
            _reveal.OnShown = it => _audio.Sfx(it.Rarity >= Rarity.Unique ? "evolve" : "runeword"); // 11-25: 유물·신화 too
            // UX plan D5: a one-line card at the top of each window the first time it opens (the camp's only once it is open).
            foreach (var (win, menu) in IntroWindows)
            {
                var m = menu;
                var card = FirstOpenCard.Attach(_ui, win, m.ToString().ToLowerInvariant(), GameText.WindowIntro(m),
                    m == MenuId.Camp ? () => World.CampUnlocked : (Func<bool>)null);
                if (card != null) _introCards.Add(card);
            }
            if (report != null && !report.Empty)
            {
                if (World.TownUnlocked) World.EnterTown(TownReason.Return, World.FloorIndex); // 11-25: a return starts at home
                if (showTitle) _afterTitle += () => _offline.Show(report, World); else _offline.Show(report, World);
                Save(rotateNow: true); // lock in the offline reward at once; the pre-offline state becomes backup 1
            }
            if (warning != null) _hud.SetWarning(warning);
            if (!World.InNightmare)
            {
                if (showTitle) _afterTitle += () => ShowZone(World.Zone, World.ActLoop);
                else ShowZone(World.Zone, World.ActLoop); // the dungeon's banner comes from UpdateNightmare
            }
            if (showTitle) { _title.Show(_firstRun ? null : SkillBook.ClassName(_classId) + " · " + CharacterSummary(_classId)); ShowPlayHud(false); }
            if (NightmarePanel.TakeEnding()) { _endingIn = 1.5f; _endingLast = true; } // home from the last tier's first clear
            _view.OnTick();

            _ppc = cam.GetComponent<PixelPerfectCamera>();
            _presenter = new WorldPresenter(cam, _ppc);
            _view.Director.Ripple = _presenter.Ripple;
            _view.Director.ImpactFrame = _presenter.Impact;
            _view.Director.ZoomKick = _presenter.Kick;
            _zoom = GrowthZoom();
            SetupPostProcessing();

        }

        /// <summary>F11 / Alt+Enter: borderless fullscreen at the display's resolution, and back to the last window size.</summary>
        // ---------- characters (GDD §7.1: one per class, each with its own save) ----------

        string _classId = "ashknight";
        static bool _switchedClass;

        static string ActiveFile => System.IO.Path.Combine(SaveSystem.DefaultDir, "active_class.txt");

        /// <summary>GDD §11.5 / §12.5: the 심지 belongs to the account — every class burns the same wick ("level xp").</summary>
        static string WickFile => System.IO.Path.Combine(SaveSystem.DefaultDir, "account_wick.txt");

        void AdoptAccountWick()
        {
            try
            {
                if (!System.IO.File.Exists(WickFile)) return;
                var parts = System.IO.File.ReadAllText(WickFile).Trim().Split(' ');
                if (parts.Length < 2 || !int.TryParse(parts[0], out int level) || !long.TryParse(parts[1], out long xp)) return;
                var h = World.Hero;
                if (level < h.WickLevel || (level == h.WickLevel && xp <= h.WickXp)) return;
                h.WickLevel = level;
                h.WickXp = xp;
                HeroStats.Recompute(h);
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not read the account wick: " + e.Message); }
        }

        /// <summary>
        /// UX plan D2: menu unlocks belong to the account too — a second character never finds them shut again. Two lines,
        /// the opened menus and the looked-at ones, as <see cref="MenuId"/> numbers.
        /// </summary>
        static string UnlocksFile => System.IO.Path.Combine(SaveSystem.DefaultDir, "account_unlocks.txt");

        void AdoptAccountUnlocks()
        {
            try
            {
                if (!System.IO.File.Exists(UnlocksFile)) return;
                var lines = System.IO.File.ReadAllLines(UnlocksFile);
                World.AdoptUnlocks(lines.Length > 0 ? ParseMenus(lines[0]) : null, lines.Length > 1 ? ParseMenus(lines[1]) : null);
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not read the account unlocks: " + e.Message); }
        }

        static System.Collections.Generic.List<MenuId> ParseMenus(string line)
        {
            var list = new System.Collections.Generic.List<MenuId>();
            foreach (var part in line.Split(' '))
                if (int.TryParse(part, out int m) && m >= 0 && m < SimWorld.MenuCount) list.Add((MenuId)m);
            return list;
        }

        void StoreAccountUnlocks()
        {
            try
            {
                // The union with what the account already holds: this character may have opened fewer.
                var opened = new System.Collections.Generic.HashSet<MenuId>(World.MenusOpened);
                var seen = new System.Collections.Generic.HashSet<MenuId>(World.MenusSeen);
                if (System.IO.File.Exists(UnlocksFile))
                {
                    var lines = System.IO.File.ReadAllLines(UnlocksFile);
                    if (lines.Length > 0) opened.UnionWith(ParseMenus(lines[0]));
                    if (lines.Length > 1) seen.UnionWith(ParseMenus(lines[1]));
                }
                string Join(System.Collections.Generic.IEnumerable<MenuId> ms) { var sb = new System.Text.StringBuilder(); foreach (var m in ms) sb.Append((int)m).Append(' '); return sb.ToString().Trim(); }
                System.IO.File.WriteAllText(UnlocksFile, Join(opened) + "\n" + Join(seen));
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not write the account unlocks: " + e.Message); }
        }

        void StoreAccountWick()
        {
            var h = World.Hero;
            if (h.WickLevel <= 0 && h.WickXp <= 0) return;
            try { System.IO.File.WriteAllText(WickFile, h.WickLevel + " " + h.WickXp); }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not write the account wick: " + e.Message); }
        }

        /// <summary>The Ashknight keeps the original folder so saves from before classes still load.</summary>
        static string ClassDir(string classId) =>
            classId == "ashknight" ? SaveSystem.DefaultDir : System.IO.Path.Combine(SaveSystem.DefaultDir, classId);

        static string ReadActiveClass()
        {
            try
            {
                if (System.IO.File.Exists(ActiveFile))
                {
                    var id = System.IO.File.ReadAllText(ActiveFile).Trim();
                    if (Array.IndexOf(SkillBook.PlayableClasses, id) >= 0) return id;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] active class unreadable: " + e.Message); }
            return "ashknight";
        }

        /// <summary>설정 → 캐릭터 선택: the character screen over the paused hunt.</summary>
        void OpenCharacters()
        {
            if (DungeonLock("캐릭터 선택")) return; // the settings row and K; the game menu offers 포기하고 귀환 instead
            if (_settings.Visible) _settings.Toggle();
            OpenClassSelect(World.Hero.ClassId, true);
        }

        /// <summary>"Lv 23 · 3막 5층" for a class that has a character, null for none (read from its own save).</summary>
        string CharacterSummary(string classId)
        {
            if (World != null && classId == World.Hero.ClassId && !_firstRun) return Summary(World.Hero.Level, World.FloorIndex);
            if (FreshClass != null || FreshLaunch) return null; // a capture or -freshstart reads no save from disk (the cards then show a first launch: 새 캐릭터)
            try
            {
                var path = System.IO.Path.Combine(ClassDir(classId), SaveSystem.MainFile);
                if (!System.IO.File.Exists(path) || !SaveSystem.TryDecode(System.IO.File.ReadAllText(path), out var d) || d == null) return null;
                if (d.ClassId != null && d.ClassId != classId) return null;
                return Summary(d.Level, d.FloorIndex);
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not read a character: " + e.Message); return null; }
        }

        static string Summary(int level, int floorIndex) =>
            $"Lv {level} · 막 {EnemyRoster.ForAct(floorIndex / SimWorld.ActLength).Numeral} {floorIndex % SimWorld.ActLength + 1}/{SimWorld.ActLength}층"; // as the HUD says it, short enough for one card line (loop 4)

        /// <summary>데모판 (Edition): a class is shut while another class has the one character.</summary>
        bool DemoClassLocked(string classId) => Edition.ClassLocked(classId, SkillBook.PlayableClasses, c => CharacterSummary(c) != null);

        void ChooseClass(string classId)
        {
            if (DemoClassLocked(classId)) { _toasts.Setting(SkillBook.ClassName(classId) + " · " + Edition.LockedLine); UiKit.Play(UiKit.UiSound.Error); return; }
            // From the game: keep this character's progress before another one loads (the first launch has none yet).
            if (!_firstRun && classId != World.Hero.ClassId && useSaves && _saves != null) Save(rotateNow: false);
            if (!NoSaves)
            {
                try { System.IO.File.WriteAllText(ActiveFile, classId); }
                catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not remember the class: " + e.Message); }
            }
            _classSelect.Show(false);
            _hud.SetVisible(true);
            _hudBar.Visible = true;
            _minimap.Hide(false);
            if (classId == World.Hero.ClassId) return;
            _switchedClass = true;
            if (FreshLaunch) FreshClass = classId; // -freshstart: the chosen class starts new in memory as well
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        // ---------- 12-01 처음부터 끝까지: title, opening, endings, credits (docs/specs/2026-12-01-full-journey.md) ----------

        /// <summary>이어하기 (새로 시작 on the first launch): the title goes, the first launch hears the opening and chooses a class,
        /// and what the load held back (the return summary, the zone's name) comes now.</summary>
        void LeaveTitle()
        {
            _title.Hide();
            if (!_firstRun) ShowPlayHud(true); // the first launch keeps it hidden until a class is chosen (ChooseClass)
            if (_settings.Visible) _settings.Toggle();
            var after = _afterTitle;
            _afterTitle = null;
            if (_firstRun) _story.Play(null, StoryText.Opening, null, null, () => { OpenClassSelect(null, false); after?.Invoke(); });
            else after?.Invoke();
        }

        /// <summary>The play HUD (bars, orbs, menu, map) away while the title is up (build check 12-01: it showed through the veil).</summary>
        void ShowPlayHud(bool v)
        {
            _hud.SetVisible(v);
            _hudBar.Visible = v;
            _minimap.Hide(!v);
            if (!v) _hunt.Update(World, 0f, false, false); // its plate stood empty over the title (it is drawn only while hunting)
        }

        /// <summary>The title or the story's lines are up: their keys only (the caller holds the world).</summary>
        void UpdateFrontScreens()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
            bool right = mouse != null && mouse.rightButton.wasPressedThisFrame;
            float dt = Time.unscaledDeltaTime;
            if (_credits.Visible) { UpdateCredits(); return; }
            if (_story.Visible)
            {
                if (esc) { _story.Dismiss(); return; }
                bool press = (kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame);
                _story.Update(dt, press && Application.isFocused);
                return;
            }
            _title.Update(dt);
            if (_ui.ConfirmOpen) { if (esc || right) _ui.CloseConfirm(); return; }
            if (_settings.Visible)
            {
                if (esc || right) { if (!_settings.CloseSystem()) _settings.Toggle(); }
                return;
            }
            if (kb != null && Application.isFocused && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                LeaveTitle();
        }

        bool _creditsEnd; // the roll after an ending closes by itself
        bool _hudHiddenForCredits;
        int _storyPreview;

        /// <summary>F1 → E: the opening, then the act VI end, then the last tier's end (with its roll), one per press.</summary>
        void PreviewStory()
        {
            int k = _storyPreview++ % 3;
            if (k == 0) _story.Play(null, StoryText.Opening, null, null, null);
            else PlayEnding(k == 2); // at once: the real one waits for the cards and windows (UpdateEnding)
        }

        /// <summary>The roll moves and takes Esc; an ending's roll closes once it has stood at its end.</summary>
        void UpdateCredits()
        {
            // The HUD's menu lifts itself over every window each frame: away while the roll is up (build check 12-01).
            if (!_credits.Visible) { if (_hudHiddenForCredits) { _hudHiddenForCredits = false; _hudBar.Visible = true; } return; }
            if (_hudBar.Visible) { _hudBar.Visible = false; _hudHiddenForCredits = true; }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            _credits.Update(Time.unscaledDeltaTime, mouse != null ? mouse.scroll.ReadValue().y : 0f);
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (_creditsEnd && _credits.Finished)) _credits.Close();
        }

        /// <summary>An ending's lines once nothing else is asking: the act VI boss after its loot and cards, the last tier at home.</summary>
        void UpdateEnding()
        {
            if (_endingIn < 0f) return;
            if (_ui.ConfirmOpen || _offline.Visible || _augment.Visible || _reveal.Showing || _classSelect.Visible || _demoEnd.Visible
                || _fade.DeathUp || _fade.RebirthUp || _escMenu.Visible || World.InNightmare) return;
            _endingIn -= Time.unscaledDeltaTime;
            if (_endingIn > 0f) return;
            _endingIn = -1f;
            PlayEnding(_endingLast);
        }

        void PlayEnding(bool last)
        {
            Action roll = () => { _creditsEnd = true; _credits.Open(() => _creditsEnd = false); };
            if (last) _story.Play(StoryText.LastTitle, StoryText.Last, null, null, roll);
            else _story.Play(StoryText.ActEndTitle, StoryText.ActEnd, StoryText.ActEndFoot, new (string, Action)[] { ("크레딧 보기", roll), ("계속 사냥", null) }, null);
        }

        // ---------- 데모판 (Edition, LK_DEMO) ----------

        bool _demoEndShown;

        /// <summary>The demo's end: once a session, when the character stands at Lv60 and nothing else is asking.</summary>
        void ShowDemoEndOnce()
        {
            if (!Edition.Demo || _demoEndShown || World.Hero.Level < SimWorld.LevelCap) return;
            if (World.InNightmare || _ui.ConfirmOpen || _offline.Visible || _classSelect.Visible || _augment.Visible) return;
            _demoEndShown = true;
            // Critique 15 (next batch): a window in the bone frame — what carries over (bust, class, Lv, worn pieces), what the full game
            // opens as icons, and one button while there is no store page (the store page leads once Edition.StorePageUrl is set).
            _demoEnd.Show(World, Edition.StorePageUrl, () => Application.OpenURL(Edition.StorePageUrl));
        }

        /// <summary>The demo's end card is up (the capture tool waits for it).</summary>
        public bool DemoEndOpen => _demoEnd.Visible;

        // ---------- P2-36 launch platform: save trash, tray, store hooks (docs/research/1125_launch_platform.md) ----------

        SaveTrash _trash;
#if UNITY_STANDALONE_WIN
        WindowsTray _tray;
#endif

        /// <summary>The trash folder, the store hooks and the start-with-Windows entry, once the world exists.</summary>
        void StartPlatform()
        {
            if (useSaves && FreshClass == null && !FreshLaunch)
            {
                _trash = new SaveTrash(SaveTrash.DefaultRoot(SaveMigration.Root, Application.isEditor));
                if (!NoSaves)
                {
                    try { _trash.Purge(DateTime.UtcNow); }
                    catch (Exception e) { Debug.LogWarning("[Lanternkeeper] save trash not emptied: " + e.Message); }
                }
            }
            PlatformServices.Achievements.Sync(World.Hero.Achieved);
            WindowsStartup.Repair(); // no-op unless a built Windows player with the entry turned on
        }

        /// <summary>The character screen, with the trash button's count.</summary>
        void OpenClassSelect(string current, bool closable)
        {
            int n = 0;
            try { if (_trash != null) n = _trash.List().Count; } catch (Exception e) { Debug.LogWarning("[Lanternkeeper] save trash unreadable: " + e.Message); }
            _classSelect.SetTrashCount(n);
            _classSelect.Open(current, CharacterSummary, closable, DemoClassLocked);
        }

        void AskDeleteCharacter(string classId)
        {
            if (_trash == null || NoSaves || _ui.ConfirmOpen) return;
            if (!_firstRun && classId == World.Hero.ClassId) return; // the one in play is switched away from first
            _ui.Confirm($"{SkillBook.ClassName(classId)} 캐릭터 ({CharacterSummary(classId)})를 삭제할까요?\n<color=#8c8580>휴지통으로 옮겨 {SaveTrash.KeepDays}일 동안 보관하며, 기간 안에 휴지통에서 복원할 수 있습니다.</color>",
                "휴지통으로", () => DeleteCharacter(classId));
        }

        void DeleteCharacter(string classId)
        {
            try
            {
                var entry = _trash.MoveToTrash(ClassDir(classId), classId, DateTime.UtcNow);
                if (entry == null) _toasts.Setting("삭제하지 못했습니다 (세이브 파일이 열려 있을 수 있습니다)");
                else
                {
                    PlatformServices.Cloud.NotifyRemoved(System.IO.Path.Combine(ClassDir(classId), SaveSystem.MainFile));
                    _toasts.Setting($"{SkillBook.ClassName(classId)} 캐릭터를 휴지통으로 옮겼습니다");
                }
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not trash a character: " + e.Message); }
            OpenClassSelect(_classSelect.Closable ? World.Hero.ClassId : null, _classSelect.Closable);
        }

        void OpenTrash(string note)
        {
            if (_trash == null) return;
            var rows = new System.Collections.Generic.List<(string, Action)>();
            try
            {
                var now = DateTime.UtcNow;
                foreach (var e in _trash.List())
                {
                    var entry = e;
                    string what = "읽을 수 없는 세이브";
                    try
                    {
                        if (SaveSystem.TryDecode(System.IO.File.ReadAllText(entry.MainPath), out var d) && d != null) what = Summary(d.Level, d.FloorIndex);
                    }
                    catch (Exception) { }
                    rows.Add(($"{SkillBook.ClassName(entry.ClassId)}   {what}   <color=#8a8178>{entry.DeletedUtc.ToLocalTime():MM-dd HH:mm} 삭제 · {entry.DaysLeft(now)}일 남음</color>", () => RestoreCharacter(entry)));
                }
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] save trash unreadable: " + e.Message); }
            _classSelect.ShowTrash(rows, note);
        }

        void RestoreCharacter(SaveTrash.Entry entry)
        {
            // The character in play is not restored over: its own autosave would overwrite the restored file.
            if (!_firstRun && entry.ClassId == World.Hero.ClassId) { OpenTrash("현재 플레이 중인 직업입니다. 다른 직업으로 바꾼 뒤 복원하세요."); return; }
            if (DemoClassLocked(entry.ClassId)) { OpenTrash($"데모에서는 캐릭터를 하나만 둘 수 있습니다. 여러 캐릭터는 {Edition.LockedLine}."); return; }
            SaveTrash.RestoreResult r;
            try { r = _trash.Restore(entry, ClassDir(entry.ClassId)); }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not restore a character: " + e.Message); r = SaveTrash.RestoreResult.Failed; }
            if (r == SaveTrash.RestoreResult.Occupied) { OpenTrash("해당 직업에 이미 캐릭터가 있습니다. 먼저 삭제한 뒤 복원하세요."); return; }
            if (r == SaveTrash.RestoreResult.Failed) { OpenTrash("복원하지 못했습니다 (파일이 열려 있을 수 있습니다)."); return; }
            _toasts.Setting($"{SkillBook.ClassName(entry.ClassId)} 캐릭터를 복원했습니다");
            OpenClassSelect(_classSelect.Closable ? World.Hero.ClassId : null, _classSelect.Closable);
            OpenTrash(null);
        }

        /// <summary>The tray: minimizing with 트레이로 최소화 on hides the window; every frame is cheap (one window query). Never runs in the editor.</summary>
        void PollTray()
        {
#if UNITY_STANDALONE_WIN
            if (!WindowsTray.Supported) return;
            _tray ??= new WindowsTray(WindowsStartup.StartedFromStartup);
            bool was = _tray.InTray;
            if (_tray.Poll(SystemSettings.Tray) == TrayCommand.Quit) { Save(); Application.Quit(); return; }
            if (_tray.InTray != was) ApplyFramePolicy(Application.isFocused);
#endif
        }

        /// <summary>Frame rate by window state: focused full vsync, unfocused every second refresh, hidden in the tray 10 fps.</summary>
        void ApplyFramePolicy(bool focused)
        {
#if UNITY_STANDALONE_WIN
            bool tray = _tray != null && _tray.InTray;
#else
            const bool tray = false;
#endif
            QualitySettings.vSyncCount = tray ? 0 : focused ? 1 : 2;
            Application.targetFrameRate = tray ? 10 : -1;
        }

        /// <summary>원정 명령 (지도 제작자, O) in words.</summary>
        static string OrderName(ExpeditionOrder o) =>
            o == ExpeditionOrder.BossRush ? "보스 직행" : o == ExpeditionOrder.TreasureHunt ? "보물 찾기" : o == ExpeditionOrder.XpFirst ? "경험치 우선" : "모두 처치";

        void ToggleFullscreen()
        {
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
            {
                _windowed = new Vector2Int(Screen.width, Screen.height);
                var r = Screen.currentResolution;
                Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
            }
            else
            {
                var w = _windowed.x > 0 ? _windowed : new Vector2Int(Diorama.WindowWidth, Diorama.WindowHeight);
                Screen.SetResolution(w.x, w.y, FullScreenMode.Windowed);
            }
        }

        Vector2Int _windowed;
        Vector3 _laidOutFor;

        // ---------- zoom (희승, 2026-11-19) ----------
        // The world zoom never follows the screen size: a bigger window or monitor shows more of the map.
        // It follows progress instead — close on the hero early on, pulled back once fights fill the screen
        // with monsters and spells. The mouse wheel overrides it for the session.
        PixelPerfectCamera _ppc;
        float _zoom = 2f, _zoomMul = 1f;
        WorldPresenter _presenter;
        Vector2Int _zoomScreen;

        /// <summary>
        /// 2026-11-21 재기획 §2: one whole step per 540 screen pixels (1080p ×2, 2160p ×4), whatever the progress.
        /// Zooming out to ×1 at Lv10 left 80% of a 1080p screen black and the hero 2–3% of a 4K screen tall.
        /// </summary>
        int AutoZoom() => Mathf.Clamp(Screen.height / 540, 1, 4);

        /// <summary>
        /// 희승 11-22 성장 줌: a new hero starts at the whole-step view (1080p ×2); as it levels and its skills and stride
        /// grow the view eases out a little further (×0.85 of it). A rebirth starts close again.
        /// </summary>
        float GrowthZoom()
        {
            var h = World.Hero;
            float lv = Mathf.Clamp01((h.Level - 1) / 39f);
            float area = Mathf.Clamp01(h.Derived.AreaPct / 0.6f);
            float move = Mathf.Clamp01((h.Stats.MoveSpeed / HeroStats.BaseMoveSpeed - 1f) / 0.5f);
            float grown = Mathf.Clamp01(0.6f * lv + 0.2f * area + 0.2f * move);
            return AutoZoom() * Mathf.Lerp(StartZoomMul, EndZoomMul, grown);
        }

        // 희승 11-22: 1.5 was "너무 가까이서 시작한다"; 11-23: 1.25 still was - the screenshot sent ("처음 시작할때 화면 사이즈
        // 이정도에서") is the Lv5 view two wheel notches out, ≈ the whole-step view (1080p ×2). A new hero starts there and
        // the growth pulls back a little past it as the fights fill the screen (×1.7 at 1080p for a grown hero).
        public const float StartZoomMul = 1f;
        public const float EndZoomMul = 0.85f;

        /// <summary>Art pixels per screen pixel stays a whole number: the PPC picks the largest zoom that fits the
        /// reference resolution, so asking for exactly screen/zoom gives exactly that zoom.</summary>
        void ApplyZoom()
        {
            _presenter?.Apply(_zoom);
        }

        /// <summary>HUD size on screen: grows with resolution in whole steps, never shrinks below the world zoom.</summary>
        int UiScale() => Mathf.Max(1, Mathf.RoundToInt(Screen.height / 540f));

        Bloom _bloom;
        Vignette _vignette;
        ColorAdjustments _grade;
        ShadowsMidtonesHighlights _smh;
        bool _postSnap = true;
        Color _vigColor = Color.black;
        float _vigIntensity = 0.3f, _hurt, _bloomBase = 0.35f;

        void SetupPostProcessing()
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            // The scene's camera was built with HDR off (SceneBuilder), so nothing passed 1.0 and the bloom never fired:
            // spell cores, fires and flashes are meant to glow (docs/research/1122_pixel_lighting.md §1).
            cam.allowHDR = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            // HDR on (2026-11-21 재기획 §3): lit floors no longer clip to orange at 1.0, so the bloom line sits at 1.0 —
            // only spell cores and prop lights pushed past it glow. White tint, no warm push from grading.
            _bloom = profile.Add<Bloom>(true);
            // 11-25 (3400_bloom): 1.0 is gamma — URP's soft knee starts at half of it, so the warnings' rims (Danger ramp
            // x1.3), hit-flashed units and every stacked effect at 0.5-1.0 bled into the glow. 1.15 (about 1.36 linear,
            // knee from 0.68) keeps those crisp; the cores pushed to 1.9-2.6 (FxSprite, PixelFx) still glow.
            _bloom.threshold.Override(1.15f);
            _bloom.highQualityFiltering.Override(true);
            _bloom.intensity.Override(0.35f);
            _bloom.scatter.Override(0.6f);
            _bloom.tint.Override(Color.white);
            _vignette = profile.Add<Vignette>(true);
            _vignette.intensity.Override(0.3f);
            _vignette.smoothness.Override(0.45f);
            _vignette.color.Override(Color.black);
            _grade = profile.Add<ColorAdjustments>(true);
            _grade.contrast.Override(8f);
            _grade.saturation.Override(0f);
            _grade.postExposure.Override(0f);
            _smh = profile.Add<ShadowsMidtonesHighlights>(true);
            _smh.shadows.Override(new Vector4(1f, 1f, 1f, 0f));
            _smh.highlights.Override(new Vector4(1f, 1f, 1f, 0f));
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        /// <summary>
        /// Per-act post (docs/research/2026-11-21-modern-pixel-rendering.md §3.2): bloom, contrast, saturation, shadow tint,
        /// a coloured vignette and a near-black void with the act's hue. Bloom is half the report's value — 희승 found the
        /// spells eye-burning, so only cores glow. Eased over about 1.5 s when the act changes.
        /// </summary>
        static readonly (float bloom, float contrast, float sat, Vector4 shadows, Vector4 highs, Color vig, float vigI, float vigS, Color voidC)[] ActPost =
        {
            (0.40f,  8f,  5f, new Vector4(1f, 1f, 1f, 0f),          new Vector4(1.02f, 1.01f, 0.98f, 0f), Hex(0x2A1E12), 0.30f, 0.45f, Hex(0x0E0B08)),
            (0.50f, 12f, 10f, new Vector4(0.96f, 1.02f, 1.02f, 0f), new Vector4(1f, 1f, 1f, 0f),          Hex(0x0E2418), 0.35f, 0.50f, Hex(0x060C09)),
            (0.45f, 10f,  0f, new Vector4(1.00f, 0.95f, 1.05f, 0f), new Vector4(1f, 1f, 1f, 0f),          Hex(0x2A0A10), 0.35f, 0.50f, Hex(0x0C0507)),
            (0.60f, 14f,  8f, new Vector4(0.94f, 0.98f, 1.08f, 0f), new Vector4(1f, 1f, 1f, 0f),          Hex(0x0B2040), 0.38f, 0.50f, Hex(0x050A12)),
            (0.70f, 12f,  5f, new Vector4(1.05f, 0.97f, 0.94f, 0f), new Vector4(1.02f, 1f, 0.97f, 0f),    Hex(0x2A0E04), 0.35f, 0.45f, Hex(0x0B0604)),
            (0.60f, 12f,  5f, new Vector4(0.97f, 0.95f, 1.08f, -0.02f), new Vector4(1f, 1f, 1f, 0f),      Hex(0x120E2A), 0.42f, 0.55f, Hex(0x040410)),
        };

        /// <summary>11-25 잿빛 마을: the one warm place — amber highlights, a brown vignette, less bloom than a fight.</summary>
        static readonly (float bloom, float contrast, float sat, Vector4 shadows, Vector4 highs, Color vig, float vigI, float vigS, Color voidC) TownPost =
            (0.42f, 6f, 10f, new Vector4(1.02f, 0.99f, 0.95f, 0f), new Vector4(1.04f, 1.01f, 0.95f, 0f), Hex(0x2A190C), 0.34f, 0.5f, Hex(0x0E0A07));

        /// <summary>
        /// 11-25 악몽 던전: a harsher place than any act — colour drained toward ash, hard contrast, cold shadows, a deep
        /// crimson vignette closing in and a near-black void (WorldView darkens the floors and the light the same way).
        /// </summary>
        // Bloom 0.45, not 0.55: four heroes' effects on one pack are already the brightest thing in the game (3400_bloom).
        static readonly (float bloom, float contrast, float sat, Vector4 shadows, Vector4 highs, Color vig, float vigI, float vigS, Color voidC) NightmarePost =
            (0.45f, 16f, -16f, new Vector4(0.95f, 0.9f, 1.05f, -0.02f), new Vector4(1.02f, 0.95f, 0.97f, 0f), Hex(0x30040E), 0.44f, 0.48f, Hex(0x060207));

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        bool _anyWindowWas, _mapAside;

        /// <summary>A window opening (any of them) sounds once: a soft creak and a page.</summary>
        void SoundWindows()
        {
            if (_gear == null) return;
            bool any = _gear.Visible || _ringPanel.Visible || _talents.Visible || _camp.Visible || _codex.Visible || _mailbox.Visible || _town.WindowOpen
                || _journal.Visible || _settings.Visible || _help.Visible || _escMenu.Visible || (_nightmare != null && _nightmare.Visible);
            if (any && !_anyWindowWas) _audio.Ui("ui_open");
            _anyWindowWas = any;
        }

        void WatchStuck()
        {
            if (World == null || _toasts == null) return;
            float now = Time.unscaledTime;
            // A new best, a rebirth (floors start over) or an idle switch that stays put on purpose: start counting again.
            bool reset = World.FloorIndex > _bestFloor || World.FloorIndex < _bestFloor - 13 || World.FloorLock || World.TopLoop || World.CodexFirst;
            if (reset) { _bestFloor = World.FloorIndex; _bestAt = now; _deathsAtBest = World.Deaths; return; }
            int deaths = World.Deaths - _deathsAtBest;
            if (now - _bestAt >= 1800f && deaths >= 3 && now - _stuckToldAt >= 1800f)
            {
                _stuckToldAt = now;
                _toasts.Stuck(Mathf.RoundToInt((now - _bestAt) / 60f), deaths);
            }
        }

        void UpdateActPost(float dt)
        {
            if (_bloom == null || World == null) return;
            var p = World.InNightmare ? NightmarePost : World.InTown ? TownPost : ActPost[Mathf.Clamp(World.ActLoop, 0, ActPost.Length - 1)]; // 11-25: home is warm
            float k = _postSnap ? 1f : 1f - Mathf.Exp(-dt * 2.5f);
            _postSnap = false;
            // Audit 11-24: the act's bloom, swelled for a quarter second by a big blow (ultimate, grand resonance, a boss's fall).
            _bloomBase = Mathf.Lerp(_bloomBase, p.bloom, k);
            _bloom.intensity.value = _bloomBase * (1f + (GameSettings.CalmFlash ? 0.3f : 1.2f) * (_view != null ? _view.BloomKick : 0f)); // 설정: 번쩍임 줄이기
            _grade.contrast.value = Mathf.Lerp(_grade.contrast.value, p.contrast, k);
            _grade.saturation.value = Mathf.Lerp(_grade.saturation.value, p.sat, k);
            _smh.shadows.value = Vector4.Lerp(_smh.shadows.value, p.shadows, k);
            _smh.highlights.value = Vector4.Lerp(_smh.highlights.value, p.highs, k);
            _vigColor = Color.Lerp(_vigColor, p.vig, k);
            _vigIntensity = Mathf.Lerp(_vigIntensity, p.vigI, k);
            // 재기획 §4.3 (DMD): a blow to the hero reddens the screen edge for 0.28 s, by how much of the life it took.
            _hurt = Mathf.Max(0f, _hurt - dt / 0.28f);
            _vignette.color.value = Color.Lerp(_vigColor, new Color(0.55f, 0.02f, 0.02f), _hurt);
            _vignette.intensity.value = _vigIntensity + 0.18f * _hurt;
            _vignette.smoothness.value = Mathf.Lerp(_vignette.smoothness.value, p.vigS, k);
            cam.backgroundColor = Color.Lerp(cam.backgroundColor, p.voidC, k);
        }

        Action _tick;
        HudBar _hudBar;
        // 정체 알림: the best floor and when it was last beaten, deaths since then (real time: it is for the watcher).
        int _bestFloor = -1, _deathsAtBest;
        float _bestAt, _stuckToldAt = -1e9f;
        bool _uiHidden;
        AudioView _audio;
        MinimapView _minimap;
        HelpPanel _help;
        EscMenu _escMenu;
        MenuBar _menu;
        SettingsPanel _settings;
        DebugPanel _debug;
        ToastView _toasts;
        JournalPanel _journal;

        /// <summary>D5: the windows that get a first-open card, by their GameObject name (UiKit.Window).</summary>
        static readonly (string window, MenuId menu)[] IntroWindows =
        {
            ("Gear Panel", MenuId.Bag), ("Ring Panel", MenuId.Ring), ("Skill Tree", MenuId.Tree), ("Character Panel", MenuId.Character),
            ("Camp Panel", MenuId.Camp), ("Codex Panel", MenuId.Codex), ("Mailbox Panel", MenuId.Story), ("Journal Panel", MenuId.Journal),
        };
        readonly System.Collections.Generic.List<FirstOpenCard> _introCards = new System.Collections.Generic.List<FirstOpenCard>();
        readonly System.Collections.Generic.List<MenuId> _newlyOpened = new System.Collections.Generic.List<MenuId>();

        /// <summary>
        /// UX plan D2/D3, every frame: record what progress opened (a notice for the level ones — the camp and the story
        /// have their own), and clear NEW from a menu whose window is open. Screen state only; the Sim never reads it.
        /// </summary>
        void TrackMenus()
        {
            _newlyOpened.Clear();
            if (World.UpdateUnlocks(_newlyOpened) > 0)
                foreach (var m in _newlyOpened)
                    if (m != MenuId.Camp && m != MenuId.Story) _toasts.Setting(GameText.MenuOpened(m, HudBar.MenuKey((int)m)));
            if (_gear.Visible) World.MarkMenuSeen(MenuId.Bag);
            if (_ringPanel.Visible) World.MarkMenuSeen(MenuId.Ring);
            if (_talents.Visible) World.MarkMenuSeen(MenuId.Tree);
            if (_camp.Visible) World.MarkMenuSeen(MenuId.Camp); // a no-op on the locked preview
            if (_codex.Visible) World.MarkMenuSeen(MenuId.Codex);
            if (_mailbox.Visible) World.MarkMenuSeen(MenuId.Story);
            if (_journal.Visible) World.MarkMenuSeen(MenuId.Journal);
            if (_character.Visible) World.MarkMenuSeen(MenuId.Character);
            if (!_captureQuiet) foreach (var c in _introCards) c.Tick();
        }

        /// <summary>D2: a locked menu's key or button only says what opens it. 야영지 opens its dark preview instead (D6).</summary>
        bool Refused(MenuId m)
        {
            if (m == MenuId.Camp || World.MenuUnlocked(m)) return false;
            _toasts.Setting(GameText.MenuLocked(m));
            UiKit.Play(UiKit.UiSound.Error); // P2-23: the locked door's dull thud
            return true;
        }

        void CloseAll(object keep)
        {
            if (keep != (object)_gear && _gear.Visible) _gear.Toggle();
            if (keep != (object)_gear && keep != (object)_character && _character.Visible) _character.Toggle();
            if (keep != (object)_ringPanel && _ringPanel.Visible) _ringPanel.Toggle();
            if (keep != (object)_talents && _talents.Visible) _talents.Toggle();
            if (keep != (object)_camp && _camp.Visible) _camp.Toggle();
            if (keep != (object)_town) _town?.CloseWindows();
            if (keep != (object)_codex) _codex.Close();
            if (keep != (object)_mailbox && _mailbox.Visible) _mailbox.Toggle();
            if (keep != (object)_settings && _settings.Visible) _settings.Toggle();
            if (keep != (object)_help && _help.Visible) _help.Toggle();
            if (keep != (object)_journal && _journal.Visible) _journal.Toggle(_toasts.History);
            if (_debug.Visible) _debug.Toggle(); // the test panel takes the keys: a menu click means the player is done with it
        }

        // ---------- UxCapture hooks (Editor/UxCapture.cs; the game itself never calls these) ----------

        /// <summary>While true nothing is written: no autosave, no backup, no account files, no quarantine of an unreadable save.</summary>
        public static bool NoSaves;

        /// <summary>-freshstart: as a first launch with no saves on disk (implies <see cref="NoSaves"/>).</summary>
        public static bool FreshLaunch;

        /// <summary>
        /// Build checks (memory check-real-build): <c>IdleARPG.exe -nosaves</c> reads the saves as usual but writes nothing,
        /// so a full-screen build can be looked at on the developer's PC without touching the player's progress.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReadLaunchFlags()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-nosaves") >= 0) NoSaves = true;
            // 12-01: -freshstart plays a first launch (title 새로 시작, the opening, the class choice) without reading or
            // writing anything, so the new player's path can be checked on a PC that has saves.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-freshstart") >= 0) { NoSaves = true; FreshLaunch = true; }
            _launchDone = false; // an editor play without a domain reload is a new launch too
        }

        /// <summary>When set, the next Awake builds a brand-new hero of this class in memory and reads no save.</summary>
        public static string FreshClass;

        bool _captureQuiet;

        /// <summary>The sim stops ticking in real time (only <see cref="CaptureStep"/> advances it): no new drop, card or flash mid-shot.</summary>
        public bool CaptureFrozen;

        /// <summary>The screen GUI, so the capture tool can find the open window, its tabs and its hover targets.</summary>
        public UiKit Ui => _ui;

        /// <summary>Quiet: no first-open cards, no first-time tips and no toasts over the shot.</summary>
        public bool CaptureQuiet
        {
            get => _captureQuiet;
            set { _captureQuiet = value; if (_toasts != null) _toasts.Hidden = value || _uiHidden; }
        }

        /// <summary>Reloads the scene with a fresh in-memory hero (<paramref name="freshClass"/>), or the saved one (null).</summary>
        public static void CaptureReload(string freshClass)
        {
            FreshClass = freshClass;
            _switchedClass = true; // a reload is not time away: no offline reward for the saved hero coming back
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Runs the real tick path (sim, views, audio events, tips) <paramref name="ticks"/> times, faster than real time.</summary>
        public void CaptureStep(int ticks)
        {
            if (_tick == null) return; // the first Update has not run yet
            for (int i = 0; i < ticks; i++) _tick();
        }

        /// <summary>Closes every window and the game menu.</summary>
        public void CaptureCloseAll()
        {
            CloseAll(null);
            _escMenu.Show(false);
            _ui.CloseConfirm();
            _demoEnd.Hide();
        }

        /// <summary>Opens one window alone (<see cref="MenuId"/> order), as its menu button does.</summary>
        public void CaptureOpen(MenuId m)
        {
            CaptureCloseAll();
            OpenFromMenu((int)m);
        }

        /// <summary>The town window on one of its stations (critique 14 13 captures the campfire's and the cartographer's cards).</summary>
        public void CaptureStation(int station)
        {
            CaptureCloseAll();
            _camp.OpenStation(station);
        }

        /// <summary>The first launch's character screen (the HUD stays hidden behind it, as at the real start), or back to the hunt.</summary>
        public void CaptureClassSelect(bool open)
        {
            if (open)
            {
                CaptureCloseAll();
                _firstRun = true; // as at the first launch: no card is "the one in play"
                OpenClassSelect(null, false);
                _hud.SetVisible(false);
                _hudBar.Visible = false;
                _minimap.Hide(true);
            }
            else
            {
                _firstRun = false;
                _classSelect.Show(false);
                _hud.SetVisible(true);
                _hudBar.Visible = true;
                _minimap.Hide(false);
            }
        }

        /// <summary>The campfire's rebirth question (the confirm box over the town window), or its yes.</summary>
        public void CaptureRebirth(bool yes)
        {
            if (yes) { _ui.AcceptConfirm(); return; }
            CaptureCloseAll();
            _camp.OpenStation(3);
            _camp.Buy(7);
        }

        /// <summary>Esc with nothing open: the game menu.</summary>
        public void CaptureEscMenu()
        {
            CaptureCloseAll();
            _escMenu.Show(true);
        }

        /// <summary>Opens one panel by menu button index (MenuBar.Buttons), closing the others like its key does.</summary>
        void OpenFromMenu(int i)
        {
            if (i >= 0 && i < SimWorld.MenuCount && Refused((MenuId)i)) return;
            if (i == 0 && DungeonLock("가방")) return;
            if (i == 1 && DungeonLock("스킬 배치")) return;
            if (i == 2 && DungeonLock("스킬 트리")) return;
            switch (i)
            {
                case 0: CloseAll(_gear); _gear.Toggle(); break;
                case 1: CloseAll(_ringPanel); _ringPanel.Toggle(); break;
                case 2: CloseAll(_talents); _talents.Toggle(); break;
                case 3: TownKey(); break; // 11-25: the town button
                case 4: CloseAll(_codex); _codex.Toggle(); break;
                case 5: CloseAll(_mailbox); _mailbox.Toggle(); break;
                case 6: CloseAll(_journal); _journal.Toggle(_toasts.History); break;
                case 7: CloseAll(_settings); _settings.Toggle(); RefreshSettings(); break;
                case 8: CloseAll(_help); _help.Toggle(); break;
                case 9: CloseAll(_gear); _character.Toggle(); break; // beside the inventory, as in Diablo II
            }
        }

        /// <summary>
        /// 11-25 Y / the town button: before the town opens, the dark preview (D6); out hunting, through the portal home;
        /// at home, the town window.
        /// </summary>
        void TownKey()
        {
            if (World.InNightmare) { _toasts.Setting(GameText.NightmareNoTown); UiKit.Play(UiKit.UiSound.Error); return; }
            if (!World.TownUnlocked || World.InTown) { bool open = _camp.Visible; CloseAll(null); if (!open) _camp.Toggle(); return; }
            CloseAll(null);
            if (World.RequestTown()) _saveSoon = true;
        }

        /// <summary>
        /// F1 → P 후반 미리보기 (SimWorld.ApplyLatePreview) without touching the save — saving stops for this run first;
        /// restart to get the real hero back.
        /// </summary>
        void LatePreview()
        {
            Save(); // the real hero is safe on disk first
            _saves = null;
            World.ApplyLatePreview();
            _debug.Previewing = true;
            _debug.Show(false);
            _toasts.Tip("후반 미리보기 · 이번 진행은 저장되지 않으며, 재시작하면 기존 캐릭터로 복귀합니다");
        }

        int _uiHiddenFrame;

        /// <summary>P2-29: hide or show every HUD part (windows close too, so only the world stays).</summary>
        void SetUiHidden(bool hidden)
        {
            if (hidden == _uiHidden) return;
            _uiHidden = hidden;
            _uiHiddenFrame = Time.frameCount;
            if (hidden) { CloseAll(null); if (_escMenu.Visible) _escMenu.Show(false); }
            _hudBar.Visible = !hidden;
            _hud.SetVisible(!hidden);
            _toasts.Hidden = hidden;
            _minimap.Hide(hidden);
            _augment.Veil(hidden); // 12-01: a waiting card deal no longer stands over the hunt (store screenshots)
        }

        void RefreshSettings() => _settings.Refresh(_audio.MusicOn, _audio.Muted, _view.Numbers.ModeName, Screen.fullScreenMode != FullScreenMode.Windowed, World.AutoIgnite);

        void ChangeSetting(int i)
        {
            switch (i)
            {
                case 0: GameSettings.CycleShake(); break; // P2-35: 100% · 50% · 끄기
                case 1: GameSettings.ToggleHitFlash(); break;
                case 2: GameSettings.CycleFx(); break;
                case 3: _view.Numbers.Toggle(); break;
                case 4: GameSettings.CycleEcho(); break; // rows follow SettingsPanel.Rows
                case 5: _audio.ToggleMusic(); break;
                case 6: _audio.ToggleMute(); break;
                case 7: ToggleFullscreen(); break;
                case 8: World.AutoIgnite = !World.AutoIgnite; _saveSoon = true; break;
                case 9: GameSettings.ToggleNotices(); break;
                case 10: GameSettings.ToggleBlood(); break;
                case 11:
                    UiFont.CycleNext();
                    _toasts.Setting(UiFont.NextSet != UiFont.Set ? $"글꼴 · {UiFont.SetNames[UiFont.NextSet]} (재시작 시 적용)" : $"글꼴 · {UiFont.SetNames[UiFont.NextSet]}");
                    break;
            }
            RefreshSettings();
        }
        UltimateCutIn _cutIn;
        ScreenFade _fade;
        MailboxPanel _mailbox;
        bool _snapCamera = true;

        /// <summary>A new hero's three opening notices are still to come (critique 10 P0-5).</summary>
        bool _starterTips;

        /// <summary>The zone's title goes to the top banner's queue (critique 10 P0-5), not over the cards and tips.</summary>
        void ShowZone(int zone, int loop)
        {
            HudView.ZoneTitle(zone, loop, out var title, out var line);
            _banner.Zone(title, line);
        }

        /// <summary>The world camera leaves the world-text layer out (critique 10 P0-2: labels, numbers and name plates
        /// showed through the augment deal's veil, over its head line and between the cards).</summary>
        void HideWorldText(bool hide)
        {
            var cam = Camera.main;
            if (cam == null) return;
            int bit = 1 << FxView.TextLayer;
            int mask = hide ? cam.cullingMask & ~bit : cam.cullingMask | bit;
            if (mask != cam.cullingMask) cam.cullingMask = mask;
        }

        void Update()
        {
            GamepadBridge.Update(Time.unscaledDeltaTime); // 12-02 Steam Deck: the pad presses the keys and the mouse read below
            PollTray();
            UpdateActPost(Time.unscaledDeltaTime);
            WatchStuck();
            SoundWindows();
            _tick ??= () =>
            {
                int deepest = World.Hero.DeepestActCleared;
                World.Tick();
                // 12-01: the act VI boss's first fall closes the story (once per character: the mark never goes back).
                int lastAct = EnemyRoster.Acts.Length - 1;
                if (deepest < lastAct && World.Hero.DeepestActCleared >= lastAct && !World.InNightmare) { _endingIn = 5f; _endingLast = false; }
                _view.OnTick();
                _audio.OnTick(World.Events);
                foreach (var ev in World.Events)
                    if (ev.Type == SimEventType.Achievement) { PlatformServices.Achievements.Sync(World.Hero.Achieved); break; } // P2-36: the store learns of it in the same tick
                foreach (var ev in World.Events)
                    if (ev.Type == SimEventType.Cast && ev.SourceId == World.Hero.Id && SkillBook.Get(ev.SkillId)?.Role == SkillRole.Ultimate && !_augment.Visible)
                    {
                        _cutIn.Play(World.Hero.ClassId, SkillBook.Get(ev.SkillId));
                        _view.SlowMo(0.3f, 0.55f);
                    }
                _minimap.OnTick();
                _toasts.OnTick(World.Events, World, _view.LeaderEventCount);
                if (!World.InNightmare) _reveal.OnTick(World.Events); // a dungeon's finds are not the bag's until a clear: the result card lists them
                // The world holds its breath for a legendary or unique as its shaft lands (11-24, the D2 "orange beam" beat).
                foreach (var ev in World.Events)
                    if (ev.Type == SimEventType.Drop && ev.Item != null && ev.Item.Rarity >= Rarity.Legendary) { _view.SlowMo(0.35f, 0.4f); break; }
                _banner.OnTick(World.Events, _view.LeaderEventCount);
                // Critique 11 P0-4: a boss's phase and rage are one line in the slot under its bar (they printed over the fight
                // in the world, two phases at once). Enemy moves may sit in a follower's part of the list: all of it is read.
                foreach (var ev in World.Events)
                    if (ev.Type == SimEventType.BossCast && (ev.SkillId == "boss_phase" || ev.SkillId == "boss_enrage") && !string.IsNullOrEmpty(ev.Text))
                        _banner.Boss(ev.Text, ev.SkillId == "boss_enrage" ? "피해와 속도가 크게 증가합니다" : "등 뒤에 부하가 나타납니다", 3f);
                _tips.OnTick(World);
                _hunt.OnTick(World.Events);
                _audio.SetAct(World.InTown ? 0 : Mathf.Min(World.ActLoop, EnemyRoster.Acts.Length - 1));
                bool died = false, retreat = false;
                foreach (var ev in World.Events)
                {
                    if (ev.Type == SimEventType.HeroDied) { died = true; retreat = ev.Value > 0f; }
                    if (ev.Type == SimEventType.Hit && ev.TargetId == World.Hero.Id && ev.Value > 0f)
                        _hurt = Mathf.Max(_hurt, Mathf.Clamp01(6f * ev.Value / Mathf.Max(1f, World.Hero.Stats.MaxHp))); // a 5% hit is a faint edge, 15% full red
                }
                if (died) { _fade.Death(World.Deaths, retreat, World.InTown); _view.SlowMo(0.3f, 0.6f); }
                foreach (var ev in World.Events)
                    if (ev.Type == SimEventType.Rebirth) // critique 15: the new start gets its moment before the augment cards (the sound is the event's own)
                        _fade.Rebirth($"환생 · 통합 레벨 {1 + (int)ev.Value}", FxView.RebirthLine(ev.Depth)); // the monologue moved here from over the hero
                if (_view.FloorChangedThisTick)
                {
                    _fade.FloorIn();
                    _snapCamera = true;
                }
                foreach (var ev in World.Events)
                {
                    if (ev.Type == SimEventType.ZoneEntered && !World.InNightmare) ShowZone((int)ev.Value, ev.Depth); // a dungeon names its own floors
                    if (ev.Type == SimEventType.FloorCleared || ev.Type == SimEventType.LevelUp ||
                        (ev.Type == SimEventType.Drop && ev.Item != null && ev.Item.Rarity >= Rarity.Legendary))
                        _saveSoon = true;
                }
            };
            // 12-01: the title and the story's lines hold the world; the credits roll over whatever is under them.
            if (_title.Visible || _story.Visible)
            {
                UpdateFrontScreens();
                _view.Render(0f, Time.deltaTime);
                return;
            }
            UpdateCredits();
            // The class screen hides the HUD bar while it is up: its numbers showed through the cards (loop 4).
            if (_classSelect.Visible) { if (_hudBar.Visible) { _hudBar.Visible = false; _hudHiddenForClass = true; } }
            else if (_hudHiddenForClass) { _hudHiddenForClass = false; _hudBar.Visible = true; }
            if (_classSelect.Visible)
            {
                _banner.Update(0f, true); // critique 15: a zone title already on screen showed through the veil behind the headline
                _classSelect.Update(Time.unscaledDeltaTime); // the campfire burns and the four move, the delete question up or not
                // First launch: the world waits until a class is chosen.
                var keys = UnityEngine.InputSystem.Keyboard.current;
                if (_ui.ConfirmOpen || _classSelect.TrashOpen) // P2-36: the delete question and the trash list answer to Esc first and take no class keys
                {
                    if (keys != null && keys.escapeKey.wasPressedThisFrame) { if (_ui.ConfirmOpen) _ui.CloseConfirm(); else _classSelect.CloseTrash(); }
                    _view.Render(0f, Time.deltaTime);
                    return;
                }
                // 12-02 모닥불: 1–4 sends that one to the front (again: chooses it), Enter chooses the one in front; Esc closes
                // the screen from the game, and at the first launch sends the one in front back to the fire.
                if (keys != null && keys.escapeKey.wasPressedThisFrame) { if (_classSelect.Closable) _classSelect.Show(false); else _classSelect.StepBack(); return; }
                if (keys != null)
                {
                    for (int i = 0; i < 4; i++)
                        if ((i == 0 ? keys.digit1Key : i == 1 ? keys.digit2Key : i == 2 ? keys.digit3Key : keys.digit4Key).wasPressedThisFrame) { _classSelect.Select(i); return; }
                    if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) { _classSelect.Confirm(); return; }
                }
                _view.Render(0f, Time.deltaTime);
                return;
            }
            _view.TickSlowMo(Time.unscaledDeltaTime);
            _view.KeepOut = _hudBar.Visible ? _hudBar.MenuScreenRect() : default; // critique 12 #21: enemy name plates stay off the menu's labels
            float dt = Time.deltaTime * _view.SlowScale; // hit-stop slows the world and its effects, not the HUD
            if (!CaptureFrozen) _clock.Step(dt * simSpeed, _tick);
            _view.Render(_clock.Alpha, dt);
            _hud.Render(Time.deltaTime);
            TrackMenus();
            // The big map too: the side lines printed over it; and the nightmare's result card (critique 11: `점화 가` stuck out
            // under its left edge).
            _hudBar.SetWindowOpen(_anyWindowWas || _character.Visible || _minimap.Large || _nightmare.ResultShowing);
            _hud.SubtitleHidden = _minimap.Large;
            // Critique 10 P1: a big window covers the minimap's left 220 px and a half map is no use; it steps aside (the big map closes too).
            bool mapAside = _anyWindowWas || _character.Visible;
            if (mapAside != _mapAside) { _mapAside = mapAside; _minimap.Hide(mapAside || _uiHidden); }
            _hudBar.Render(Time.unscaledDeltaTime);
            _minimap.Render(World.Hero.Pos);
            if (_augment.Visible) _cutIn.Stop(); // critique 15: the cut-in lay over the augment deal's head line
            _cutIn.Render(Time.unscaledDeltaTime);
            _fade.Render(Time.unscaledDeltaTime);
            _mailbox.Render();
            ShowDemoEndOnce();
            UpdateEnding();
            // The cards never cut into a panel the player is reading (they dealt over the open inventory and picked on their
            // own seconds later, 11-23): while one is open the offer waits - its auto-pick clock held - and comes on close.
            bool reading = _gear.Visible || _character.Visible || _ringPanel.Visible || _talents.Visible || _camp.Visible || _codex.Visible || _town.WindowOpen
                || _mailbox.Visible || _settings.Visible || _help.Visible || _journal.Visible || _debug.Visible || _escMenu.Visible || _nightmare.Visible;
            // The clock also stands still while the offer waits for any other reason (class choice, return summary).
            if (ModalOrder.HoldAugmentClock(World.Hero.AugOffer != null, _augment.Visible && !reading)) World.Hero.AugOfferAt = World.Time;
            _augment.Veil(_uiHidden || reading); // cards already dealt step aside for a window (they stood behind the game menu, 12-02)
            _augment.Update(Time.deltaTime, World, !_offline.Visible && !_classSelect.Visible && !reading && !_fade.RebirthUp);
            // The hunt board steps aside while a window is open: windows cut it down to bare numbers (loop 2 P0), and while a
            // modal card (augment deal, event choice) is up on the right of the screen.
            // Critique 11 P0-5: the rates are measured only while the hunt runs (the board: the hunt goes on under a window;
            // the level estimate keeps its last hunting value under one too).
            bool hunting = ModalOrder.Hunting(CaptureFrozen || _offline.Visible || _classSelect.Visible, World.InTown, World.InNightmare, false);
            _hudBar.Hunting = hunting && !reading;
            _hunt.Update(World, Time.unscaledDeltaTime, !_uiHidden && !_offline.Visible && !_classSelect.Visible && !reading && !World.InNightmare && !World.InTown // idle-hunt rates mean nothing in a run
                && !_augment.Visible && !_eventPrompt.Showing && !_minimap.Large, hunting);
            // One modal moment at a time: augment deal, then the reveal card, then the first tips (ModalOrder).
            _tips.Hidden = ModalOrder.TipsCovered(_uiHidden || _captureQuiet || _offline.Visible || _classSelect.Visible, _augment.Visible, _reveal.Showing, _banner.Busy);
            _tips.Render(Time.unscaledDeltaTime);
            if (_starterTips && ModalOrder.StarterTipsDue(World.Kills, _banner.ZoneBusy))
            {
                _starterTips = false;
                _toasts.Starter("영웅은 자동으로 사냥합니다. 지켜보기만 해도 됩니다.",
                    "I 가방 · C 능력치 · H 도움말 · 다른 메뉴는 레벨이 오르면 열립니다", // D2: R and T are locked at Lv 1
                    "Space 또는 등불 클릭: 점화 (피해 +15%)   Esc: 게임 메뉴");
            }
            HideWorldText(_augment.Visible); // critique 10 P0-2: no world word or number over the deal
            // Under an open window it waits (critique 6: the box lay over the skill card); its own timer still picks the default.
            _eventPrompt.Render(World, _uiHidden || _offline.Visible || _classSelect.Visible || _anyWindowWas || _character.Visible);
            // Critique 11 P0-1/2: one top-centre slot. A find card waits its turn behind the banner's line and the banner waits
            // behind a card; in the town neither shows — the return card tells the trip (its finds and its level-ups).
            _reveal.Render(World, ModalOrder.RevealCovered(_uiHidden || _offline.Visible || _classSelect.Visible || _anyWindowWas || _character.Visible,
                World.Hero.AugOffer != null, _augment.Visible), _banner.Showing, World.InTown, _hudBar.BossBottom); // never over a window, and after the augment deal; under the boss bar
            if (World.InTown) _banner.Clear();
            _banner.Update(Time.unscaledDeltaTime, ModalOrder.BannerCovered(_uiHidden || _offline.Visible || _classSelect.Visible || _character.Visible || _minimap.Large || World.InTown || _fade.DeathUp, // DeathUp is the rebirth's wash too
                _augment.Visible, _reveal.Showing), _hudBar.BossBottom);

            var kb = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            // While the return's decision cards are up, a click belongs to them; a key still closes.
            bool anyInput = (kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame && !_offline.CardsUp);
            if (_offline.Visible || !Application.isFocused) _hud.ClearHover();
            // 11-25: the town holds while the player does anything, and lights the building under the pointer.
            if (mouse != null)
                _town.Update(cam, mouse.position.ReadValue(), UiKit.PointerOverGui, anyInput || (mouse.rightButton.wasPressedThisFrame),
                    _anyWindowWas || _character.Visible || _offline.Visible || _augment.Visible || _ui.ConfirmOpen || _demoEnd.Visible || _escMenu.Visible || _classSelect.Visible || _debug.Visible,
                    _uiHidden || _minimap.Large, _reveal.Showing);
            if (_offline.Visible)
            {
                _offline.Update(Time.deltaTime, anyInput && Application.isFocused); // Esc also just closes the summary
            }
            else if (kb != null && Application.isFocused)
            {
                // Mouse: the menu buttons (hover lights them), then the settings lines.
                // The screen GUI takes its own clicks (right click there salvages): the world ignores a pointer over it.
                bool overGui = UiKit.PointerOverGui;
                if (mouse != null && !overGui)
                {
                    var mp = mouse.position.ReadValue();
                    int over = _menu.Hit(cam, mp);
                    _menu.Hovered(over);
                    _hud.HoverRing(cam, mp);
                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        if (over >= 0) { OpenFromMenu(over); goto AfterInput; }
                        if (_town.Click()) goto AfterInput; // 11-25: a building in the town
                        bool panelOpen = _debug.Visible || _settings.Visible || _help.Visible || _journal.Visible || _mailbox.Visible || _gear.Visible
                            || _camp.Visible || _talents.Visible || _codex.Visible || _ringPanel.Visible || _escMenu.Visible;
                        if (!panelOpen && _minimap.Hit(cam, mp)) { _minimap.ToggleLarge(); goto AfterInput; }
                    }
                }
                // P2-29: while the UI is hidden any key or click brings it back (the press is spent on that).
                if (_uiHidden)
                {
                    if (Time.frameCount > _uiHiddenFrame + 1 && (kb.anyKey.wasPressedThisFrame || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))))
                        SetUiHidden(false);
                    goto AfterInput;
                }
                // The big map closes on Esc or any click (P2-29).
                if (_minimap.Large && (kb.escapeKey.wasPressedThisFrame || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))))
                {
                    _minimap.ToggleLarge();
                    goto AfterInput;
                }
                // F1 test panel: kept in player builds while 희승 tests them. Turn DebugPanel.Enabled off before release.
                if (DebugPanel.Enabled && kb.f1Key.wasPressedThisFrame && !DungeonLock("시험 패널")) _debug.Toggle();
                // F2 (재기획 §5.8): hide the HUD, the notices and the map — only the hunt on screen; any key or click brings them back.
                if (kb.f2Key.wasPressedThisFrame) SetUiHidden(true);
                if (_debug.Visible)
                {
                    // F1 test panel: digits jump acts and grant levels, legendaries, mastery (see DebugPanel.Act).
                    // Key lists Digit1..Digit9, then Digit0: "Digit0 + i" read Shift, Alt, Ctrl … for 1-9 (12-01).
                    for (int i = 0; i <= 9; i++)
                        if (kb[i == 0 ? UnityEngine.InputSystem.Key.Digit0 : UnityEngine.InputSystem.Key.Digit1 + (i - 1)].wasPressedThisFrame) { _debug.Act(i); _saveSoon = true; }
                    if (kb.pKey.wasPressedThisFrame) LatePreview();
                    if (kb.eKey.wasPressedThisFrame) { _debug.Toggle(); PreviewStory(); } // 12-01: the story's lines and the roll, to look at
                    if (kb.vKey.wasPressedThisFrame) { _view.Showcase = !_view.Showcase; _toasts.Tip(_view.Showcase ? "VFX 쇼케이스 · 다시 F1 → V로 끕니다" : "VFX 쇼케이스 끔"); }
                    if (kb.escapeKey.wasPressedThisFrame || (mouse != null && mouse.rightButton.wasPressedThisFrame)) _debug.Toggle();
                    goto AfterInput;
                }
                if (_credits.Visible) goto AfterInput; // 12-01: the roll takes the keys (UpdateCredits closes it on Esc)
                // The shared confirm box (E3) takes the keys while it is up: Esc or a right click says no.
                if (_ui.ConfirmOpen)
                {
                    if (kb.escapeKey.wasPressedThisFrame || (mouse != null && mouse.rightButton.wasPressedThisFrame)) _ui.CloseConfirm();
                    goto AfterInput;
                }
                if (_demoEnd.Visible) // the demo's end card: Esc or a right click goes on hunting
                {
                    if (kb.escapeKey.wasPressedThisFrame || (mouse != null && mouse.rightButton.wasPressedThisFrame)) _demoEnd.Hide();
                    goto AfterInput;
                }
                if (_escMenu.Visible)
                {
                    if (kb.escapeKey.wasPressedThisFrame || (mouse != null && mouse.rightButton.wasPressedThisFrame)) _escMenu.Show(false);
                    goto AfterInput; // the menu takes the keys while it is up
                }
                if (_settings.Visible)
                {
                    if (!_settings.SystemOpen) // P2-36: the 시스템 page is on top: its rows take no number keys
                    {
                        for (int i = 0; i < 9; i++) if (kb[UnityEngine.InputSystem.Key.Digit1 + i].wasPressedThisFrame) ChangeSetting(i);
                        if (kb.digit0Key.wasPressedThisFrame) ChangeSetting(9); // the tenth row
                    }
                    if (kb.escapeKey.wasPressedThisFrame || (mouse != null && mouse.rightButton.wasPressedThisFrame)) { if (!_settings.CloseSystem()) _settings.Toggle(); }
                    goto AfterInput; // the panel takes the keys, but rendering and autosave go on below
                }
                // Any panel key closes the journal first (it is a full overlay).
                if (_journal.Visible && (kb.tabKey.wasPressedThisFrame || kb.tKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame
                    || kb.cKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame || kb.hKey.wasPressedThisFrame)) _journal.Toggle(_toasts.History);
                if ((kb.tabKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame) && !DungeonLock("가방")) _gear.Toggle(); // I: Diablo II's inventory key
                if (kb.fKey.wasPressedThisFrame && !DungeonLock("자동 분해")) { _gear.CycleFilter(); _saveSoon = true; _toasts.Setting(World.AutoSalvage < 0 ? $"자동 분해 · {GearPanel.SalvageName(World.AutoSalvage)}" : $"자동 분해 · {GearPanel.SalvageName(World.AutoSalvage)} (전설 이상·잠근 장비는 유지)"); }
                if (kb.pKey.wasPressedThisFrame && !DungeonLock("스킬 배치")) { World.SetPreset(World.Hero.Preset + 1); _saveSoon = true; _toasts.Setting($"스킬 배치 · {SkillBook.PresetsFor(World.Hero.ClassId)[World.Hero.Preset].Name}"); }
                // K opens the character screen (희승 11-23: "k키로 직업 변경하려고 했더니 안되던데" - it wanted a second press
                // within two seconds, a rule nobody could see): four cards with each character's level and act, click or 1-4.
                if (kb.kKey.wasPressedThisFrame) { OpenCharacters(); goto AfterInput; }
                // GDD §14: the cartographer unlocks orders (Lv1) and the floor lock (Lv2).
                if (kb.oKey.wasPressedThisFrame && World.CartographerLevel >= 1 && !DungeonLock("원정 명령")) { World.Order = (ExpeditionOrder)(((int)World.Order + 1) % 4); _saveSoon = true; _toasts.Setting($"원정 명령 · {OrderName(World.Order)}"); }
                if (kb.sKey.wasPressedThisFrame && !DungeonLock("태세")) { World.Stance = (Stance)(((int)World.Stance + 1) % 3); _saveSoon = true; _toasts.Setting(World.Stance == Stance.Charge ? $"태세 · {SimWorld.StanceName(World.Stance)} (쉬지 않음)" : World.Stance == Stance.Careful ? $"태세 · {SimWorld.StanceName(World.Stance)} (자주 쉼)" : $"태세 · {SimWorld.StanceName(World.Stance)} (기본)"); }
                // L cycles the idle switches: off → 층 고정 → 도감 먼저 (지도 제작자 Lv3) → off.
                if (kb.lKey.wasPressedThisFrame && World.CartographerLevel >= 2 && !DungeonLock("방치 방식"))
                {
                    // off → 층 고정 → 도감 먼저 → 꼭대기 반복 (the last two need 지도 제작자 Lv3) → off
                    if (!World.FloorLock && !World.CodexFirst && !World.TopLoop) World.FloorLock = true;
                    else if (World.FloorLock && World.CartographerLevel >= 3) { World.FloorLock = false; World.CodexFirst = true; }
                    else if (World.CodexFirst) { World.CodexFirst = false; World.TopLoop = true; }
                    else { World.FloorLock = false; World.CodexFirst = false; World.TopLoop = false; }
                    _saveSoon = true;
                    _toasts.Setting(World.FloorLock ? "방치 방식 · 층 고정 (현재 층에서 계속 사냥)" : World.CodexFirst ? "방치 방식 · 도감 우선" : World.TopLoop ? "방치 방식 · 최상층 반복" : "방치 방식 · 끔 (계속 내려감)");
                }
                if (kb.cKey.wasPressedThisFrame) { if (_talents.Visible) _talents.Toggle(); if (_camp.Visible) _camp.Toggle(); _character.Toggle(); } // Diablo II's character screen
                if (kb.yKey.wasPressedThisFrame) TownKey(); // 11-25: home, or the town window when already home
                if (kb.tKey.wasPressedThisFrame && !Refused(MenuId.Tree) && !DungeonLock("스킬 트리")) { if (_character.Visible) _character.Toggle(); if (_gear.Visible) _gear.Toggle(); if (_camp.Visible) _camp.Toggle(); _codex.Close(); _talents.Toggle(); }
                if (kb.jKey.wasPressedThisFrame && !Refused(MenuId.Codex)) { if (_character.Visible) _character.Toggle(); if (_gear.Visible) _gear.Toggle(); if (_camp.Visible) _camp.Toggle(); if (_talents.Visible) _talents.Toggle(); if (_ringPanel.Visible) _ringPanel.Toggle(); _codex.Toggle(); }
                if (kb.rKey.wasPressedThisFrame && !Refused(MenuId.Ring) && !DungeonLock("스킬 배치")) { if (_character.Visible) _character.Toggle(); if (_gear.Visible) _gear.Toggle(); if (_camp.Visible) _camp.Toggle(); if (_talents.Visible) _talents.Toggle(); _codex.Close(); _ringPanel.Toggle(); }
                if (_ringPanel.Visible)
                {
                    for (int i = 0; i < 4; i++)
                        if ((i == 0 ? kb.digit1Key : i == 1 ? kb.digit2Key : i == 2 ? kb.digit3Key : kb.digit4Key).wasPressedThisFrame) _ringPanel.SelectSlot(i);
                    if (kb.qKey.wasPressedThisFrame) { _ringPanel.CycleSkill(-1); _saveSoon = true; }
                    if (kb.eKey.wasPressedThisFrame) { _ringPanel.CycleSkill(1); _saveSoon = true; }
                    if (kb.aKey.wasPressedThisFrame) { _ringPanel.CycleSigil(-1); _saveSoon = true; }
                    if (kb.dKey.wasPressedThisFrame) { _ringPanel.CycleSigil(1); _saveSoon = true; }
                }
                else if (_camp.Visible)
                {
                    if (kb.qKey.wasPressedThisFrame) _camp.NextSpot(-1);
                    if (kb.eKey.wasPressedThisFrame) _camp.NextSpot(1);
                    if (kb.aKey.wasPressedThisFrame) _camp.NextLine(-1);
                    if (kb.dKey.wasPressedThisFrame) _camp.NextLine(1);
                    for (int i = 0; i < 3; i++) // the picked station's buttons, from 1 (critique 11 2.N3)
                        if ((i == 0 ? kb.digit1Key : i == 1 ? kb.digit2Key : kb.digit3Key).wasPressedThisFrame && _camp.Key(i + 1)) _saveSoon = true;
                }
                else if (World.PendingEvent != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame) World.ChooseEvent(0);
                    else if (kb.digit2Key.wasPressedThisFrame) World.ChooseEvent(1);
                    else if (kb.digit3Key.wasPressedThisFrame) World.ChooseEvent(2);
                }
                if (kb.f11Key.wasPressedThisFrame) ToggleFullscreen();
                if (kb.mKey.wasPressedThisFrame) _audio.ToggleMute();   // GDD §18
                if (kb.vKey.wasPressedThisFrame) _view.Numbers.Toggle();
                // Z was only the minimap; for five seconds after a hand salvage it puts the piece back first (UX plan A7).
                if (kb.zKey.wasPressedThisFrame && !_gear.TryUndoSalvage()) _minimap.Toggle();
                if (kb.hKey.wasPressedThisFrame) _help.Toggle();
                if (kb.uKey.wasPressedThisFrame && !Refused(MenuId.Story)) { if (_character.Visible) _character.Toggle(); _mailbox.Toggle(); }
                if (kb.gKey.wasPressedThisFrame) OpenFromMenu(6); // 사냥 일지
                if (_mailbox.Visible)
                {
                    if (kb.qKey.wasPressedThisFrame) _mailbox.Move(-1);
                    if (kb.eKey.wasPressedThisFrame) _mailbox.Move(1);
                }
                if (kb.xKey.wasPressedThisFrame && !DungeonLock("등불 색")) { World.CycleLantern(); _saveSoon = true; _toasts.Setting($"등불 색 · {SimWorld.LanternColors[World.Hero.LanternColor].name}"); }
                if (kb.bKey.wasPressedThisFrame) { Save(); BossKey(); }
                if (kb.nKey.wasPressedThisFrame) _audio.ToggleMusic();
                // GDD §5.3 등불 점화: Space, or a click on the lantern vial or on the hero who carries it.
                bool clicked = mouse != null && mouse.leftButton.wasPressedThisFrame && !overGui;
                if (kb.spaceKey.wasPressedThisFrame || (clicked && LanternClicked(mouse.position.ReadValue()))) World.Ignite();
                float wheel = mouse != null && !overGui ? mouse.scroll.ReadValue().y : 0f; // over the GUI the wheel scrolls lists
                if (wheel != 0f)
                {
                    _zoomMul = Mathf.Clamp(_zoomMul * (wheel > 0f ? 1.12f : 1f / 1.12f), 0.6f, 1.8f); // the wheel nudges the growth zoom
                }
                // Esc closes the panel, else leaves fullscreen. It never quits: the window has a close button.
                // Right click closes the open panel, like Esc, but never opens the settings.
                bool rightClick = mouse != null && mouse.rightButton.wasPressedThisFrame && !overGui;
                bool anyPanel = _help.Visible || _journal.Visible || _mailbox.Visible || _gear.Visible || _camp.Visible || _talents.Visible || _codex.Visible || _ringPanel.Visible || _town.WindowOpen
                    || _nightmare.Visible || _character.Visible;
                // 11-25: the dungeon's result card owns Esc (it goes home, UpdateNightmare).
                if ((kb.escapeKey.wasPressedThisFrame || (rightClick && anyPanel)) && !_nightmare.ResultShowing)
                {
                    if (_help.Visible) _help.Toggle();
                    else if (_journal.Visible) _journal.Toggle(_toasts.History);
                    else if (_mailbox.Visible) _mailbox.Toggle();
                    else if (_gear.Visible) _gear.Toggle();
                    else if (_camp.Visible) _camp.Toggle();
                    else if (_talents.Visible) _talents.Toggle();
                    else if (_codex.Visible) _codex.Close();
                    else if (_ringPanel.Visible) _ringPanel.Toggle();
                    else if (_character.Visible) _character.Toggle();
                    else if (_nightmare.Visible) _nightmare.Show(false);
                    else if (_town.Escape()) { }
                    else if (!rightClick || kb.escapeKey.wasPressedThisFrame) _escMenu.Show(true); // nothing open: the game menu (critique 8 #7)
                }
            }
            AfterInput:
            _debug.Render(Time.unscaledDeltaTime);
            _toasts.StartersHidden = _augment.Visible || _reveal.Showing;
            _toasts.Render(Time.unscaledDeltaTime);
            _gear.Render();
            _character.Render();
            _camp.Render();
            _town.Render(cam, Time.unscaledTime);
            _talents.Render();
            _codex.Render(Time.unscaledDeltaTime);
            _ringPanel.Render();
            UpdateNightmare(kb);

            _saveTimer += Time.unscaledDeltaTime;
            _backupTimer += Time.unscaledDeltaTime;
            if (_saveSoon || _saveTimer >= AutosaveSeconds) Save();
        }

        bool LanternClicked(Vector2 screen)
        {
            if (_hud.LanternHit(cam, screen)) return true;
            var p = WorldPresenter.ScreenToWorld(cam, screen);
            var hero = _view.HeroWorldPos(_clock.Alpha) + new Vector3(0f, 0.35f, 0f);
            return (new Vector2(p.x - hero.x, p.y - hero.y)).sqrMagnitude <= 0.6f * 0.6f;
        }

        void Save() => Save(false);

        void Save(bool rotateNow)
        {
            _saveSoon = false;
            _saveTimer = 0f;
            if (NoSaves || _saves == null || World == null) return;
            bool rotate = rotateNow || _backupTimer >= BackupSeconds;
            if (rotate) _backupTimer = 0f;
            try
            {
                _saves.Save(World.ToSave(), DateTime.UtcNow, rotate);
                PlatformServices.Cloud.NotifySaved(System.IO.Path.Combine(_saves.Dir, SaveSystem.MainFile));
                StoreAccountWick();
                StoreAccountUnlocks();
                CodexAccount.Store(World);
                StoreAccountNightmare();
                if (_saveFailures >= 3) _hud.SetWarning(null);
                _saveFailures = 0;
            }
            catch (Exception e)
            {
                _saveFailures++;
                Debug.LogWarning("[Lanternkeeper] save failed: " + e.Message);
                if (_saveFailures >= 3) _hud.SetWarning("저장에 계속 실패하고 있습니다");
            }
        }

        int _saveFailures;

        // ---------- 11-25 악몽 던전 (NightmarePanel; docs/design/1125_nightmare_dungeon.md) ----------

        NightmarePanel _nightmare;
        bool _goingHome;

        /// <summary>The account's nightmare record (door, best tier, next tier, first clears, run log), like the wick's file.</summary>
        static string NightmareFile => System.IO.Path.Combine(SaveSystem.DefaultDir, "account_nightmare.txt");

        void AdoptAccountNightmare()
        {
            try
            {
                if (!System.IO.File.Exists(NightmareFile)) return;
                var rec = JsonUtility.FromJson<NightmareRecord>(System.IO.File.ReadAllText(NightmareFile));
                if (rec != null) World.NightmareRecord = NightmareRecord.Merge(World.NightmareRecord, rec);
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not read the nightmare record: " + e.Message); }
        }

        void StoreAccountNightmare()
        {
            if (!World.NightmareUnlocked && World.NightmareRecord.RunCount == 0) return;
            try
            {
                var rec = World.NightmareRecord.Clone();
                rec.Unlocked |= World.NightmareUnlocked;
                if (System.IO.File.Exists(NightmareFile)) rec = NightmareRecord.Merge(rec, JsonUtility.FromJson<NightmareRecord>(System.IO.File.ReadAllText(NightmareFile)));
                System.IO.File.WriteAllText(NightmareFile, JsonUtility.ToJson(rec));
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not write the nightmare record: " + e.Message); }
        }

        /// <summary>A class's save for the party: this character's from memory, another's from its own folder (null if none).</summary>
        SaveData LoadClassSave(string classId)
        {
            if (World != null && classId == World.Hero.ClassId) return World.ToSave();
            if (!useSaves || FreshClass != null || FreshLaunch) return null; // a capture or -freshstart reads nothing from disk
            try
            {
                var path = System.IO.Path.Combine(ClassDir(classId), SaveSystem.MainFile);
                if (!System.IO.File.Exists(path) || !SaveSystem.TryDecode(System.IO.File.ReadAllText(path), out var d) || d == null) return null;
                return d.ClassId != null && d.ClassId != classId ? null : d;
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not read a character for the party: " + e.Message); return null; }
        }

        void EnterNightmare(NightmareRun run)
        {
            Save(rotateNow: false); // the idle hero is safe on disk before the door
            NightmarePanel.Enter(World, run, () =>
            {
                _switchedClass = true; // the reload is not time away: no offline reward
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            });
        }

        /// <summary>
        /// 11-25 악몽 던전: what would change the hero mid-run is shut, with a one-line reason. The run is fought by worlds
        /// built from the saves at the door; the bag, ring, tree, town and character switch of the leader's copy would be
        /// thrown away on the way home (and the town's rebirth and salvage would touch a bag that is not the real one).
        /// </summary>
        bool DungeonLock(string what)
        {
            if (World == null || !World.InNightmare) return false;
            _toasts.Setting(GameText.NightmareLocked(what));
            UiKit.Play(UiKit.UiSound.Error);
            return true;
        }

        /// <summary>The game menu's 포기하고 귀환 and W mid-run: one question, then home (nothing is lost; no reward).</summary>
        void AskAbandon()
        {
            if (!World.InNightmare || _nightmare.ResultShowing || _ui.ConfirmOpen) return;
            var run = World.Dungeon;
            _ui.Confirm($"악몽 단계 {run.Tier} 도전을 포기하고 돌아갈까요?\n<color=#8c8580>손해는 없지만 이번 판의 전리품과 경험치를 얻지 못합니다. 기록에도 남지 않습니다.</color>",
                "포기하고 귀환", GoHomeFromNightmare);
        }

        /// <summary>
        /// The town calls this from its 악몽의 문 (TownView): the door window, or what keeps it shut. W does the same.
        /// </summary>
        public void OpenNightmareDoor()
        {
            if (World.InNightmare || _classSelect.Visible || _offline.Visible) return;
            if (!World.NightmareUnlocked) { _toasts.Setting(Edition.Demo ? $"악몽의 문 · {Edition.LockedLine}" : "악몽의 문 · 캐릭터 하나가 통합 레벨 100이 되면 열립니다"); UiKit.Play(UiKit.UiSound.Error); return; }
            CloseAll(null);
            if (_escMenu.Visible) _escMenu.Show(false);
            _nightmare.Show(true);
        }

        int _nmFloorShown = -1;

        /// <summary>W opens the door (once it is open for the account); in a dungeon, the run's HUD and its result.</summary>
        void UpdateNightmare(UnityEngine.InputSystem.Keyboard kb)
        {
            if (!World.InNightmare)
            {
                // Critique 15: the town's return card and the notices shared the top-left corner and showed through each other.
                var rc = _town.ReturnCardBox;
                _toasts.TopY = rc.gameObject.activeSelf ? 64f + rc.sizeDelta.y + 6f : 8f;
            }
            if (World.InNightmare)
            {
                var run = World.Dungeon;
                // The top banner names the nightmare floor, not act VI's zone the floors are cut from.
                if (run.FloorNumber != _nmFloorShown)
                {
                    _nmFloorShown = run.FloorNumber;
                    if (!run.OnBossFloor) // the boss floor's name plate is the boss bar (the banner lay under it)
                        _banner.Zone($"악몽 단계 {run.Tier}", $"{run.FloorNumber + 1}층 / {Nightmare.Floors} · 처치율을 채우면 보스의 문이 열립니다");
                }
                _nightmare.RenderRun(World, GoHomeFromNightmare, _uiHidden || _minimap.Large);
                _toasts.TopY = _nightmare.HudBottom; // the notices under the run's panel, not over its clock (critique 14)
                if (_nightmare.ResultShowing && kb != null && (kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) GoHomeFromNightmare();
                // W mid-run: give up and go home (nothing is lost; the run is not logged).
                else if (!_nightmare.ResultShowing && kb != null && kb.wKey.wasPressedThisFrame && !_escMenu.Visible) AskAbandon();
                return;
            }
            if (kb == null || !Application.isFocused || !kb.wKey.wasPressedThisFrame) return;
            if (_escMenu.Visible || _settings.Visible || _debug.Visible || _ui.ConfirmOpen || _demoEnd.Visible || _classSelect.Visible || _offline.Visible) return;
            if (_nightmare.Visible) { _nightmare.Show(false); return; }
            OpenNightmareDoor();
        }

        void GoHomeFromNightmare()
        {
            if (_goingHome) return;
            _goingHome = true;
            bool write = useSaves && !NoSaves && FreshClass == null;
            NightmarePanel.GoHome(write ? (Action<SimWorld>)SaveOtherClass : null, write ? LoadClassSave : (Func<string, SaveData>)null, () =>
            {
                _switchedClass = true;
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            });
        }

        /// <summary>Another party member's rewards go into its own save (it is not the one being played).</summary>
        void SaveOtherClass(SimWorld w)
        {
            try { new SaveSystem(ClassDir(w.Hero.ClassId)).Save(w.ToSave(), DateTime.UtcNow, false); }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] could not save a party member's reward: " + e.Message); }
        }

        void OnApplicationQuit()
        {
            Save(); _toasts?.OnApplicationQuit(); // the journal keeps its last lines too
#if UNITY_STANDALONE_WIN
            _tray?.Dispose(); // the icon must not outlive the game
#endif
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        /// <summary>
        /// GDD §3.2 저전력: unfocused (watched on a second monitor while working) it renders every second refresh — 30 fps on
        /// 60 Hz, 72 on 144 Hz — still vsynced and smooth, about half the GPU/CPU. The Sim runs on its own clock.
        /// </summary>
        void OnApplicationFocus(bool focused)
        {
            ApplyFramePolicy(focused);
            _audio?.SetFocused(focused); // P2-36: 창이 뒤로 가면 소리 (설정 → 시스템)
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
#endif

        /// <summary>GDD §3.2 보스 키 (B): hide the window at once; the world keeps going.</summary>
        static void BossKey()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (Screen.fullScreenMode != FullScreenMode.Windowed) Screen.fullScreenMode = FullScreenMode.Windowed;
            ShowWindow(GetActiveWindow(), 6); // SW_MINIMIZE
#endif
        }

        void LateUpdate()
        {
            // The pixel-perfect camera resizes the view with the window: keep the HUD on the view's edges.
            // A new window size hands the zoom back to the screen rule; the wheel only overrides it until then.
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (screen != _zoomScreen) { _zoomScreen = screen; _zoomMul = 1f; _zoom = GrowthZoom(); }
            // Eases toward the growth zoom (a level-up or a new stride never jerks the view).
            // 11-25: the town is one fixed diorama — its own zoom and a still camera, snapped on the way in and out.
            bool town = World.InTown;
            float want = town ? TownView.Zoom() : GrowthZoom() * _zoomMul;
            if (town != _townCam) { _townCam = town; _zoom = want; _snapCamera = true; }
            _zoom = Mathf.Exp(Mathf.MoveTowards(Mathf.Log(_zoom), Mathf.Log(want), Time.unscaledDeltaTime * 0.3f));
            ApplyZoom();
            _ui.UpdateScale();
            float ui = UiScale() / (float)_zoom;
            var half = new Vector3(cam.orthographicSize * cam.aspect, cam.orthographicSize, ui);
            if (half != _laidOutFor)
            {
                _laidOutFor = half;
                _hud.Layout(half.x, half.y, ui);
                _minimap.Layout(half.x, half.y, ui);
                _debug.SetScale(ui);
                _menu.Layout(half.x, half.y, ui);
                _cutIn.Layout(half.x, half.y, ui);
                _fade.Layout(half.x, half.y, ui);
            }

            var target = town ? TownView.CameraTarget : _view.HeroWorldPos(_clock.Alpha);
            target.z = cam.transform.position.z;
            if (_snapCamera)
            {
                cam.transform.position = target; // new floor: jump, don't pan across the old map
                _camVel = Vector3.zero;
                _shakeOffset = Vector3.zero;
                _snapCamera = false;
                return;
            }
            // Lock onto the hero on the same 1/64 pixel grid the sprites snap to. A damped camera lagged the
            // constant-speed hero, and the two rounded to pixels independently, so everything wobbled by ±1 px.
            const float px = 1f / 64f;
            var locked = new Vector3(Mathf.Round(target.x / px) * px, Mathf.Round(target.y / px) * px, target.z);
            _shakeOffset = Vector3.zero;
            if (_view.Shake > 0.001f && GameSettings.Shake)
            {
                // 재기획 §4.3 trauma shake: amplitude = 4 art px × trauma² (trauma = Shake / 0.2), smooth 28 Hz noise
                // instead of a fresh random spot every frame. It reached 12.8 px before, a fifth of the hero's height.
                float trauma = Mathf.Clamp01(_view.Shake / 0.2f);
                float amp = 4f * px * trauma * trauma * GameSettings.ShakeScale; // 설정: 흔들림 세기
                float t = Time.unscaledTime * 28f;
                _shakeOffset = new Vector3(Mathf.Round((Mathf.PerlinNoise(t, 0.3f) * 2f - 1f) * amp / px) * px,
                                           Mathf.Round((Mathf.PerlinNoise(0.7f, t) * 2f - 1f) * amp * 0.6f / px) * px, 0f);
            }
            cam.transform.position = locked + _shakeOffset;
        }

        Vector3 _shakeOffset;
    }
}
