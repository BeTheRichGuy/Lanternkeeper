using System;
using System.IO;
using System.Linq;
using Lanternkeeper.Platform;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>P2-36: the save trash (temp folders only, never the real save folder), the focus-sound rule, the tray rule, the startup command and the Steam name table.</summary>
    public class LaunchPlatformTests
    {
        string _root, _classDir, _trashRoot;
        SaveTrash _trash;
        static readonly DateTime T0 = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "lk-platform-tests-" + Guid.NewGuid().ToString("N"));
            _classDir = Path.Combine(_root, "saves", "oathknight");
            _trashRoot = Path.Combine(_root, "saves-trash");
            _trash = new SaveTrash(_trashRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        /// <summary>A class folder with a main save and one backup, plus a file that is not ours.</summary>
        void MakeCharacter()
        {
            var saves = new SaveSystem(_classDir);
            var data = new SimWorld(5).ToSave();
            saves.Save(data, T0, false);
            saves.Save(data, T0.AddMinutes(1), true); // the first write becomes backup 1
            File.WriteAllText(Path.Combine(_classDir, "note.txt"), "keep me");
        }

        string Main => Path.Combine(_classDir, SaveSystem.MainFile);
        string Bak1 => Path.Combine(_classDir, "save.bak1.json");

        [Test]
        public void MoveToTrash_takes_the_save_files_and_nothing_else()
        {
            MakeCharacter();
            var entry = _trash.MoveToTrash(_classDir, "oathknight", T0);

            Assert.That(entry, Is.Not.Null);
            Assert.That(File.Exists(Main), Is.False);
            Assert.That(File.Exists(Bak1), Is.False);
            Assert.That(File.Exists(Path.Combine(_classDir, "note.txt")), Is.True, "files that are not saves stay");
            Assert.That(File.Exists(entry.MainPath), Is.True);
            Assert.That(File.Exists(Path.Combine(entry.Dir, "save.bak1.json")), Is.True);
            Assert.That(SaveSystem.TryDecode(File.ReadAllText(entry.MainPath), out var d) && d != null, Is.True, "the trashed save still loads");
            var list = _trash.List();
            Assert.That(list.Count, Is.EqualTo(1));
            Assert.That(list[0].ClassId, Is.EqualTo("oathknight"));
            Assert.That(list[0].DeletedUtc, Is.EqualTo(T0));
        }

        [Test]
        public void MoveToTrash_with_no_save_does_nothing()
        {
            Directory.CreateDirectory(_classDir);
            Assert.That(_trash.MoveToTrash(_classDir, "oathknight", T0), Is.Null);
            Assert.That(Directory.Exists(_trashRoot), Is.False);
        }

        [Test]
        public void Restore_puts_the_character_back_and_empties_its_trash_folder()
        {
            MakeCharacter();
            var entry = _trash.MoveToTrash(_classDir, "oathknight", T0);

            Assert.That(_trash.Restore(entry, _classDir), Is.EqualTo(SaveTrash.RestoreResult.Restored));
            Assert.That(File.Exists(Main), Is.True);
            Assert.That(File.Exists(Bak1), Is.True);
            Assert.That(Directory.Exists(entry.Dir), Is.False);
            Assert.That(new SaveSystem(_classDir).Load(out _), Is.Not.Null);
        }

        [Test]
        public void Restore_over_a_living_character_is_refused_and_moves_nothing()
        {
            MakeCharacter();
            var entry = _trash.MoveToTrash(_classDir, "oathknight", T0);
            new SaveSystem(_classDir).Save(new SimWorld(9).ToSave(), T0.AddHours(1), false); // a new character took the slot

            Assert.That(_trash.Restore(entry, _classDir), Is.EqualTo(SaveTrash.RestoreResult.Occupied));
            Assert.That(File.Exists(entry.MainPath), Is.True, "the trashed one is still there");
        }

        [Test]
        public void A_file_that_cannot_be_removed_leaves_the_character_whole()
        {
            MakeCharacter();
            byte[] mainBefore = File.ReadAllBytes(Main);
            // Readable but not deletable: the copy works, removing the original fails.
            using (new FileStream(Bak1, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var entry = _trash.MoveToTrash(_classDir, "oathknight", T0);
                Assert.That(entry, Is.Null);
            }
            Assert.That(File.ReadAllBytes(Main), Is.EqualTo(mainBefore), "the main save is back exactly as it was");
            Assert.That(File.Exists(Bak1), Is.True);
            Assert.That(_trash.List(), Is.Empty);
            Assert.That(Directory.Exists(Path.Combine(_trashRoot, "oathknight_" + T0.ToString("yyyyMMddTHHmmssZ"))), Is.False, "no half-made trash folder");
        }

        [Test]
        public void Purge_removes_only_entries_older_than_the_keep_days()
        {
            MakeCharacter();
            var entry = _trash.MoveToTrash(_classDir, "oathknight", T0);
            var stranger = Path.Combine(_trashRoot, "not-ours");
            Directory.CreateDirectory(stranger);

            Assert.That(_trash.Purge(T0.AddDays(SaveTrash.KeepDays - 1)), Is.EqualTo(0));
            Assert.That(Directory.Exists(entry.Dir), Is.True);
            Assert.That(_trash.Purge(T0.AddDays(SaveTrash.KeepDays)), Is.EqualTo(1));
            Assert.That(Directory.Exists(entry.Dir), Is.False);
            Assert.That(Directory.Exists(stranger), Is.True, "a folder that does not follow the naming is never deleted");
        }

        [Test]
        public void DaysLeft_counts_down_to_zero()
        {
            var e = new SaveTrash.Entry { ClassId = "starseer", DeletedUtc = T0 };
            Assert.That(e.DaysLeft(T0), Is.EqualTo(SaveTrash.KeepDays));
            Assert.That(e.DaysLeft(T0.AddDays(10).AddHours(5)), Is.EqualTo(SaveTrash.KeepDays - 10));
            Assert.That(e.DaysLeft(T0.AddDays(99)), Is.EqualTo(0));
        }

        [Test]
        public void List_is_newest_first()
        {
            MakeCharacter();
            _trash.MoveToTrash(_classDir, "oathknight", T0);
            var otherDir = Path.Combine(_root, "saves", "windhunter");
            new SaveSystem(otherDir).Save(new SimWorld(7).ToSave(), T0, false);
            _trash.MoveToTrash(otherDir, "windhunter", T0.AddDays(2));

            Assert.That(_trash.List().Select(e => e.ClassId).ToArray(), Is.EqualTo(new[] { "windhunter", "oathknight" }));
        }

        [Test]
        public void Trash_sits_beside_the_saves_not_inside()
        {
            string root = SaveTrash.DefaultRoot(Path.Combine("x", "data"), false);
            Assert.That(root, Is.EqualTo(Path.Combine("x", "data", "saves-trash")));
            Assert.That(SaveTrash.DefaultRoot("d", true), Does.Not.StartWith(Path.Combine("d", "saves") + Path.DirectorySeparatorChar));
        }

        // ---------- focus sound, tray, startup ----------

        [Test]
        public void Focus_gain_follows_the_mode()
        {
            Assert.That(SystemSettings.FocusGain(true, SystemSettings.FocusOff), Is.EqualTo(1f));
            Assert.That(SystemSettings.FocusGain(false, SystemSettings.FocusKeep), Is.EqualTo(1f));
            Assert.That(SystemSettings.FocusGain(false, SystemSettings.FocusOff), Is.EqualTo(0f));
            Assert.That(SystemSettings.FocusGain(false, SystemSettings.FocusQuiet), Is.EqualTo(SystemSettings.QuietGain));
        }

        [Test]
        public void Tray_policy_hides_on_minimize_only_when_enabled()
        {
            Assert.That(TrayPolicy.Decide(true, true, false), Is.EqualTo(TrayAction.Hide));
            Assert.That(TrayPolicy.Decide(true, false, false), Is.EqualTo(TrayAction.None));
            Assert.That(TrayPolicy.Decide(false, true, false), Is.EqualTo(TrayAction.None));
            Assert.That(TrayPolicy.Decide(true, true, true), Is.EqualTo(TrayAction.None), "already in the tray");
            Assert.That(TrayPolicy.Decide(false, true, true), Is.EqualTo(TrayAction.Show), "setting turned off while hidden brings the window back");
        }

        [Test]
        public void Startup_command_quotes_the_path_and_marks_the_login_start()
        {
            const string exe = @"C:\Program Files (x86)\Steam\steamapps\common\Lanternkeeper\IdleARPG.exe";
            string cmd = WindowsStartup.Command(exe);
            Assert.That(cmd, Is.EqualTo("\"" + exe + "\" -lk-startup"));
            Assert.That(WindowsStartup.Matches(cmd.ToLowerInvariant(), exe), Is.True);
            Assert.That(WindowsStartup.Matches(cmd, @"D:\other\IdleARPG.exe"), Is.False);
            Assert.That(WindowsStartup.Matches(null, exe), Is.False);
            Assert.That(cmd.Length, Is.LessThanOrEqualTo(WindowsStartup.MaxCommand));
        }

        [Test]
        public void Startup_entry_is_never_touched_in_the_editor()
        {
            Assert.That(WindowsStartup.Supported, Is.False);
            Assert.That(WindowsStartup.SetEnabled(true), Is.False); // would write the Run key in a player; here it must do nothing
            Assert.That(WindowsStartup.IsEnabled(), Is.False);
            Assert.That(WindowsStartup.StartedFromStartup, Is.False);
        }

        // ---------- store hooks ----------

        [Test]
        public void Every_achievement_has_a_unique_valid_steam_name()
        {
            var names = SimWorld.Achievements.Select(a => SteamAchievementMap.Name(a.Id)).ToList();
            Assert.That(names.All(SteamAchievementMap.IsValidName), Is.True);
            Assert.That(names.Distinct().Count(), Is.EqualTo(names.Count), "two achievements share a Steam name");
            Assert.That(names.Count, Is.LessThanOrEqualTo(SteamAchievementMap.MaxBeforeVetting), "Steam allows 100 achievements until the store page is vetted");
        }

        [Test]
        public void The_frozen_steam_table_matches_the_achievements()
        {
            var ids = SimWorld.Achievements.Select(a => a.Id).ToHashSet();
            foreach (var (id, steam) in SteamAchievementMap.Table)
            {
                Assert.That(ids.Contains(id), Is.True, "table row for an achievement that no longer exists: " + id);
                Assert.That(SteamAchievementMap.Name(id), Is.EqualTo(steam));
            }
            var inTable = SteamAchievementMap.Table.Select(t => t.id).ToHashSet();
            var missing = ids.Where(i => !inTable.Contains(i)).ToArray();
            Assert.That(missing, Is.Empty, "add a row to SteamAchievementMap.Table (Steam names are frozen once published): " + string.Join(", ", missing));
        }

        [Test]
        public void Unlisted_achievement_falls_back_to_ACH_and_the_id_in_capitals()
        {
            Assert.That(SteamAchievementMap.Name("brand_new_1"), Is.EqualTo("ACH_BRAND_NEW_1"));
        }

        [Test]
        public void Local_services_send_nothing_and_say_so()
        {
            Assert.That(PlatformServices.Achievements.Connected, Is.False);
            Assert.That(PlatformServices.Cloud.Available, Is.False);
            var a = new LocalAchievements();
            a.Sync(new[] { "kills_100", "act1" });
            a.Sync(new[] { "kills_100" });
            Assert.That(a.SentCount, Is.EqualTo(2));
            Assert.That(a.Has("act1"), Is.True);
            Assert.DoesNotThrow(() => a.Sync(null));
        }
    }
}
