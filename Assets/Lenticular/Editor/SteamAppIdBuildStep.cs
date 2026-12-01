using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Lenticular.EditorTools
{
    /// <summary>
    /// After every desktop build: put steam_appid.txt (the App ID) beside the game, so a build
    /// started straight from its folder (not through Steam) still connects to Steam. Without it,
    /// Steam refuses with "No appID found" and the game plays offline.
    /// Once the game ships on Steam with its own App ID and RestartThroughSteam is on, Steam always
    /// starts it and this file isn't needed (Valve suggests leaving it out of the shipped depot).
    /// </summary>
    class SteamAppIdBuildStep : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneWindows &&
                target != BuildTarget.StandaloneLinux64 && target != BuildTarget.StandaloneOSX) return;
            // The game's folder: beside the .exe (Windows/Linux), or beside the .app (macOS).
            string folder = Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(folder)) return;
            File.WriteAllText(Path.Combine(folder, "steam_appid.txt"), SteamService.AppId.ToString());
        }
    }
}
