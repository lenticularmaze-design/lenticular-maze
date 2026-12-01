using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Lenticular.EditorTools
{
    /// <summary>
    /// Builds always carry the release company name ("Deep Threat Studios"), while the Editor stays on
    /// its own name. The company name picks the save folder (LocalLow\&lt;company&gt;\Lenticular and the
    /// registry), so this keeps the Editor's test saves apart from real players' saves, and keeps
    /// every release on the same folder so saves carry over between updates.
    ///
    /// Before a build the name is swapped in; once the build ends (finished, failed or cancelled)
    /// the Editor's name is put back. If the Editor closes mid-build, it's put back on next load.
    /// </summary>
    class ReleaseCompanyBuildStep : IPreprocessBuildWithReport
    {
        public const string ReleaseCompany = "Deep Threat Studios"; // (was "Lenticular Games" until 2026-11-16: SaveFolderMove carries old saves over)
        const string PendingKey = "Lenticular.EditorCompanyDuringBuild"; // the Editor's own name while a build has it swapped out

        public int callbackOrder => -1000; // before anything else reads the settings

        public void OnPreprocessBuild(BuildReport report)
        {
            if (PlayerSettings.companyName == ReleaseCompany) return;
            EditorPrefs.SetString(PendingKey, PlayerSettings.companyName);
            PlayerSettings.companyName = ReleaseCompany;
            EditorApplication.update -= RestoreWhenDone;
            EditorApplication.update += RestoreWhenDone;
        }

        static void RestoreWhenDone()
        {
            if (BuildPipeline.isBuildingPlayer) return;
            EditorApplication.update -= RestoreWhenDone;
            Restore();
        }

        [InitializeOnLoadMethod]
        static void RestoreAfterReload()
        {
            if (!BuildPipeline.isBuildingPlayer) Restore();
        }

        static void Restore()
        {
            if (!EditorPrefs.HasKey(PendingKey)) return;
            PlayerSettings.companyName = EditorPrefs.GetString(PendingKey);
            EditorPrefs.DeleteKey(PendingKey);
            AssetDatabase.SaveAssets();
        }
    }
}
