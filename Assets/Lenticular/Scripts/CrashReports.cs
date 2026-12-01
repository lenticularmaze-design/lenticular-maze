using UnityEngine;
using UnityEngine.CrashReportHandler;

namespace Lenticular
{
    /// <summary>
    /// Crash and error reports, through Unity Cloud Diagnostics (turned on for builds in Project
    /// Settings > Services; reports appear on the Unity Cloud dashboard for this project).
    ///
    /// - A crash (the game closing unexpectedly) sends a report from Unity's crash handler.
    /// - An error in the game's code (an exception) sends a report while Gameplay Settings > Send
    ///   error reports is on (the default).
    /// Each report carries the game version and what the player was doing (set here with
    /// <see cref="Note"/>: the maze, the mode, whether online), never the Steam name or ID.
    /// Keep the privacy statement (TitleScreenCredits) in step with what's sent.
    /// </summary>
    public static class CrashReports
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SetUp()
        {
            Apply();
            Note("version", Application.version + (Demo.On ? " demo" : TestBuild.On ? " test build" : ""));
            Note("platform", Application.platform.ToString());
        }

        /// <summary>Follow the Send error reports setting.</summary>
        public static void Apply()
        {
            try { CrashReportHandler.enableCaptureExceptions = GameSettings.SendErrorReports; }
            catch (System.Exception) { } // (not available on every platform)
        }

        /// <summary>Something about what the player is doing, attached to any report sent from now on.</summary>
        public static void Note(string key, string value)
        {
            try { CrashReportHandler.SetUserMetadata(key, value ?? ""); }
            catch (System.Exception) { }
        }
    }
}
