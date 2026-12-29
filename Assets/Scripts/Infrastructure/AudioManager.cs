using System;
using UnityEngine;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Infrastructure
{
    /// <summary>
    /// Phần tử kênh âm thanh SFX dùng trong ObjectPool&lt;PooledAudioChannel&gt; để tái sử dụng AudioSource thời gian thực (0 GC Alloc).
    /// </summary>
    public sealed class PooledAudioChannel : MonoBehaviour
    {
        private AudioSource _source;
        private float _remainingTime;
        private Action<PooledAudioChannel> _onCompleted;

        public void EnsureConfigured()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null) _source = gameObject.AddComponent<AudioSource>();
            _source.spatialBlend = 0f;
            _source.panStereo = 0f;
            _source.loop = false;
            _source.playOnAwake = false;
            _source.ignoreListenerPause = true;
        }

        public void PlayClip(AudioClip clip, float volume, float pitch, Action<PooledAudioChannel> onCompleted)
        {
            EnsureConfigured();
            _onCompleted = onCompleted;
            _source.clip = clip;
            _source.volume = volume;
            _source.pitch = pitch;
            _remainingTime = clip != null ? Mathf.Max(0.08f, clip.length / Mathf.Max(0.5f, pitch)) + 0.03f : 0.05f;
            _source.Play();
        }

        private void Update()
        {
            _remainingTime -= Time.unscaledDeltaTime;
            if (_remainingTime <= 0f)
            {
                if (_source != null) _source.Stop();
                _onCompleted?.Invoke(this);
            }
        }
    }

    /// <summary>
    /// Quản lý Âm thanh 2D cài đặt IAudioService (DIP) kết hợp ObjectPool&lt;PooledAudioChannel&gt; cho hiệu ứng SFX đa kênh thời gian thực.
    /// </summary>
    public class AudioManager : MonoBehaviour, IAudioService
    {
        public static AudioManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance()
        {
            Instance = null;
        }

        [Header("Audio Sources")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("Audio Clips (BGM + 14 SFX)")]
        [SerializeField] private AudioClip bgmClip;
        [SerializeField] private AudioClip kickSfx;
        [SerializeField] private AudioClip passSfx;
        [SerializeField] private AudioClip collisionSfx;
        [SerializeField] private AudioClip postClangSfx;
        [SerializeField] private AudioClip bumperBounceSfx;
        [SerializeField] private AudioClip skillSfx;
        [SerializeField] private AudioClip goalWhistleSfx;
        [SerializeField] private AudioClip crowdCheerSfx;
        [SerializeField] private AudioClip kickoffWhistleSfx;
        [SerializeField] private AudioClip countdownBeepSfx;
        [SerializeField] private AudioClip victoryFanfareSfx;
        [SerializeField] private AudioClip defeatToneSfx;
        [SerializeField] private AudioClip lanNotifySfx;
        [SerializeField] private AudioClip uiClickSfx;

        private ISaveStorage _storage;
        private ObjectPool<PooledAudioChannel> _sfxChannelPool;
        private PooledAudioChannel _channelTemplate;
        private float _lastCollisionSfxTime = -10f;
        private float _lastPostSfxTime = -10f;
        private float _lastBumperSfxTime = -10f;
        private bool _initialized;

        public AudioConfigData Config { get; private set; }
        public int PooledChannelCapacity => 12;

        public static AudioManager EnsureInstance(ISaveStorage injectedStorage = null)
        {
            if (Instance != null)
            {
                if (injectedStorage != null) Instance.ConfigureStorage(injectedStorage);
                return Instance;
            }

            var existing = FindAnyObjectByType<AudioManager>();
            if (existing != null)
            {
                Instance = existing;
                if (injectedStorage != null) existing.ConfigureStorage(injectedStorage);
                existing.InitializeIfNeeded();
                return existing;
            }

            var go = new GameObject("AudioManager_Auto");
            var mgr = go.AddComponent<AudioManager>();
            Instance = mgr;
            if (injectedStorage != null) mgr.ConfigureStorage(injectedStorage);
            mgr.InitializeIfNeeded();
            return mgr;
        }

        public void ConfigureStorage(ISaveStorage storage)
        {
            if (storage == null) return;
            _storage = storage;
            if (_initialized)
            {
                Config = _storage.LoadAudioConfig();
                NormalizeLegacySilentConfig();
                ApplyVolumes();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeIfNeeded();
        }

        private void OnDestroy()
        {
            _sfxChannelPool?.ReleaseAll();
            if (Instance == this) Instance = null;
        }

        private void InitializeIfNeeded()
        {
            if (_initialized) return;
            _initialized = true;

            transform.position = Vector3.zero;
            AudioListener.volume = 1f;
            AudioListener.pause = false;

            AudioListener listener = FindAnyObjectByType<AudioListener>();
            if (listener == null)
            {
                Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
                if (cam != null) listener = cam.gameObject.AddComponent<AudioListener>();
            }
            else if (!listener.enabled)
            {
                listener.enabled = true;
            }

            if (bgmSource == null) bgmSource = gameObject.AddComponent<AudioSource>();
            if (sfxSource == null || sfxSource == bgmSource) sfxSource = gameObject.AddComponent<AudioSource>();

            Configure2DSource(bgmSource, loop: true);
            Configure2DSource(sfxSource, loop: false);
            InitializeSfxPool();

            if (bgmClip == null) bgmClip = Resources.Load<AudioClip>("Audio/bgm_disco_football");
            if (kickSfx == null) kickSfx = Resources.Load<AudioClip>("Audio/sfx_kick");
            if (passSfx == null) passSfx = Resources.Load<AudioClip>("Audio/sfx_pass");
            if (collisionSfx == null) collisionSfx = Resources.Load<AudioClip>("Audio/sfx_collision");
            if (postClangSfx == null) postClangSfx = Resources.Load<AudioClip>("Audio/sfx_post_clang");
            if (bumperBounceSfx == null) bumperBounceSfx = Resources.Load<AudioClip>("Audio/sfx_bumper_bounce");
            if (skillSfx == null) skillSfx = Resources.Load<AudioClip>("Audio/sfx_skill");
            if (goalWhistleSfx == null) goalWhistleSfx = Resources.Load<AudioClip>("Audio/sfx_goal_whistle");
            if (crowdCheerSfx == null) crowdCheerSfx = Resources.Load<AudioClip>("Audio/sfx_crowd_cheer");
            if (kickoffWhistleSfx == null) kickoffWhistleSfx = Resources.Load<AudioClip>("Audio/sfx_kickoff_whistle");
            if (countdownBeepSfx == null) countdownBeepSfx = Resources.Load<AudioClip>("Audio/sfx_countdown_beep");
            if (victoryFanfareSfx == null) victoryFanfareSfx = Resources.Load<AudioClip>("Audio/sfx_victory_fanfare");
            if (defeatToneSfx == null) defeatToneSfx = Resources.Load<AudioClip>("Audio/sfx_defeat_tone");
            if (lanNotifySfx == null) lanNotifySfx = Resources.Load<AudioClip>("Audio/sfx_lan_notify");
            if (uiClickSfx == null) uiClickSfx = Resources.Load<AudioClip>("Audio/sfx_ui_click");

            PreloadClip(bgmClip);
            PreloadClip(kickSfx);
            PreloadClip(passSfx);
            PreloadClip(collisionSfx);
            PreloadClip(postClangSfx);
            PreloadClip(bumperBounceSfx);
            PreloadClip(skillSfx);
            PreloadClip(goalWhistleSfx);
            PreloadClip(crowdCheerSfx);
            PreloadClip(kickoffWhistleSfx);
            PreloadClip(countdownBeepSfx);
            PreloadClip(victoryFanfareSfx);
            PreloadClip(defeatToneSfx);
            PreloadClip(lanNotifySfx);
            PreloadClip(uiClickSfx);

            if (_storage == null) _storage = new JsonSaveStorage();
            Config = _storage.LoadAudioConfig();
            NormalizeLegacySilentConfig();

            ApplyVolumes();
            StartBgmIfReady();
        }

        private void InitializeSfxPool()
        {
            if (_sfxChannelPool != null) return;
            var tplGo = new GameObject("Tpl_PooledSfxChannel");
            tplGo.transform.SetParent(transform, false);
            _channelTemplate = tplGo.AddComponent<PooledAudioChannel>();
            _channelTemplate.EnsureConfigured();
            tplGo.SetActive(false);

            _sfxChannelPool = new ObjectPool<PooledAudioChannel>(_channelTemplate, PooledChannelCapacity, transform);
        }

        private void NormalizeLegacySilentConfig()
        {
            if (Config == null) Config = new AudioConfigData();
            if (Config.bgmVolume <= 0.02f && Config.sfxVolume <= 0.02f && !Config.isMuted)
            {
                Config.bgmVolume = 0.65f;
                Config.sfxVolume = 0.85f;
                _storage?.SaveAudioConfig(Config);
            }
        }

        private static void Configure2DSource(AudioSource src, bool loop)
        {
            if (src == null) return;
            src.spatialBlend = 0f;
            src.panStereo = 0f;
            src.pitch = 1f;
            src.loop = loop;
            src.playOnAwake = false;
            src.mute = false;
            src.ignoreListenerPause = true;
        }

        private static void PreloadClip(AudioClip clip)
        {
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
        }

        public void StartBgmIfReady()
        {
            InitializeIfNeeded();
            if (bgmSource == null || bgmClip == null) return;
            if (bgmSource.clip != bgmClip) bgmSource.clip = bgmClip;
            bgmSource.loop = true;
            if (!bgmSource.isPlaying) bgmSource.Play();
        }

        public void SetBgmVolume(float value)
        {
            InitializeIfNeeded();
            Config.bgmVolume = Mathf.Clamp01(value);
            ApplyVolumes();
            _storage?.SaveAudioConfig(Config);
        }

        public void SetSfxVolume(float value)
        {
            InitializeIfNeeded();
            Config.sfxVolume = Mathf.Clamp01(value);
            ApplyVolumes();
            _storage?.SaveAudioConfig(Config);
        }

        public void ToggleMute()
        {
            InitializeIfNeeded();
            Config.isMuted = !Config.isMuted;
            ApplyVolumes();
            _storage?.SaveAudioConfig(Config);
        }

        private void ApplyVolumes()
        {
            float mult = Config.isMuted ? 0f : 1f;
            if (bgmSource != null) bgmSource.volume = Config.bgmVolume * mult;
            if (sfxSource != null) sfxSource.volume = Config.sfxVolume * mult;
        }

        public void PlayKick() => PlayPooledSfx(kickSfx, 1.0f, 1.0f);
        public void PlayPass() => PlayPooledSfx(passSfx != null ? passSfx : kickSfx, 0.82f, UnityEngine.Random.Range(0.96f, 1.06f));
        public void PlaySkill() => PlayPooledSfx(skillSfx != null ? skillSfx : kickSfx, 0.95f, 1.06f);
        public void PlayGoalWhistle() => PlayPooledSfx(goalWhistleSfx, 1.0f, 1.0f);
        public void PlayUiClick() => PlayPooledSfx(uiClickSfx != null ? uiClickSfx : collisionSfx, 0.70f, 1.0f);
        public void PlayCrowdCheer() => PlayPooledSfx(crowdCheerSfx, 0.88f, 1.0f);
        public void PlayKickoffWhistle() => PlayPooledSfx(kickoffWhistleSfx != null ? kickoffWhistleSfx : goalWhistleSfx, 0.92f, 1.02f);
        public void PlayCountdownBeep() => PlayPooledSfx(countdownBeepSfx != null ? countdownBeepSfx : uiClickSfx, 0.85f, 1.0f);
        public void PlayVictoryFanfare() => PlayPooledSfx(victoryFanfareSfx, 0.95f, 1.0f);
        public void PlayDefeatTone() => PlayPooledSfx(defeatToneSfx, 0.85f, 1.0f);
        public void PlayLanNotify() => PlayPooledSfx(lanNotifySfx != null ? lanNotifySfx : uiClickSfx, 0.82f, 1.0f);

        public void PlayCollision()
        {
            if (Time.unscaledTime - _lastCollisionSfxTime < 0.07f) return;
            _lastCollisionSfxTime = Time.unscaledTime;
            PlayPooledSfx(collisionSfx, 0.75f, 0.98f);
        }

        public void PlayPostClang()
        {
            if (Time.unscaledTime - _lastPostSfxTime < 0.14f) return;
            _lastPostSfxTime = Time.unscaledTime;
            PlayPooledSfx(postClangSfx != null ? postClangSfx : collisionSfx, 0.95f, UnityEngine.Random.Range(0.96f, 1.04f));
        }

        public void PlayBumperBounce()
        {
            if (Time.unscaledTime - _lastBumperSfxTime < 0.09f) return;
            _lastBumperSfxTime = Time.unscaledTime;
            PlayPooledSfx(bumperBounceSfx != null ? bumperBounceSfx : collisionSfx, 0.90f, UnityEngine.Random.Range(0.94f, 1.12f));
        }

        private void PlayPooledSfx(AudioClip clip, float scale, float pitch)
        {
            InitializeIfNeeded();
            if (Config.isMuted || clip == null) return;

            float vol = Mathf.Clamp01(Config.sfxVolume * scale);
            if (_sfxChannelPool != null)
            {
                PooledAudioChannel ch = _sfxChannelPool.Get(Vector3.zero, Quaternion.identity);
                ch.PlayClip(clip, vol, pitch, completed => _sfxChannelPool.Release(completed));
            }
            else if (sfxSource != null)
            {
                sfxSource.PlayOneShot(clip, vol);
            }
        }
    }
}
