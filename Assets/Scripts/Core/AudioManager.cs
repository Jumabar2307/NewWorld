using UnityEngine;

namespace NewWorld.Core
{
    /// <summary>
    /// Gestor de audio autónomo con música ambiental tranquila y efectos pixel-art
    /// generados proceduralmente (sin dependencias externas ni problemas de licencia).
    /// Guarda los volúmenes y pantalla completa en PlayerPrefs.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        private const string PrefMusicVol = "NewWorld_MusicVolume";
        private const string PrefSfxVol = "NewWorld_SfxVolume";
        private const int SampleRate = 22050;

        public static AudioManager Instance { get; private set; }

        private AudioSource _musicSource;
        private AudioSource _sfxSource;

        private AudioClip _musicLoop;
        private AudioClip _clickClip;
        private AudioClip _paintClip;
        private AudioClip _spawnClip;
        private AudioClip _buildClip;
        private AudioClip _rainClip;
        private AudioClip _lightningClip;
        private AudioClip _meteorClip;

        private float _musicVolume = 0.45f;
        private float _sfxVolume = 0.70f;
        private float _lastPaintSfxTime;

        public float MusicVolume => _musicVolume;
        public float SfxVolume => _sfxVolume;

        public static AudioManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            AudioManager existing = FindFirstObjectByType<AudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("AudioManager");
            Instance = go.AddComponent<AudioManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _musicVolume = PlayerPrefs.GetFloat(PrefMusicVol, 0.45f);
            _sfxVolume = PlayerPrefs.GetFloat(PrefSfxVol, 0.70f);

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = true;
            _musicSource.playOnAwake = false;
            _musicSource.volume = _musicVolume;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
            _sfxSource.volume = _sfxVolume;

            BuildAllClips();
            _musicSource.clip = _musicLoop;
            _musicSource.Play();
        }

        public void SetMusicVolume(float value)
        {
            _musicVolume = Mathf.Clamp01(value);
            if (_musicSource != null) _musicSource.volume = _musicVolume;
            PlayerPrefs.SetFloat(PrefMusicVol, _musicVolume);
            PlayerPrefs.Save();
        }

        public void SetSfxVolume(float value)
        {
            _sfxVolume = Mathf.Clamp01(value);
            if (_sfxSource != null) _sfxSource.volume = _sfxVolume;
            PlayerPrefs.SetFloat(PrefSfxVol, _sfxVolume);
            PlayerPrefs.Save();
        }

        public void PlayClick() => PlayOneShot(_clickClip, 0.65f);
        public void PlaySpawn() => PlayOneShot(_spawnClip, 0.70f);
        public void PlayBuildComplete() => PlayOneShot(_buildClip, 0.55f);
        public void PlayRain() => PlayOneShot(_rainClip, 0.50f);
        public void PlayLightning() => PlayOneShot(_lightningClip, 0.85f);
        public void PlayMeteor() => PlayOneShot(_meteorClip, 0.95f);

        public void PlayPaintThrottled()
        {
            if (Time.unscaledTime - _lastPaintSfxTime < 0.09f) return;
            _lastPaintSfxTime = Time.unscaledTime;
            PlayOneShot(_paintClip, 0.35f);
        }

        private void PlayOneShot(AudioClip clip, float scale)
        {
            if (_sfxSource == null || clip == null || _sfxVolume <= 0.001f) return;
            _sfxSource.PlayOneShot(clip, _sfxVolume * scale);
        }

        private void BuildAllClips()
        {
            _musicLoop = GenerateAmbientMusicLoop();
            _clickClip = GenerateToneClip("SFX_Click", 0.055f, 520f, 680f, 0.35f, addNoise: false);
            _paintClip = GenerateToneClip("SFX_Paint", 0.050f, 240f, 180f, 0.25f, addNoise: true);
            _spawnClip = GenerateToneClip("SFX_Spawn", 0.11f, 340f, 620f, 0.35f, addNoise: false);
            _buildClip = GenerateChordClip("SFX_Build", 0.22f, new[] { 440f, 554.37f, 659.25f }, 0.28f);
            _rainClip = GenerateNoiseClip("SFX_Rain", 0.28f, 0.18f, softLowpass: true);
            _lightningClip = GenerateImpactClip("SFX_Lightning", 0.42f, 900f, 65f, 0.55f);
            _meteorClip = GenerateImpactClip("SFX_Meteor", 0.65f, 190f, 36f, 0.70f);
        }

        private static AudioClip GenerateAmbientMusicLoop()
        {
            // Bucle musical tranquilo pentatónico (estilo arpa/laúd medieval suave, 16 segundos)
            const float duration = 16f;
            int totalSamples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[totalSamples];

            float[] notes =
            {
                261.63f, 329.63f, 392.00f, 329.63f,
                293.66f, 349.23f, 440.00f, 349.23f,
                220.00f, 261.63f, 329.63f, 392.00f,
                196.00f, 246.94f, 293.66f, 392.00f
            };

            float stepDur = duration / notes.Length;
            for (int n = 0; n < notes.Length; n++)
            {
                float freq = notes[n];
                float bassFreq = freq * 0.5f;
                int start = Mathf.RoundToInt(n * stepDur * SampleRate);
                int len = Mathf.RoundToInt(stepDur * 1.4f * SampleRate);

                for (int i = 0; i < len; i++)
                {
                    int idx = (start + i) % totalSamples;
                    float t = i / (float)SampleRate;
                    float env = Mathf.Min(1f, t / 0.04f) * Mathf.Exp(-t * 2.2f);
                    float pluck = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.65f +
                                  Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.20f;
                    float pad = Mathf.Sin(2f * Mathf.PI * bassFreq * t) * 0.25f;
                    data[idx] += (pluck + pad) * env * 0.16f;
                }
            }

            AudioClip clip = AudioClip.Create("AmbientMusicLoop", totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateToneClip(string name, float duration, float startFreq, float endFreq, float amp, bool addNoise)
        {
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            float phase = 0f;
            uint rng = 1337u;

            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float freq = Mathf.Lerp(startFreq, endFreq, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = (1f - u) * (1f - u);
                float sample = Mathf.Sin(phase);
                if (addNoise)
                {
                    rng = rng * 1664525u + 1013904223u;
                    float noise = ((rng & 0xFFFFu) / 32768f) - 1f;
                    sample = sample * 0.55f + noise * 0.45f;
                }
                data[i] = sample * env * amp;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateChordClip(string name, float duration, float[] freqs, float amp)
        {
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)samples;
                float env = Mathf.Min(1f, t / 0.015f) * (1f - u);
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * t);
                }
                data[i] = (sum / freqs.Length) * env * amp;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateNoiseClip(string name, float duration, float amp, bool softLowpass)
        {
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            uint rng = 99123u;
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float env = Mathf.Sin(u * Mathf.PI);
                rng = rng * 1664525u + 1013904223u;
                float n = ((rng & 0xFFFFu) / 32768f) - 1f;
                if (softLowpass)
                {
                    n = prev * 0.72f + n * 0.28f;
                    prev = n;
                }
                data[i] = n * env * amp;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip GenerateImpactClip(string name, float duration, float startFreq, float endFreq, float amp)
        {
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            float phase = 0f;
            uint rng = 445566u;
            float prev = 0f;

            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float freq = Mathf.Lerp(startFreq, endFreq, Mathf.Sqrt(u));
                phase += 2f * Mathf.PI * freq / SampleRate;
                rng = rng * 1664525u + 1013904223u;
                float n = ((rng & 0xFFFFu) / 32768f) - 1f;
                prev = prev * 0.65f + n * 0.35f;
                float env = Mathf.Pow(1f - u, 1.8f);
                data[i] = (Mathf.Sin(phase) * 0.5f + prev * 0.6f) * env * amp;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
