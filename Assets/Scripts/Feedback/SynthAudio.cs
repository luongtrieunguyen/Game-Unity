using System.Collections.Generic;
using UnityEngine;

namespace NeonSurvivor
{
    /// <summary>
    /// Synthesizes procedural PCM audio clips at startup (no external audio assets required)
    /// and plays them through a small pooled AudioSource bank with gain control.
    /// </summary>
    public class SynthAudio : MonoBehaviour
    {
        public static SynthAudio Instance { get; private set; }

        private const int SampleRate = 44100;

        private AudioClip _shootClip;
        private AudioClip _hitClip;
        private AudioClip _pickupClip;
        private AudioClip _dashClip;
        private AudioClip _hurtClip;
        private AudioClip _levelUpClip;
        private AudioClip _victoryClip;
        private AudioClip _defeatClip;
        private AudioClip _uiClickClip;

        private readonly List<AudioSource> _sources = new List<AudioSource>();
        private int _nextSource;

        private void Awake()
        {
            Instance = this;
            BuildClips();
            BuildSourcePool(10);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void BuildSourcePool(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sources.Add(src);
            }
        }

        private void BuildClips()
        {
            _shootClip = CreateToneSweep("Shoot", 0.065f, 760f, 340f, 0.16f, squareMix: 0.25f);
            _hitClip = CreateToneSweep("Hit", 0.05f, 260f, 120f, 0.22f, squareMix: 0.45f);
            _pickupClip = CreateToneSweep("Pickup", 0.09f, 880f, 1320f, 0.20f, squareMix: 0.05f);
            _dashClip = CreateNoiseBurst("Dash", 0.11f, 0.24f, pitchDecay: true);
            _hurtClip = CreateToneSweep("Hurt", 0.16f, 190f, 75f, 0.34f, squareMix: 0.55f);
            _levelUpClip = CreateTriad("LevelUp", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.095f, 0.26f);
            _victoryClip = CreateTriad("Victory", new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, 0.11f, 0.28f);
            _defeatClip = CreateTriad("Defeat", new[] { 349.23f, 311.13f, 261.63f, 196.00f }, 0.14f, 0.26f);
            _uiClickClip = CreateNoiseBurst("UiClick", 0.024f, 0.18f, pitchDecay: false);
        }

        public void PlayShoot() => Play(_shootClip, 0.28f, Random.Range(0.95f, 1.07f));
        public void PlayHit() => Play(_hitClip, 0.26f, Random.Range(0.92f, 1.12f));
        public void PlayPickup() => Play(_pickupClip, 0.42f, Random.Range(0.92f, 1.08f));
        public void PlayDash() => Play(_dashClip, 0.40f, Random.Range(0.96f, 1.05f));
        public void PlayPlayerHurt() => Play(_hurtClip, 0.55f, 1f);
        public void PlayLevelUp() => Play(_levelUpClip, 0.55f, 1f);
        public void PlayVictory() => Play(_victoryClip, 0.60f, 1f);
        public void PlayDefeat() => Play(_defeatClip, 0.55f, 1f);
        public void PlayUiClick() => Play(_uiClickClip, 0.45f, 1.1f);

        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || _sources.Count == 0) return;
            AudioSource src = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % _sources.Count;
            src.pitch = pitch;
            src.volume = volume;
            src.clip = clip;
            src.Play();
        }

        private AudioClip CreateToneSweep(string name, float duration, float startHz, float endHz, float gain, float squareMix)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            var data = new float[samples];
            float phase = 0f;
            int fadeSamples = Mathf.Min(samples / 3, Mathf.RoundToInt(SampleRate * 0.005f));

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float sine = Mathf.Sin(phase);
                float sq = Mathf.Sign(sine);
                float wave = Mathf.Lerp(sine, sq, squareMix);
                float env = (1f - t) * FadeEnvelope(i, samples, fadeSamples);
                data[i] = wave * env * gain;
            }

            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateTriad(string name, float[] notesHz, float noteDuration, float gain)
        {
            int noteSamples = Mathf.RoundToInt(SampleRate * noteDuration);
            int totalSamples = noteSamples * notesHz.Length;
            var data = new float[totalSamples];
            int fadeSamples = Mathf.RoundToInt(SampleRate * 0.005f);

            for (int n = 0; n < notesHz.Length; n++)
            {
                float phase = 0f;
                float freq = notesHz[n];
                int offset = n * noteSamples;
                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / noteSamples;
                    phase += (2f * Mathf.PI * freq) / SampleRate;
                    float wave = Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.2f;
                    float env = Mathf.Pow(1f - t, 0.7f) * FadeEnvelope(i, noteSamples, fadeSamples);
                    data[offset + i] = wave * env * gain;
                }
            }

            var clip = AudioClip.Create(name, totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateNoiseBurst(string name, float duration, float gain, bool pitchDecay)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            var data = new float[samples];
            int fadeSamples = Mathf.Min(samples / 3, Mathf.RoundToInt(SampleRate * 0.005f));
            float lowPass = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float white = (i * 1103515245 + 12345 & 0x7fffffff) / (float)0x3fffffff - 1f;
                float cutoff = pitchDecay ? Mathf.Lerp(0.45f, 0.08f, t) : 0.35f;
                lowPass = Mathf.Lerp(lowPass, white, cutoff);
                float env = (1f - t) * FadeEnvelope(i, samples, fadeSamples);
                data[i] = lowPass * env * gain;
            }

            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float FadeEnvelope(int index, int total, int fadeSamples)
        {
            if (fadeSamples <= 0) return 1f;
            float fadeIn = Mathf.Clamp01((float)index / fadeSamples);
            float fadeOut = Mathf.Clamp01((float)(total - 1 - index) / fadeSamples);
            return Mathf.Min(fadeIn, fadeOut);
        }
    }
}
