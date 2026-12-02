using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 세이브 휴지통 (GDD §19.1 "삭제는 휴지통으로"): a deleted character's save files move into
    /// <c>trash/&lt;class&gt;_&lt;UTC time&gt;/</c> and stay for <see cref="KeepDays"/> days, and can be put back until then.
    /// Nothing is ever hard-deleted on the spot. Moves are all or nothing: files are copied first, checked, and only then
    /// removed from the save folder, so a locked file leaves the character exactly as it was.
    /// Only the four save files are touched (the class folder of the first class also holds account files and other classes).
    /// </summary>
    public sealed class SaveTrash
    {
        public const int KeepDays = 30;
        const string Stamp = "yyyyMMddTHHmmssZ";

        public readonly string Root;

        public SaveTrash(string root) { Root = root; }

        /// <summary>Beside the save folder (not inside it), so a cloud sync of the saves never uploads the trash.</summary>
        public static string DefaultRoot(string persistentDataPath, bool editor) =>
            Path.Combine(persistentDataPath, editor ? "saves-trash-editor" : "saves-trash");

        public sealed class Entry
        {
            public string ClassId;
            public DateTime DeletedUtc;
            public string Dir;
            public int DaysLeft(DateTime utcNow) => Math.Max(0, KeepDays - (int)Math.Floor((utcNow - DeletedUtc).TotalDays));
            public string MainPath => Path.Combine(Dir, SaveSystem.MainFile);
        }

        public enum RestoreResult { Restored, Occupied, Failed }

        static IEnumerable<string> SaveFiles()
        {
            yield return SaveSystem.MainFile;
            for (int i = 1; i <= SaveSystem.Backups; i++) yield return $"save.bak{i}.json";
        }

        /// <summary>Moves the class folder's save files to the trash. Null when there was nothing to move or a file could not be moved (nothing changed then).</summary>
        public Entry MoveToTrash(string classDir, string classId, DateTime utcNow)
        {
            if (!File.Exists(Path.Combine(classDir, SaveSystem.MainFile))) return null;
            string dir = Path.Combine(Root, classId + "_" + utcNow.ToUniversalTime().ToString(Stamp, CultureInfo.InvariantCulture));
            if (Directory.Exists(dir)) return null; // the same second twice: refuse rather than mix two deletions
            var moved = MoveFiles(classDir, dir);
            return moved ? new Entry { ClassId = classId, DeletedUtc = utcNow.ToUniversalTime(), Dir = dir } : null;
        }

        /// <summary>Puts the saved character back into <paramref name="classDir"/>. Occupied (and nothing moved) when that class already has a save.</summary>
        public RestoreResult Restore(Entry entry, string classDir)
        {
            if (!Directory.Exists(entry.Dir)) return RestoreResult.Failed;
            if (File.Exists(Path.Combine(classDir, SaveSystem.MainFile))) return RestoreResult.Occupied;
            if (!MoveFiles(entry.Dir, classDir)) return RestoreResult.Failed;
            if (Directory.GetFileSystemEntries(entry.Dir).Length == 0) TryDeleteDir(entry.Dir); // anything else in it stays for a person to look at
            return RestoreResult.Restored;
        }

        /// <summary>Copy every save file, confirm the copies, then remove the originals; any failure removes the copies and keeps the originals.</summary>
        static bool MoveFiles(string from, string to)
        {
            var copied = new List<string>();
            var sources = new List<string>();
            bool createdDir = !Directory.Exists(to);
            try
            {
                Directory.CreateDirectory(to);
                foreach (var name in SaveFiles())
                {
                    var src = Path.Combine(from, name);
                    if (!File.Exists(src)) continue;
                    var dst = Path.Combine(to, name);
                    File.Copy(src, dst, false);
                    copied.Add(dst);
                    sources.Add(src);
                    if (new FileInfo(dst).Length != new FileInfo(src).Length) throw new IOException("copy differs: " + name);
                }
                // Originals last. Delete can fail on a locked file; that sends us to the rollback below.
                foreach (var src in sources) File.Delete(src);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Restore any original already deleted from its copy, then drop the copies.
                for (int i = 0; i < copied.Count; i++)
                {
                    try { if (!File.Exists(sources[i])) File.Copy(copied[i], sources[i], false); } catch { }
                }
                foreach (var c in copied) { try { File.Delete(c); } catch { } }
                if (createdDir) TryDeleteDir(to);
                return false;
            }
        }

        static void TryDeleteDir(string dir) { try { Directory.Delete(dir, false); } catch { } }

        /// <summary>The trashed characters, newest first. Folders that do not follow the naming are ignored.</summary>
        public List<Entry> List()
        {
            var list = new List<Entry>();
            if (!Directory.Exists(Root)) return list;
            foreach (var dir in Directory.GetDirectories(Root))
            {
                if (TryParse(Path.GetFileName(dir), out var classId, out var when)) list.Add(new Entry { ClassId = classId, DeletedUtc = when, Dir = dir });
            }
            list.Sort((a, b) => b.DeletedUtc.CompareTo(a.DeletedUtc));
            return list;
        }

        static bool TryParse(string name, out string classId, out DateTime when)
        {
            classId = null; when = default;
            int cut = name.LastIndexOf('_');
            if (cut <= 0) return false;
            classId = name.Substring(0, cut);
            return DateTime.TryParseExact(name.Substring(cut + 1), Stamp, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out when);
        }

        /// <summary>Removes entries older than <see cref="KeepDays"/> days (the only place the trash is really emptied). Returns how many.</summary>
        public int Purge(DateTime utcNow)
        {
            int n = 0;
            foreach (var e in List())
            {
                if ((utcNow - e.DeletedUtc).TotalDays < KeepDays) continue;
                try { Directory.Delete(e.Dir, true); n++; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            }
            return n;
        }
    }
}
