using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lanternkeeper.EditorTools
{
    /// <summary>
    /// 12-01 (docs/specs/2026-12-01-full-journey.md §2): the SIL Open Font License asks that the licence travel with the fonts.
    /// After every player build the font licences go to a <c>Licenses</c> folder next to the executable, which the credits
    /// point to.
    /// </summary>
    public sealed class LicenseCopy : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            string exeDir = Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(exeDir)) return;
            string src = Path.Combine(Application.dataPath, "_Game", "Resources", "Fonts");
            string dst = Path.Combine(exeDir, "Licenses");
            Directory.CreateDirectory(dst);
            int n = 0;
            foreach (var f in Directory.GetFiles(src, "*-OFL.txt"))
            {
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
                n++;
            }
            Debug.Log($"[Lanternkeeper] {n} font licences copied to {dst}");
        }
    }
}
