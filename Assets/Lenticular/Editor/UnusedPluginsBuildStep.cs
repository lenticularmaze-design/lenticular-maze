using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Lenticular.EditorTools
{
    /// <summary>
    /// After every Windows build: takes out the App UI libraries, which Unity's AI Assistant package (an
    /// editor tool) puts in every build. Nothing in the game uses them, and shipping them would mean
    /// carrying their third-party licences too (see StreamingAssets/Licences.txt).
    /// </summary>
    class UnusedPluginsBuildStep : IPostprocessBuildWithReport
    {
        static readonly string[] Unused = { "AppUINativePlugin.dll", "AppUITextMateLib.dll" };

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
            string exe = report.summary.outputPath;
            string plugins = Path.Combine(Path.GetDirectoryName(exe), Path.GetFileNameWithoutExtension(exe) + "_Data", "Plugins");
            foreach (string cpu in new[] { "x86_64", "ARM64" })
            {
                string folder = Path.Combine(plugins, cpu);
                if (!Directory.Exists(folder)) continue;
                foreach (string name in Unused) File.Delete(Path.Combine(folder, name)); // (the folder itself stays: Windows can refuse to delete it)
            }
        }
    }
}
