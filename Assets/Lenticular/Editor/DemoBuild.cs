using UnityEditor;
using UnityEngine;

namespace Lenticular.EditorTools
{
    /// <summary>
    /// Lenticular > Build Demo: the demo, into Builds/Demo_Build (see Demo and Docs/DemoPlan.md). It's the same
    /// project with the LENTICULAR_DEMO define, and its own product name, so its saves and settings are kept
    /// apart from the full game's and the two can sit on one PC.
    /// </summary>
    static class DemoBuild
    {
        public const string Output = "Builds/Demo_Build/Lenticular Demo.exe";
        const string PendingKey = "Lenticular.EditorProductDuringBuild"; // the project's own name while a build has it swapped out

        [MenuItem("Lenticular/Build Demo")]
        static void BuildMenu() => Build(false);

        /// <param name="released">The version that replaces it when the full game comes out (no online play, nothing carries over).</param>
        public static void Build(bool released)
        {
            string name = PlayerSettings.productName;
            EditorPrefs.SetString(PendingKey, name);
            try
            {
                PlayerSettings.productName = DemoCarryOver.DemoProduct;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/Boot.unity", "Assets/Scenes/ParallelRooms.unity" },
                    locationPathName = Output,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    extraScriptingDefines = released ? new[] { "LENTICULAR_DEMO", "LENTICULAR_DEMO_RELEASED" } : new[] { "LENTICULAR_DEMO" },
                });
                Debug.Log($"[Lenticular] Demo build: {report.summary.result}, {report.summary.totalErrors} errors.");
            }
            finally { Restore(); }
        }

        /// <summary>The project's own name back (also on the next load, if the Editor closed mid-build).</summary>
        [InitializeOnLoadMethod]
        static void RestoreAfterReload()
        {
            if (!BuildPipeline.isBuildingPlayer) Restore();
        }

        static void Restore()
        {
            if (!EditorPrefs.HasKey(PendingKey)) return;
            PlayerSettings.productName = EditorPrefs.GetString(PendingKey);
            EditorPrefs.DeleteKey(PendingKey);
            AssetDatabase.SaveAssets();
        }
    }
}
