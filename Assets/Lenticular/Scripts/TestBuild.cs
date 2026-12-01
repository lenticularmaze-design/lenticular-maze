namespace Lenticular
{
    /// <summary>
    /// Is this the multiplayer test build for friends? Its build script adds the
    /// LENTICULAR_TEST_BUILD define (BuildPlayerOptions.extraScriptingDefines), which unlocks every
    /// title and ribbon to view and use. Release builds and the Editor never set it.
    /// </summary>
    public static class TestBuild
    {
#if LENTICULAR_TEST_BUILD
        public const bool On = true;
#else
        public const bool On = false;
#endif
    }
}
