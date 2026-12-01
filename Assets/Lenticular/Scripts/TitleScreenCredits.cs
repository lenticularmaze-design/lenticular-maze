using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// CREDITS &amp; PRIVACY (settings menu), kept to what's legally needed (the owner's request, 2026-11-30):
    /// who made the game, a short privacy statement, and the licences' names. The licence texts that must
    /// ship (Nunito's, Steamworks.NET's, FXAA's) are in StreamingAssets/Licences.txt, copied into every
    /// build: add any new third-party code or asset there. Shown in the Help window's frame (DrawHelpWindow).
    ///
    /// Keep the privacy statement true when anything changes: new data sent to Steam or anywhere
    /// else, analytics or crash reporting.
    /// </summary>
    public partial class TitleScreen
    {
        bool _creditsPage; // the Help window is showing Credits & Privacy

        void OpenCredits()
        {
            _settingsOpen = false;
            _creditsPage = true;
            _helpWindow = true;
            _helpScroll = Vector2.zero;
        }

        /// <summary>
        /// A text page's scroll view (Help, Credits &amp; Privacy, arcade rules): the controller's right
        /// stick scrolls it up and down, faster the further it's pushed. (Its buttons sit outside the
        /// view, so the usual scroll-under-the-highlight can't reach the text.)
        /// </summary>
        static void PadScroll(ref Vector2 scroll, float max)
        {
            if (Event.current.type != EventType.Repaint) return;   // (once a frame)
            float y = PadInput.ScrollStick.y;
            if (Mathf.Abs(y) < 0.2f) return;
            float speed = 1100f * Mathf.Sign(y) * Mathf.InverseLerp(0.2f, 1f, Mathf.Abs(y));
            scroll.y = Mathf.Clamp(scroll.y - speed * Time.unscaledDeltaTime, 0f, Mathf.Max(0f, max));
        }

        // (These give the text in the language in use, one table row per paragraph. Names of people,
        // typefaces, licences and products, and web addresses, stay as they are inside the sentences.)
        static string CreditsText() =>
            Loc.F($"Lenticular  ·  version {Application.version}\n") +
            Loc.T("A game by Deep Threat Studios.\n\n");

        // (The data folder is named after the game's file: Lenticular_Data, or the demo's.)
        static string LicencesFile => (Application.isEditor ? "Lenticular_Data" : System.IO.Path.GetFileName(Application.dataPath)) + "\\StreamingAssets\\Licences.txt";

        static string LicencesText() =>
            Loc.Keep("Nunito © 2014 The Nunito Project Authors (SIL Open Font License 1.1)\n") +
            Loc.Keep("Steamworks.NET © 2013-2022 Riley Labrecque (MIT License)\n") +
            Loc.F($"The full licences are in the game's folder: {LicencesFile}");

        const string ContactEmail = "lenticularmaze@gmail.com";

        static string PrivacyText() =>
            Loc.T("•  Through Steam: leaderboards, record lookups, multiplayer, voice chat and achievements use your Steam ID and name, your results and run recordings, your titles and, only if you turn on your microphone, your voice. Other players can see or hear these. The game never records your voice. Valve handles this under the Steam Privacy Policy.\n") +
            Loc.T("•  Crash and error reports go to Unity so we can fix problems. They hold the error and the latest log lines (which can include file paths), the game version, what you were playing, your PC's hardware and system, and an ID for this installation, but not your Steam ID or name. They are kept for up to 90 days. You can turn error reports off in Gameplay Settings; a full crash is still reported. Unity may also collect technical information about your hardware and how the game runs. Unity handles this under its privacy policy.\n") +
            Loc.T("•  Everything else stays on your PC (and in Steam Cloud, if it's on). We run no servers, collect no analytics, show no ads and sell no data.\n") +
            Loc.F($"•  We use this only to run the features you use and, as our legitimate interest, to fix problems. To see, correct or delete your data, or object to its use, email Deep Threat Studios at {ContactEmail}. You can also complain to your data protection authority.");
    }
}
