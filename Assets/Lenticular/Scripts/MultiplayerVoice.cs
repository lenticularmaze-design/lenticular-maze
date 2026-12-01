#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    /// <summary>
    /// Voice chat, the session's half. Who hears whom depends on the lobby (<see cref="VoiceRules"/>):
    /// ranked races are quiet until you finish, unranked races are open to all, arcade rounds go by dimension. Steam records and compresses the microphone; the compressed sound goes
    /// player-to-player over Steam's networking, on its own channel beside the position messages;
    /// each player's voice is decoded and played by a <see cref="VoiceSpeaker"/>, whose loudness and
    /// left/right pan are set every frame from where the two of you are.
    ///
    /// Every voice message starts with two bytes: a tag, and the speaker's "room" (0 = out of the
    /// race: lobby, results, finished; 1 + dimension = racing in that dimension). The listener
    /// decides what it can hear, so a voice from another dimension is never even decoded.
    /// </summary>
    public partial class MultiplayerSession
    {
        // How far a voice carries inside a dimension, in tiles: full loudness up close, fading to
        // a quarter-ish at the far end (never to nothing: sharing a dimension means hearing each other).
        const float VoiceNearTiles = 3f, VoiceFarTiles = 14f, VoiceFarGain = 0.3f;

        readonly Dictionary<ulong, VoiceSpeaker> _speakers = new Dictionary<ulong, VoiceSpeaker>();
        readonly List<ulong> _voiceIds = new List<ulong>(), _voiceGone = new List<ulong>();
        bool _voiceTest;

        /// <summary>Voice chat applies here (a Steam lobby; or a test round with stand-in voices): the speaker icons show.</summary>
        public bool VoiceShown => InSteamLobby || _voiceTest;

        static int VoiceRate => Mathf.Clamp(AudioSettings.outputSampleRate, 11025, 48000);

        RacePlayer PlayerById(ulong id)
        {
            for (int i = 0; i < Players.Count; i++) if (Players[i].id == id) return Players[i];
            return null;
        }

        VoiceSpeaker Speaker(ulong id)
        {
            if (_speakers.TryGetValue(id, out var sp) && sp != null) return sp;
            sp = VoiceSpeaker.Create(transform, "Voice " + (_speakers.Count + 1), VoiceRate);
            _speakers[id] = sp;
            return sp;
        }

        /// <summary>The room your own voice goes out from (see the class comment).</summary>
        int VoiceRoom() => State == SessionState.Racing && !_localFinished && _world != null ? 1 + _world.universes.Current : 0;

        /// <summary>Which voice rules this lobby plays by (user's rules, 2026-11-18).</summary>
        public enum VoiceRules
        {
            /// <summary>Ranked races: voice only in the lobby, on the results and once you've finished (watching); racers can't talk or hear.</summary>
            Ranked,
            /// <summary>Unranked races (matchmaking and private): everyone hears everyone, all the time, every dimension.</summary>
            Open,
            /// <summary>Multiplayer Arcade modes without rules of their own yet: in a round you hear your own dimension, louder up close.</summary>
            Dimensions,
            /// <summary>Infected (user's rules 2026-11-18): zombies talk with zombies and survivors with survivors in every dimension; survivors also hear zombies in their own dimension (louder up close); zombies never hear survivors.</summary>
            Infected,
            /// <summary>Hot Potato (user's rules 2026-11-18): the bomb carrier hears nobody; players still in hear each other and the carrier in every dimension; players who are out talk only with each other.</summary>
            Potato,
            /// <summary>The Minotaur (user's rules 2026-11-18): runners hear runners and caged players in every dimension, and the Minotaur only in their own dimension (both ways); caged players talk only with each other; the Minotaur also hears the caged.</summary>
            Minotaur,
            /// <summary>Prop Hunt (user's rules 2026-11-18): seekers talk with seekers in every dimension and never hear props; props hear props and seekers only in their own dimension (louder up close).</summary>
            PropHunt,
            /// <summary>King of the Dimension, Key Heist, Coin Rush (user's rules 2026-11-18): everyone hears everyone, all the time, in every dimension.</summary>
            AllOpen,
            /// <summary>Thin Ice, Trails, Collapse (user's rules 2026-11-18): players still in hear each other in every dimension; players who are out (fallen, out of lives, finished or out of the race) talk only with each other.</summary>
            InAndOut,
        }

        // Private lobbies (user's rule, 2026-11-21): voice is always open to everyone, whatever the mode.
        public VoiceRules VoiceRulesNow => IsPrivate ? VoiceRules.Open
            : Settings.IsInfected ? VoiceRules.Infected : Settings.IsPotato ? VoiceRules.Potato : Settings.IsMinotaur ? VoiceRules.Minotaur : Settings.IsPropHunt ? VoiceRules.PropHunt
            : Settings.IsKing || Settings.IsHeist || Settings.IsCoins ? VoiceRules.AllOpen
            : Settings.IsThinIce || Settings.IsTrails || Settings.IsCollapse ? VoiceRules.InAndOut
            : Settings.IsArcade ? VoiceRules.Dimensions : Settings.ranked && !IsPrivate ? VoiceRules.Ranked : VoiceRules.Open;

        /// <summary>
        /// Out of the round for voice (Thin Ice, Trails, Collapse): left, fallen through the ice or out
        /// of lives (outAt), or in Collapse finished or out of the race.
        /// </summary>
        bool VoiceOut(RacePlayer p) => p.left || p.outAt >= 0f || (Settings.IsCollapse && (p.finished || p.dnf || (p.isLocal && _localFinished)));

        /// <summary>You're in a ranked race and haven't finished: your microphone is off and you hear nobody.</summary>
        public bool VoiceQuietRace => VoiceRulesNow == VoiceRules.Ranked && State == SessionState.Racing && !_localFinished;

        /// <summary>
        /// How loud you hear a voice from this room right now (0 = not at all), and where it sits
        /// left to right.
        /// </summary>
        float VoiceGain(ulong id, int room, out float pan)
        {
            pan = 0f;
            bool racing = State == SessionState.Racing;
            bool active = racing && !_localFinished;
            switch (VoiceRulesNow)
            {
                case VoiceRules.Open:
                    return 1f;                                   // unranked race: everyone, everywhere, full volume
                case VoiceRules.Ranked:
                    if (active) return 0f;                       // racing: silence
                    return room == 0 ? 1f : 0f;                  // lobby, results, finished: those out of the race (racers never talk)
                case VoiceRules.Infected when active && room > 0 && !_infOver:
                {
                    // In the round: it depends on which side each of you is on.
                    var speaker = PlayerById(id);
                    var me = LocalPlayer;
                    bool iAmZombie = me != null && me.infected, theyAreZombie = speaker != null && speaker.infected;
                    if (iAmZombie) return theyAreZombie ? 1f : 0f;   // zombies: the horde, everywhere; never the survivors
                    if (!theyAreZombie) return 1f;                    // survivors: each other, everywhere
                    break;                                            // a zombie, heard by a survivor: only in your dimension, louder up close (below)
                }
                case VoiceRules.Potato when racing && !_potatoOver:
                {
                    // In the round (being out counts as finished, so this goes by who's out, not by "racing").
                    var speaker = PlayerById(id);
                    var me = LocalPlayer;
                    if (me != null && _bombHolder == me.id) return 0f;        // holding the bomb: you hear nobody
                    bool iAmOut = me == null || me.left || me.outAt >= 0f;
                    bool theyAreOut = speaker == null || speaker.left || speaker.outAt >= 0f;
                    if (iAmOut) return theyAreOut ? 1f : 0f;                   // out: only the others who are out
                    return theyAreOut ? 0f : 1f;                               // still in: everyone still in (the carrier too), every dimension
                }
                case VoiceRules.Minotaur when racing && !_minoOver:
                {
                    var speaker = PlayerById(id);
                    var me = LocalPlayer;
                    bool iAmMino = me != null && me.id == _minoId, theyAreMino = id == _minoId;
                    bool iAmCaged = me != null && me.cagedAt >= 0f, theyAreCaged = speaker != null && speaker.cagedAt >= 0f;
                    bool iEscaped = me != null && me.escapedAt >= 0f;
                    if (iAmCaged) return theyAreCaged ? 1f : 0f;               // caged: only the other caged players
                    if (iAmMino)
                    {
                        if (theyAreCaged) return 1f;                           // the Minotaur hears its prisoners, wherever they are
                        if (speaker != null && speaker.escapedAt >= 0f) return 0f;   // (escaped: out of the Labyrinth)
                        break;                                                 // runners: only in its dimension, louder up close (below)
                    }
                    // A runner (still in the Labyrinth, or escaped).
                    if (!theyAreMino) return 1f;                               // runners and caged players, every dimension
                    if (iEscaped) return 0f;                                   // (out of the Labyrinth: never in its dimension)
                    break;                                                     // the Minotaur: only in your dimension, louder up close (below)
                }
                case VoiceRules.AllOpen:
                    return 1f;                                                 // everyone, all the time, every dimension
                case VoiceRules.InAndOut when racing:
                {
                    var speaker = PlayerById(id);
                    var me = LocalPlayer;
                    bool iAmOut = me == null || VoiceOut(me), theyAreOut = speaker == null || VoiceOut(speaker);
                    return iAmOut == theyAreOut ? 1f : 0f;                     // still in with still in, out with out; every dimension
                }
                case VoiceRules.PropHunt when racing && !_propOver:
                {
                    // (A prop who's found becomes a seeker, and from then on hears and talks as one.)
                    var speaker = PlayerById(id);
                    var me = LocalPlayer;
                    bool iSeek = me != null && me.seeker, theySeek = speaker != null && speaker.seeker;
                    if (iSeek) return theySeek ? 1f : 0f;                      // seekers: each other, every dimension; never the props
                    break;                                                     // a prop hears props and seekers only in its own dimension, louder up close (below)
                }
            }
            if (room == 0) return active ? 0f : 1f;   // out of the race: heard by everyone else who is out of it
            if (!racing || _world == null) return 0f; // (racers aren't heard from the lobby or the results)

            // Where you're listening from: your runner, or (finished) the player you're watching.
            int myDim;
            Vector3 ear;
            if (active)
            {
                myDim = _world.universes.Current;
                ear = _world.mover.transform.position;
            }
            else
            {
                var watched = Spectated;
                if (watched == null) return 0f;
                if (watched.id == id) return 1f;
                myDim = watched.dimension;
                ear = watched.ghost != null ? watched.ghost.position : Vector3.zero;
            }
            if (room - 1 != myDim) return 0f;         // another dimension: silence

            var p = PlayerById(id);
            var maze = _world.universes.universes[0].maze;
            if (p == null || maze == null) return VoiceFarGain;
            Vector3 from = p.ghost != null ? p.ghost.position : maze.CellCenter(p.cell);
            Vector3 to = from - ear;
            to.y = 0f;
            float tiles = to.magnitude / Mathf.Max(0.01f, maze.cellSize);
            float t = Mathf.InverseLerp(VoiceNearTiles, VoiceFarTiles, tiles);
            float gain = Mathf.Lerp(1f, VoiceFarGain, t * t * (3f - 2f * t));

            // A little left / right, by where they are on screen (none when they're on top of you).
            var cam = _world.universes.viewCamera;
            if (cam != null && tiles > 0.25f)
            {
                Vector3 right = cam.transform.right;
                right.y = 0f;
                if (right.sqrMagnitude > 0.0001f)
                    pan = Mathf.Clamp(Vector3.Dot(to.normalized, right.normalized), -1f, 1f) * 0.6f * Mathf.Clamp01(tiles / 2f);
            }
            return gain;
        }

        /// <summary>Every frame: the microphone, incoming voices, and how loud each one is.</summary>
        void VoiceUpdate()
        {
#if !DISABLESTEAMWORKS
            if (_inLobby && SteamService.Ready)
            {
                VoiceCapture();
                VoiceReceive();
            }
            else VoiceMicOff();
#endif
            VoiceMix();
        }

        void VoiceMix()
        {
            ulong me = LocalSteamId;
            _voiceIds.Clear();
            foreach (ulong id in MemberIds) if (id != me) _voiceIds.Add(id);
            foreach (var p in Players)
                if (!p.isLocal && !p.isBot && !_voiceIds.Contains(p.id)) _voiceIds.Add(p.id);
            if (VoiceChat.Loopback && me != 0) _voiceIds.Add(me);

            float master = VoiceChat.Volume / 100f;
            foreach (ulong id in _voiceIds)
            {
                float pan = 0f;
                float gain = VoiceChat.IsMuted(id) || VoiceBlocked(id) ? 0f
                    : id == me ? 1f : VoiceGain(id, VoiceChat.RoomOf(id), out pan);
                if (master <= 0f) gain = 0f;
                VoiceChat.SetGain(id, gain);
                if (_speakers.TryGetValue(id, out var sp) && sp != null)
                {
                    if (gain <= 0f) sp.Clear();
                    sp.SetMix(gain * master, pan);
                }
            }

            // Players who've gone: their speaker goes too.
            _voiceGone.Clear();
            foreach (var kv in _speakers) if (!_voiceIds.Contains(kv.Key)) _voiceGone.Add(kv.Key);
            foreach (ulong id in _voiceGone)
            {
                if (_speakers[id] != null) Destroy(_speakers[id].gameObject);
                _speakers.Remove(id);
                VoiceChat.Forget(id);
            }
        }

        /// <summary>Leaving the lobby: microphone off, every voice gone.</summary>
        void VoiceStop()
        {
#if !DISABLESTEAMWORKS
            VoiceMicOff();
#endif
            foreach (var kv in _speakers) if (kv.Value != null) Destroy(kv.Value.gameObject);
            _speakers.Clear();
            VoiceChat.ForgetAll();
            _voiceTest = false;
        }

        // ---------------- Testing without a second player ----------------

        /// <summary>
        /// Test only: a player "talks" from a room (0 = out of the race, 1 + dimension = racing
        /// there) without any network. Their icon lights; the sound plays if you'd hear it.
        /// </summary>
        public void TestVoice(ulong id, int room, float[] samples)
        {
            _voiceTest = true;
            VoiceChat.Heard(id, room);
            if (VoiceChat.IsMuted(id) || VoiceChat.Volume == 0) return;
            if (VoiceGain(id, room, out _) <= 0f) return;
            Speaker(id).Push(samples);
        }

        /// <summary>Test only: how loud a voice from that room would be right now, and its pan.</summary>
        public float TestVoiceGain(ulong id, int room, out float pan) => VoiceGain(id, room, out pan);

        /// <summary>Test only: the speaker playing a player's voice (null if they've never been audible).</summary>
        public VoiceSpeaker TestSpeaker(ulong id) => _speakers.TryGetValue(id, out var sp) ? sp : null;

        /// <summary>Where a report happened, for its note: the kind of lobby, the mode, and whether a race was on.</summary>
        public string ReportContext() =>
            $"{(IsPrivate ? "private" : Settings.ranked ? "ranked" : "unranked")} / {(Settings.IsArcade ? MatchSettings.ArcadeName(Settings.arcade) : "race")} / {State}";

#if DISABLESTEAMWORKS
        public ulong LocalSteamId => 0;
        public bool VoiceBlocked(ulong id) => false;
        public void OpenSteamProfile(ulong id) { }
        void VoiceRelease() { }
#else
        /// <summary>
        /// Show a player's Steam profile (reporting: they can be blocked or reported to Steam from
        /// there): in Steam's overlay, or the web browser if the overlay is off. Bots and test
        /// stand-ins have no profile.
        /// </summary>
        public void OpenSteamProfile(ulong id)
        {
            if (!SteamService.Ready) return;
            var who = new CSteamID(id);
            if (!who.IsValid() || !who.BIndividualAccount()) return;
            if (SteamUtils.IsOverlayEnabled()) SteamFriends.ActivateGameOverlayToUser("steamid", who);
            else Application.OpenURL("https://steamcommunity.com/profiles/" + id);
        }

        const int VoiceChannel = 1;        // (positions use channel 0)
        const byte VoiceTag = 0xA1;
        const int VoiceHeader = 2;         // tag, room
        const int VoiceChunk = 16384;      // the most compressed sound read or accepted at once

        readonly byte[] _voiceCapture = new byte[VoiceChunk];
        readonly byte[] _voiceIn = new byte[VoiceChunk];
        byte[] _voicePcm = new byte[44100];
        readonly IntPtr[] _voiceInbox = new IntPtr[32];
        IntPtr _voiceSend = IntPtr.Zero;
        bool _voiceRecording, _voiceDraining;

        /// <summary>Your own Steam ID (0 when Steam isn't connected).</summary>
        public ulong LocalSteamId => SteamService.Ready ? Me : 0;

        readonly Dictionary<ulong, (bool blocked, float at)> _voiceBlocks = new Dictionary<ulong, (bool, float)>();

        /// <summary>Someone you've blocked on Steam: never heard here either (looked up every 10 s).</summary>
        public bool VoiceBlocked(ulong id)
        {
            if (!SteamService.Ready || id == 0) return false;
            if (_voiceBlocks.TryGetValue(id, out var known) && Time.unscaledTime - known.at < 10f) return known.blocked;
            var rel = SteamFriends.GetFriendRelationship(new CSteamID(id));
            bool blocked = rel == EFriendRelationship.k_EFriendRelationshipIgnored || rel == EFriendRelationship.k_EFriendRelationshipIgnoredFriend;
            _voiceBlocks[id] = (blocked, Time.unscaledTime);
            return blocked;
        }

        /// <summary>Should the microphone be recording right now?</summary>
        bool VoiceWantsMic()
        {
            if (VoiceChat.MicMuted) return false;
            if (State != SessionState.Lobby && State != SessionState.Racing && State != SessionState.Results) return false;
            if (VoiceQuietRace) return false;   // ranked race, still racing: the microphone stays off until you finish
            if (SteamMatchmaking.GetNumLobbyMembers(_lobby) < 2 && !VoiceChat.Loopback) return false; // nobody to hear you
            switch (VoiceChat.Mode)
            {
                case VoiceMode.OpenMic: return true;
                case VoiceMode.PushToTalk: return KeyBindings.IsHeld(GameAction.PushToTalk);
                default: return false;
            }
        }

        void VoiceMicOff()
        {
            if (_voiceRecording && SteamService.Ready) SteamUser.StopVoiceRecording();
            _voiceRecording = _voiceDraining = false;
        }

        /// <summary>Switch the microphone on or off as needed, and send whatever it has picked up.</summary>
        void VoiceCapture()
        {
            bool want = VoiceWantsMic();
            if (want && !_voiceRecording)
            {
                SteamUser.StartVoiceRecording();
                _voiceRecording = true;
                _voiceDraining = false;
            }
            else if (!want && _voiceRecording)
            {
                // (Steam keeps recording a moment longer, for push-to-talk keys let go early: keep reading until it says it's done.)
                SteamUser.StopVoiceRecording();
                _voiceRecording = false;
                _voiceDraining = true;
            }
            if (!_voiceRecording && !_voiceDraining) return;

            // Steam hands over nothing while you're silent, so sound here means you're talking.
            var result = SteamUser.GetVoice(true, _voiceCapture, (uint)_voiceCapture.Length, out uint bytes);
            if (result == EVoiceResult.k_EVoiceResultNotRecording) { _voiceDraining = false; return; }
            if (result != EVoiceResult.k_EVoiceResultOK || bytes == 0) return;

            int room = VoiceRoom();
            if (_voiceSend == IntPtr.Zero) _voiceSend = Marshal.AllocHGlobal(VoiceChunk + VoiceHeader);
            Marshal.WriteByte(_voiceSend, 0, VoiceTag);
            Marshal.WriteByte(_voiceSend, 1, (byte)room);
            Marshal.Copy(_voiceCapture, 0, IntPtr.Add(_voiceSend, VoiceHeader), (int)bytes);
            ulong me = Me;
            foreach (var m in LobbyMembers())
            {
                if (m.m_SteamID == me) continue;
                var to = new SteamNetworkingIdentity();
                to.SetSteamID(m);
                SteamNetworkingMessages.SendMessageToUser(ref to, _voiceSend, bytes + VoiceHeader,
                    Constants.k_nSteamNetworkingSend_UnreliableNoNagle | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession, VoiceChannel);
            }
            VoiceChat.MarkSent();
            if (VoiceChat.Loopback) VoiceHear(me, room, _voiceCapture, (int)bytes);
        }

        void VoiceReceive()
        {
            int n = SteamNetworkingMessages.ReceiveMessagesOnChannel(VoiceChannel, _voiceInbox, _voiceInbox.Length);
            for (int i = 0; i < n; i++)
            {
                var msg = Marshal.PtrToStructure<SteamNetworkingMessage_t>(_voiceInbox[i]);
                int size = msg.m_cbSize;
                if (size > VoiceHeader && size <= VoiceChunk + VoiceHeader && Marshal.ReadByte(msg.m_pData, 0) == VoiceTag)
                {
                    ulong from = msg.m_identityPeer.GetSteamID().m_SteamID;
                    int room = Marshal.ReadByte(msg.m_pData, 1);
                    int length = size - VoiceHeader;
                    Marshal.Copy(IntPtr.Add(msg.m_pData, VoiceHeader), _voiceIn, 0, length);
                    if (from != Me) VoiceHear(from, room, _voiceIn, length);
                }
                SteamNetworkingMessage_t.Release(_voiceInbox[i]);
            }
        }

        /// <summary>A piece of someone's voice: note they're talking, and play it if you can hear them.</summary>
        void VoiceHear(ulong from, int room, byte[] data, int length)
        {
            if (!IsMember(from)) return;
            VoiceChat.Heard(from, room);
            if (VoiceChat.Volume == 0 || VoiceChat.IsMuted(from) || VoiceBlocked(from)) return;
            if (from != Me && VoiceGain(from, room, out _) <= 0f) return; // out of earshot: not even decoded

            uint rate = (uint)VoiceRate;
            var result = SteamUser.DecompressVoice(data, (uint)length, _voicePcm, (uint)_voicePcm.Length, out uint written, rate);
            if (result == EVoiceResult.k_EVoiceResultBufferTooSmall)
            {
                _voicePcm = new byte[written + 8192];
                result = SteamUser.DecompressVoice(data, (uint)length, _voicePcm, (uint)_voicePcm.Length, out written, rate);
            }
            if (result != EVoiceResult.k_EVoiceResultOK || written == 0) return;
            Speaker(from).Push(_voicePcm, (int)written);
        }

        void VoiceRelease()
        {
            if (_voiceSend != IntPtr.Zero) Marshal.FreeHGlobal(_voiceSend);
            _voiceSend = IntPtr.Zero;
        }
#endif
    }
}
