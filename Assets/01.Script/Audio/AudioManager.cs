using UnityEngine;

namespace BeforeTheTide.Audio
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Optional External Clips (falls back to procedural audio if empty)")]
        [SerializeField] private AudioClip _wavesLoopClip;
        [SerializeField] private AudioClip _digClip;
        [SerializeField] private AudioClip _waterClip;
        [SerializeField] private AudioClip _buildClip;
        [SerializeField] private AudioClip _waveCrashClip;
        [SerializeField] private AudioClip _collapseClip;
        [SerializeField] private AudioClip _shellClip;
        [SerializeField] private AudioClip _uiClickClip;
        [SerializeField] private AudioClip _glassClip;

        private AudioSource _ambienceSource;
        private AudioSource _sfxSource;
        private float _musicVolume = 0.7f;
        private float _sfxVolume = 0.8f;
        private float _tideFactor = 0.35f;
        private bool _unlocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _ambienceSource = gameObject.AddComponent<AudioSource>();
            _ambienceSource.loop = true;
            _ambienceSource.playOnAwake = false;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;

            EnsureProceduralClips();
        }

        private void EnsureProceduralClips()
        {
            if (_wavesLoopClip == null) _wavesLoopClip = CreateWaveAmbienceClip();
            if (_digClip == null) _digClip = CreateNoiseBurstClip("ProcDig", 0.10f, 0.35f, 0.6f);
            if (_waterClip == null) _waterClip = CreateToneNoiseClip("ProcWater", 0.16f, 440f, 680f, 0.30f);
            if (_buildClip == null) _buildClip = CreateToneClip("ProcBuild", 0.12f, 220f, 150f, 0.40f);
            if (_waveCrashClip == null) _waveCrashClip = CreateNoiseBurstClip("ProcWaveCrash", 0.90f, 0.50f, 0.25f);
            if (_collapseClip == null) _collapseClip = CreateNoiseBurstClip("ProcCollapse", 0.38f, 0.38f, 0.4f);
            if (_shellClip == null) _shellClip = CreateToneClip("ProcShell", 0.18f, 780f, 1180f, 0.35f);
            if (_uiClickClip == null) _uiClickClip = CreateToneClip("ProcClick", 0.06f, 620f, 520f, 0.25f);
            if (_glassClip == null) _glassClip = CreateToneClip("ProcGlass", 0.25f, 1240f, 1760f, 0.30f);
        }

        public void UnlockAndStartAmbience()
        {
            if (_unlocked) return;
            _unlocked = true;
            if (_ambienceSource != null && _wavesLoopClip != null)
            {
                _ambienceSource.clip = _wavesLoopClip;
                _ambienceSource.volume = _musicVolume * _tideFactor;
                _ambienceSource.Play();
            }
        }

        public void SetVolumes(float music, float sfx)
        {
            _musicVolume = Mathf.Clamp01(music);
            _sfxVolume = Mathf.Clamp01(sfx);
            if (_ambienceSource != null)
                _ambienceSource.volume = _musicVolume * _tideFactor;
        }

        public void SetTideProgress(float progress01)
        {
            _tideFactor = Mathf.Lerp(0.35f, 0.78f, Mathf.Clamp01(progress01));
            if (_ambienceSource != null)
                _ambienceSource.volume = _musicVolume * _tideFactor;
        }

        public void PlayDig() => PlaySfx(_digClip, Random.Range(0.92f, 1.12f), 0.7f);
        public void PlayWater() => PlaySfx(_waterClip, Random.Range(0.95f, 1.1f), 0.7f);
        public void PlayBuild() => PlaySfx(_buildClip, Random.Range(0.9f, 1.08f), 0.85f);
        public void PlayWaveCrash(bool big) => PlaySfx(_waveCrashClip, big ? 0.75f : 0.95f, big ? 1.0f : 0.7f);
        public void PlayCollapse() => PlaySfx(_collapseClip, Random.Range(0.8f, 0.95f), 0.8f);
        public void PlayShell(int combo = 1) => PlaySfx(_shellClip, Mathf.Min(1.8f, 1f + (combo - 1) * 0.08f), 0.8f);
        public void PlayUiClick() => PlaySfx(_uiClickClip, 1f, 0.65f);
        public void PlayGlass() => PlaySfx(_glassClip, Random.Range(0.94f, 1.16f), 0.75f);

        private void PlaySfx(AudioClip clip, float pitch, float scale)
        {
            if (!_unlocked || _sfxSource == null || clip == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, _sfxVolume * scale);
        }

        private static AudioClip CreateWaveAmbienceClip()
        {
            int sr = 22050;
            int len = sr * 4;
            var data = new float[len];
            float smooth = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = 0.35f + 0.35f * Mathf.Sin(t * Mathf.PI * 0.5f) * Mathf.Sin(t * Mathf.PI * 0.5f);
                float white = (Random.value * 2f - 1f);
                smooth = Mathf.Lerp(smooth, white, 0.05f);
                data[i] = smooth * env * 0.65f;
            }
            var clip = AudioClip.Create("ProcWaves", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseBurstClip(string name, float dur, float amp, float lpAlpha)
        {
            int sr = 22050;
            int len = Mathf.Max(256, Mathf.RoundToInt(sr * dur));
            var data = new float[len];
            float smooth = 0f;
            for (int i = 0; i < len; i++)
            {
                float p = (float)i / len;
                float env = Mathf.Sin(p * Mathf.PI);
                float white = Random.value * 2f - 1f;
                smooth = Mathf.Lerp(smooth, white, lpAlpha);
                data[i] = smooth * env * amp;
            }
            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateToneClip(string name, float dur, float freqStart, float freqEnd, float amp)
        {
            int sr = 22050;
            int len = Mathf.Max(256, Mathf.RoundToInt(sr * dur));
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float p = (float)i / len;
                float freq = Mathf.Lerp(freqStart, freqEnd, p);
                phase += (2f * Mathf.PI * freq) / sr;
                float env = (1f - p) * (1f - p);
                data[i] = Mathf.Sin(phase) * env * amp;
            }
            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateToneNoiseClip(string name, float dur, float f0, float f1, float amp)
        {
            int sr = 22050;
            int len = Mathf.Max(256, Mathf.RoundToInt(sr * dur));
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float p = (float)i / len;
                phase += (2f * Mathf.PI * Mathf.Lerp(f0, f1, p)) / sr;
                float env = Mathf.Sin(p * Mathf.PI);
                float n = (Random.value * 2f - 1f) * 0.25f;
                data[i] = (Mathf.Sin(phase) * 0.75f + n) * env * amp;
            }
            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
