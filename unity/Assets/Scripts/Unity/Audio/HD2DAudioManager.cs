using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Harken;
using Harken.Unity;
using UnityEngine;

namespace RainbowEngine.Unity.Audio
{
    /// <summary>
    /// Formal HD-2D Audio Manager powered by XD's Harken Audio Engine (com.harken.core 0.10.0).
    /// - Drives all 21 symphonic Rainbow Castle BGM tracks (16 authentic scenes + 4 biome normal battles + Game Over elegy) with smooth crossfading.
    /// - Preloads all 15 HD-2D JRPG SFX packs (UI / Footsteps / Combat / Magic) for zero-latency playback.
    /// - Supports Harken Studio live profiler connection & PlayerPrefs volume/mute persistence.
    /// </summary>
    public sealed class HD2DAudioManager : MonoBehaviour
    {
        public const string PrefMasterVolume = "RainbowCastle.Audio.MasterVolume";
        public const string PrefBgmVolume    = "RainbowCastle.Audio.BgmVolume";
        public const string PrefSfxVolume    = "RainbowCastle.Audio.SfxVolume";
        public const string PrefMuted        = "RainbowCastle.Audio.Muted";

        // Stable Harken Project Bus GUIDs (audio/RainbowCastleAudio/Busses/*.vp)
        public static readonly Guid HarkenBgmBusGuid = new Guid("96685572-05c4-4e4c-af71-aeb3cd3a2ca0");
        public static readonly Guid HarkenSfxBusGuid = new Guid("6f29f189-f8c6-498c-af88-b30a5f990944");
        public static readonly Guid HarkenUiBusGuid  = new Guid("deb6018d-90a9-40a1-8c0c-b4a9938c45bb");
        private static readonly VnObjectId HarkenBgmBusId = VnObjectId.FromGuid(HarkenBgmBusGuid);
        private static readonly VnObjectId HarkenSfxBusId = VnObjectId.FromGuid(HarkenSfxBusGuid);
        private static readonly VnObjectId HarkenUiBusId  = VnObjectId.FromGuid(HarkenUiBusGuid);
        private const float BgmBusBaseDb = -2.2f; // Matched to CinemaBgmBaseVolume (0.78 linear = -2.16 dB)
        private const float SfxBusBaseDb = 0.0f;
        private const float UiBusBaseDb  = -1.5f;

        private static readonly HashSet<int> ValidBgmTracks = new HashSet<int>
        {
            0, 1, 2, 3, 4, 5, 7, 8, 10, 11, 12, 13, 15, 16, 17, 18,
            20, 21, 22, 23, 24
        };

        private static readonly string[] PreloadSfxActions =
        {
            "Play_SFX_UI_Cursor",
            "Play_SFX_UI_Confirm",
            "Play_SFX_UI_Cancel",
            "Play_SFX_Dialog_Blip",
            "Play_SFX_Shop_Coin",
            "Play_SFX_Equip_Clink",
            "Play_SFX_Save_Chime",
            "Play_SFX_Footstep",
            "Play_SFX_Chest_Open",
            "Play_SFX_Portal_Warp",
            "Play_SFX_Level_Up",
            "Play_SFX_Revive_Awaken",
            "Play_SFX_Battle_Encounter",
            "Play_SFX_Battle_Slash",
            "Play_SFX_Battle_Crit",
            "Play_SFX_Battle_Hit",
            "Play_SFX_Magic_Fire",
            "Play_SFX_Magic_Wind",
            "Play_SFX_Magic_Thunder",
            "Play_SFX_Magic_Explode",
            "Play_SFX_Magic_Heal",
        };

        public static IReadOnlyList<string> AllPreloadSfxActions => PreloadSfxActions;

        public static HD2DAudioManager Instance { get; private set; }
        /// <summary>Notifies deterministic video recorders whenever a BGM or SFX action is triggered (kind="bgm"|"sfx", actionName).</summary>
        public static event Action<string, string> OnAudioActionPlayed;

        public bool IsHarkenReady => _harken != null && _harken.IsReady;
        public int CurrentBgmTrackId => _currentBgmTrackId;
        public int FieldBgmTrackId => _fieldBgmTrackId;
        public float MasterVolume => _masterVolume;
        public float BgmVolume => _bgmVolume;
        public float SfxVolume => _sfxVolume;
        public bool IsMuted => _isMuted;
        public string LastPlayedAction => _lastPlayedAction;
        public int SfxPlayedCount => _sfxPlayedCount;

        private HarkenAudioSystem _harken;
        private ActionPreparation _sfxPreload;
        private ActionFiring _activeBgmFiring;
        private int _currentBgmTrackId = -1;
        private int _fieldBgmTrackId = 4; // Default SC1003 Rainbow Castle theme
        private int _pendingBgmTrackId = -1;
        private bool _pendingIsFieldBgm = true;
        private float _masterVolume = 0.85f;
        private float _bgmVolume = 0.85f;
        private float _sfxVolume = 0.90f;
        private bool _isMuted;
        private float _lastFootstepTime = -10f;
        private string _lastPlayedAction = string.Empty;
        private int _sfxPlayedCount;

        // Native Unity Cinema Audio Bus (Suno V6 orchestral BGM overrides & ElevenLabs cinematic SFX)
        private const string CinemaResourcePrefix = "Audio/OpeningCinema/";
        private readonly Dictionary<string, AudioClip> _cinemaClipCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private AudioSource _cinemaBgmSource;
        private AudioSource _cinemaSfxSource;
        private float _cinemaBgmFadeGain = 1f;
        private float _cinemaBgmFadeTarget = 1f;
        private float _cinemaBgmFadeSpeed = 4f;
        private const float CinemaBgmBaseVolume = 0.78f;

        public static HD2DAudioManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<HD2DAudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = new GameObject("HD2D_HarkenAudioManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<HD2DAudioManager>();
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
            DontDestroyOnLoad(gameObject);

            _masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVolume, 0.85f));
            _bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefBgmVolume, 0.85f));
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVolume, 0.90f));
            _isMuted = PlayerPrefs.GetInt(PrefMuted, 0) != 0;

            EnsureCinemaAudioSources();
            InitializeHarken();
        }

        private void EnsureCinemaAudioSources()
        {
            if (_cinemaBgmSource == null)
            {
                _cinemaBgmSource = gameObject.AddComponent<AudioSource>();
                _cinemaBgmSource.playOnAwake = false;
                _cinemaBgmSource.spatialBlend = 0f;
                _cinemaBgmSource.loop = true;
            }
            if (_cinemaSfxSource == null)
            {
                _cinemaSfxSource = gameObject.AddComponent<AudioSource>();
                _cinemaSfxSource.playOnAwake = false;
                _cinemaSfxSource.spatialBlend = 0f;
                _cinemaSfxSource.loop = false;
            }
            ApplyCinemaSourceVolumes();
        }

        private void Update()
        {
            if (_cinemaBgmSource == null) return;
            if (!Mathf.Approximately(_cinemaBgmFadeGain, _cinemaBgmFadeTarget))
            {
                float dt = Time.unscaledDeltaTime;
                if (dt <= 0f) dt = 1f / 60f;
                _cinemaBgmFadeGain = Mathf.MoveTowards(_cinemaBgmFadeGain, _cinemaBgmFadeTarget, dt * _cinemaBgmFadeSpeed);
                ApplyCinemaSourceVolumes();
                if (_cinemaBgmFadeTarget <= 0.001f && _cinemaBgmFadeGain <= 0.001f && _cinemaBgmSource.isPlaying)
                {
                    _cinemaBgmSource.Stop();
                }
            }
        }

        private void ApplyCinemaSourceVolumes()
        {
            float master = _isMuted ? 0f : _masterVolume;
            if (_cinemaBgmSource != null)
            {
                _cinemaBgmSource.volume = master * _bgmVolume * CinemaBgmBaseVolume * _cinemaBgmFadeGain;
            }
            if (_cinemaSfxSource != null)
            {
                _cinemaSfxSource.volume = master * _sfxVolume;
            }
        }

        private AudioClip TryLoadCinemaClip(string clipKey)
        {
            if (string.IsNullOrEmpty(clipKey)) return null;
            if (_cinemaClipCache.TryGetValue(clipKey, out var cached)) return cached;
            var loaded = Resources.Load<AudioClip>(CinemaResourcePrefix + clipKey);
            _cinemaClipCache[clipKey] = loaded;
            return loaded;
        }

        private void OnDestroy()
        {
            if (_harken != null)
            {
                _harken.BecameReady -= HandleHarkenReady;
            }
            if (_activeBgmFiring.IsValid)
            {
                _activeBgmFiring.Stop(100);
                _activeBgmFiring = default;
            }
            if (_sfxPreload != null)
            {
                _sfxPreload.Release();
                _sfxPreload = null;
            }
            if (Instance == this) Instance = null;
        }

        private void InitializeHarken()
        {
            _harken = HarkenAudioSystem.Instance;
            if (_harken == null)
            {
                _harken = FindFirstObjectByType<HarkenAudioSystem>();
            }
            if (_harken == null)
            {
                // Configure platform (Windows / macOS) cleanly on a root GameObject before Awake runs
                var hostGo = new GameObject("HarkenAudioSystem");
                hostGo.SetActive(false);
                _harken = hostGo.AddComponent<HarkenAudioSystem>();
                string platform = HarkenAudioSystem.CurrentPackBasePlatform();
                if (!string.IsNullOrEmpty(platform))
                {
                    _harken.ConfigurePlatformBeforeStartup(platform);
                }
                hostGo.SetActive(true);
            }

            _harken.BecameReady += HandleHarkenReady;
            if (_harken.IsReady)
            {
                HandleHarkenReady(_harken);
            }
        }

        private void HandleHarkenReady(HarkenAudioSystem system)
        {
            ApplyMasterVolume();

            // Preload all 15 SFX packs so combat & UI hits have zero cold I/O delay
            if (system.Session != null && system.Session.IsActive && _sfxPreload == null)
            {
                var prepRes = system.Session.PrepareActions(PreloadSfxActions, system.Session.ProjectId, out _sfxPreload);
                if (prepRes != VnResult.VN_OK)
                {
                    Debug.LogWarning($"[HD2DAudioManager] Harken SFX preload returned {prepRes}");
                }
            }

            if (_pendingBgmTrackId >= 0)
            {
                int track = _pendingBgmTrackId;
                bool isField = _pendingIsFieldBgm;
                _pendingBgmTrackId = -1;
                PlayBgmInternal(track, isField, 250);
            }
        }

        public void SetMasterVolume(float volume)
        {
            _masterVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefMasterVolume, _masterVolume);
            PlayerPrefs.Save();
            ApplyMasterVolume();
        }

        public void SetBgmVolume(float volume)
        {
            _bgmVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefBgmVolume, _bgmVolume);
            PlayerPrefs.Save();
            ApplyMasterVolume();
        }

        public void SetSfxVolume(float volume)
        {
            _sfxVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefSfxVolume, _sfxVolume);
            PlayerPrefs.Save();
            ApplyMasterVolume();
        }

        public void SetMuted(bool muted)
        {
            _isMuted = muted;
            PlayerPrefs.SetInt(PrefMuted, _isMuted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMasterVolume();
        }

        public bool ToggleMute()
        {
            SetMuted(!_isMuted);
            return _isMuted;
        }

        private static float LinearVolumeToBusDb(float linear01, float baselineDb)
        {
            float clamped = Mathf.Clamp01(linear01);
            if (clamped <= 0.0001f) return -960f;
            return baselineDb + 20f * Mathf.Log10(clamped);
        }

        private void ApplyMasterVolume()
        {
            ApplyCinemaSourceVolumes();
            if (!IsHarkenReady) return;
            _harken.SetMasterVolume(_isMuted ? 0f : _masterVolume);
            HarkenEngine.SetBusOutputVolume(HarkenBgmBusId, LinearVolumeToBusDb(_bgmVolume, BgmBusBaseDb), 40);
            HarkenEngine.SetBusOutputVolume(HarkenSfxBusId, LinearVolumeToBusDb(_sfxVolume, SfxBusBaseDb), 40);
            HarkenEngine.SetBusOutputVolume(HarkenUiBusId, LinearVolumeToBusDb(_sfxVolume, UiBusBaseDb), 40);
        }

        /// <summary>
        /// Parses original script sound references like "4.mid", "12.mid", or "4" and plays the BGM.
        /// </summary>
        public void PlayBgmFromFile(string soundFile, uint fadeMs = 450)
        {
            if (string.IsNullOrWhiteSpace(soundFile)) return;
            var m = Regex.Match(soundFile, @"(\d+)");
            if (!m.Success || !int.TryParse(m.Groups[1].Value, out int trackId)) return;
            PlayFieldBgm(trackId, fadeMs);
        }

        public void PlayFieldBgm(int trackId, uint fadeMs = 450)
        {
            if (!ValidBgmTracks.Contains(trackId)) return;
            _fieldBgmTrackId = trackId;
            PlayBgmInternal(trackId, true, fadeMs);
        }

        /// <summary>
        /// Resolves the symphonic battle BGM track ID for a given battle type and 3D arena biome:
        /// - Boss/Forced battles always use bgm_1 (Boss Battle).
        /// - Normal battles adapt to the 3D arena biome:
        ///   bgId 8 (Mist Forest) -> bgm_20, bgId 2 (Crystal Cavern) -> bgm_21,
        ///   bgId 3 (Castle/Tower) -> bgm_22, bgId 6/7 (Ancient Temple / Dark Altar) -> bgm_23,
        ///   bgId 1 (Meadow Plains) & fallback -> bgm_2.
        /// </summary>
        public static int ResolveBattleBgmTrackId(bool isBossBattle, int biomeBgId = 1)
        {
            if (isBossBattle) return 1;
            switch (biomeBgId)
            {
                case 8: return 20; // Misty Forest Battle
                case 2: return 21; // Crystal Cavern Battle
                case 3: return 22; // Castle / Tower Battle
                case 6:
                case 7: return 23; // Ancient Temple / Dark Altar Battle
                default: return 2; // Meadow Plains Battle (authentic 2.mid)
            }
        }

        public void PlayBattleBgm(bool isBossBattle, int biomeBgId = 1)
        {
            int trackId = ResolveBattleBgmTrackId(isBossBattle, biomeBgId);
            PlayBgmInternal(trackId, false, 220);
        }

        public void PlayVictoryFanfare()
        {
            // Authentic Rainbow Castle 1: 3.mid = Victory Fanfare (one-shot)
            PlayBgmInternal(3, false, 180);
        }

        public void PlayGameOverBgm(uint fadeMs = 550)
        {
            // Symphonic Game Over Elegy (solo cello & piano lament, loops softly on defeat overlay)
            PlayBgmInternal(24, false, fadeMs);
        }

        public void RestoreFieldBgm(uint fadeMs = 450)
        {
            if (ValidBgmTracks.Contains(_fieldBgmTrackId))
            {
                PlayBgmInternal(_fieldBgmTrackId, true, fadeMs);
            }
        }

        public void StopBgm(uint fadeMs = 350)
        {
            if (_activeBgmFiring.IsValid)
            {
                _activeBgmFiring.Stop(fadeMs);
                _activeBgmFiring = default;
            }
            if (_cinemaBgmSource != null && _cinemaBgmSource.isPlaying)
            {
                if (fadeMs > 0)
                {
                    _cinemaBgmFadeTarget = 0f;
                    _cinemaBgmFadeSpeed = 1000f / Mathf.Max(80f, fadeMs);
                }
                else
                {
                    _cinemaBgmFadeGain = 0f;
                    _cinemaBgmFadeTarget = 0f;
                    _cinemaBgmSource.Stop();
                }
            }
            _currentBgmTrackId = -1;
        }

        private void PlayBgmInternal(int trackId, bool recordAsField, uint fadeMs)
        {
            if (!ValidBgmTracks.Contains(trackId)) return;
            if (recordAsField) _fieldBgmTrackId = trackId;

            string actionName = $"Play_BGM_{trackId}";
            EnsureCinemaAudioSources();
            var cinemaBgm = TryLoadCinemaClip($"bgm_{trackId}");
            if (cinemaBgm != null && _cinemaBgmSource != null)
            {
                if (_currentBgmTrackId == trackId && _cinemaBgmSource.isPlaying && _cinemaBgmSource.clip == cinemaBgm && _cinemaBgmFadeTarget > 0.5f)
                {
                    return;
                }
                if (_activeBgmFiring.IsValid)
                {
                    _activeBgmFiring.Stop(fadeMs);
                    _activeBgmFiring = default;
                }
                _pendingBgmTrackId = -1;
                _cinemaBgmSource.Stop();
                _cinemaBgmSource.clip = cinemaBgm;
                _cinemaBgmSource.loop = (trackId != 3);
                _cinemaBgmFadeGain = fadeMs > 0 ? 0.05f : 1f;
                _cinemaBgmFadeTarget = 1f;
                _cinemaBgmFadeSpeed = fadeMs > 0 ? (1000f / Mathf.Max(80f, fadeMs)) : 100f;
                ApplyCinemaSourceVolumes();
                _cinemaBgmSource.Play();
                _currentBgmTrackId = trackId;
                _lastPlayedAction = actionName;
                OnAudioActionPlayed?.Invoke("bgm", actionName);
                return;
            }

            if (_cinemaBgmSource != null && _cinemaBgmSource.isPlaying)
            {
                if (fadeMs > 0)
                {
                    _cinemaBgmFadeTarget = 0f;
                    _cinemaBgmFadeSpeed = 1000f / Mathf.Max(80f, fadeMs);
                }
                else
                {
                    _cinemaBgmFadeGain = 0f;
                    _cinemaBgmFadeTarget = 0f;
                    _cinemaBgmSource.Stop();
                }
            }

            if (!IsHarkenReady)
            {
                _pendingBgmTrackId = trackId;
                _pendingIsFieldBgm = recordAsField;
                return;
            }

            if (_currentBgmTrackId == trackId && _activeBgmFiring.IsValid)
            {
                return;
            }

            if (_activeBgmFiring.IsValid)
            {
                _activeBgmFiring.Stop(fadeMs);
                _activeBgmFiring = default;
            }

            string projectId = _harken.Session?.ProjectId;
            var res = _harken.PlayAction(actionName, projectId, out ActionFiring firing);
            if (res == VnResult.VN_OK)
            {
                _activeBgmFiring = firing;
                _currentBgmTrackId = trackId;
                _lastPlayedAction = actionName;
                OnAudioActionPlayed?.Invoke("bgm", actionName);
            }
            else
            {
                Debug.LogWarning($"[HD2DAudioManager] Harken PlayAction({actionName}) failed: {res} ({_harken.LastStartupError})");
            }
        }

        public void PlaySfx(string actionName)
        {
            if (string.IsNullOrEmpty(actionName)) return;

            if (actionName.StartsWith("Play_SFX_", StringComparison.OrdinalIgnoreCase))
            {
                string clipKey = "sfx_" + actionName.Substring("Play_SFX_".Length).ToLowerInvariant();
                var cinemaSfx = TryLoadCinemaClip(clipKey);
                if (cinemaSfx != null)
                {
                    EnsureCinemaAudioSources();
                    if (_cinemaSfxSource != null)
                    {
                        float gain = clipKey.Contains("waterfall") ? 0.42f
                            : (clipKey.Contains("thunder") || clipKey.Contains("explode") ? 0.96f : 0.84f);
                        _cinemaSfxSource.PlayOneShot(cinemaSfx, gain);
                    }
                    _lastPlayedAction = actionName;
                    _sfxPlayedCount++;
                    OnAudioActionPlayed?.Invoke("sfx", actionName);
                    return;
                }
            }

            if (!IsHarkenReady) return;
            var res = _harken.PlayAction(actionName, _harken.Session?.ProjectId, out _);
            if (res == VnResult.VN_OK)
            {
                _lastPlayedAction = actionName;
                _sfxPlayedCount++;
                OnAudioActionPlayed?.Invoke("sfx", actionName);
            }
        }

        public void PlayUiCursor() => PlaySfx("Play_SFX_UI_Cursor");
        public void PlayUiConfirm() => PlaySfx("Play_SFX_UI_Confirm");
        public void PlayUiCancel() => PlaySfx("Play_SFX_UI_Cancel");
        public void PlayDialogBlip() => PlaySfx("Play_SFX_Dialog_Blip");
        public void PlayShopCoin() => PlaySfx("Play_SFX_Shop_Coin");
        public void PlayEquipClink() => PlaySfx("Play_SFX_Equip_Clink");
        public void PlaySaveChime() => PlaySfx("Play_SFX_Save_Chime");
        public void PlayChestOpen() => PlaySfx("Play_SFX_Chest_Open");
        public void PlayPortalWarp() => PlaySfx("Play_SFX_Portal_Warp");
        public void PlayLevelUp() => PlaySfx("Play_SFX_Level_Up");
        public void PlayReviveAwaken() => PlaySfx("Play_SFX_Revive_Awaken");
        public void PlayBattleEncounter() => PlaySfx("Play_SFX_Battle_Encounter");

        public void PlayFootstep()
        {
            if (Time.unscaledTime - _lastFootstepTime < 0.24f) return;
            _lastFootstepTime = Time.unscaledTime;
            PlaySfx("Play_SFX_Footstep");
        }

        private readonly Dictionary<string, AudioClip> _battleVfxSfxCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        private AudioClip TryLoadBattleVfxSfx(string vfxKey)
        {
            if (string.IsNullOrWhiteSpace(vfxKey)) return null;
            string cleanKey = vfxKey.Trim().ToLowerInvariant();
            if (_battleVfxSfxCache.TryGetValue(cleanKey, out var cached)) return cached;
            var clip = Resources.Load<AudioClip>($"Audio/BattleVfxSfx/sfx_vfx_{cleanKey}");
            _battleVfxSfxCache[cleanKey] = clip;
            return clip;
        }

        // A sound within an already announced action, never another skill event.
        internal void PlayImpactAccent(string key)
        {
            var clip = TryLoadBattleVfxSfx(key);
            if (clip == null) return;
            EnsureCinemaAudioSources();
            _cinemaSfxSource.PlayOneShot(clip, .94f);
        }

        public void PlaySkillSfx(string vfxKey, bool isCrit, bool isHeal, float bedGain = 1f, string bedKey = null)
        {
            string key = (vfxKey ?? string.Empty).Trim().ToLowerInvariant();

            // 1. Prioritize bespoke per-skill cinema impact SFX when available in Resources/Audio/BattleVfxSfx/
            // Keep the skill event key stable when the hit sounds are triggered separately.
            var bespokeClip = TryLoadBattleVfxSfx(bedKey ?? key);
            if (bespokeClip != null)
            {
                EnsureCinemaAudioSources();
                if (_cinemaSfxSource != null)
                {
                    _cinemaSfxSource.PlayOneShot(bespokeClip, bedGain * (isCrit ? 1.04f : 0.94f));
                }
                _lastPlayedAction = $"Play_SFX_VFX_{key}";
                _sfxPlayedCount++;
                OnAudioActionPlayed?.Invoke("sfx", _lastPlayedAction);
                return;
            }

            if (isHeal)
            {
                PlaySfx("Play_SFX_Magic_Heal");
                return;
            }

            if (key.Contains("fire") || key.Contains("flame") || key.Contains("burn"))
                PlaySfx("Play_SFX_Magic_Fire");
            else if (key.Contains("wind") || key.Contains("storm") || key.Contains("tornado"))
                PlaySfx("Play_SFX_Magic_Wind");
            else if (key.Contains("thunder") || key.Contains("lightning") || key.Contains("bolt"))
                PlaySfx("Play_SFX_Magic_Thunder");
            else if (key.Contains("explode") || key.Contains("blast") || key.Contains("meteor") || key.Contains("dark"))
                PlaySfx("Play_SFX_Magic_Explode");
            else if (key.Contains("heal") || key.Contains("cure") || key.Contains("holy") || key.Contains("buff"))
                PlaySfx("Play_SFX_Magic_Heal");
            else if (isCrit)
                PlaySfx("Play_SFX_Battle_Crit");
            else if (key.Contains("slash") || key.Contains("sword") || key.Contains("claw"))
                PlaySfx("Play_SFX_Battle_Slash");
            else
                PlaySfx("Play_SFX_Battle_Hit");
        }
    }
}
