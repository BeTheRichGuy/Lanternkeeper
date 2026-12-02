using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Lanternkeeper.EditorTools
{
    /// <summary>
    /// 데모판 빌드 (Sim/Edition.cs): turns the scripting define <c>LK_DEMO</c> on or off for Windows/Standalone. A demo build
    /// is: this item on → File → Build Profiles → Build (same company and product name, so the full game reads its saves) →
    /// this item off again. The item is ticked while the define is on.
    /// </summary>
    public static class DemoBuildMenu
    {
        const string Item = "Lanternkeeper/Build/Demo define (LK_DEMO)", Define = "LK_DEMO";
        static readonly NamedBuildTarget Target = NamedBuildTarget.Standalone;

        static string[] Defines() => PlayerSettings.GetScriptingDefineSymbols(Target).Split(';').Where(s => s.Length > 0).ToArray();

        [MenuItem(Item)]
        static void Toggle()
        {
            var defs = Defines().ToList();
            bool on = defs.Remove(Define);
            if (!on) defs.Add(Define);
            PlayerSettings.SetScriptingDefineSymbols(Target, string.Join(";", defs));
            AssetDatabase.SaveAssets();
            Debug.Log("[Lanternkeeper] " + Define + (on ? " off: full game" : " on: demo build (one character, Lv 60)"));
        }

        [MenuItem(Item, true)]
        static bool ToggleCheck()
        {
            Menu.SetChecked(Item, Defines().Contains(Define));
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
