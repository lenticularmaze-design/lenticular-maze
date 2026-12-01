#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    /// <summary>The Steam half of <see cref="MultiplayerSession"/>: lobbies, search, invites and messages.</summary>
    public partial class MultiplayerSession
    {
#if DISABLESTEAMWORKS
        void SetUpSteam() { }
        void SteamUpdate() { }
        void LeaveSteamLobby() { }
        void SetMember(string key, string value) { }
        string PlayerName(ulong id) => "Player";
        void SendState() { }
        void ReleaseSendBuffer() { }
        public void SearchMatch(MatchSettings s) => Fail(Loc.T("Online play needs Steam."));
        public void CreatePrivate(MatchSettings s) => Fail(Loc.T("Online play needs Steam."));
        public void JoinByCode(string code) => Fail(Loc.T("Online play needs Steam."));
        public void HostStart() { }
        public bool CanHostChangeSettings => false;
        public void HostChangeSettings(MatchSettings s) { }
        public void InviteFriends() { }
        public bool CanHostStart => false;
        public bool LobbyBusy => false;
        long RaceKey() => _round;
        void ShareRating() { }
        bool SteamOnline() => true;
        string Data(string key) => "";
        void SetData(string key, string value) { }
        bool InSteamLobby => false;
        string MemberValue(ulong id, string key) => "";
        ulong LocalId => 99; // (solo arcade rounds)
        public string HostNotice => "";
        public bool ShowHostNotice => false;
#else
        /// <summary>In a Steam lobby (false in a test round with no network).</summary>
        bool InSteamLobby => _inLobby;

        /// <summary>A lobby member's data value ("" if none).</summary>
        string MemberValue(ulong id, string key) => _inLobby ? MemberData(new CSteamID(id), key) ?? "" : "";
        /// <summary>A race is running in this lobby that we're not in (e.g. we came back early for a rematch).</summary>
        public bool LobbyBusy => _inLobby && State == SessionState.Lobby && Data(StateKey) == StateRacing;

        CSteamID _lobby = CSteamID.Nil;
        bool _inLobby;
        CallResult<LobbyCreated_t> _onCreated;
        CallResult<LobbyEnter_t> _onEntered;
        CallResult<LobbyMatchList_t> _onList;
        Callback<GameLobbyJoinRequested_t> _onInvite;
        Callback<SteamNetworkingMessagesSessionRequest_t> _onSessionRequest;

        enum ListPurpose { Matchmaking, JoinCode, Hop }
        ListPurpose _listPurpose;
        string _wantedCode = "";
        bool _joiningForMatchmaking;

        void SetUpSteam()
        {
            if (!SteamService.Ready) return;
            _onCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
            _onEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);
            _onList = CallResult<LobbyMatchList_t>.Create(OnLobbyList);
            _onInvite = Callback<GameLobbyJoinRequested_t>.Create(OnInviteAccepted);
            _onSessionRequest = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionRequest);
            SteamNetworkingUtils.InitRelayNetworkAccess(); // warm up Steam's relays so the first race connects quickly
        }

        bool SteamOk()
        {
            if (Demo.Released) { Fail(Loc.T("The demo's online play has ended. It carries on in the full game.")); return false; }
            if (SteamService.Ready && _onCreated == null) SetUpSteam(); // (Steam connected after the game started)
            if (SteamService.Ready && _onCreated != null) return true;
            Fail(Loc.T("Online play needs Steam running and signed in."));
            return false;
        }

        ulong Me => SteamUser.GetSteamID().m_SteamID;
        /// <summary>Solo arcade rounds: you, by your Steam ID when Steam is up (so your name shows).</summary>
        ulong LocalId => SteamService.Ready ? Me : 99;
        string Data(string key) => _inLobby ? SteamMatchmaking.GetLobbyData(_lobby, key) : "";
        void SetData(string key, string value) { if (_inLobby) SteamMatchmaking.SetLobbyData(_lobby, key, value); }
        // Only what changed goes to Steam: some modes report their input every frame, and Steam limits how
        // fast member data goes out, so repeats could hold up (or lose) the updates that matter. (Cleared
        // with each lobby: see LeaveSteamLobby.)
        readonly Dictionary<string, string> _memberSent = new Dictionary<string, string>();
        void SetMember(string key, string value)
        {
            if (!_inLobby) return;
            value ??= "";
            if (_memberSent.TryGetValue(key, out var was) && was == value) return;
            _memberSent[key] = value;
            SteamMatchmaking.SetLobbyMemberData(_lobby, key, value);
        }
        string MemberData(CSteamID who, string key) => SteamMatchmaking.GetLobbyMemberData(_lobby, who, key);
        string PlayerName(ulong id) => SteamService.Ready ? SteamFriends.GetFriendPersonaName(new CSteamID(id)) : "Player";   // (offline: the test games)

        // ---------------- Starting: search, create, join ----------------

        /// <summary>Matchmaking: join an open lobby with these settings, or open a new one and wait there.</summary>
        public void SearchMatch(MatchSettings s)
        {
            if (!SteamOk()) return;
            LeaveQuietly();
            s = Demo.Limit(s);
            s.maxPlayers = MatchSettings.MatchmakingPlayers;
            Settings = s;
            IsPrivate = false;
            _wantBots = !s.ranked && s.bots;
            State = SessionState.Searching;
            Status = s.party ? (s.ranked ? Loc.T("Searching for a ranked Party Night…") : Loc.T("Searching for an unranked Party Night…")) : s.IsArcade ? Loc.F($"Searching for a game of {Loc.T(MatchSettings.ArcadeName(s.arcade))}…")
                : s.ranked ? Loc.F($"Searching for a ranked {Loc.T(s.difficulty.ToString())} match near {Mathf.RoundToInt(RankedRating.Rating(s.difficulty))}…") : Loc.F($"Searching for an unranked {Loc.T(s.difficulty.ToString())} match…");
            _searchStartedAt = Time.unscaledTime;
            RequestLobbies(ListPurpose.Matchmaking);
        }

        float _searchStartedAt;
        long _lastJoinAt;          // host: server time someone last joined (bots fill 60 s after)
        int _lastMemberCount;

        /// <summary>Ranked: how far from your rating a lobby may be. ±150 at first, 150 wider every 15 s of waiting.</summary>
        int RatingWindow() => 150 + 150 * Mathf.FloorToInt((Time.unscaledTime - _searchStartedAt) / 15f);

        /// <summary>Identifies this race for the rating file (so one race never counts twice).</summary>
        long RaceKey() => (long)_lobby.m_SteamID ^ ((long)_round << 40);

        /// <summary>Still connected to Steam (false while the connection is down).</summary>
        bool SteamOnline() => !SteamService.Ready || SteamUser.BLoggedOn();

        /// <summary>Host: a ranked lobby's average rating, so searches can find lobbies near their own.</summary>
        void UpdateLobbyRating()
        {
            float sum = 0f; int n = 0;
            foreach (var m in LobbyMembers())
                if (int.TryParse(MemberData(m, RatingKey), out int r)) { sum += r; n++; }
            string value = Mathf.RoundToInt(n > 0 ? sum / n : RankedRating.Rating(Settings.difficulty)).ToString();
            if (Data(LobbyRatingKey) != value) SetData(LobbyRatingKey, value);
        }

        /// <summary>Private lobby: create one; friends join with its code or a Steam invite.</summary>
        public void CreatePrivate(MatchSettings s)
        {
            if (!SteamOk()) return;
            LeaveQuietly();
            s.ranked = false; // private lobbies are never ranked
            s = Demo.Limit(s);
            Settings = s;
            IsPrivate = true;
            State = SessionState.Searching;
            Status = Loc.T("Creating your lobby…");
            _onCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, Mathf.Clamp(s.maxPlayers, 2, 8)));
        }

        /// <summary>Join a private lobby by its 6-letter code.</summary>
        public void JoinByCode(string code)
        {
            if (!SteamOk()) return;
            code = CleanCode(code);
            if (code.Length != 6) { Fail(Loc.T("A lobby code is 6 letters and numbers.")); return; }
            LeaveQuietly();
            _wantedCode = code;
            State = SessionState.Searching;
            Status = Loc.F($"Looking for lobby {code}…");
            RequestLobbies(ListPurpose.JoinCode);
        }

        void RequestLobbies(ListPurpose purpose)
        {
            _listPurpose = purpose;
            SteamMatchmaking.AddRequestLobbyListStringFilter(GameKey, GameValue, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(VersionKey, VersionValue, ELobbyComparison.k_ELobbyComparisonEqual);
            if (purpose == ListPurpose.JoinCode)
            {
                SteamMatchmaking.AddRequestLobbyListStringFilter(KindKey, KindPrivate, ELobbyComparison.k_ELobbyComparisonEqual);
                SteamMatchmaking.AddRequestLobbyListStringFilter(CodeKey, _wantedCode, ELobbyComparison.k_ELobbyComparisonEqual);
            }
            else
            {
                // Only open matchmaking lobbies with exactly these settings (ranked: Ranked + difficulty).
                SteamMatchmaking.AddRequestLobbyListStringFilter(KindKey, KindMatch, ELobbyComparison.k_ELobbyComparisonEqual);
                SteamMatchmaking.AddRequestLobbyListStringFilter(OpenKey, "1", ELobbyComparison.k_ELobbyComparisonEqual);
                foreach (var (key, value) in Settings.SearchFilters())
                    SteamMatchmaking.AddRequestLobbyListStringFilter(key, value, ELobbyComparison.k_ELobbyComparisonEqual);
                if (Settings.ranked && !Settings.IsArcade)
                {
                    // Ranked: only lobbies whose average rating is near yours.
                    int me = Mathf.RoundToInt(RankedRating.Rating(Settings.difficulty)), window = RatingWindow();
                    SteamMatchmaking.AddRequestLobbyListNumericalFilter(LobbyRatingKey, me - window, ELobbyComparison.k_ELobbyComparisonEqualToOrGreaterThan);
                    SteamMatchmaking.AddRequestLobbyListNumericalFilter(LobbyRatingKey, me + window, ELobbyComparison.k_ELobbyComparisonEqualToOrLessThan);
                }
            }
            SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(1);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(50);
            _onList.Set(SteamMatchmaking.RequestLobbyList());
        }

        void OnLobbyList(LobbyMatchList_t result, bool ioFailure)
        {
            if (ioFailure) { if (_listPurpose != ListPurpose.Hop) Fail(Loc.T("Couldn't reach Steam's lobby list.")); return; }
            int count = (int)result.m_nLobbiesMatching;
            switch (_listPurpose)
            {
                case ListPurpose.Matchmaking:
                {
                    if (State != SessionState.Searching) return;
                    // Join the fullest lobby that still has room (so matches fill up and start sooner).
                    CSteamID best = CSteamID.Nil;
                    int bestMembers = -1;
                    for (int i = 0; i < count; i++)
                    {
                        var id = SteamMatchmaking.GetLobbyByIndex(i);
                        int n = SteamMatchmaking.GetNumLobbyMembers(id);
                        if (n > bestMembers && n < MatchSettings.MatchmakingPlayers) { best = id; bestMembers = n; }
                    }
                    if (best != CSteamID.Nil) { _joiningForMatchmaking = true; Join(best); }
                    else
                    {
                        Status = Loc.T("No open match yet: opening one and waiting for players…");
                        _onCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, MatchSettings.MatchmakingPlayers));
                    }
                    break;
                }
                case ListPurpose.JoinCode:
                    if (State != SessionState.Searching) return;
                    if (count == 0) Fail(Loc.F($"No lobby found with code {_wantedCode} (it may be full or already racing)."));
                    else Join(SteamMatchmaking.GetLobbyByIndex(0));
                    break;
                case ListPurpose.Hop:
                    // Alone in our own matchmaking lobby: if another open lobby with the same settings has
                    // players, move there (only toward the lower lobby ID, so two lonely lobbies don't swap).
                    if (State != SessionState.Lobby || !_inLobby || SteamMatchmaking.GetNumLobbyMembers(_lobby) != 1) return;
                    for (int i = 0; i < count; i++)
                    {
                        var id = SteamMatchmaking.GetLobbyByIndex(i);
                        if (id == _lobby || SteamMatchmaking.GetNumLobbyMembers(id) < 1 || id.m_SteamID > _lobby.m_SteamID) continue;
                        SteamMatchmaking.LeaveLobby(_lobby);
                        _inLobby = false;
                        State = SessionState.Searching;
                        Status = Loc.T("Found other players: joining them…");
                        _joiningForMatchmaking = true;
                        Join(id);
                        break;
                    }
                    break;
            }
        }

        void Join(CSteamID lobby)
        {
            Status = Loc.T("Joining…");
            _onEntered.Set(SteamMatchmaking.JoinLobby(lobby));
        }

        void OnLobbyCreated(LobbyCreated_t result, bool ioFailure)
        {
            if (ioFailure || result.m_eResult != EResult.k_EResultOK) { Fail(Loc.F($"Couldn't create a lobby ({result.m_eResult}).")); return; }
            _lobby = new CSteamID(result.m_ulSteamIDLobby);
            _inLobby = true;
            _memberSent.Clear(); // (a new lobby: nothing of ours is in it yet)
            SetData(GameKey, GameValue);
            SetData(VersionKey, VersionValue);
            SetData(KindKey, IsPrivate ? KindPrivate : KindMatch);
            foreach (var (key, value) in Settings.ToLobbyData()) SetData(key, value);
            SetData(OpenKey, "1");
            SetData(StateKey, StateWaiting);
            SetData(RoundKey, "0");
            if (Settings.ranked && !Settings.IsArcade) SetData(LobbyRatingKey, Mathf.RoundToInt(RankedRating.Rating(Settings.difficulty)).ToString());
            if (IsPrivate)
            {
                LobbyCode = NewLobbyCode();
                SetData(CodeKey, LobbyCode);
            }
            EnterLobby();
        }

        void OnLobbyEntered(LobbyEnter_t result, bool ioFailure)
        {
            bool ok = !ioFailure && result.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            bool forMatchmaking = _joiningForMatchmaking;
            _joiningForMatchmaking = false;
            if (!ok)
            {
                // Someone else took the last spot, or it just started: matchmaking opens its own lobby instead.
                if (forMatchmaking && State == SessionState.Searching)
                {
                    Status = Loc.T("That match filled up: opening a new one…");
                    _onCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, MatchSettings.MatchmakingPlayers));
                }
                else Fail(Loc.T("Couldn't join that lobby (it may be full or already racing)."));
                return;
            }
            _lobby = new CSteamID(result.m_ulSteamIDLobby);
            _inLobby = true;
            _memberSent.Clear(); // (a new lobby: nothing of ours is in it yet)
            // (Searches only find lobbies of this version; an invite can lead anywhere.)
            if (Data(VersionKey).StartsWith("demo") != Demo.On)
            {
                LeaveQuietly();
                Fail(Demo.On ? Loc.T("That lobby is in the full game, so the demo can't join it.") : Loc.T("That lobby is in the demo, so the full game can't join it."));
                return;
            }
            IsPrivate = Data(KindKey) == KindPrivate;
            LobbyCode = Data(CodeKey);
            int max = SteamMatchmaking.GetLobbyMemberLimit(_lobby);
            Settings = MatchSettings.FromLobbyData(Data, max);
            EnterLobby();
        }

        void EnterLobby()
        {
            State = SessionState.Lobby;
            Status = "";
            int.TryParse(Data(RoundKey), out _round); // don't jump into a race that started before we came
            SetMember(ReadyKey, "1");
            SetMember(WantBotsKey, _wantBots && !IsPrivate ? "1" : "0");
            SetMember(TitleKey, PlayerTitles.CurrentId);
            _sentProof = null; // (shared on the next update)
            ShareRating();
            _hopTimer = 8f;
            _lastMemberCount = 0; // (the bot wait starts now)
            RefreshLobby();
        }

        /// <summary>Tell the lobby your rating and ranked games at its difficulty (shown next to your name; used for rating changes).</summary>
        void ShareRating()
        {
            SetMember(RatingKey, Mathf.RoundToInt(RankedRating.Rating(Settings.difficulty)).ToString());
            SetMember(GamesKey, RankedRating.Games(Settings.difficulty).ToString());
        }

        /// <summary>Accepted a friend's Steam invite (from the Steam overlay or friends list).</summary>
        void OnInviteAccepted(GameLobbyJoinRequested_t invite)
        {
            if (InMatch) return; // finish or leave the current race first
            if (Demo.Released && !SteamOk()) return;
            LeaveQuietly();
            State = SessionState.Searching;
            Status = Loc.T("Joining your friend's lobby…");
            if (_title != null) _title.ShowLobby();
            Join(invite.m_steamIDLobby);
        }

        /// <summary>Open Steam's invite list for this lobby.</summary>
        public void InviteFriends()
        {
            if (_inLobby) SteamFriends.ActivateGameOverlayInviteDialog(_lobby);
        }

        void LeaveSteamLobby()
        {
            if (_inLobby && SteamService.Ready) SteamMatchmaking.LeaveLobby(_lobby);
            _inLobby = false;
            _memberSent.Clear();
            _lobby = CSteamID.Nil;
            _lastOwner = 0;
            _hostNoticeAt = -100f;
        }

        // ---------------- Each frame in a lobby ----------------

        /// <summary>A lobby member's title as we'll show it (a Founder title only once their Steam proof checks out).</summary>
        string TitleOf(CSteamID who) => PlayerTitles.FromNetwork(MemberData(who, TitleKey), who.m_SteamID, MemberData(who, SteamFounder.ProofKey));

        string _sentProof;

        void SteamUpdate()
        {
            if (!_inLobby || !SteamService.Ready) return;
            // Wearing Founder: share Steam's proof of the item (it's renewed every 30 minutes).
            string proof = PlayerTitles.CurrentId == PlayerTitles.FounderId ? SteamFounder.Proof : "";
            if (proof != _sentProof) { SetMember(SteamFounder.ProofKey, proof); _sentProof = proof; }
            ReceiveMessages();
            RefreshLobby();
            KickUpdate();   // (private lobby: kicked or blocked players leave)
            if (IsHost) HostDuties();
            HopCheck();
        }

        IEnumerable<CSteamID> LobbyMembers()
        {
            int n = SteamMatchmaking.GetNumLobbyMembers(_lobby);
            for (int i = 0; i < n; i++) yield return SteamMatchmaking.GetLobbyMemberByIndex(_lobby, i);
        }

        ulong _lastOwner;
        float _hostNoticeAt = -100f;

        /// <summary>"X is the host now" for a few seconds after the host left (shown in the lobby window).</summary>
        public string HostNotice { get; private set; } = "";
        public bool ShowHostNotice => Time.unscaledTime - _hostNoticeAt < 8f;

        bool IsMember(ulong id)
        {
            foreach (var m in LobbyMembers()) if (m.m_SteamID == id) return true;
            return false;
        }

        /// <summary>Test hook: extra lobby rows (name, ready, host, rating, title) to check how they look. Always null in play.</summary>
        internal static List<(string name, bool ready, bool host, int rating, string title)> TestLobbyMembers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTestLobbyMembers() => TestLobbyMembers = null;

        void RefreshLobby()
        {
            var owner = SteamMatchmaking.GetLobbyOwner(_lobby);
            IsHost = owner.m_SteamID == Me;
            // The host left: Steam hands the lobby (public or private) to someone still in it, and their
            // game takes over the host's jobs (starting rounds, the arcade rules, the bots) from there.
            if (_lastOwner != 0 && owner.m_SteamID != 0 && owner.m_SteamID != _lastOwner)
            {
                string who = IsHost ? Loc.T("You're the host now") : Loc.F($"{SteamFriends.GetFriendPersonaName(owner)} is the host now");
                InfectedFeed.Add((IsHost ? Loc.T("The host left. You're the host now.") : Loc.F($"The host left. {SteamFriends.GetFriendPersonaName(owner)} is the host now."), new Color(1f, 0.82f, 0.25f), Time.unscaledTime));
                HostNotice = who;
                _hostNoticeAt = Time.unscaledTime;
            }
            _lastOwner = owner.m_SteamID;
            MaxMembers = SteamMatchmaking.GetLobbyMemberLimit(_lobby);

            Members.Clear();
            MemberIds.Clear();
            bool allWantBots = true;
            foreach (var m in LobbyMembers())
            {
                MemberIds.Add(m.m_SteamID);
                Members.Add((SteamFriends.GetFriendPersonaName(m), MemberData(m, ReadyKey) == "1", m == owner,
                    int.TryParse(MemberData(m, RatingKey), out int rating) ? rating : -1, m.m_SteamID == Me ? PlayerTitles.CurrentId : TitleOf(m)));
                if (MemberData(m, WantBotsKey) != "1") allWantBots = false;
            }
            if (TestLobbyMembers != null)   // (test only: stand-ins to check the rows, with made-up IDs)
            {
                Members.AddRange(TestLobbyMembers);
                for (int t = 0; t < TestLobbyMembers.Count; t++) MemberIds.Add(1001UL + (ulong)t);
            }
            // Private lobby, waiting in the lobby: the host may change the game setup at any time; pick it up.
            if (IsPrivate && !IsHost && State == SessionState.Lobby && Data(StateKey) != StateRacing && Data(MatchSettings.KeyMode) != "")
                Settings = MatchSettings.FromLobbyData(Data, MaxMembers);
            // Matchmaking: everyone said Yes. Private lobbies: the host's Bots choice.
            BotsWillFill = IsPrivate ? Settings.bots : !Settings.ranked && Members.Count > 0 && allWantBots;

            string state = Data(StateKey);
            CountdownLeft = (state == StateCountdown || state == StatePartyNext) && long.TryParse(Data(CountdownKey), out long end)
                ? (int)Math.Max(0, end - ServerNow()) : -1;

            // A race has been started that includes us: go. (Online Party Night: straight from the
            // last round's results.)
            bool partyNext = State == SessionState.Results && _partyAwaitingNext;
            if ((State == SessionState.Lobby || partyNext) && state == StateRacing && int.TryParse(Data(RoundKey), out int round) && round > _round
                && long.TryParse(Data(SeedKey), out long seed) && long.TryParse(Data(StartKey), out long startAt))
            {
                var roster = new List<ulong>();
                foreach (var part in Data(RosterKey).Split(','))
                    if (ulong.TryParse(part, out ulong id)) roster.Add(id);
                if (roster.Contains(Me))
                {
                    if (partyNext) ClearRace(); // (the last round's leftovers)
                    // The race's settings (ranked: the maze the host rolled from the pool).
                    Settings = MatchSettings.FromLobbyData(Data, MaxMembers);
                    BeginRace(round, seed, startAt, roster, Me, BotRacer.Decode(Data(BotsKey)));
                    // Everyone's rating (and title) going in, for the rating changes afterwards.
                    foreach (var p in Players)
                    {
                        if (p.isLocal || p.isBot) continue;
                        var who = new CSteamID(p.id);
                        // (They show under Steam's "Recent players", so they can still be blocked or reported after they've left.)
                        SteamFriends.SetPlayedWith(who);
                        p.rating = int.TryParse(MemberData(who, RatingKey), out int r) ? r : RankedRating.Start;
                        p.games = int.TryParse(MemberData(who, GamesKey), out int g) ? g : 0;
                        p.title = TitleOf(who);
                    }
                }
                else
                {
                    _round = round; // started without us (we weren't ready): wait for the next one
                    if (partyNext) Rematch(); // (left off the party's next round somehow: back to the lobby rather than stuck on the results)
                }
            }

            // During a race: pick up finishes (and who left) from lobby data.
            if (State == SessionState.Racing || State == SessionState.Results)
            {
                foreach (var p in Players)
                {
                    if (p.isLocal || p.isTest || p.isBot) continue;
                    var who = new CSteamID(p.id);
                    if (!IsMember(p.id)) { if (!p.finished) p.left = true; continue; }
                    // Their title (a Founder title appears once Steam has confirmed their proof).
                    p.title = TitleOf(who);
                    // (Only what they've reported about THIS round: see FinRoundKey.)
                    string fin = FinishOf(who, _round);
                    // Out of the race (forfeit, AFK, shift limit, out of time).
                    if (fin == "2" && !p.finished && !p.dnf)
                    {
                        p.dnf = true;
                        p.dnfReason = MemberData(who, DnfKey);
                    }
                    // A timed round (a race, Collapse): a finish counts only with its time.
                    bool timed = !Settings.IsArcade || Settings.IsCollapse;
                    if (fin == "1" && !p.finished
                        && (!timed || (float.TryParse(MemberData(who, TimeKey), NumberStyles.Float, CultureInfo.InvariantCulture, out float t) && t > 0f)))
                    {
                        p.finished = true;
                        float.TryParse(MemberData(who, TimeKey), NumberStyles.Float, CultureInfo.InvariantCulture, out p.time);
                        int.TryParse(MemberData(who, ShiftsKey), out p.shifts);
                        float.TryParse(MemberData(who, ScoreKey), NumberStyles.Float, CultureInfo.InvariantCulture, out p.score);
                        p.extraShifts = ExtraShifts(p.shifts);
                        p.verified = MemberData(who, VerifiedKey) != "0";
                    }
                }
            }
        }

        /// <summary>
        /// A member's finish flag for this round: "1" finished, "2" out, "0" still playing. Their flag
        /// counts only once their game has started this round (their FinRoundKey matches): until then
        /// it's still last round's, so they're playing.
        /// </summary>
        string FinishOf(CSteamID who, int round) => MemberData(who, FinRoundKey) == round.ToString() ? MemberData(who, FinishedKey) ?? "0" : "0";

        /// <summary>Seconds the host waits on its results for players whose "done" hasn't arrived (see HostDuties).</summary>
        const float HostResultsGrace = 5f;

        /// <summary>The host's jobs: the matchmaking countdown, starting races, reopening after one.</summary>
        void HostDuties()
        {
            string state = Data(StateKey);
            if (state == StateRacing)
            {
                // Everyone in the race finished, dropped out, disconnected or left: reopen the lobby
                // for rematches (and new players).
                bool allDone = true;
                foreach (var part in Data(RosterKey).Split(','))
                {
                    if (!ulong.TryParse(part, out ulong id) || !IsMember(id)) continue;
                    string fin = FinishOf(new CSteamID(id), _round);   // (a finish from the round before isn't one)
                    var known = Players.Find(p => p.id == id);
                    if (fin != "1" && fin != "2" && (known == null || (!known.left && !known.dnf && !known.finished))) { allDone = false; break; }   // (judged out here too: e.g. gone silent)
                }
                // The host's own round is over, so it's over for everyone (the arcade modes end on the host's
                // word; a race ends here only once everyone has finished, dropped out or left). A player's
                // "done" can still arrive late or not at all (Steam limits how fast member data goes out), so
                // after a short wait on the results the host stops waiting for it. (Party Night stalled with
                // only LEAVE on the results until the player whose "done" never came left, 2026-11-21.)
                if (!allDone && State == SessionState.Results && ResultsShownFor >= HostResultsGrace) allDone = true;
                if (PartyAutoNext)
                {
                    // Online Party Night, mid-party: the next round starts by itself 30 s after this one's
                    // results are up, with everyone still here (the lobby stays closed until the party's
                    // over). Only once the round is really over: a player marks themselves done as soon
                    // as they finish (Collapse's goal, the Minotaur's exit) while the rest still play on,
                    // and starting the next round then would swap the mode under the round in progress.
                    if (allDone && State == SessionState.Results)
                    {
                        long next = ServerNow() + PartyNextRoundSeconds;
                        OpenPartyVote(next, new System.Random(unchecked((int)ServerNow() ^ _round * 977)));   // (two unplayed modes to vote on until then)
                        SetData(StateKey, StatePartyNext);
                        SetData(CountdownKey, next.ToString());
                    }
                    return;
                }
                if (allDone && State != SessionState.Racing)   // (and the host's own round is over: no one joins a round still running)
                {
                    SetData(StateKey, StateWaiting);
                    SetData(CountdownKey, "");
                    SetData(OpenKey, "1");
                    SteamMatchmaking.SetLobbyJoinable(_lobby, true);
                    _lastMemberCount = 0; // the bot wait starts again
                }
                return;
            }
            if (state == StatePartyNext)
            {
                // (Public or private: Party Night carries on by itself between rounds. A new host picks this up too.)
                // (Never while this host's own game is still in a round: StartRace sets up the next mode.)
                if (State != SessionState.Racing && long.TryParse(Data(CountdownKey), out long next) && ServerNow() >= next) StartRace();
                return;
            }
            if (IsPrivate) return; // the host starts private races by hand
            if (Settings.ranked && !Settings.IsArcade) UpdateLobbyRating();

            // Bots: the wait restarts whenever someone new joins.
            int members = SteamMatchmaking.GetNumLobbyMembers(_lobby);
            if (members > _lastMemberCount) _lastJoinAt = ServerNow();
            _lastMemberCount = members;

            int ready = 0;
            foreach (var m in LobbyMembers()) if (MemberData(m, ReadyKey) == "1") ready++;
            if (Settings.IsArcade)
            {
                // Multiplayer Arcade (user's rule): nothing starts until 4 players are in; then 60 s,
                // cut to 15 s once the lobby is full. Under 4 again: the clock stops (and starts over
                // from 60 when there are 4). Bots (unranked, if chosen) take any places still empty.
                long now = ServerNow();
                long.TryParse(Data(CountdownKey), out long was);
                long end = ArcadeCountdownEnd(ready, MaxMembers, state == StateCountdown ? was : 0, now);
                if (end < 0)
                {
                    if (state == StateCountdown) { SetData(StateKey, StateWaiting); SetData(CountdownKey, ""); }
                    return;
                }
                if (state != StateCountdown || Data(CountdownKey) != end.ToString())
                {
                    SetData(StateKey, StateCountdown);
                    SetData(CountdownKey, end.ToString());
                }
                else if (now >= end) StartRace();
                return;
            }
            if (BotsWillFill && ready >= 1)
            {
                // Everyone's happy with bots: start 60 s after the last player joined, bots in the empty places.
                string end = (_lastJoinAt + BotFillSeconds).ToString();
                if (state != StateCountdown || Data(CountdownKey) != end)
                {
                    SetData(StateKey, StateCountdown);
                    SetData(CountdownKey, end);
                }
                else if (ServerNow() >= _lastJoinAt + BotFillSeconds) StartRace();
            }
            else if (ready >= 2)
            {
                if (state != StateCountdown)
                {
                    SetData(StateKey, StateCountdown);
                    SetData(CountdownKey, (ServerNow() + CountdownSeconds).ToString());
                }
                else if (long.TryParse(Data(CountdownKey), out long end) && ServerNow() >= end) StartRace();
            }
            else if (state == StateCountdown)
            {
                // Down to one player: stop; it starts again from 60 when someone joins.
                SetData(StateKey, StateWaiting);
                SetData(CountdownKey, "");
            }
        }

        /// <summary>Private lobby host: can the race start now (anyone ready, no race running)?</summary>
        public bool CanHostStart => _inLobby && IsHost && IsPrivate && State == SessionState.Lobby && Data(StateKey) != StateRacing
            && (!NeedsOthers || Members.Count >= 2 || Settings.bots); // (Infected needs someone to chase, and so on)

        /// <summary>Private lobby: the host starts the race.</summary>
        public void HostStart()
        {
            if (CanHostStart) StartRace();
        }

        /// <summary>Private lobby host, in the lobby with no round running: can the game setup be changed now?</summary>
        public bool CanHostChangeSettings => _inLobby && IsHost && IsPrivate && State == SessionState.Lobby && Data(StateKey) != StateRacing;

        /// <summary>
        /// Private lobby host: change the game setup (mode, maze, players, bots) for everyone, without
        /// anyone rejoining. Everyone's game picks it up from the lobby data. A new mode starts a fresh
        /// Party Night; the player limit never drops below who's already here.
        /// </summary>
        public void HostChangeSettings(MatchSettings s)
        {
            if (!CanHostChangeSettings) return;
            s.ranked = false; // (private lobbies are never ranked)
            s = Demo.Limit(s);
            s.maxPlayers = Mathf.Clamp(Mathf.Max(s.maxPlayers, Members.Count), 2, MatchSettings.MatchmakingPlayers);
            Settings = s;
            foreach (var (key, value) in s.ToLobbyData()) SetData(key, value);
            if (s.maxPlayers != MaxMembers && SteamMatchmaking.SetLobbyMemberLimit(_lobby, s.maxPlayers)) MaxMembers = s.maxPlayers;
            SetPartyData(PartyRoundKey, "0"); // (the next start is a new party, if it's one)
        }

        /// <summary>Host: everyone who's ready races a fresh seed, starting a few seconds from now.</summary>
        void StartRace()
        {
            // Never while this host is still in a round (its game runs the round's rules and bots), nor
            // from an arcade round's results except Party Night's automatic next round.
            if (State == SessionState.Racing) return;
            if (State == SessionState.Results && Settings.IsArcade && !_partyAwaitingNext) return;
            var roster = new List<string>();
            // Between Party Night rounds everyone still in the lobby is in the next round (the lobby is shut
            // to newcomers mid-party), whether or not their "ready" has reached us yet.
            bool partyNext = Data(StateKey) == StatePartyNext;
            foreach (var m in LobbyMembers()) if (partyNext || MemberData(m, ReadyKey) == "1") roster.Add(m.m_SteamID.ToString());
            if (roster.Count == 0) return;
            int.TryParse(Data(RoundKey), out int round);
            var rng = new System.Random(unchecked((int)ServerNow() ^ round * 7919));
            bool newParty = false;
            // The next round's settings, published for everyone. (Not put in Settings here: this game picks
            // them up with everyone else's when the round begins, so a results screen still showing the
            // last round never turns into the next mode's.)
            var next = Settings;
            if (Settings.IsArcade)
            {
                // Arcade modes (matchmaking or private): a fresh random maze every round. Party Night:
                // the party's next mode.
                bool party = Settings.party;
                var mode = party ? NextPartyMode(rng, out newParty) : Settings.arcade;
                var s = MatchSettings.ArcadePool(mode, rng, MaxMembers, Settings.bots && !Settings.ranked);
                s.party = party;
                s.ranked = Settings.ranked && !IsPrivate;   // (a ranked Party Night stays ranked every round)
                next = s;
                foreach (var (key, value) in next.ToLobbyData()) SetData(key, value);
            }
            else if (!IsPrivate)
            {
                // Matchmaking: roll this race's maze from the ranked or unranked pool (same difficulty) and publish it.
                next = MatchSettings.Pool(Settings.ranked, Settings.difficulty, rng);
                foreach (var (key, value) in next.ToLobbyData()) SetData(key, value);
            }

            // Bots take the empty places (unranked matchmaking when everyone said Yes, or a private
            // lobby whose host turned bots on), at a pace around the players' own.
            string bots = "";
            int botCount = 0;
            if (BotsWillFill && !next.ranked && roster.Count < MaxMembers)
            {
                float sum = 0f; int n = 0;
                var names = new List<string>();
                foreach (var m in LobbyMembers())
                {
                    names.Add(SteamFriends.GetFriendPersonaName(m));
                    if (MemberData(m, ReadyKey) != "1") continue;
                    sum += int.TryParse(MemberData(m, RatingKey), out int r) ? r : RankedRating.Start;
                    n++;
                }
                float pace = BotRacer.LobbyPace(n > 0 ? sum / n : RankedRating.Start, next.Mode);
                botCount = MaxMembers - roster.Count;
                // Party Night: the same bots all party long (so their points add up), unless the
                // number of places for them changed.
                var sameBots = next.party && !newParty ? BotRacer.Decode(Data(BotsKey)) : null;
                bots = sameBots != null && sameBots.Count == botCount ? Data(BotsKey) : BotRacer.Encode(BotRacer.Make(botCount, pace, rng, names));
            }
            long startAt = ServerNow() + RaceLeadInSeconds;
            // Infected: the first zombie, picked from everyone (bots too), before anyone starts.
            if (next.IsInfected) SetData(InfectedKey, FirstInfectedData(round + 1, startAt, roster, botCount));
            SetData(BotsKey, bots);
            SetData(SeedKey, next.NewSeedCode().ToString());
            SetData(RosterKey, string.Join(",", roster));
            SetData(StartKey, startAt.ToString());
            SetData(RoundKey, (round + 1).ToString());
            SetData(CountdownKey, "");
            SetData(OpenKey, "0");
            SetData(StateKey, StateRacing);
            SteamMatchmaking.SetLobbyJoinable(_lobby, false); // nobody joins mid-race
        }

        void HopCheck()
        {
            if (IsPrivate || State != SessionState.Lobby || SteamMatchmaking.GetNumLobbyMembers(_lobby) != 1) return;
            _hopTimer -= Time.unscaledDeltaTime;
            if (_hopTimer > 0f) return;
            _hopTimer = 8f;
            RequestLobbies(ListPurpose.Hop);
        }

        // ---------------- Positions, player to player ----------------

        const int PacketSize = 13; // (9 before momentum: older packets are still read)
        const int OldPacketSize = 9;
        readonly byte[] _packet = new byte[PacketSize];
        readonly IntPtr[] _inbox = new IntPtr[64];
        IntPtr _sendBuffer = IntPtr.Zero;

        /// <summary>Send where you are (cell, dimension, facing) to everyone else in the race.</summary>
        void SendState()
        {
            if (!_inLobby || _world == null || _localFinished) return;
            var m = _world.mover;
            _packet[0] = 1;                                   // packet type: position
            _packet[1] = (byte)(_round & 0xff);
            BitConverter.GetBytes((short)m.Cell.x).CopyTo(_packet, 2);
            BitConverter.GetBytes((short)m.Cell.y).CopyTo(_packet, 4);
            _packet[6] = (byte)_world.universes.Current;
            _packet[7] = (byte)m.Facing;
            _packet[8] = (byte)_world.ShownRunner;            // your runner (skin, or the zombie), so others see you as it
            WriteMotion(_packet, 9, m.IsMoving, m.StepProgress, m.CurrentSpeed); // (momentum: where in your step, how fast)
            if (_sendBuffer == IntPtr.Zero) _sendBuffer = Marshal.AllocHGlobal(BotPacketSize);
            Marshal.Copy(_packet, 0, _sendBuffer, PacketSize);
            SendToHumans(PacketSize);

            // Infected: the host runs the bots live, so it sends where each one is (packet type 3).
            if (Settings.IsArcade && IsHost)
                for (int i = 0; i < Players.Count; i++)
                {
                    var b = Players[i];
                    if (!b.isBot || b.left) continue;
                    _botPacket[0] = 3;
                    _botPacket[1] = (byte)(_round & 0xff);
                    _botPacket[2] = (byte)(b.id - BotIdBase);
                    BitConverter.GetBytes((short)b.cell.x).CopyTo(_botPacket, 3);
                    BitConverter.GetBytes((short)b.cell.y).CopyTo(_botPacket, 5);
                    _botPacket[7] = (byte)b.dimension;
                    _botPacket[8] = (byte)b.facing;
                    float bt = StepProgressOf(b, out bool bMoving);
                    WriteMotion(_botPacket, 9, bMoving, bt, bMoving ? FigureSpeedOf(b) : 0f);
                    Marshal.Copy(_botPacket, 0, _sendBuffer, BotPacketSize);
                    SendToHumans(BotPacketSize);
                }
        }

        const int BotPacketSize = 13;
        readonly byte[] _botPacket = new byte[BotPacketSize];

        void SendToHumans(int size)
        {
            foreach (var p in Players)
            {
                if (p.isLocal || p.isTest || p.isBot || p.left) continue;
                var to = new SteamNetworkingIdentity();
                to.SetSteamID(new CSteamID(p.id));
                SteamNetworkingMessages.SendMessageToUser(ref to, _sendBuffer, (uint)size,
                    Constants.k_nSteamNetworkingSend_Unreliable | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession, 0);
            }
        }

        readonly byte[] _received = new byte[PacketSize];

        /// <summary>Momentum: mid-step or not, how far through the step (0..1, in 255ths), and speed (cm a second).</summary>
        static void WriteMotion(byte[] buf, int at, bool moving, float progress, float speed)
        {
            buf[at] = (byte)(moving ? 1 : 0);
            buf[at + 1] = (byte)Mathf.RoundToInt(Mathf.Clamp01(progress) * 255f);
            BitConverter.GetBytes((ushort)Mathf.Clamp(Mathf.RoundToInt(speed * 100f), 0, 65535)).CopyTo(buf, at + 2);
        }

        static void ReadMotion(byte[] buf, int at, int size, RacePlayer p)
        {
            if (size < at + 4) { p.netMoving = false; p.netProgress = 1f; p.netSpeed = 0f; return; } // (an older game: cell only)
            p.netMoving = buf[at] != 0;
            p.netProgress = buf[at + 1] / 255f;
            p.netSpeed = BitConverter.ToUInt16(buf, at + 2) / 100f;
        }

        void ReceiveMessages()
        {
            int n = SteamNetworkingMessages.ReceiveMessagesOnChannel(0, _inbox, _inbox.Length);
            for (int i = 0; i < n; i++)
            {
                var msg = Marshal.PtrToStructure<SteamNetworkingMessage_t>(_inbox[i]);
                if (msg.m_cbSize >= OldPacketSize)
                {
                    int size = Mathf.Min(msg.m_cbSize, PacketSize);
                    Marshal.Copy(msg.m_pData, _received, 0, size);
                    ulong from = msg.m_identityPeer.GetSteamID().m_SteamID;
                    if (_received[0] == 1 && _received[1] == (byte)(_round & 0xff))
                    {
                        var p = Players.Find(x => x.id == from);
                        if (p != null && !p.isLocal)
                        {
                            p.cell = new Vector2Int(BitConverter.ToInt16(_received, 2), BitConverter.ToInt16(_received, 4));
                            p.dimension = _received[6];
                            p.facing = (Cardinal)(_received[7] & 3);
                            p.runner = RunnerLibrary.Clean(_received[8]);
                            ReadMotion(_received, 9, size, p);
                            p.hasState = true;
                            p.lastHeard = Time.unscaledTime; // (for spotting disconnects)
                        }
                    }
                    // Arcade modes: a bot's position, from the host (only the lobby's owner runs bots).
                    else if (_received[0] == 3 && _received[1] == (byte)(_round & 0xff) && !IsHost
                             && from == SteamMatchmaking.GetLobbyOwner(_lobby).m_SteamID)
                    {
                        ulong botId = BotIdBase + _received[2];
                        var p = Players.Find(x => x.isBot && x.id == botId);
                        if (p != null)
                        {
                            p.cell = new Vector2Int(BitConverter.ToInt16(_received, 3), BitConverter.ToInt16(_received, 5));
                            p.dimension = _received[7];
                            p.facing = (Cardinal)(_received[8] & 3);
                            p.lastHeard = Time.unscaledTime;
                            ReadMotion(_received, 9, size, p);
                        }
                    }
                }
                SteamNetworkingMessage_t.Release(_inbox[i]);
            }
        }

        /// <summary>Someone wants to send us messages: accept if they're in our lobby.</summary>
        void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t request)
        {
            var who = request.m_identityRemote;
            if (_inLobby && IsMember(who.GetSteamID().m_SteamID)) SteamNetworkingMessages.AcceptSessionWithUser(ref who);
        }

        void ReleaseSendBuffer()
        {
            if (_sendBuffer != IntPtr.Zero) Marshal.FreeHGlobal(_sendBuffer);
            _sendBuffer = IntPtr.Zero;
        }
#endif
    }
}
