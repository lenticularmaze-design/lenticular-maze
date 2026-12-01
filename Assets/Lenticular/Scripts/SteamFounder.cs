#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using System.Collections.Generic;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    /// <summary>
    /// The Founder title, backed by Steam Inventory (no server of our own).
    ///
    /// On Steamworks the game has a "Founder" item set to be granted free to owners of the game
    /// (a promo item, rule "owns" this app). When Steam connects, the game asks Steam for it: Steam
    /// checks ownership itself and grants it once; the grant is turned off on Steamworks after
    /// about 2,500 copies sold, and anyone who already has it keeps it.
    ///
    /// Other players can't fake it: the game sends a proof of the item (a result set signed by
    /// Steam, made with GetItemsByID + SerializeResult) in its lobby member data; every other
    /// game checks it with DeserializeResult + CheckResultSteamID before showing the title.
    /// Proofs expire after an hour, so a fresh one is made every 30 minutes.
    ///
    /// Going live: create the item on Steamworks (Inventory Service: an item definition with
    /// "promo": "owns:APPID") and put its number in <see cref="ItemDef"/>. While it's 0 (and on the
    /// test App ID 480) nothing is granted, and no one shows Founder unless the testing switch
    /// (PlayerTitles.UnlockAllForTesting) is on.
    /// </summary>
    public static class SteamFounder
    {
        /// <summary>The Founder item's definition number on Steamworks (0 = not set up yet).</summary>
        public static readonly int ItemDef = 0;

        /// <summary>Member data key for the Founder proof in a lobby.</summary>
        public const string ProofKey = "fproof";

        /// <summary>Does Steam say you own the Founder item (this session)?</summary>
        public static bool Owned { get; private set; }

        /// <summary>The proof to share in a lobby ("" until made, or if you're not a Founder).</summary>
        public static string Proof { get; private set; } = "";

        enum Check { Pending, Valid, Invalid }

#if !DISABLESTEAMWORKS
        static Callback<SteamInventoryResultReady_t> _onResult;
        static SteamInventoryResult_t _ownHandle = SteamInventoryResult_t.Invalid;
        static SteamInventoryResult_t _proofHandle = SteamInventoryResult_t.Invalid;
        static SteamItemInstanceID_t _item;
        static float _proofAt = -1e9f;
        // Other players' proofs being checked, and what we found: by Steam ID.
        static readonly Dictionary<ulong, (string proof, Check state)> _checks = new Dictionary<ulong, (string, Check)>();
        static readonly Dictionary<int, ulong> _checking = new Dictionary<int, ulong>(); // result handle → Steam ID
#endif

        // Domain reload is off in the editor, so reset between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Owned = false;
            Proof = "";
#if !DISABLESTEAMWORKS
            _onResult = null;
            _ownHandle = _proofHandle = SteamInventoryResult_t.Invalid;
            _proofAt = -1e9f;
            _checks.Clear();
            _checking.Clear();
#endif
        }

        /// <summary>Steam just connected: ask for the Founder item (granted only while the giveaway is on) and check what you own.</summary>
        public static void OnSteamReady()
        {
#if !DISABLESTEAMWORKS
            if (ItemDef <= 0 || Demo.On) return;
            if (_onResult == null) _onResult = Callback<SteamInventoryResultReady_t>.Create(OnResult);
            // AddPromoItem returns your inventory's Founder item if you're eligible (or already have it).
            if (SteamInventory.AddPromoItem(out var promo, new SteamItemDef_t(ItemDef))) _ownHandle = promo;
            else if (SteamInventory.GetAllItems(out var all)) _ownHandle = all;
#endif
        }

        /// <summary>Each frame (from SteamService): keep a fresh proof while you're a Founder.</summary>
        public static void Tick()
        {
#if !DISABLESTEAMWORKS
            if (!Owned || _proofHandle != SteamInventoryResult_t.Invalid) return;
            if (Time.unscaledTime - _proofAt < 30f * 60f && Proof.Length > 0) return;
            if (SteamInventory.GetItemsByID(out var h, new[] { _item }, 1)) _proofHandle = h;
            _proofAt = Time.unscaledTime;
#endif
        }

        /// <summary>
        /// Is this player's Founder title real? True once their proof checks out with Steam; false
        /// while it's being checked or if it doesn't. While every title is unlocked for testing, any
        /// Founder is shown.
        /// </summary>
        public static bool IsVerified(ulong steamId, string proof)
        {
            if (PlayerTitles.UnlockAllForTesting) return true;
#if DISABLESTEAMWORKS
            return false;
#else
            if (ItemDef <= 0 || string.IsNullOrEmpty(proof) || !SteamService.Ready) return false;
            if (_checks.TryGetValue(steamId, out var known) && known.proof == proof) return known.state == Check.Valid;

            // A new proof from this player: check it with Steam (the answer arrives in OnResult).
            _checks[steamId] = (proof, Check.Pending);
            byte[] bytes;
            try { bytes = Convert.FromBase64String(proof); }
            catch (FormatException) { _checks[steamId] = (proof, Check.Invalid); return false; }
            if (!SteamInventory.DeserializeResult(out var h, bytes, (uint)bytes.Length)) { _checks[steamId] = (proof, Check.Invalid); return false; }
            _checking[h.m_SteamInventoryResult] = steamId;
            return false;
#endif
        }

#if !DISABLESTEAMWORKS
        static void OnResult(SteamInventoryResultReady_t r)
        {
            var h = r.m_handle;
            bool ours = true;
            try
            {
                if (h == _ownHandle)
                {
                    _ownHandle = SteamInventoryResult_t.Invalid;
                    if (r.m_result == EResult.k_EResultOK && FindFounder(h, out var id))
                    {
                        Owned = true;
                        _item = id;
                        PlayerStats.RecordFounder(); // remembers the day you became a Founder
                    }
                }
                else if (h == _proofHandle)
                {
                    _proofHandle = SteamInventoryResult_t.Invalid;
                    if (r.m_result == EResult.k_EResultOK && SteamInventory.SerializeResult(h, null, out uint size) && size > 0)
                    {
                        var buffer = new byte[size];
                        if (SteamInventory.SerializeResult(h, buffer, out size)) Proof = Convert.ToBase64String(buffer, 0, (int)size);
                    }
                }
                else if (_checking.TryGetValue(h.m_SteamInventoryResult, out ulong who))
                {
                    _checking.Remove(h.m_SteamInventoryResult);
                    // Signed by Steam for this player and holding the Founder item. ("Expired" only
                    // means the proof is over an hour old; the item is still theirs, so it passes.)
                    bool ok = (r.m_result == EResult.k_EResultOK || r.m_result == EResult.k_EResultExpired)
                        && SteamInventory.CheckResultSteamID(h, new CSteamID(who)) && FindFounder(h, out _);
                    if (_checks.TryGetValue(who, out var c)) _checks[who] = (c.proof, ok ? Check.Valid : Check.Invalid);
                }
                else ours = false; // some other inventory request: leave it alone
            }
            finally
            {
                if (ours) SteamInventory.DestroyResult(h);
            }
        }

        /// <summary>Does this result set hold a Founder item? (its instance id if so)</summary>
        static bool FindFounder(SteamInventoryResult_t h, out SteamItemInstanceID_t id)
        {
            id = default;
            uint count = 0;
            if (!SteamInventory.GetResultItems(h, null, ref count) || count == 0) return false;
            var items = new SteamItemDetails_t[count];
            if (!SteamInventory.GetResultItems(h, items, ref count)) return false;
            foreach (var it in items)
                if (it.m_iDefinition.m_SteamItemDef == ItemDef && it.m_unQuantity > 0) { id = it.m_itemId; return true; }
            return false;
        }
#endif
    }
}
