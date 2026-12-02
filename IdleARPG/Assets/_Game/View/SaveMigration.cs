using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 회사 이름 변경 (희승 11-25: "회사 이름은 DokkaebiWorks"). Unity's save root is <c>…\AppData\LocalLow\&lt;company&gt;\&lt;product&gt;</c>,
    /// so a new company name opens an empty folder. Once, before the first scene, a Windows player COPIES the save folders
    /// from the first older location that has any (<see cref="OldLocations"/>: the old company, later a demo's own product
    /// name) — never moves, never deletes the old files, never overwrites a file already at the new place.
    /// Each folder is copied whole into a staging folder, checked file by file, then renamed into place; a pending note makes an
    /// interrupted copy pick up where it stopped on the next launch, and a done note ends it for good.
    /// PlayerPrefs (the settings and the seen tips) live in the registry under the company name and are not carried: they
    /// start from their defaults once (docs/research/1125_launch_platform.md §6.1).
    /// </summary>
    public static class SaveMigration
    {
        /// <summary>Older (company, product) places to look in, first match wins. Add a demo's product name here if Steam gives it its own.</summary>
        public static readonly (string company, string product)[] OldLocations =
        {
            ("DokkaebiWorks", "Emberlast"),  // 12-01: the maker named Heeseung Goh (희승: "개인 브랜드로 바꾸자")
            ("DokkaebiWorks", "IdleARPG"),   // 12-01: the product named Emberlast (희승: "제목은 Emberlast로 가고")
            ("DefaultCompany", "IdleARPG"),
        };

        /// <summary>Everything the game keeps on disk: the saves (account files and class folders inside), and the trash.</summary>
        public static readonly string[] Folders = { "saves", "saves-editor", "saves-trash", "saves-trash-editor" };

        public const string DoneFile = "migrated_from.txt", PendingFile = "migration_pending.txt", StagingDir = ".migrating";

        public enum Result { AlreadyDone, NewHasData, NothingFound, Copied, Failed }

        /// <summary>The older roots beside <paramref name="persistentDataPath"/> (…\LocalLow\company\product), in order, without itself.</summary>
        public static List<string> OldRoots(string persistentDataPath)
        {
            var list = new List<string>();
            var product = Directory.GetParent(Path.GetFullPath(persistentDataPath));
            var localLow = product?.Parent;
            if (localLow == null) return list;
            string self = Path.GetFullPath(persistentDataPath).TrimEnd(Path.DirectorySeparatorChar);
            foreach (var (company, name) in OldLocations)
            {
                var p = Path.Combine(localLow.FullName, company, name);
                if (!string.Equals(p, self, StringComparison.OrdinalIgnoreCase)) list.Add(p);
            }
            return list;
        }

        /// <summary>Copies the first old root's folders into <paramref name="newRoot"/> (see the class note). <paramref name="from"/>: the root used.</summary>
        public static Result Run(string newRoot, IList<string> oldRoots, DateTime utcNow, out string from)
        {
            from = null;
            string done = Path.Combine(newRoot, DoneFile), pending = Path.Combine(newRoot, PendingFile);
            if (File.Exists(done)) return Result.AlreadyDone;
            try
            {
                if (File.Exists(pending)) from = File.ReadAllText(pending).Trim(); // an interrupted copy: the same source again
                else
                {
                    foreach (var f in Folders) if (HasFiles(Path.Combine(newRoot, f))) return Result.NewHasData;
                    foreach (var root in oldRoots)
                    {
                        bool any = false;
                        foreach (var f in Folders) any |= HasFiles(Path.Combine(root, f));
                        if (any) { from = root; break; }
                    }
                    if (from == null) return Result.NothingFound;
                    Directory.CreateDirectory(newRoot);
                    File.WriteAllText(pending, from);
                }
                string stage = Path.Combine(newRoot, StagingDir);
                foreach (var f in Folders)
                {
                    string src = Path.Combine(from, f), dst = Path.Combine(newRoot, f);
                    if (!Directory.Exists(src) || HasFiles(dst)) continue; // nothing there, or already in place: never overwrite
                    string tmp = Path.Combine(stage, f);
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true); // our own half copy from an interrupted run
                    CopyTree(src, tmp);
                    if (Directory.Exists(dst)) Directory.Delete(dst, true); // empty folders only (HasFiles above)
                    Directory.Move(tmp, dst);
                }
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
                File.WriteAllText(done, from + "\n" + utcNow.ToString("o"));
                File.Delete(pending);
                return Result.Copied;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Lanternkeeper] save migration stopped (it tries again next launch): " + e.Message);
                return Result.Failed;
            }
        }

        static bool HasFiles(string dir) =>
            Directory.Exists(dir) && Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length > 0;

        /// <summary>Copies a folder tree and checks every copy's size against its source.</summary>
        static void CopyTree(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var file in Directory.GetFiles(src))
            {
                var to = Path.Combine(dst, Path.GetFileName(file));
                File.Copy(file, to, false);
                if (new FileInfo(to).Length != new FileInfo(file).Length) throw new IOException("copy differs: " + file);
            }
            foreach (var dir in Directory.GetDirectories(src)) CopyTree(dir, Path.Combine(dst, Path.GetFileName(dir)));
        }

        /// <summary>A Windows player only: the editor and other platforms never run it (the editor's saves stay where they are).</summary>
        static string _root;

        /// <summary>
        /// Where the saves are read and written: the player's own folder, except in a build check (-nosaves, which writes
        /// nothing) on a PC whose saves are still only at an older place — then that place is read as it is, and nothing
        /// is copied (a copy made by a check would stop the player's later progress there from ever being carried over).
        /// </summary>
        public static string Root => _root ?? Application.persistentDataPath;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AtStartup()
        {
            _root = null;
            if (Application.platform != RuntimePlatform.WindowsPlayer) return;
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-nosaves") >= 0 || Array.IndexOf(args, "-freshstart") >= 0)
            {
                string self = Application.persistentDataPath;
                bool has = false;
                foreach (var f in Folders) has |= HasFiles(Path.Combine(self, f));
                if (!has)
                    foreach (var old in OldRoots(self))
                    {
                        bool oldHas = false;
                        foreach (var f in Folders) oldHas |= HasFiles(Path.Combine(old, f));
                        if (oldHas) { _root = old; break; }
                    }
                return;
            }
            try
            {
                string root = Application.persistentDataPath;
                var r = Run(root, OldRoots(root), DateTime.UtcNow, out var from);
                if (r == Result.Copied) Debug.Log("[Lanternkeeper] saves copied from " + from + " to " + root + " (the old folder is kept)");
            }
            catch (Exception e) { Debug.LogWarning("[Lanternkeeper] save migration skipped: " + e.Message); }
        }
    }
}
