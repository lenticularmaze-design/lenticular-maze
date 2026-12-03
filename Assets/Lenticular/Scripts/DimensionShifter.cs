using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Shift keys jump straight into a dimension: by default 1-9 on the top row or the number
    /// pad shift to dimensions 1-9 (rebindable in Controls). Keys for dimensions beyond the
    /// number in play do nothing. Shifting never interrupts movement.
    /// </summary>
    [RequireComponent(typeof(CardinalMover))]
    public class DimensionShifter : MonoBehaviour
    {
        CardinalMover _mover;

        void Awake() => _mover = GetComponent<CardinalMover>();

        void Update()
        {
            // (The full map no longer stops shifting, or walking: with momentum, playing from the map is no faster. The owner, 2026-12-02.)
            for (int k = 0; k < KeyBindings.DimensionKeys; k++)
                if (KeyBindings.WasPressed(KeyBindings.ShiftAction(k)) && Tutorial.ShiftAllowed(k)) _mover.ShiftTo(k);

            // Controller: a right-stick flick, its click (dimension 5), or LB / RB (see PadInput).
            // (The tutorial turns walking off at its shift step but wants the shift, as with the keys above.)
            if (!_mover.inputEnabled && !Tutorial.Active) return;
            var u = _mover.universes;
            int pad = PadInput.ShiftRequest(u.ActiveCount, u.Current, d => !MultiplayerSession.DimensionCollapsed(d) && Tutorial.ShiftAllowed(d));
            if (pad >= 0 && Tutorial.ShiftAllowed(pad)) _mover.ShiftTo(pad);
        }
    }
}
