#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Private lobby host: kick a player, or block them from this lobby (which also kicks them).
    /// Steam lets nobody force someone out of a lobby, so it's done through the lobby's data: the host
    /// lists who must go ("kick") and who may never come back ("block"), and each player's own game
    /// leaves when it finds itself on either list (and leaves again at once if it rejoins while blocked).
    /// A block lasts as long as this lobby: a new lobby, even from the same host, starts with nobody
    /// blocked (user's rule, 2026-11-21).
    /// </summary>
    public partial class MultiplayerSession
    {
        const string KickKey = "kick", BlockKey = "block"; // lobby: Steam IDs, comma-separated

        static HashSet<ulong> IdsIn(string list)
        {
            var set = new HashSet<ulong>();
            if (string.IsNullOrEmpty(list)) return set;
            foreach (var part in list.Split(',')) if (ulong.TryParse(part, out ulong id)) set.Add(id);
            return set;
        }

        static string ListOf(HashSet<ulong> ids) => string.Join(",", ids);

        /// <summary>Can the host kick or block this player (a private lobby, someone else in it)?</summary>
        public bool CanKick(ulong id) => InSteamLobby && IsPrivate && IsHost && id != 0 && id != LocalId;

        /// <summary>Private lobby host: remove a player from the lobby (they can come back with the code or an invite).</summary>
        public void KickMember(ulong id)
        {
            if (!CanKick(id)) return;
            var kick = IdsIn(Data(KickKey));
            if (kick.Add(id)) SetData(KickKey, ListOf(kick));
        }

        /// <summary>Private lobby host: remove a player and keep them out of this lobby for as long as it lasts.</summary>
        public void BlockMember(ulong id)
        {
            if (!CanKick(id)) return;
            var block = IdsIn(Data(BlockKey));
            if (block.Add(id)) SetData(BlockKey, ListOf(block));
            KickMember(id);
        }

        /// <summary>
        /// Each frame in a private lobby. Everyone: on the kick or block list, leave (with a note why).
        /// Host: a kicked player who has gone comes off the kick list (so they can come back); blocked
        /// players stay blocked.
        /// </summary>
        void KickUpdate()
        {
            if (!InSteamLobby || !IsPrivate) return;
            ulong me = LocalId;
            if (!IsHost)
            {
                bool blocked = IdsIn(Data(BlockKey)).Contains(me);
                if (blocked || IdsIn(Data(KickKey)).Contains(me))
                {
                    bool inMatch = InMatch;
                    Fail(blocked ? Loc.T("The host blocked you from that lobby.") : Loc.T("The host removed you from the lobby."));
                    if (inMatch && _title != null) _title.ReturnFromMatch();
                }
                return;
            }
            var kick = IdsIn(Data(KickKey));
            if (kick.Count == 0) return;
            var block = IdsIn(Data(BlockKey));
            bool changed = false;
            foreach (var id in new List<ulong>(kick))
                if (!MemberIdsContain(id) && !block.Contains(id)) { kick.Remove(id); changed = true; }
            if (changed) SetData(KickKey, ListOf(kick));
        }

        bool MemberIdsContain(ulong id)
        {
            for (int i = 0; i < MemberIds.Count; i++) if (MemberIds[i] == id) return true;
            return false;
        }
    }
}
