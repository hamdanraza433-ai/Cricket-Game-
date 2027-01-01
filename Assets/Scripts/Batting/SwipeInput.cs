using System.Collections.Generic;
using FreshCricket.Core;
using UnityEngine;

namespace FreshCricket.Batting
{
    /// <summary>
    /// Swipe detection shared by Android touches and mouse (Stage 2 bug fix).
    ///
    /// Root cause of the Stage 1 phone bug ("swipe karta hoon, batsman hilta hi nahi"):
    /// the old code only accepted a swipe while the ball was already in flight
    /// (~0.45 s for a 140 km/h delivery) and silently discarded swipes made during
    /// the bowler's run-up, so most real swipes produced no animation at all.
    ///
    /// This processor is state-independent: it fires the moment a finger/mouse drag
    /// crosses the distance threshold, whenever that happens, and the controller
    /// plays the shot animation immediately. Timing is measured at threshold
    /// crossing minus a documented 40 ms allowance for finger travel from touch-down
    /// to threshold, so a swipe started as the ball reaches the bat grades fairly.
    /// Swings crossing more than 350 ms before ideal contact are practice swings
    /// (animation only; the batter may swing again). Threshold is the larger of
    /// 24 px or 3.5% of screen height (was 7% — too far on a phone).
    /// </summary>
    public class SwipeInput
    {
        public const float ThresholdFractionOfHeight = 0.035f;
        public const float ThresholdMinPixels = 24f;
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
}
