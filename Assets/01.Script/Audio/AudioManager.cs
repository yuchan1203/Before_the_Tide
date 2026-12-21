using BeforeTheTide.Data;
using UnityEngine;

namespace BeforeTheTide.Audio
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Kenney Catalog (optional)")]
        [SerializeField] private VisualAssetCatalogSO _catalog;

        private AudioSource _ambienceSource;
        private AudioSource _sfxSource;
        private AudioClip _wavesLoopClip;
        private AudioClip _waveCrashClip;
        private AudioClip _waterClip;
        private AudioClip _fallbackDigClip;
        private AudioClip _fallbackBuildClip;
        private AudioClip _fallbackCollapseClip;
        private AudioClip _fallbackShellClip;
        private AudioClip _fallbackUiClip;
        private AudioClip _fallbackGlassClip;

        private float _musicVolume = 0.7f;
        private float _sfxVolume = 0.8f;
        private float _tideFactor = 0.35f;
        private bool _unlocked;

        public void SetCatalog(VisualAssetCatalogSO catalog)
        {
            _catalog = catalog;
        }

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
            _wavesLoopClip = CreateWaveAmbienceClip();
            _waveCrashClip = CreateNoiseBurstClip("ProcWaveCrash", 0.90f, 0.50f, 0.25f);
            _waterClip = CreateToneNoiseClip("ProcWater", 0.16f, 440f, 680f, 0.30f);
            _fallbackDigClip = CreateNoiseBurstClip("ProcDig", 0.10f, 0.35f, 0.6f);
            _fallbackBuildClip = CreateToneClip("ProcBuild", 0.12f, 220f, 150f, 0.40f);
            _fallbackCollapseClip = CreateNoiseBurstClip("ProcCollapse", 0.38f, 0.38f, 0.4f);
            _fallbackShellClip = CreateToneClip("ProcShell", 0.18f, 780f, 1180f, 0.35f);
            _fallbackUiClip = CreateToneClip("ProcClick", 0.06f, 620f, 520f, 0.25f);
            _fallbackGlassClip = CreateToneClip("ProcGlass", 0.25f, 1240f, 1760f, 0.30f);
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
            _tideFactor = Mathf.Lerp(0.32f, 0.72f, Mathf.Clamp01(progress01));
            if (_ambienceSource != null)
                _ambienceSource.volume = _musicVolume * _tideFactor;
        }

        public void PlayDig() => PlayFrom(_catalog?.DigClips, _fallbackDigClip, Random.Range(0.92f, 1.15f), 0.65f);
        public void PlayWater() => PlaySfx(_waterClip, Random.Range(0.92f, 1.12f), 0.72f);
        public void PlayBuild() => PlayFrom(_catalog?.BuildClips, _fallbackBuildClip, Random.Range(0.92f, 1.10f), 0.80f);
        public void PlayHeavyBuild() => PlayFrom(_catalog?.HeavyBuildClips, _fallbackBuildClip, Random.Range(0.90f, 1.04f), 0.88f);
        public void PlayWaveCrash(bool big) => PlaySfx(_waveCrashClip, big ? 0.72f : 0.94f, big ? 1.0f : 0.68f);
        public void PlayCollapse() => PlayFrom(_catalog?.CollapseClips, _fallbackCollapseClip, Random.Range(0.82f, 0.98f), 0.82f);
        public void PlayShell(int combo = 1) => PlayFrom(_catalog?.ShellCoinClips, _fallbackShellClip, Mathf.Min(1.75f, 1f + (combo - 1) * 0.08f), 0.82f);
        public void PlayUiClick() => PlayFrom(_catalog?.UiClickClips, _fallbackUiClip, Random.Range(0.96f, 1.04f), 0.65f);
        public void PlayConfirm() => PlayFrom(_catalog?.ConfirmClips, _fallbackGlassClip, 1f, 0.85f);
        public void PlayError() => PlayFrom(_catalog?.ErrorClips, _fallbackUiClip, 0.75f, 0.65f);
        public void PlayGlass() => PlayFrom(_catalog?.GlassClinkClips, _fallbackGlassClip, Random.Range(0.94f, 1.16f), 0.82f);

        private void PlayFrom(AudioClip[] clips, AudioClip fallback, float pitch, float scale)
        {
            if (clips != null && clips.Length > 0)
            {
                var c = clips[Random.Range(0, clips.Length)];
                if (c != null) { PlaySfx(c, pitch, scale); return; }
            }
            PlaySfx(fallback, pitch, scale);
        }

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
                data[i] = smooth * env * 0.60f;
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
