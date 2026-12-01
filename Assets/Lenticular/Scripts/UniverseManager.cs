using System;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Holds the parallel dimensions (up to nine, numbered 1-9). They share the same coordinates
    /// and stay loaded; each lives on its own layer and has its own maze. Only the first
    /// <see cref="ActiveCount"/> are in play (the player picks 2-9 on the title screen).
    /// The current dimension decides what the camera draws and which walls block movement.
    /// </summary>
    public class UniverseManager : MonoBehaviour
    {
        [Serializable]
        public class Universe
        {
            public string name;
            public Color color;
            public GameObject root;
            public int layer;
            public MazeLayout maze;
        }

        public Universe[] universes = Array.Empty<Universe>();
        [SerializeField] int startIndex;

        public Camera viewCamera;
        public LenticularTransition transition;

        int _allUniversesMask;
        int _activeCount = -1;

        public int Current { get; private set; } = -1;
        public Universe CurrentUniverse => universes[Current < 0 ? startIndex : Current];
        public event Action<int> Changed;
        /// <summary>The dimension a shift is leaving (still on show while its flip plays).</summary>
        public int Previous { get; private set; } = -1;
        /// <summary>Raised whenever another universe is on show (a shift or a snap), once it is current.</summary>
        public event Action<int> Shown;
        /// <summary>Is this layer a dimension that can't be seen now (not the current one, nor the one a flip is still leaving)?</summary>
        public bool Hidden(int layer)
        {
            if ((_allUniversesMask & (1 << layer)) == 0 || CurrentUniverse.layer == layer) return false;
            return !(transition != null && transition.Active && Previous >= 0 && Previous < universes.Length && universes[Previous].layer == layer);
        }

        /// <summary>
        /// Raised just before a universe is shown (a shift or a snap to it), so its geometry can be
        /// built on the spot if it hasn't been yet (the world builds the others a frame at a time).
        /// </summary>
        public event Action<int> BeforeShow;

        /// <summary>How many dimensions are in play (the first N); the rest are hidden and empty.</summary>
        public int ActiveCount
        {
            get => _activeCount < 0 ? universes.Length : _activeCount;
            set
            {
                _activeCount = Mathf.Clamp(value, 1, universes.Length);
                for (int i = 0; i < universes.Length; i++)
                    if (universes[i].root != null) universes[i].root.SetActive(i < _activeCount);
            }
        }

        void Awake()
        {
            _allUniversesMask = 0;
            foreach (var u in universes)
            {
                _allUniversesMask |= 1 << u.layer;
                if (u.root != null) u.root.SetActive(true); // all universes coexist
            }

            Current = startIndex;
            if (transition != null) transition.Snap(MaskFor(Current));
            else if (viewCamera != null) viewCamera.cullingMask = MaskFor(Current);
        }

        public int MaskFor(int index) => ~_allUniversesMask | (1 << universes[index].layer);

        /// <summary>Switch the logical dimension now and start the visual swap.</summary>
        public void BeginShift(int to, int sweepDirection)
        {
            if (to < 0 || to >= ActiveCount || to == Current) return;
            BeforeShow?.Invoke(to);
            int from = Current;
            Previous = from;
            Current = to;
            if (transition != null) transition.Begin(MaskFor(from), MaskFor(to), sweepDirection);
            else if (viewCamera != null) viewCamera.cullingMask = MaskFor(to);
            Changed?.Invoke(to);
            Shown?.Invoke(to);
        }

        /// <summary>Jump to a universe instantly, with no effect (used when restarting).</summary>
        public void SnapTo(int index)
        {
            if (index < 0 || index >= ActiveCount) return;
            BeforeShow?.Invoke(index);
            Current = index;
            if (transition != null) transition.Snap(MaskFor(index));
            else if (viewCamera != null) viewCamera.cullingMask = MaskFor(index);
            Shown?.Invoke(index);
        }

        public void UpdateShift(float progress, float stripOffset)
        {
            if (transition != null) transition.SetProgress(progress, stripOffset);
        }

        public void EndShift()
        {
            if (transition != null) transition.End();
        }
    }
}
