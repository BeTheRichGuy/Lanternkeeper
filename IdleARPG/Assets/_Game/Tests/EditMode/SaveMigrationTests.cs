using System;
using System.IO;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    /// <summary>회사 이름 변경의 세이브 복사 (SaveMigration): temp folders only, never the real LocalLow.</summary>
    public class SaveMigrationTests
    {
        string _tmp, _localLow, _old, _new;
        static readonly DateTime T0 = new DateTime(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            _tmp = Path.Combine(Path.GetTempPath(), "lk-migration-tests-" + Guid.NewGuid().ToString("N"));
            _localLow = Path.Combine(_tmp, "LocalLow");
            _old = Path.Combine(_localLow, "DefaultCompany", "IdleARPG");
            _new = Path.Combine(_localLow, "Heeseung Goh", "Emberlast"); // 12-01: the maker and the product renamed
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
        }

        /// <summary>The old place as a player leaves it: the Ashknight's save, account files, another class, the trash.</summary>
        void MakeOld(string root)
        {
            var w = new SimWorld(9);
            new SaveSystem(Path.Combine(root, "saves")).Save(w.ToSave(), T0, false);
            File.WriteAllText(Path.Combine(root, "saves", "account_wick.txt"), "3 120");
            File.WriteAllText(Path.Combine(root, "saves", "active_class.txt"), "starseer");
            new SaveSystem(Path.Combine(root, "saves", "starseer")).Save(new SimWorld(10, "starseer").ToSave(), T0, false);
            Directory.CreateDirectory(Path.Combine(root, "saves-trash", "oathknight_20261120T100000Z"));
            File.WriteAllText(Path.Combine(root, "saves-trash", "oathknight_20261120T100000Z", "save.json"), "x");
        }

        [Test]
        public void Copies_everything_once_and_keeps_the_old_folder()
        {
            MakeOld(_old);
            var r = SaveMigration.Run(_new, SaveMigration.OldRoots(_new), T0, out var from);

            Assert.That(r, Is.EqualTo(SaveMigration.Result.Copied));
            Assert.That(from, Is.EqualTo(_old));
            Assert.That(File.ReadAllText(Path.Combine(_new, "saves", "account_wick.txt")), Is.EqualTo("3 120"));
            Assert.That(File.ReadAllText(Path.Combine(_new, "saves", "active_class.txt")), Is.EqualTo("starseer"));
            Assert.That(new SaveSystem(Path.Combine(_new, "saves", "starseer")).Load(out _), Is.Not.Null, "the class folder came along and loads");
            Assert.That(new SaveSystem(Path.Combine(_new, "saves")).Load(out _), Is.Not.Null);
            Assert.That(File.Exists(Path.Combine(_new, "saves-trash", "oathknight_20261120T100000Z", "save.json")), Is.True);
            Assert.That(File.Exists(Path.Combine(_old, "saves", SaveSystem.MainFile)), Is.True, "copied, never moved");
            Assert.That(File.Exists(Path.Combine(_new, SaveMigration.DoneFile)), Is.True);
            Assert.That(File.Exists(Path.Combine(_new, SaveMigration.PendingFile)), Is.False);
            Assert.That(Directory.Exists(Path.Combine(_new, SaveMigration.StagingDir)), Is.False);

            Assert.That(SaveMigration.Run(_new, SaveMigration.OldRoots(_new), T0, out _), Is.EqualTo(SaveMigration.Result.AlreadyDone));
        }

        [Test]
        public void A_new_folder_with_saves_is_never_touched()
        {
            MakeOld(_old);
            Directory.CreateDirectory(Path.Combine(_new, "saves"));
            File.WriteAllText(Path.Combine(_new, "saves", "account_wick.txt"), "9 9");

            var r = SaveMigration.Run(_new, SaveMigration.OldRoots(_new), T0, out _);

            Assert.That(r, Is.EqualTo(SaveMigration.Result.NewHasData));
            Assert.That(File.ReadAllText(Path.Combine(_new, "saves", "account_wick.txt")), Is.EqualTo("9 9"));
            Assert.That(File.Exists(Path.Combine(_new, "saves", SaveSystem.MainFile)), Is.False);
            Assert.That(Directory.Exists(Path.Combine(_new, "saves-trash")), Is.False);
        }

        [Test]
        public void Nothing_to_copy_writes_nothing()
        {
            Assert.That(SaveMigration.Run(_new, SaveMigration.OldRoots(_new), T0, out _), Is.EqualTo(SaveMigration.Result.NothingFound));
            Assert.That(Directory.Exists(_new), Is.False);
        }

        [Test]
        public void An_interrupted_copy_finishes_next_time_without_overwriting()
        {
            MakeOld(_old);
            // The last launch put "saves" in place, left a half staged trash, and stopped before the done note.
            Directory.CreateDirectory(Path.Combine(_new, "saves"));
            File.WriteAllText(Path.Combine(_new, "saves", "account_wick.txt"), "already here");
            Directory.CreateDirectory(Path.Combine(_new, SaveMigration.StagingDir, "saves-trash"));
            File.WriteAllText(Path.Combine(_new, SaveMigration.StagingDir, "saves-trash", "half"), "");
            File.WriteAllText(Path.Combine(_new, SaveMigration.PendingFile), _old);

            var r = SaveMigration.Run(_new, SaveMigration.OldRoots(_new), T0, out var from);

            Assert.That(r, Is.EqualTo(SaveMigration.Result.Copied));
            Assert.That(from, Is.EqualTo(_old));
            Assert.That(File.ReadAllText(Path.Combine(_new, "saves", "account_wick.txt")), Is.EqualTo("already here"), "a folder already in place is left alone");
            Assert.That(File.Exists(Path.Combine(_new, "saves-trash", "oathknight_20261120T100000Z", "save.json")), Is.True);
            Assert.That(File.Exists(Path.Combine(_new, "saves-trash", "half")), Is.False, "the stale half copy was dropped, not moved in");
            Assert.That(File.Exists(Path.Combine(_new, SaveMigration.DoneFile)), Is.True);
        }

        [Test]
        public void The_lookup_list_is_data_and_a_later_entry_is_found()
        {
            // A demo under its own product name (if Steam ends up giving it one): only that place has saves.
            var demo = Path.Combine(_localLow, "DokkaebiWorks", "Lanternkeeper Demo");
            MakeOld(demo);
            var r = SaveMigration.Run(_new, new[] { _old, demo }, T0, out var from);
            Assert.That(r, Is.EqualTo(SaveMigration.Result.Copied));
            Assert.That(from, Is.EqualTo(demo));
            Assert.That(File.Exists(Path.Combine(_new, "saves", SaveSystem.MainFile)), Is.True);
        }

        [Test]
        public void OldRoots_sit_beside_the_new_root_and_skip_itself()
        {
            var roots = SaveMigration.OldRoots(_new);
            Assert.That(roots, Has.Count.EqualTo(SaveMigration.OldLocations.Length));
            Assert.That(roots[0], Is.EqualTo(Path.Combine(_localLow, "DokkaebiWorks", "Emberlast")), "the last name first");
            Assert.That(roots[1], Is.EqualTo(Path.Combine(_localLow, "DokkaebiWorks", "IdleARPG")));
            Assert.That(roots[2], Is.EqualTo(_old));
            Assert.That(SaveMigration.OldRoots(_old), Has.No.Member(_old), "the old place never copies onto itself");
        }
    }
}
