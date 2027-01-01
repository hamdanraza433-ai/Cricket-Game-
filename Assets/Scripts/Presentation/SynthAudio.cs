using System;
using UnityEngine;

namespace FreshCricket.Presentation
{
    /// <summary>All sounds synthesized in code (no audio files, no copyrighted samples).</summary>
    public class SynthAudio : MonoBehaviour
    {
        private AudioSource _src;
        private AudioClip _bat, _bounce, _stumps, _edge, _crowd, _whoosh, _throw, _catch, _celebrate;

        private void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _bat = Make(0.16f, (t, rnd) =>
                Mathf.Sin(t * 2f * Mathf.PI * 190f) * Mathf.Exp(-t * 55f) * 0.9f +
                (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-t * 140f) * 0.45f);
            _edge = Make(0.10f, (t, rnd) =>
                Mathf.Sin(t * 2f * Mathf.PI * 620f) * Mathf.Exp(-t * 70f) * 0.5f +
                (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-t * 160f) * 0.3f);
            _bounce = Make(0.12f, (t, rnd) =>
                Mathf.Sin(t * 2f * Mathf.PI * 95f) * Mathf.Exp(-t * 38f) * 0.8f);
            _stumps = Make(0.35f, (t, rnd) =>
                Mathf.Sin(t * 2f * Mathf.PI * 340f) * Mathf.Exp(-t * 22f) * 0.6f +
                Mathf.Sin(t * 2f * Mathf.PI * 517f) * Mathf.Exp(-t * 30f) * 0.4f +
                (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-t * 90f) * 0.35f);
            _whoosh = Make(0.22f, (t, rnd) =>
                (float)(rnd.NextDouble() * 2 - 1) * Mathf.Sin(t / 0.22f * Mathf.PI) * 0.18f);
            _throw = Make(0.30f, (t, rnd) =>
                (float)(rnd.NextDouble() * 2 - 1) * Mathf.Sin(Mathf.Clamp01(t / 0.30f) * Mathf.PI) * 0.26f);
            _catch = Make(0.18f, (t, rnd) =>
                Mathf.Sin(t * 2f * Mathf.PI * 150f) * Mathf.Exp(-t * 34f) * 0.85f +
                (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-t * 110f) * 0.30f);
            _celebrate = Make(1.4f, (t, rnd) =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 1.4f) * Mathf.PI);
                float cheer = Mathf.Sin(t * 2f * Mathf.PI * (520f + 180f * Mathf.Sin(t * 9f))) * 0.10f;
                return ((float)(rnd.NextDouble() * 2 - 1) * 0.20f + cheer) * env;
            });
            _crowd = Make(1.6f, (t, rnd) =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 1.6f) * Mathf.PI);
                return (float)(rnd.NextDouble() * 2 - 1) * env * 0.22f;
            });
        }

        private AudioClip Make(float seconds, Func<float, System.Random, float> sample)
        {
            const int rate = 22050;
            int n = Mathf.RoundToInt(seconds * rate);
            var data = new float[n];
            var rnd = new System.Random(7);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float v = sample(i / (float)rate, rnd);
                prev = prev * 0.55f + v * 0.45f; // gentle low-pass, keeps it clean
                data[i] = Mathf.Clamp(prev, -1f, 1f);
            }
            var clip = AudioClip.Create("synth", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Bat(float volume = 1f) { _src.PlayOneShot(_bat, volume); }
        public void Edge() { _src.PlayOneShot(_edge, 0.9f); }
        public void Bounce() { _src.PlayOneShot(_bounce, 0.7f); }
        public void Stumps() { _src.PlayOneShot(_stumps, 1f); }
        public void Whoosh() { _src.PlayOneShot(_whoosh, 0.8f); }
        public void Crowd() { _src.PlayOneShot(_crowd, 0.9f); }
        public void Throw() { _src.PlayOneShot(_throw, 0.9f); }
        public void Catch() { _src.PlayOneShot(_catch, 1f); }
        public void Celebrate() { _src.PlayOneShot(_celebrate, 0.95f); }
    }
}
