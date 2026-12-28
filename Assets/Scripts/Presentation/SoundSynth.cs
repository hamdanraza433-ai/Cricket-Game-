using UnityEngine;

namespace TestCricket.Presentation
{
    /// All audio synthesized in code (original, $0, no downloads):
    /// bat/bounce/stumps/keeper, layered crowd bed + reactions (appeal
    /// "oooh", boundary/wicket roar, milestone applause), menu music loop.
    /// Three channels with independent volumes: SFX, Crowd, Music.
    /// Commentary stays text-only — no fake voice.
    public class SoundSynth : MonoBehaviour
    {
        AudioSource sfx, crowd, music;
        AudioClip batClip, batSoftClip, bounceClip, stumpClip, cheerClip, clickClip;
        AudioClip ooohClip, roarClip, applauseClip, keeperClip, padClip;
        AudioClip appealClip, gaspClip, chantClip, edgeClip, whooshClip;
        public float Volume = 0.8f;        // master (legacy setting)
        public float SfxVolume = 1f, CrowdVolume = 1f, MusicVolume = 0.7f;
        const int Rate = 22050;
        float crowdExcitement;             // 0..1, decays; drives bed level

        void Awake()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            crowd = gameObject.AddComponent<AudioSource>();
            music = gameObject.AddComponent<AudioSource>();
            batClip = Make(0.16f, (t, i) => (Noise(i) * Mathf.Exp(-t * 55f) * 0.9f + Mathf.Sin(t * 2f * Mathf.PI * 210f) * Mathf.Exp(-t * 40f) * 0.5f));
            batSoftClip = Make(0.14f, (t, i) => (Noise(i) * Mathf.Exp(-t * 70f) * 0.45f + Mathf.Sin(t * 2f * Mathf.PI * 165f) * Mathf.Exp(-t * 45f) * 0.35f));
            bounceClip = Make(0.12f, (t, i) => Mathf.Sin(t * 2f * Mathf.PI * 95f) * Mathf.Exp(-t * 30f) * 0.7f);
            stumpClip = Make(0.30f, (t, i) => (Mathf.Sin(t * 2f * Mathf.PI * 620f) + Mathf.Sin(t * 2f * Mathf.PI * 940f) * 0.6f) * Mathf.Exp(-t * 16f) * 0.45f);
            clickClip = Make(0.06f, (t, i) => Mathf.Sin(t * 2f * Mathf.PI * 880f) * Mathf.Exp(-t * 60f) * 0.35f);
            keeperClip = Make(0.10f, (t, i) => Mathf.Sin(t * 2f * Mathf.PI * 140f) * Mathf.Exp(-t * 38f) * 0.55f + Noise(i) * Mathf.Exp(-t * 80f) * 0.25f);
            padClip = Make(0.12f, (t, i) => Mathf.Sin(t * 2f * Mathf.PI * 110f) * Mathf.Exp(-t * 26f) * 0.5f);
            cheerClip = Make(2.2f, (t, i) => FilteredNoise(i) * Mathf.Sin(Mathf.Clamp01(t / 2.2f) * Mathf.PI) * 0.55f);
            // Appeal "oooh": rising filtered noise with a vocal-ish formant sweep.
            ooohClip = Make(1.1f, (t, i) =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 1.1f) * Mathf.PI);
                float f = 320f + 260f * Mathf.Sin(Mathf.Clamp01(t / 1.1f) * Mathf.PI);
                return (Mathf.Sin(t * 2f * Mathf.PI * f) * 0.30f
                      + Mathf.Sin(t * 2f * Mathf.PI * f * 1.5f) * 0.14f
                      + FilteredNoise(i) * 0.35f) * env;
            });
            // Boundary/wicket roar: bigger, longer, brighter than cheer.
            roarClip = Make(3.2f, (t, i) =>
            {
                float env = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t / 3.2f) * Mathf.PI), 0.7f);
                return (FilteredNoise(i) * 0.75f + Noise(i) * 0.10f * env) * env;
            });
            // Milestone applause: clap bursts (short noise pulses) over a cheer bed.
            applauseClip = Make(3.6f, (t, i) =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 3.6f) * Mathf.PI);
                float clapPhase = (t * 7.3f + Mathf.Sin(i * 0.0007f) * 0.6f) % 1f;
                float clap = clapPhase < 0.08f ? Noise(i) * (1f - clapPhase / 0.08f) * 0.5f : 0f;
                return (clap + FilteredNoise(i) * 0.30f) * env;
            });
            // v2.2.0 extra synthesized layers (no external audio).
            appealClip = Make(1.4f, (t, i) =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 1.4f) * Mathf.PI);
                float f = 420f + 380f * Mathf.Clamp01(t / 1.4f);
                return (Mathf.Sin(t * 2f * Mathf.PI * f) * 0.22f + FilteredNoise(i) * 0.45f) * env;
            });
            gaspClip = Make(0.8f, (t, i) =>
                FilteredNoise(i) * Mathf.Exp(-t * 4f) * Mathf.Sin(Mathf.Clamp01(t / 0.8f) * Mathf.PI) * 0.6f);
            chantClip = Make(3.0f, (t, i) =>
            {
                float beat = (t * 2f) % 1f;
                float pulse = beat < 0.35f ? Mathf.Sin(beat / 0.35f * Mathf.PI) : 0f;
                return (FilteredNoise(i) * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * 196f) * 0.08f) * pulse;
            });
            edgeClip = Make(0.10f, (t, i) => (Noise(i) * Mathf.Exp(-t * 90f) * 0.5f
                + Mathf.Sin(t * 2f * Mathf.PI * 1400f) * Mathf.Exp(-t * 70f) * 0.25f));
            whooshClip = Make(0.35f, (t, i) =>
                FilteredNoise(i) * Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI) * 0.35f);
            var bed = Make(4f, (t, i) => FilteredNoise(i) * 0.16f);
            crowd.clip = bed; crowd.loop = true; crowd.volume = 0.5f; crowd.Play();
            music.clip = MakeMusicLoop();
            music.loop = true; music.volume = 0f; music.Play();
            LoadVolumes();
        }
        /// Original menu music: gentle plucked arpeggio over a warm pad,
        /// C major pentatonic, 8-second seamless loop, all synthesized.
        AudioClip MakeMusicLoop()
        {
            const float seconds = 8f;
            float[] notes = { 261.63f, 329.63f, 392.00f, 523.25f, 392.00f, 329.63f, 440.00f, 392.00f,
                              261.63f, 329.63f, 392.00f, 587.33f, 523.25f, 440.00f, 392.00f, 329.63f };
            float step = seconds / notes.Length;
            return Make(seconds, (t, i) =>
            {
                int idx = Mathf.Min(notes.Length - 1, (int)(t / step));
                float lt = t - idx * step;
                float pluck = Mathf.Sin(lt * 2f * Mathf.PI * notes[idx]) * Mathf.Exp(-lt * 5.5f) * 0.30f
                            + Mathf.Sin(lt * 2f * Mathf.PI * notes[idx] * 2f) * Mathf.Exp(-lt * 9f) * 0.10f;
                float pad = (Mathf.Sin(t * 2f * Mathf.PI * 130.81f) + Mathf.Sin(t * 2f * Mathf.PI * 196.00f) * 0.7f
                           + Mathf.Sin(t * 2f * Mathf.PI * 261.63f) * 0.5f) * 0.055f;
                float fade = Mathf.Min(1f, Mathf.Min(t, seconds - t) / 0.4f);
                return (pluck + pad) * fade;
            });
        }
        float lastN;
        float Noise(int i) { return Random.Range(-1f, 1f); }
        float FilteredNoise(int i) { lastN = Mathf.Lerp(lastN, Random.Range(-1f, 1f), 0.06f); return lastN * 2.2f; }
        AudioClip Make(float seconds, System.Func<float, int, float> fn)
        {
            int n = (int)(seconds * Rate); var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(fn(i / (float)Rate, i), -1f, 1f);
            var clip = AudioClip.Create("synth", n, 1, Rate, false); clip.SetData(data, 0); return clip;
        }
        void Update()
        {
            crowdExcitement = Mathf.Max(0f, crowdExcitement - Time.deltaTime * 0.18f);
            if (crowd != null)
                crowd.volume = Volume * CrowdVolume * (0.42f + crowdExcitement * 0.55f);
        }
        void Play(AudioClip c, float v = 1f)
        { if (c != null) sfx.PlayOneShot(c, v * Volume * SfxVolume); }
        void PlayCrowd(AudioClip c, float v = 1f)
        {
            if (c != null) sfx.PlayOneShot(c, v * Volume * CrowdVolume);
            crowdExcitement = Mathf.Min(1f, crowdExcitement + 0.55f);
        }
        public void Bat(float power = 1f)
        {
            // Varied contact: defensive nudge vs full-blooded crack.
            if (power < 0.45f) Play(batSoftClip, 0.5f + power);
            else { sfx.pitch = 0.94f + power * 0.14f; Play(batClip, Mathf.Clamp01(power)); sfx.pitch = 1f; }
        }
        public void Bounce() { Play(bounceClip, 0.7f); }
        public void Stumps() { Play(stumpClip); }
        public void KeeperTake() { Play(keeperClip, 0.8f); }
        public void Pad() { Play(padClip, 0.8f); }
        public void Click() { Play(clickClip, 0.7f); }
        public void Cheer() { PlayCrowd(cheerClip); }
        public void Oooh() { PlayCrowd(ooohClip, 0.9f); }
        public void Roar() { PlayCrowd(roarClip); }
        public void Applause() { PlayCrowd(applauseClip); }
        public void Appeal() { PlayCrowd(appealClip, 0.95f); }
        public void Gasp() { PlayCrowd(gaspClip, 0.9f); }
        public void Chant() { PlayCrowd(chantClip, 0.8f); }
        public void Edge() { Play(edgeClip, 0.9f); }
        public void ThrowWhoosh() { Play(whooshClip, 0.7f); }
        /// Event-driven crowd bed: boundaries/wickets excite, dots settle.
        public void CrowdReact(float excitement01)
        { crowdExcitement = Mathf.Clamp01(crowdExcitement + excitement01); }
        public void SetMusicOn(bool on)
        { if (music != null) music.volume = on ? Volume * MusicVolume * 0.55f : 0f; }
        public void SetVolume(float v) { Volume = v; ApplyVolumes(); }
        public void SetChannelVolumes(float sfxV, float crowdV, float musicV)
        {
            SfxVolume = Mathf.Clamp01(sfxV); CrowdVolume = Mathf.Clamp01(crowdV);
            MusicVolume = Mathf.Clamp01(musicV);
            PlayerPrefs.SetFloat("tc_vol_sfx", SfxVolume);
            PlayerPrefs.SetFloat("tc_vol_crowd", CrowdVolume);
            PlayerPrefs.SetFloat("tc_vol_music", MusicVolume);
            PlayerPrefs.Save();
            ApplyVolumes();
        }
        void LoadVolumes()
        {
            SfxVolume = PlayerPrefs.GetFloat("tc_vol_sfx", 1f);
            CrowdVolume = PlayerPrefs.GetFloat("tc_vol_crowd", 1f);
            MusicVolume = PlayerPrefs.GetFloat("tc_vol_music", 0.7f);
            ApplyVolumes();
        }
        void ApplyVolumes()
        {
            if (crowd != null) crowd.volume = Volume * CrowdVolume * 0.5f;
            if (music != null && music.volume > 0f) music.volume = Volume * MusicVolume * 0.55f;
        }
    }
}
