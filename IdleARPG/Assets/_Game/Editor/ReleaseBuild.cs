using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Lanternkeeper.EditorTools
{
    /// <summary>
    /// 12-02 release build (희승: "출시 빌드 만들어보고, 내가 직접 플레이해보면서"). Windows 64-bit, Emberlast.exe, built with
    /// LK_RELEASE so the F1 test panel is gone (DebugPanel.Enabled). Licences are copied beside it by LicenseCopy.
    /// Menu: Lanternkeeper/Build Release. Batch: -executeMethod Lanternkeeper.EditorTools.ReleaseBuild.Run [-releaseOut &lt;dir&gt;].
    /// </summary>
    public static class ReleaseBuild
    {
        const string DefaultOut = @"C:\UnityClone\Builds\Release\Emberlast";

        [MenuItem("Lanternkeeper/Build Release")]
        public static void Menu() => Build(DefaultOut, false);

        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-releaseOut");
            string dir = at >= 0 && at + 1 < args.Length ? args[at + 1] : DefaultOut;
            Build(dir, true);
        }

        static void Build(string dir, bool exit)
        {
            Directory.CreateDirectory(dir);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(dir, "Emberlast.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "LK_RELEASE" },
            });
            Debug.Log("[ReleaseBuild] " + report.summary.result + " errors " + report.summary.totalErrors + " size "
                      + (report.summary.totalSize / 1048576) + " MB -> " + dir);
            if (exit) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
