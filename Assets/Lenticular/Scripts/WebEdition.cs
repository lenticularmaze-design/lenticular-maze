namespace Lenticular
{
    /// <summary>
    /// The web edition (the public copy's web branch, 2026-12-03: the owner's design for itch.io, played in a browser).
    /// Just the solo maze game: the maze settings and every maze mode, loading a seed, the recent seeds (kept only while
    /// the page is open), the appearance page, the controls, the tutorial and a short help. In English only. Nothing is
    /// saved about a run: no records, stats, titles, replays or run checks. No multiplayer, Steam, challenges,
    /// leaderboards, accolades, gameplay settings, credits or quitting (the page is the window). The game fills the
    /// page's frame, whatever its size.
    /// </summary>
    public static class WebEdition
    {
        public const bool On = true;
    }
}
