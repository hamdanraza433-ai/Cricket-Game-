using System.Collections.Generic;
using FreshCricket.Core;
using UnityEngine;

namespace FreshCricket.Batting
{
    /// <summary>
    /// Swipe detection shared by Android touches, mouse and IMGUI events.
    ///
    /// v0.2.1 (user phone report: batsman STILL did not move on swipe in v0.2.0).
    /// The v0.2.0 fix made detection state-independent, but three Android-side
    /// holes remained: (1) huge exclusion zones (bottom 16% strip + right-bottom
    /// 32%×36%) covered exactly where a thumb naturally starts a swipe, so most
    /// real swipes were marked excluded at touch-down and never fired;
    /// (2) a fast swipe whose Began phase was never observed (Began+Moved/Ended
    /// coalesced between frames) had no track and was dropped; (3) input was
    /// polled last in Update, so any exception earlier in the frame on device
    /// silently killed input while the game still rendered.
    ///
    /// Now: swipes fire from anywhere except the exact button rectangles,
    /// missing tracks are recovered from deltaPosition, fast Began->Ended swipes
    /// fire on the final position, a second IMGUI event path feeds the same
    /// processor, and SwipeGate de-duplicates the parallel paths so one physical
    /// swipe fires exactly once. Timing is measured at threshold crossing minus
    /// a documented 40 ms allowance. Threshold is the larger of 18 px or 2.5%
    /// of screen height — a short thumb flick counts.
    /// </summary>
    public class SwipeInput
    {
        public const float ThresholdFractionOfHeight = 0.025f;
        public const float ThresholdMinPixels = 18f;
        public const float TimingAllowanceSeconds = 0.040f;
        public const float PracticeSwingWindowSeconds = 0.350f;

        public struct SwipeEvent
        {
            public ShotDirection Direction;
            public float StartTime;   // touch-down time (seconds, caller clock)
            public float CrossTime;   // threshold-crossing time
            public Vector2 Delta;     // pixels from start to crossing
        }

        private struct Track
        {
            public Vector2 Start;
            public float StartTime;
            public bool Fired;
            public bool Excluded;
        }

        private readonly Dictionary<int, Track> _tracks = new Dictionary<int, Track>();

        public static float ThresholdPixels(float screenHeight)
        {
            return Mathf.Max(ThresholdMinPixels, screenHeight * ThresholdFractionOfHeight);
        }

        /// <summary>Begin tracking a finger/mouse. excluded = started on a UI button.</summary>
        public void PointerDown(int id, Vector2 pos, float time, bool excluded = false)
        {
            _tracks[id] = new Track { Start = pos, StartTime = time, Fired = false, Excluded = excluded };
        }

        /// <summary>Feed a move (or final up) position. Returns true once, at threshold crossing.</summary>
        public bool PointerMove(int id, Vector2 pos, float time, float screenHeight, out SwipeEvent ev)
        {
            ev = default(SwipeEvent);
            Track t;
            if (!_tracks.TryGetValue(id, out t) || t.Fired || t.Excluded) return false;
            Vector2 delta = pos - t.Start;
            if (delta.magnitude < ThresholdPixels(screenHeight)) return false;
            t.Fired = true;
            _tracks[id] = t;
            ev = new SwipeEvent
            {
                Direction = BattingModel.DirectionFromSwipe(delta.x, delta.y),
                StartTime = t.StartTime,
                CrossTime = time,
                Delta = delta,
            };
            return true;
        }

        public void PointerUp(int id) { _tracks.Remove(id); }

        public bool HasTrack(int id) { return _tracks.ContainsKey(id); }

        /// <summary>
        /// Recover a track whose Began phase was never observed (fast swipe
        /// coalesced between frames on Android): reconstruct the start point
        /// from the current position minus the frame delta.
        /// </summary>
        public void EnsureTrack(int id, Vector2 pos, Vector2 delta, float time,
                                bool excluded = false)
        {
            if (_tracks.ContainsKey(id)) return;
            _tracks[id] = new Track
            {
                Start = pos - delta,
                StartTime = time,
                Fired = false,
                Excluded = excluded,
            };
        }

        /// <summary>True if a GUI-space point (origin top-left) is inside any rect.</summary>
        public static bool IsInsideAny(Vector2 guiPos, IList<Rect> rects)
        {
            for (int i = 0; i < rects.Count; i++)
                if (rects[i].Contains(guiPos)) return true;
            return false;
        }

        /// <summary>Timing error vs ideal contact, measured at crossing minus allowance.</summary>
        public static float TimingErrorMs(SwipeEvent ev, float idealContactTime)
        {
            return (ev.CrossTime - TimingAllowanceSeconds - idealContactTime) * 1000f;
        }

        /// <summary>True if this swing is too early to count (animation only, may swing again).</summary>
        public static bool IsPracticeSwing(SwipeEvent ev, float idealContactTime)
        {
            return idealContactTime - (ev.CrossTime - TimingAllowanceSeconds)
                   > PracticeSwingWindowSeconds;
        }
    }

    /// <summary>
    /// De-duplicates parallel input paths (legacy touch + mouse emulation +
    /// IMGUI events all see the same physical swipe on Android): the first
    /// path to fire wins, repeats inside the window are ignored.
    /// </summary>
    public class SwipeGate
    {
        public const float DedupeWindowSeconds = 0.30f;
        private float _lastFiredAt = -10f;

        public bool TryFire(float time)
        {
            if (time - _lastFiredAt < DedupeWindowSeconds) return false;
            _lastFiredAt = time;
            return true;
        }
    }
}
