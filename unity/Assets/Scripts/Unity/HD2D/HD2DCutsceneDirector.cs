using System;
using System.Collections;
using System.Collections.Generic;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.Scripting;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// 1:1 HD-2D Cutscene Choreography Director (Issue #16: ad.java + i.java):
    /// Executes dynamic cutscene sprites (csprite / dsprite), actor teleports (msprite),
    /// visibility toggles (show), 14-command serial walk paths (cserial / sserial),
    /// cinematic timing delays (delay), and camera targeting/panning (scenter / pcenter).
    /// All dynamic sprites automatically use HD2DSpriteSource (2x HD + seamless Retro toggle).
    /// </summary>
    public sealed class HD2DCutsceneDirector : MonoBehaviour
    {
        private sealed class CutsceneActorRef
        {
            public int Id;
            public int SpriteId;
            public GameObject Root;
            public HD2DBillboardSprite Billboard;
            public Vector2 TilePos;
            public Vector3 BasePos;
            public int Dir;
            public bool IsDynamic;
            public bool IsStatic1x1;
            public float ZLayerBias;
            public Vector3 PositionOffset;
            public float SpawnTime;
            public bool FadeOutOnMove;
            public float BaseAlpha = 1f;
            public float DriftSpeedX;
            public float BobAmpY;
            public float BobFreq;
            public float BobPhase;
            public Coroutine ActivePath;
        }

        private HD2DPlayerController _player;
        private HD2DCameraRig _cameraRig;
        private MapDef _map;
        private GameState _state;
        private Dictionary<int, GameObject> _sceneNpcs;
        private Transform _dynamicParent;

        private sealed class SC101EmoteBubble
        {
            public GameObject Root;
            public RectTransform Rect;
            public RawImage Image;
            public Transform Anchor;
            public HD2DBillboardSprite AnchorBillboard;
            public float AnchorHeadHeight;
            public Vector3 FallbackPos;
            public float PhaseOffset;
            public float CyclePeriod;
            public float ActiveDuration;
        }

        private sealed class SC101Butterfly
        {
            public Transform Root;
            public Vector3 Center;
            public float RadiusX;
            public float RadiusZ;
            public float BaseY;
            public float Speed;
            public float Phase;
            public float FlapSpeed;
            public float BaseScale;
        }

        private sealed class SC103SiegeFireInstance
        {
            public Transform Root;
            public Material BaseMat;
            public Material GlowMat;
            public float Fps;
            public float PhaseOffset;
            public int LastFrame = -1;
        }

        private readonly Dictionary<int, CutsceneActorRef> _dynamicSprites = new Dictionary<int, CutsceneActorRef>();
        private readonly Dictionary<int, Coroutine> _npcPathCoroutines = new Dictionary<int, Coroutine>();
        private readonly List<SC101EmoteBubble> _sc101Bubbles = new List<SC101EmoteBubble>();
        private readonly List<SC101Butterfly> _sc101Butterflies = new List<SC101Butterfly>();
        private readonly List<SC103SiegeFireInstance> _sc103SiegeFires = new List<SC103SiegeFireInstance>();
        private GameObject _sc101AtmosphereRoot;
        private GameObject _ch1FinaleVfxRoot;
        private sealed class Ch1FinaleCrystalOrb
        {
            public Transform Root;
            public Transform Flare;
            public Transform RuneRing;
            public Vector3 BasePos;
            public float Phase;
        }
        private readonly List<Ch1FinaleCrystalOrb> _ch1FinaleOrbs = new List<Ch1FinaleCrystalOrb>();
        private readonly List<GameObject> _ch1FinaleHiddenNpcs = new List<GameObject>();
        private readonly List<(MeshRenderer mr, Material origMat, Material cloneMat)> _ch1FinaleTintedPillars = new List<(MeshRenderer, Material, Material)>();
        private bool _ch1FinaleSavedLighting;
        private Light _ch1FinaleSunLight;
        private float _ch1FinaleOrigSunIntensity;
        private Color _ch1FinaleOrigSunColor;
        private Color _ch1FinaleOrigAmbientSky;
        private Color _ch1FinaleOrigAmbientEquator;
        private Color _ch1FinaleOrigAmbientGround;
        private bool _ch1FinaleSavedPlayerPos;
        private Vector3 _ch1FinaleOrigPlayerPos;
        private int _ch1FinaleOrigPlayerDir;
        private bool _ch1FinaleOrigPlayerOcclusion;
        private Canvas _sc101BubbleCanvas;
        private Canvas _montageFadeCanvas;
        private Image _montageFadeImage;
        private Coroutine _montageFadeCoroutine;
        private Coroutine _sc101NpcLifeCoroutine;
        private Coroutine _sc103SiegeRumbleCoroutine;
        private int _sc101MoveCount;
        private int _sc103FireSpawnCount;
        private int _sc104SerialCount;
        private int _sc102RainbowSpawnCount;
        private bool _sc102ShatterTriggered;
        private bool _sc100CloudWindSfxPlayed;
        private bool _sc103FireSfxPlayed;
        private ParticleSystem _sc102RainbowSparklesPs;
        private Material _sc102SkyBackdropMat;
        private Coroutine _sc102StormLightningCoroutine;
        private Coroutine _blockingCoroutine;
        private Coroutine _skyZoomCoroutine;
        private bool _fastForwardRequested;

        public bool IsBlockingCutscene => _blockingCoroutine != null;

        private void OnEnable()
        {
            Canvas.willRenderCanvases += SyncSC101BubblesOnCanvasRender;
        }

        private void OnDisable()
        {
            Canvas.willRenderCanvases -= SyncSC101BubblesOnCanvasRender;
        }

        public void Bind(
            HD2DPlayerController player,
            HD2DCameraRig cameraRig,
            MapDef map,
            GameState state,
            Dictionary<int, GameObject> sceneNpcs,
            Transform dynamicParent)
        {
            _player = player;
            _cameraRig = cameraRig;
            _map = map;
            _state = state;
            _sceneNpcs = sceneNpcs;
            _dynamicParent = dynamicParent;
            _sc101MoveCount = 0;
            _sc103FireSpawnCount = 0;
            _sc104SerialCount = 0;
            _sc102RainbowSpawnCount = 0;
            _sc102ShatterTriggered = false;
            _sc100CloudWindSfxPlayed = false;
            _sc103FireSfxPlayed = false;
            _sc102RainbowSparklesPs = null;
            _sc102SkyBackdropMat = null;
            _sc102StormLightningCoroutine = null;
            _sc103SiegeRumbleCoroutine = null;

            if (_state != null && _state.CurrentSceneId == 100 && _map != null)
            {
                ConfigureSkyVistaCamera();
            }
            else if (_state != null && _state.CurrentSceneId == 101 && _map != null)
            {
                SetupSC101PeacefulTownMontage();
            }
            else if (_state != null && _state.CurrentSceneId == 102 && _map != null)
            {
                ConfigureSkyVistaCamera();
                CacheSC102SkyBackdropMaterial();
            }
            else if (_state != null && _state.CurrentSceneId == 103 && _map != null)
            {
                SetupSC103ChaosMontage();
            }
            else if (_state != null && _state.CurrentSceneId == 104 && _map != null)
            {
                SetupSC104PalaceCommission();
            }
        }

        public void ClearAll()
        {
            StopAllCoroutines();
            _blockingCoroutine = null;
            _skyZoomCoroutine = null;
            _montageFadeCoroutine = null;
            _sc101NpcLifeCoroutine = null;
            _sc103SiegeRumbleCoroutine = null;
            _sc102StormLightningCoroutine = null;
            _sc101MoveCount = 0;
            _sc103FireSpawnCount = 0;
            _sc104SerialCount = 0;
            _sc102RainbowSpawnCount = 0;
            ClearSC103SiegeFires();
            _sc102ShatterTriggered = false;
            _sc100CloudWindSfxPlayed = false;
            _sc103FireSfxPlayed = false;
            _sc102RainbowSparklesPs = null;
            if (_sc102SkyBackdropMat != null)
            {
                if (_sc102SkyBackdropMat.HasProperty("_LightningFlash")) _sc102SkyBackdropMat.SetFloat("_LightningFlash", 0f);
                _sc102SkyBackdropMat = null;
            }
            _fastForwardRequested = false;
            _npcPathCoroutines.Clear();

            foreach (var kv in _dynamicSprites)
            {
                if (kv.Value?.Root != null) Destroy(kv.Value.Root);
            }
            _dynamicSprites.Clear();

            ClearSC101MontageVisuals();
            EndChapter1AltarCinematography();

            if (_player != null)
            {
                _player.CutsceneControlled = false;
                _player.SetVisible(true);
                if (_player.Billboard != null) _player.Billboard.IsWalking = false;
            }
            _cameraRig?.ClearCutsceneCamera();
        }

        private void Update()
        {
            float now = Time.time;
            if (_dynamicSprites.Count > 0)
            {
                foreach (var kv in _dynamicSprites)
                {
                    var actor = kv.Value;
                    if (actor?.Root == null) continue;
                    if (actor.BobAmpY <= 0f && Mathf.Abs(actor.DriftSpeedX) <= 0.0001f) continue;

                    float elapsed = now - actor.SpawnTime;
                    Vector3 pos = actor.BasePos;
                    if (Mathf.Abs(actor.DriftSpeedX) > 0.0001f)
                    {
                        // Gentle serene horizontal cloud drift (unhurried breathing pace in peaceful sky scenes)
                        float driftFreq = (_state != null && _state.CurrentSceneId == 100) ? 0.16f : 0.28f;
                        pos.x += Mathf.Sin(elapsed * driftFreq + actor.BobPhase) * actor.DriftSpeedX * 3.4f;
                    }
                    if (actor.BobAmpY > 0f)
                    {
                        float bob = Mathf.Sin(elapsed * actor.BobFreq + actor.BobPhase) * actor.BobAmpY;
                        pos.y += bob;
                        pos.z += bob * 0.35f;
                    }
                    actor.Root.transform.position = pos;
                }
            }

            if (_sc101Bubbles.Count > 0 || _sc101Butterflies.Count > 0)
            {
                UpdateSC101LivingEnsemble(now);
            }
            if (_sc103SiegeFires.Count > 0)
            {
                UpdateSC103SiegeFires(now);
            }
            if (_ch1FinaleOrbs.Count > 0)
            {
                UpdateChapter1AltarOrbs(now);
            }
        }

        public bool TryFastForwardBlockingCue()
        {
            if (!IsBlockingCutscene) return false;
            _fastForwardRequested = true;
            return true;
        }

        public void SpawnCutsceneSprite(ScriptYield y, Action onBlockingComplete = null)
        {
            if (_map == null)
            {
                if (y.SerialBlocksScript) onBlockingComplete?.Invoke();
                return;
            }

            // Original SC103 reuses ids 64/65 for multiple simultaneous war fires (sprite 44) without dsprite;
            // keep all simultaneous fire instances alive while still letting SC102 replace rainbow #10 cleanly.
            int storeKey = y.NpcId;
            if (y.CutsceneSpriteId == 44)
            {
                while (_dynamicSprites.ContainsKey(storeKey)) storeKey += 10000;
            }
            else if (_dynamicSprites.TryGetValue(storeKey, out var existing))
            {
                if (existing.ActivePath != null) StopCoroutine(existing.ActivePath);
                if (existing.Root != null) Destroy(existing.Root);
                _dynamicSprites.Remove(storeKey);
            }

            var go = new GameObject($"CutsceneSprite_{y.NpcId}_{y.SpeakerName}");
            if (_dynamicParent != null) go.transform.SetParent(_dynamicParent, false);

            float yLayer = ResolveLayerOffset(y.CutsceneSpriteId, y.NpcId);
            float zBias = y.CutsceneSpriteId == 41 ? -0.55f : (y.CutsceneSpriteId == 31 ? 0.65f : 0f);
            bool isClearBlueSkySC100 = _state != null && _state.CurrentSceneId == 100;
            bool isSkyStormSC102 = _state != null && _state.CurrentSceneId == 102;
            bool isHeroicSkyScene = isClearBlueSkySC100 || isSkyStormSC102;
            Vector3 worldPos = HD2DMapBuilder.TileToWorld(y.TargetX, y.TargetY, _map.Height, yLayer) + new Vector3(0f, 0f, zBias);
            Vector3 positionOffset = Vector3.zero;
            bool flipHorizontal = false;

            ComputeSkyVistaAxes(out Vector3 skyFwd, out Vector3 skyUp, out Vector3 castleBase, out Vector3 castleCenter, out Vector3 castleSpire);

            ParseAnimGrid(y.SpriteAnimType, out int cols, out int rows);
            bool isStatic1x1 = string.Equals(y.SpriteAnimType, "1*1*1", StringComparison.Ordinal);
            float worldW = Mathf.Clamp((y.SpritePixelW > 0 ? y.SpritePixelW : 16) / 16f, 0.75f, 18f);
            float worldH = Mathf.Clamp((y.SpritePixelH > 0 ? y.SpritePixelH : 24) / 16f, 0.75f, 12f);

            string explicitTexPath = null;

            // Heroic Studio Ghibli / Makoto Shinkai sky vista composition for SC100 & SC102
            if (isHeroicSkyScene)
            {
                if (y.CutsceneSpriteId == 30)
                {
                    worldW = SkyCastleWorldSize;
                    worldH = SkyCastleWorldSize;
                    // Shift subtly left (-0.18) so the castle's visual mass (fortress + waterfall + flags) sits optically centered inside the Rainbow Arch
                    positionOffset = (castleBase + Vector3.right * (-0.18f)) - worldPos;
                }
                else if (y.CutsceneSpriteId == 31)
                {
                    // Grand sweeping 7-color Rainbow Arch crowning the monumental floating castle cleanly inside the letterboxed frame
                    worldW = 17.8f;
                    worldH = 10.3f;
                    Vector3 archPivot = castleBase + skyUp * 0.52f + skyFwd * 1.65f;
                    positionOffset = archPivot - worldPos;
                }
                else if (y.CutsceneSpriteId == 39)
                {
                    // Painterly Studio Ghibli asymmetric horizon clouds (3:2 aspect, zero flat bottom edges, zero mirrored stickers!)
                    worldW = 14.4f;
                    worldH = 9.6f;
                    Vector3 desiredCloud = castleBase;
                    if (isClearBlueSkySC100)
                    {
                        if (y.NpcId == 6)
                        {
                            // Grand left towering Laputa cumulus bank (39.png) framing the left sky edge & left rainbow leg
                            worldW = 14.4f; worldH = 9.6f;
                            desiredCloud = castleBase + Vector3.right * (-9.4f) + skyUp * (-2.6f) + skyFwd * 1.15f;
                        }
                        else if (y.NpcId == 4)
                        {
                            // Lower-left sweeping horizontal cloud sea (41.png wave) gliding softly beneath the floating cliff
                            explicitTexPath = "HD/sprite/41";
                            worldW = 15.6f; worldH = 10.4f;
                            desiredCloud = castleBase + Vector3.right * (-8.4f) + skyUp * (-9.15f) - skyFwd * 0.95f;
                        }
                        else if (y.NpcId == 5)
                        {
                            // Lower-right sweeping horizontal cloud sea (41.png wave, offset & larger for natural asymmetry)
                            explicitTexPath = "HD/sprite/41";
                            worldW = 16.4f; worldH = 10.9f;
                            desiredCloud = castleBase + Vector3.right * (9.2f) + skyUp * (-9.65f) - skyFwd * 0.85f;
                            flipHorizontal = true;
                        }
                    }
                    else
                    {
                        if (y.NpcId == 16)
                        {
                            worldW = 14.4f; worldH = 9.6f;
                            desiredCloud = castleBase + Vector3.right * (-9.4f) + skyUp * (-2.5f) + skyFwd * 1.15f;
                        }
                        else if (y.NpcId == 4)
                        {
                            explicitTexPath = "HD/sprite/41";
                            worldW = 15.8f; worldH = 10.5f;
                            desiredCloud = castleBase + Vector3.right * (-6.8f) + skyUp * (-9.25f) - skyFwd * 0.95f;
                        }
                        else if (y.NpcId == 15)
                        {
                            explicitTexPath = "HD/sprite/41";
                            worldW = 16.4f; worldH = 10.9f;
                            desiredCloud = castleBase + Vector3.right * (9.8f) + skyUp * (-9.60f) - skyFwd * 0.85f;
                            flipHorizontal = true;
                        }
                    }
                    positionOffset = desiredCloud - worldPos;
                }
                else if (y.CutsceneSpriteId == 41)
                {
                    // Full-bleed edge-to-edge sunlit Studio Ghibli cloud-curtain sea (2 rows x 4 overlapping horizontal waves)
                    // Zero weird pyramid pileup; completely fills 16:9 cinema aperture at t=0 before sweeping swiftly outward!
                    worldW = 22.0f;
                    worldH = 14.6f;
                    bool isUpperRow = y.TargetY <= 20;
                    float colX;
                    if (y.NpcId == 24 || y.NpcId == 23) colX = -7.8f;
                    else if (y.NpcId == 14 || y.NpcId == 13) colX = -2.8f;
                    else if (y.NpcId == 12 || y.NpcId == 11) colX = 2.8f;
                    else colX = 7.8f;
                    float rowUp = isUpperRow ? -1.4f : -6.6f;
                    Vector3 desiredPart = castleBase
                        + Vector3.right * colX
                        + skyUp * rowUp
                        - skyFwd * (2.25f + (y.NpcId % 4) * 0.14f);
                    positionOffset = desiredPart - worldPos;
                    flipHorizontal = (y.NpcId == 22 || y.NpcId == 21 || y.NpcId == 12 || y.NpcId == 11);
                }
                else if (y.CutsceneSpriteId == 43 && isClearBlueSkySC100)
                {
                    // Luminous celestial Star-Fairy weaving gracefully around the monumental castle without hitting the upper letterbox edge
                    worldW = 1.55f;
                    worldH = 1.55f;
                    Vector3 desiredFairy = castleBase + Vector3.right * (-2.10f) + skyUp * 1.40f - skyFwd * 2.55f;
                    positionOffset = desiredFairy - worldPos;
                }
            }
            worldPos += positionOffset;
            go.transform.position = worldPos;

            bool isSkyOrEffectSprite = ShouldDisableCutsceneShadows(y.CutsceneSpriteId);
            var bb = go.AddComponent<HD2DBillboardSprite>();
            bb.EnableOcclusionSilhouette = false;
            bb.BlocksCharacterSilhouette = !isSkyOrEffectSprite;
            if (isSkyOrEffectSprite)
            {
                bb.EnableContactShadow = false;
                bb.CastAndReceiveShadows = false;
            }
            bb.BillboardTiltDegrees = isHeroicSkyScene
                ? SkyCameraPitchDeg
                : (y.CutsceneSpriteId >= 30 && y.CutsceneSpriteId <= 41 ? 50f : 28f);
            go.transform.rotation = Quaternion.Euler(bb.BillboardTiltDegrees, 0f, 0f);
            if (flipHorizontal)
            {
                go.transform.localScale = new Vector3(-1f, 1f, 1f);
            }
            bb.WorldWidth = worldW;
            bb.WorldHeight = worldH;
            bb.WalkFrameRate = y.CutsceneSpriteId == 44 ? 7.5f : 5.5f;
            bb.Initialize(y.CutsceneSpriteId > 0 ? y.CutsceneSpriteId : 1, y.TargetDir, go.name, explicitTexPath, cols, rows);
            bb.SetWorldSize(worldW, worldH);
            // Continuous frame animation for fairies (43) and war flames (44)
            if (cols > 1) bb.IsWalking = true;

            float baseAlpha = 1f;
            bool fadeOutOnMove = false;
            float driftX = 0f;
            float bobAmpY = 0f;
            float bobFreq = 0f;

            // Configure dedicated clear-blue-sky & storm-shatter cloud, rainbow, gem/fairy, and castle visuals
            if (y.CutsceneSpriteId == 30)
            {
                // Floating Rainbow Castle: same iconic levitation bob as SC100; SC102 mirrors SC100's zoom-in with a brooding push -> shatter -> lonely pull-back
                bobAmpY = 0.14f;
                bobFreq = 1.45f;
                if (isClearBlueSkySC100)
                {
                    AttachCastleWaterfallEffect(go.transform, isStorm: false);
                    SpawnSkyHorizonCumulusSea(isStorm: false);
                    SpawnCastleSkyMotes(go.transform);
                    if (_cameraRig != null && _skyZoomCoroutine == null)
                    {
                        _skyZoomCoroutine = StartCoroutine(RunSC100SlowZoomRoutine());
                    }
                }
                else if (isSkyStormSC102)
                {
                    AttachCastleWaterfallEffect(go.transform, isStorm: true);
                    SpawnSkyHorizonCumulusSea(isStorm: true);
                    CacheSC102SkyBackdropMaterial();
                    if (_cameraRig != null && _skyZoomCoroutine == null)
                    {
                        _skyZoomCoroutine = StartCoroutine(RunSC102StormCameraRoutine());
                    }
                    if (_sc102StormLightningCoroutine == null)
                    {
                        _sc102StormLightningCoroutine = StartCoroutine(RunSC102StormLightningRoutine(castleSpire));
                    }
                }
            }
            else if (y.CutsceneSpriteId == 39)
            {
                // Painterly Studio Ghibli horizon clouds: warm sunlit ivory/azure natively in SC100, dramatic indigo-silver storm clouds in SC102
                bool isLowerWave = explicitTexPath != null;
                baseAlpha = isClearBlueSkySC100 ? (isLowerWave ? 0.90f : 0.98f) : (isSkyStormSC102 ? (isLowerWave ? 0.88f : 0.95f) : 0.90f);
                Color tint = isClearBlueSkySC100
                    ? new Color(1.00f, 1.00f, 1.00f, baseAlpha)
                    : (isSkyStormSC102 ? new Color(0.86f, 0.90f, 1.00f, baseAlpha) : new Color(1f, 1f, 1f, baseAlpha));
                Material cloudMat = bb.SwitchToCutsceneSkyMaterial(
                    skyRemap: isClearBlueSkySC100 ? 0.0f : (isSkyStormSC102 ? 0.88f : 0.85f),
                    tint: tint,
                    glowIntensity: isClearBlueSkySC100 ? 1.01f : (isSkyStormSC102 ? 0.92f : 0.90f),
                    edgeFeather: 0.0f,
                    pulseStrength: 0f,
                    renderQueueOffset: 20 + (y.NpcId % 4));
                SetSkyMaterialTextureBilinear(cloudMat);
                if (isSkyStormSC102 && cloudMat != null)
                {
                    cloudMat.SetColor("_ShadowColor", new Color(0.08f, 0.12f, 0.28f, 1f));
                    cloudMat.SetColor("_MidColor", new Color(0.24f, 0.33f, 0.56f, 1f));
                    cloudMat.SetColor("_HighlightColor", new Color(0.72f, 0.82f, 0.98f, 1f));
                }
                driftX = isSkyStormSC102
                    ? ((y.NpcId % 2 == 0) ? -0.34f : -0.24f)
                    : ((y.NpcId % 2 == 0) ? 0.08f : -0.07f);
                bobAmpY = isSkyStormSC102 ? 0.06f : 0.024f;
                bobFreq = isSkyStormSC102 ? (0.95f + (y.NpcId % 3) * 0.20f) : (0.48f + (y.NpcId % 3) * 0.12f);
            }
            else if (y.CutsceneSpriteId == 41)
            {
                // Full-bleed Studio Ghibli opening cloud curtain veiling the sky before sweeping briskly outward
                baseAlpha = isClearBlueSkySC100 ? 0.99f : 0.94f;
                Color tint = isClearBlueSkySC100
                    ? new Color(1.00f, 1.00f, 1.00f, baseAlpha)
                    : (isSkyStormSC102 ? new Color(0.62f, 0.74f, 0.94f, baseAlpha) : new Color(1f, 1f, 1f, baseAlpha));
                Material partingCloudMat = bb.SwitchToCutsceneSkyMaterial(
                    skyRemap: isClearBlueSkySC100 ? 0.0f : (isSkyStormSC102 ? 0.72f : 0.85f),
                    tint: tint,
                    glowIntensity: isClearBlueSkySC100 ? 1.02f : 0.88f,
                    edgeFeather: 0f,
                    pulseStrength: 0f,
                    renderQueueOffset: 30 + (y.NpcId % 8));
                SetSkyMaterialTextureBilinear(partingCloudMat);
                // Foreground parting clouds must strictly veil the bobbing Sky Castle until they part outward (prevents coplanar ZTest pop)
                if (partingCloudMat != null && partingCloudMat.HasProperty("_ZTestMode"))
                {
                    partingCloudMat.SetFloat("_ZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
                }
                fadeOutOnMove = true;
            }
            else if (y.CutsceneSpriteId == 31)
            {
                if (isSkyStormSC102)
                {
                    // SC102: Same grand sweeping Rainbow Arch from SC100, now surging & flickering violently before shattering!
                    _sc102RainbowSpawnCount++;
                    bool isFirstAppearance = _sc102RainbowSpawnCount == 1;
                    baseAlpha = isFirstAppearance ? 0.95f : ((_sc102RainbowSpawnCount % 2 == 0) ? 0.70f : 0.98f);
                    float overloadGlow = isFirstAppearance
                        ? 1.42f
                        : Mathf.Lerp(1.46f, 1.72f, Mathf.Clamp01((_sc102RainbowSpawnCount - 1) / 9f));
                    Color flickerTint = isFirstAppearance
                        ? new Color(1.00f, 1.00f, 1.00f, baseAlpha)
                        : ((_sc102RainbowSpawnCount % 3 == 0)
                            ? new Color(0.86f, 0.94f, 1.00f, baseAlpha)
                            : new Color(1.00f, 0.88f, 0.96f, baseAlpha));
                    if (!isFirstAppearance)
                    {
                        float jitterX = ((_sc102RainbowSpawnCount % 2 == 0) ? 1f : -1f) * 0.14f;
                        worldPos += new Vector3(jitterX, 0f, 0f);
                        go.transform.position = worldPos;
                    }
                    Material rbStormMat = bb.SwitchToCutsceneSkyMaterial(
                        skyRemap: 0f,
                        tint: flickerTint,
                        glowIntensity: overloadGlow,
                        edgeFeather: 0.0f,
                        pulseStrength: isFirstAppearance ? 0.14f : 0.24f,
                        renderQueueOffset: 6,
                        flowSpeed: isFirstAppearance ? 0.88f : 1.55f);
                    SetSkyMaterialTextureBilinear(rbStormMat);
                    if (rbStormMat != null && rbStormMat.HasProperty("_ArchReveal"))
                        rbStormMat.SetFloat("_ArchReveal", 1f);
                    bb.SetCutsceneVisualParams(baseAlpha, 1.0f, overloadGlow);
                    if (isFirstAppearance && _sc102RainbowSparklesPs == null)
                    {
                        _sc102RainbowSparklesPs = SpawnRainbowSparkleBurst(castleSpire, spawnCrownBurst: false);
                    }
                    else if (_sc102RainbowSpawnCount == 4 || _sc102RainbowSpawnCount == 8)
                    {
                        TriggerSC102LightningPulse(0.55f, 0.14f, castleSpire + Vector3.right * (_sc102RainbowSpawnCount == 4 ? -3.4f : 3.6f));
                    }
                }
                else
                {
                    // SC100 Grand Celestial Rainbow Arch: left-to-right arc sweep reveal + warm sunlit golden God Rays + prism star-sparkles!
                    baseAlpha = 0.96f;
                    Material rbMat = bb.SwitchToCutsceneSkyMaterial(
                        skyRemap: 0f,
                        tint: new Color(1.00f, 1.00f, 1.00f, 0f),
                        glowIntensity: 1.46f,
                        edgeFeather: 0.0f,
                        pulseStrength: 0.12f,
                        renderQueueOffset: 6,
                        flowSpeed: 0.72f);
                    SetSkyMaterialTextureBilinear(rbMat);
                    if (rbMat != null && rbMat.HasProperty("_ArchReveal"))
                        rbMat.SetFloat("_ArchReveal", 1f);
                    bb.SetCutsceneVisualParams(0f, 0.02f, 1.46f);
                    StartCoroutine(AnimateRainbowRevealRoutine(bb, castleSpire, baseAlpha));
                }
            }
            else if (y.CutsceneSpriteId == 43 && isClearBlueSkySC100)
            {
                // SC100 Winged Celestial Star-Fairy: HDR golden-aqua glow + comet ribbon trail + 4-point star sparkles!
                baseAlpha = 0.98f;
                Material fairyMat = bb.SwitchToCutsceneSkyMaterial(
                    skyRemap: 0f,
                    tint: new Color(1.00f, 1.00f, 1.00f, baseAlpha),
                    glowIntensity: 1.52f,
                    edgeFeather: 0f,
                    pulseStrength: 0.18f,
                    renderQueueOffset: 48);
                if (fairyMat != null && fairyMat.HasProperty("_ZTestMode"))
                {
                    fairyMat.SetFloat("_ZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
                }
                AttachFairyTrailParticles(go.transform, isClearBlueSky: true);
            }
            else if (y.CutsceneSpriteId == 43 && isSkyStormSC102)
            {
                // SC102 Seven Rainbow Gems: ignite along the glowing 7-gem crown arc framing the monumental castle cleanly inside the letterboxed frame,
                // then shatter radially across the camera-aligned sky vista!
                const float gemSize = 0.86f;
                int gemIdx = Mathf.Clamp(y.NpcId - 31, 0, 6);
                float arcRad = Mathf.Lerp(-72f, 72f, gemIdx / 6f) * Mathf.Deg2Rad;
                // Subtract half gemSize along skyUp because HD2DBillboardSprite is bottom-center pivoted;
                // apex center sits right at 8.12 (crowning the spire at vis_y ~7.3%, top edge ~2.9% — zero letterbox clipping!)
                worldPos = castleBase
                    + skyUp * (4.42f - gemSize * 0.5f)
                    + Vector3.right * (Mathf.Sin(arcRad) * 5.65f)
                    + skyUp * (Mathf.Cos(arcRad) * 3.70f)
                    - skyFwd * 0.95f;
                go.transform.position = worldPos;

                Color gemColor = ResolveSC102RainbowGemColor(y.NpcId);
                baseAlpha = 0.98f;

                var gemTex = Resources.Load<Texture2D>("HD/vfx/rainbow_gem_facet");
                if (gemTex != null)
                {
                    gemTex.filterMode = FilterMode.Point;
                    bb.IsWalking = false;
                    bb.Initialize(43, 0, go.name, "HD/vfx/rainbow_gem_facet", 1, 1);
                }

                bb.SetWorldSize(gemSize, gemSize);
                Material gemMat = bb.SwitchToCutsceneSkyMaterial(
                    skyRemap: 0f,
                    tint: new Color(
                        Mathf.Lerp(gemColor.r, 1f, 0.24f),
                        Mathf.Lerp(gemColor.g, 1f, 0.24f),
                        Mathf.Lerp(gemColor.b, 1f, 0.24f),
                        baseAlpha),
                    glowIntensity: 1.95f,
                    edgeFeather: 0f,
                    pulseStrength: 0.24f,
                    renderQueueOffset: 152 + (y.NpcId % 7));
                if (gemMat != null && gemMat.HasProperty("_ZTestMode"))
                {
                    gemMat.SetFloat("_ZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
                }
                AttachSC102RainbowGemVfx(go.transform, gemColor);

                if (!_sc102ShatterTriggered)
                {
                    _sc102ShatterTriggered = true;
                    TriggerSC102GemShatterClimax(castleSpire);
                }
            }
            else if (y.CutsceneSpriteId == 44 && _state != null && _state.CurrentSceneId == 103)
            {
                // SC103 (开场动画4：大陆陷入混乱):
                // Upgrade legacy 2-frame J2ME fire (44.png) into Sword of Convallaria NeoPixel dual-pass HDR looping siege fire + pixel smoke!
                var legacyMr = go.GetComponent<MeshRenderer>();
                if (legacyMr != null) legacyMr.enabled = false;
                AttachSC103NeoPixelSiegeFire(go.transform, _sc103FireSpawnCount++);
                if (!_sc103FireSfxPlayed)
                {
                    _sc103FireSfxPlayed = true;
                    HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Fire");
                }
            }

            var actorRef = new CutsceneActorRef
            {
                Id = storeKey,
                SpriteId = y.CutsceneSpriteId,
                Root = go,
                Billboard = bb,
                TilePos = new Vector2(y.TargetX, y.TargetY),
                BasePos = worldPos,
                Dir = y.TargetDir,
                IsDynamic = true,
                IsStatic1x1 = isStatic1x1,
                ZLayerBias = zBias,
                PositionOffset = positionOffset,
                SpawnTime = Time.time,
                FadeOutOnMove = fadeOutOnMove,
                BaseAlpha = baseAlpha,
                DriftSpeedX = driftX,
                BobAmpY = bobAmpY,
                BobFreq = bobFreq,
                BobPhase = (y.NpcId * 1.17f) % (Mathf.PI * 2f),
            };
            _dynamicSprites[storeKey] = actorRef;

            if (y.SerialSteps != null && y.SerialSteps.Count > 0)
            {
                ExecuteSerialPath(storeKey, y.SerialSteps, y.SerialBlocksScript, y.SpriteSpeedLevel, onBlockingComplete);
            }
            else if (y.SerialBlocksScript)
            {
                onBlockingComplete?.Invoke();
            }
        }

        public bool HideDynamicSpriteIfPresent(int npcId)
        {
            if (!_dynamicSprites.TryGetValue(npcId, out var dyn)) return false;
            Vector3 lastPos = dyn.Root != null ? dyn.Root.transform.position : dyn.BasePos;
            bool isSC102FinalRainbowExtinguish = _state != null
                && _state.CurrentSceneId == 102
                && npcId == 10
                && dyn.SpriteId == 31
                && _sc102ShatterTriggered;

            if (dyn.ActivePath != null) StopCoroutine(dyn.ActivePath);
            if (dyn.Root != null) Destroy(dyn.Root);
            _dynamicSprites.Remove(npcId);

            if (isSC102FinalRainbowExtinguish)
            {
                ExtinguishSC102RainbowAfterShatter(lastPos);
            }
            return true;
        }

        public void MoveActor(int actorId, int tx, int ty, int dir)
        {
            if (_map == null) return;
            if (actorId == 0)
            {
                if (_player != null)
                {
                    bool isMontageScene = _state != null && (_state.CurrentSceneId == 101 || _state.CurrentSceneId == 103);
                    bool isSC101ShotCut = isMontageScene && _sc101MoveCount > 0;
                    _sc101MoveCount++;
                    _player.TeleportCutsceneTile(tx, ty, dir);
                    if (_state != null)
                    {
                        _state.PlayerX = tx;
                        _state.PlayerY = ty;
                        _state.PlayerDir = dir;
                    }
                    _cameraRig?.SnapToTarget();
                    if (isSC101ShotCut)
                    {
                        TriggerSC101MontageFadeIn(0.46f);
                    }
                }
                return;
            }

            var actor = ResolveActor(actorId);
            if (actor?.Root != null)
            {
                float yPos = actor.Root.transform.position.y;
                actor.TilePos = new Vector2(tx, ty);
                actor.Dir = dir;
                actor.Root.transform.position = HD2DMapBuilder.TileToWorld(tx, ty, _map.Height, yPos) + new Vector3(0f, 0f, actor.ZLayerBias);
                actor.Billboard?.SetDirection(dir);
                if (!actor.IsDynamic && actorId > 0)
                {
                    _player?.SetNpcRuntimeTile(actorId, tx, ty);
                }
            }
        }

        public void SetActorVisible(int actorId, bool visible)
        {
            if (actorId == 0)
            {
                _player?.SetVisible(visible);
                return;
            }
            var actor = ResolveActor(actorId);
            if (actor?.Root != null)
            {
                var mr = actor.Root.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = visible;
            }
        }

        public void SetCameraTarget(int actorId)
        {
            if (_cameraRig == null) return;
            if (actorId == 0)
            {
                _cameraRig.ClearCutsceneCamera();
                return;
            }
            var actor = ResolveActor(actorId);
            if (actor?.Root != null)
            {
                _cameraRig.SetCutsceneTarget(actor.Root.transform);
            }
        }

        public void StartDelay(int originalFrames, Action onComplete)
        {
            // Original RC1 runs at ~14 FPS (71ms/frame). Keep short flickers crisp and allow SC100 cloud-parting reveal (~4.5s max, Space to fast-forward).
            float sec = Mathf.Clamp(originalFrames * 0.055f, 0.04f, 4.5f);
            if (_state != null && _state.CurrentSceneId == 100 && originalFrames == 25)
            {
                // Hold the heroic SC100 finale long enough for the sweeping Rainbow Arch to fully bloom and shine (~1.15s sweep + ~1.5s hold)
                sec = 2.65f;
            }
            bool isMontageScene = _state != null && (_state.CurrentSceneId == 101 || _state.CurrentSceneId == 103);
            bool isSC101InterShotDip = isMontageScene && originalFrames <= 4;
            bool isSC101FinalFadeOut = isMontageScene && originalFrames >= 25;
            if (isSC101InterShotDip)
            {
                // Give a brief, graceful cinema fade-out dip before the next montage shot snaps in!
                sec = Mathf.Max(sec, 0.24f);
                TriggerSC101MontageFadeOut(sec * 0.92f);
            }
            else if (isSC101FinalFadeOut)
            {
                // Hold the sunlit council/courtyard shot, then softly fade out right before SC102!
                StartCoroutine(DelayedSC101FinalFadeOut(Mathf.Max(0.4f, sec - 0.50f), 0.46f));
            }
            if (_blockingCoroutine != null) StopCoroutine(_blockingCoroutine);
            _fastForwardRequested = false;
            _blockingCoroutine = StartCoroutine(DelayRoutine(sec, onComplete));
        }

        public void StartCameraPan(int tx, int ty, int speedLevel, Action onComplete)
        {
            if (_cameraRig == null || _map == null)
            {
                onComplete?.Invoke();
                return;
            }
            Vector3 targetWorld = HD2DMapBuilder.TileToWorld(tx, ty, _map.Height, 0.01f);
            if (_blockingCoroutine != null) StopCoroutine(_blockingCoroutine);
            _fastForwardRequested = false;
            _blockingCoroutine = StartCoroutine(CameraPanRoutine(targetWorld, speedLevel, onComplete));
        }

        public void ExecuteSerialPath(
            int actorId,
            List<SerialStep> steps,
            bool blocksScript,
            int initialSpeedLevel,
            Action onComplete)
        {
            if (steps == null || steps.Count == 0 || _map == null)
            {
                if (blocksScript) onComplete?.Invoke();
                return;
            }

            if (_state != null && _state.CurrentSceneId == 104 && actorId == 0)
            {
                _sc104SerialCount++;
                OnSC104AdaMarchStarted(_sc104SerialCount);
            }

            if (blocksScript)
            {
                if (_blockingCoroutine != null) StopCoroutine(_blockingCoroutine);
                _fastForwardRequested = false;
                _blockingCoroutine = StartCoroutine(SerialPathRoutine(actorId, steps, initialSpeedLevel, true, onComplete));
            }
            else
            {
                if (_npcPathCoroutines.TryGetValue(actorId, out var prev) && prev != null) StopCoroutine(prev);
                var co = StartCoroutine(SerialPathRoutine(actorId, steps, initialSpeedLevel, false, null));
                _npcPathCoroutines[actorId] = co;
                if (_dynamicSprites.TryGetValue(actorId, out var dyn)) dyn.ActivePath = co;
            }
        }

        private IEnumerator DelayRoutine(float seconds, Action onComplete)
        {
            float t = 0f;
            while (t < seconds && !_fastForwardRequested)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _blockingCoroutine = null;
            _fastForwardRequested = false;
            onComplete?.Invoke();
        }

        private IEnumerator CameraPanRoutine(Vector3 targetWorld, int speedLevel, Action onComplete)
        {
            Vector3 startWorld = _player != null ? _player.transform.position : targetWorld;
            float dist = Vector3.Distance(startWorld, targetWorld);
            float tilesPerSec = ResolveTilesPerSecond(speedLevel > 0 ? speedLevel : 2);
            float dur = Mathf.Clamp(dist / Mathf.Max(2f, tilesPerSec), 0.35f, 2.4f);

            float t = 0f;
            while (t < dur && !_fastForwardRequested)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / dur);
                _cameraRig.SetCutsceneLookOverride(Vector3.Lerp(startWorld, targetWorld, u));
                t += Time.deltaTime;
                yield return null;
            }
            _cameraRig.SetCutsceneLookOverride(targetWorld, snap: _fastForwardRequested);
            _blockingCoroutine = null;
            _fastForwardRequested = false;
            onComplete?.Invoke();
        }

        private IEnumerator SerialPathRoutine(
            int actorId,
            List<SerialStep> steps,
            int initialSpeedLevel,
            bool isBlocking,
            Action onComplete)
        {
            var actor = ResolveActor(actorId);
            if (actor?.Root == null)
            {
                if (isBlocking)
                {
                    _blockingCoroutine = null;
                    onComplete?.Invoke();
                }
                yield break;
            }

            if (actorId == 0 && _player != null) _player.CutsceneControlled = true;
            float tilesPerSec = ResolveTilesPerSecond(initialSpeedLevel > 0 ? initialSpeedLevel : 2, actor.IsStatic1x1);
            bool autoFace = true;
            float yPos = actor.Root.transform.position.y;

            for (int i = 0; i < steps.Count; i++)
            {
                var st = steps[i];
                switch (st.Op)
                {
                    case "cspeed":
                        tilesPerSec = ResolveTilesPerSecond(st.Arg, actor.IsStatic1x1);
                        break;

                    case "auto":
                        autoFace = st.Arg != 0;
                        break;

                    case "turn":
                        actor.Dir = Mathf.Clamp(st.Arg, 0, 3);
                        if (actorId == 0) _player?.SetCutsceneDirection(actor.Dir);
                        else actor.Billboard?.SetDirection(actor.Dir);
                        break;

                    case "state":
                        if (actor.Billboard != null) actor.Billboard.IsWalking = st.Arg != 0;
                        break;

                    case "trigger":
                        if (_state != null && st.Arg > 0) _state.SetFlag(st.Arg, true);
                        break;

                    case "wait":
                    {
                        // Brisk staggered cinema curtain opening for SC100 parting clouds (~0.15s outer wave, ~0.40s inner wave)
                        float waitSec = actor.FadeOutOnMove
                            ? Mathf.Clamp(st.Arg * 0.048f, 0.05f, 0.45f)
                            : (actor.IsStatic1x1
                                ? Mathf.Clamp(st.Arg * 0.14f, 0.08f, 1.8f)
                                : Mathf.Clamp(st.Arg * 0.06f, 0.05f, 1.5f));
                        if (actor.Billboard != null && !actor.IsDynamic) actor.Billboard.IsWalking = false;
                        float wt = 0f;
                        while (wt < waitSec && !(isBlocking && _fastForwardRequested))
                        {
                            wt += Time.deltaTime;
                            yield return null;
                        }
                        break;
                    }

                    case "xmove":
                    case "xmoveto":
                    case "ymove":
                    case "ymoveto":
                    {
                        Vector2 fromTile = actor.TilePos;
                        Vector2 toTile = fromTile;
                        if (st.Op == "xmove") toTile.x += st.Arg;
                        else if (st.Op == "xmoveto") toTile.x = st.Arg;
                        else if (st.Op == "ymove") toTile.y += st.Arg;
                        else if (st.Op == "ymoveto") toTile.y = st.Arg;

                        Vector2 delta = toTile - fromTile;
                        float tileDist = delta.magnitude;
                        if (tileDist < 0.01f) break;

                        if (autoFace)
                        {
                            int moveDir = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                                ? (delta.x > 0 ? 1 : 3)
                                : (delta.y > 0 ? 2 : 0);
                            actor.Dir = moveDir;
                            if (actorId == 0) _player?.SetCutsceneDirection(moveDir);
                            else actor.Billboard?.SetDirection(moveDir);
                        }

                        bool isHeroicSkyActor = _state != null
                            && (_state.CurrentSceneId == 100 || _state.CurrentSceneId == 102)
                            && (actor.SpriteId == 39 || actor.SpriteId == 41 || actor.SpriteId == 43);

                        if (actor.Billboard != null) actor.Billboard.IsWalking = true;
                        Vector3 startPos = actor.Root.transform.position;
                        Vector3 endPos = TileToWorldFloat(toTile.x, toTile.y, _map.Height, yPos)
                            + new Vector3(0f, 0f, actor.ZLayerBias)
                            + actor.PositionOffset;
                        if (isHeroicSkyActor)
                        {
                            // Keep sky clouds, parting clouds, and Star-Fairy moving smoothly inside the 26-deg camera plane (never drifting into depth!)
                            ComputeSkyVistaAxes(out _, out Vector3 skyUpMove, out _, out _, out _);
                            float dTileX = toTile.x - actor.TilePos.x;
                            float dTileUp = actor.TilePos.y - toTile.y; // negative tile Y = upward on screen
                            float scaleMove = actor.SpriteId == 43 ? 0.56f : (actor.SpriteId == 39 ? 0.62f : 1.0f);
                            endPos = startPos + Vector3.right * (dTileX * scaleMove) + skyUpMove * (dTileUp * scaleMove);
                        }
                        float dur = isBlocking
                            ? Mathf.Clamp(tileDist / Mathf.Max(1.8f, tilesPerSec), 0.12f, 3.2f)
                            : Mathf.Clamp(tileDist / Mathf.Max(0.8f, tilesPerSec), 0.12f, 22f);

                        if (actor.FadeOutOnMove && isHeroicSkyActor && actor.SpriteId == 41)
                        {
                            // Serene, tranquil Laputa-style cloud sea parting: unhurried smoothstep breeze over ~4.45s
                            // (fills the natural 4.6s peaceful breath before the golden Rainbow Arch rises over the castle!)
                            ComputeSkyVistaAxes(out _, out Vector3 skyUpPart, out _, out _, out _);
                            bool isLeftCurtain = (actorId == 24 || actorId == 23 || actorId == 14 || actorId == 13);
                            bool isUpperCurtain = (actorId == 24 || actorId == 14 || actorId == 12 || actorId == 22);
                            bool isOuterBank = (actorId >= 21);
                            float horizMag = isOuterBank ? 14.6f : 12.2f;
                            float outX = isLeftCurtain ? -horizMag : horizMag;
                            float outUp = isUpperCurtain ? 1.9f : -1.5f;
                            endPos = startPos + Vector3.right * outX + skyUpPart * outUp;
                            // Slight layered stagger (outer banks 4.25s, inner veil 4.65s) for organic, peaceful depth!
                            dur = isOuterBank ? 4.25f : 4.65f;
                            if (!_sc100CloudWindSfxPlayed)
                            {
                                _sc100CloudWindSfxPlayed = true;
                                HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Wind");
                                HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Sky_Waterfall");
                            }
                        }

                        bool isSC102RainbowGem = _state != null
                            && _state.CurrentSceneId == 102
                            && actor.SpriteId == 43
                            && actorId >= 31
                            && actorId <= 37;
                        Vector2 gemArcLift = Vector2.zero;
                        if (isSC102RainbowGem)
                        {
                            // Hold briefly in the iconic 7-gem crown arc above the castle during the lightning strike,
                            // then burst radially across the 16:9 camera-aligned sky plane!
                            ComputeSkyVistaAxes(out _, out Vector3 skyUpGem, out _, out _, out _);
                            Vector2 scatter = ResolveSC102GemScatterVector(actorId);
                            endPos = startPos + Vector3.right * scatter.x + skyUpGem * (scatter.y * 0.92f);
                            gemArcLift = new Vector2(0f, scatter.y < -6f ? 1.4f : 2.1f);
                            dur = 2.05f + ((actorId - 31) % 3) * 0.14f;
                            float crownHold = 0.22f + Mathf.Abs(actorId - 34) * 0.04f;
                            float stT = 0f;
                            while (stT < crownHold)
                            {
                                stT += Time.deltaTime;
                                yield return null;
                            }
                        }

                        float t = 0f;
                        while (t < dur && !(isBlocking && _fastForwardRequested))
                        {
                            float u = Mathf.Clamp01(t / dur);
                            float moveT = isSC102RainbowGem
                                ? (1f - Mathf.Pow(1f - u, 1.55f)) // Explosive initial burst tapering into graceful comet glide
                                : (actor.FadeOutOnMove ? (u * u * (3f - 2f * u)) : u); // Serene Smoothstep S-curve (zero sudden blast!)
                            Vector3 nextPos = Vector3.Lerp(startPos, endPos, moveT);
                            if (isSC102RainbowGem)
                            {
                                ComputeSkyVistaAxes(out _, out Vector3 skyUpArc, out _, out _, out _);
                                float arch = Mathf.Sin(u * Mathf.PI);
                                nextPos += skyUpArc * (arch * gemArcLift.y * 0.45f);
                            }
                            actor.Root.transform.position = nextPos;
                            actor.BasePos = nextPos;
                            if (actor.FadeOutOnMove && actor.Billboard != null)
                            {
                                // Unhurried airy dissolve across u=0.22..0.94 so clouds drift peacefully away before melting into blue sky
                                float fadeU = Mathf.Clamp01((u - 0.22f) / 0.72f);
                                float alpha = actor.BaseAlpha * (1f - fadeU * fadeU * (3f - 2f * fadeU));
                                actor.Billboard.SetCutsceneVisualParams(alpha);
                            }
                            t += Time.deltaTime;
                            yield return null;
                        }

                        actor.Root.transform.position = endPos;
                        actor.BasePos = endPos;
                        if (actor.FadeOutOnMove && actor.Billboard != null)
                        {
                            actor.Billboard.SetCutsceneVisualParams(0f);
                        }
                        actor.TilePos = toTile;
                        int rx = Mathf.RoundToInt(toTile.x);
                        int ry = Mathf.RoundToInt(toTile.y);
                        if (actorId == 0 && _player != null)
                        {
                            _player.TeleportCutsceneTile(rx, ry, actor.Dir);
                            if (_state != null)
                            {
                                _state.PlayerX = rx;
                                _state.PlayerY = ry;
                                _state.PlayerDir = actor.Dir;
                            }
                        }
                        else if (!actor.IsDynamic && actorId > 0)
                        {
                            _player?.SetNpcRuntimeTile(actorId, rx, ry);
                        }
                        break;
                    }

                    case "over":
                        if (actor.Billboard != null && !actor.IsDynamic) actor.Billboard.IsWalking = false;
                        break;
                }
            }

            if (actor.Billboard != null && !actor.IsDynamic) actor.Billboard.IsWalking = false;
            if (actorId == 0 && _player != null) _player.CutsceneControlled = false;

            if (isBlocking)
            {
                _blockingCoroutine = null;
                _fastForwardRequested = false;
                onComplete?.Invoke();
            }
            else
            {
                _npcPathCoroutines.Remove(actorId);
            }
        }

        private CutsceneActorRef ResolveActor(int actorId)
        {
            if (actorId == 0 && _player != null)
            {
                return new CutsceneActorRef
                {
                    Id = 0,
                    Root = _player.gameObject,
                    Billboard = _player.Billboard,
                    TilePos = new Vector2(_player.CurrentTile.x, _player.CurrentTile.y),
                    Dir = _player.FacingDir,
                    IsDynamic = false,
                };
            }
            if (_dynamicSprites.TryGetValue(actorId, out var dyn)) return dyn;
            if (_sceneNpcs != null && _sceneNpcs.TryGetValue(actorId, out var npcGo) && npcGo != null)
            {
                var tile = _map != null ? HD2DMapBuilder.WorldToTile(npcGo.transform.position, _map.Height) : Vector2Int.zero;
                var bb = npcGo.GetComponent<HD2DBillboardSprite>();
                return new CutsceneActorRef
                {
                    Id = actorId,
                    Root = npcGo,
                    Billboard = bb,
                    TilePos = new Vector2(tile.x, tile.y),
                    Dir = bb != null ? bb.Direction : 2,
                    IsDynamic = false,
                };
            }
            return null;
        }

        private static Vector3 TileToWorldFloat(float tx, float ty, int mapHeight, float y)
        {
            return new Vector3(tx + 0.5f, y, (mapHeight - 1f - ty) + 0.5f);
        }

        private static float ResolveTilesPerSecond(int speedLevel, bool isStatic1x1 = false)
        {
            if (isStatic1x1)
            {
                // Original g.java line 69: 1*1*1 sprites use raw pixels/frame directly (1 -> ~1.1 tiles/s, 2 -> ~2.2 tiles/s)
                if (speedLevel <= 1) return 1.1f;
                if (speedLevel == 2) return 2.2f;
                return Mathf.Clamp(speedLevel * 1.1f, 1.1f, 10f);
            }
            // Original t.java speed table {0, 2, 4, 8, 16} px/frame @ 14fps -> ~1.75 / 3.5 / 7 / 14 tiles/sec
            switch (speedLevel)
            {
                case 1: return 2.6f;
                case 2: return 4.4f;
                case 3: return 7.5f;
                case 4: return 11.5f;
                default: return 4.4f;
            }
        }

        public static bool ShouldDisableCutsceneShadows(int spriteId)
        {
            // Sky castle (30), rainbow (31), clouds (39/41), flying gems/fairies (43), and war flames (44)
            return spriteId >= 30 && spriteId <= 44;
        }

        private static float ResolveLayerOffset(int spriteId, int npcId)
        {
            // Layer sky castle, rainbow, clouds, gems, and fires cleanly without Z-fighting
            if (spriteId == 30) return 0.08f; // Sky Castle
            if (spriteId == 31) return 0.16f; // Rainbow arc above castle
            if (spriteId == 39) return 0.24f + (npcId % 4) * 0.02f; // Foreground clouds
            if (spriteId == 41) return 0.34f + (npcId % 8) * 0.02f; // Dramatic parting clouds
            if (spriteId == 43) return 0.42f; // Flying rainbow gems / fairy
            return 0.04f;
        }

        private const float SkyCameraPitchDeg = 26f;
        private const float SkyCastleWorldSize = 8.4f;

        private void ComputeSkyVistaAxes(
            out Vector3 camForward,
            out Vector3 camUp,
            out Vector3 castleBase,
            out Vector3 castleCenter,
            out Vector3 castleSpire)
        {
            Quaternion skyRot = Quaternion.Euler(SkyCameraPitchDeg, 0f, 0f);
            camForward = skyRot * Vector3.forward;
            camUp = skyRot * Vector3.up;
            int mapH = _map != null ? _map.Height : 50;
            castleBase = HD2DMapBuilder.TileToWorld(24, 19, mapH, 0.08f);
            castleCenter = castleBase + camUp * (SkyCastleWorldSize * 0.50f);
            castleSpire = castleBase + Vector3.right * (-0.18f) + camUp * (SkyCastleWorldSize * 0.965f);
        }

        private void ConfigureSkyVistaCamera()
        {
            if (_cameraRig == null || _map == null) return;
            ComputeSkyVistaAxes(out _, out Vector3 skyUp, out Vector3 castleBase, out _, out _);
            // Lock camera optical axis right at 46.5% of the monumental 8.4-unit castle (nearly dead-on visual mass center 44.5%)
            // so the castle fills 64%-76% of the cinema aperture with ~15-20% floating clearance below AND virtually zero sink on zoom-in!
            Vector3 skyLook = castleBase + skyUp * (SkyCastleWorldSize * 0.465f);
            _cameraRig.SetCutsceneUnclamped(true);
            _cameraRig.SetCutscenePitchOverride(SkyCameraPitchDeg, snap: false);
            _cameraRig.SetCutsceneLookOverride(skyLook - _cameraRig.LookOffset, snap: true);
        }

        private static void SetSkyMaterialTextureBilinear(Material mat)
        {
            if (mat == null) return;
            Texture tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            if (tex == null && mat.HasProperty("_MainTex")) tex = mat.GetTexture("_MainTex");
            if (tex != null)
            {
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
            }
        }

        /// <summary>
        /// Spawns asymmetric right Studio Ghibli cumulus bank (distinct artwork from left bank) and distant soft
        /// atmospheric horizon cloud shelves for genuine theatrical multi-plane aerial depth.
        /// </summary>
        private void SpawnSkyHorizonCumulusSea(bool isStorm)
        {
            if (_dynamicParent == null) return;
            ComputeSkyVistaAxes(out Vector3 skyFwd, out Vector3 skyUp, out Vector3 castleBase, out _, out _);

            var specs = new (string name, string texPath, float right, float up, float depth, float w, float h, bool flipX, float alphaScale, int queueOff)[]
            {
                // Distinct asymmetric right-side terraced Ghibli cumulus bank (zero mirror duplication!)
                ("SkySea_MidRightFlank",  "HD/vfx/sky_cloud_bank_right",   9.6f,  -2.40f, 1.25f, 14.6f,  9.75f, false, 1.00f, 12),
                // Soft distant atmospheric horizon cloud shelves behind the rainbow & flanks for aerial perspective
                ("SkySea_BackLeftShelf",  "HD/sprite/41",                -11.5f, -10.50f, 3.30f, 19.5f, 13.00f, false, 0.62f,  2),
                ("SkySea_BackRightShelf", "HD/sprite/41",                 11.8f, -10.90f, 3.45f, 20.0f, 13.30f, true,  0.58f,  3),
            };

            foreach (var s in specs)
            {
                int spriteId = s.texPath.EndsWith("/41") ? 41 : 39;
                var go = new GameObject(s.name);
                go.transform.SetParent(_dynamicParent, false);
                Vector3 pos = castleBase + Vector3.right * s.right + skyUp * s.up + skyFwd * s.depth;
                go.transform.position = pos;

                var bb = go.AddComponent<HD2DBillboardSprite>();
                bb.EnableOcclusionSilhouette = false;
                bb.BlocksCharacterSilhouette = false;
                bb.EnableContactShadow = false;
                bb.CastAndReceiveShadows = false;
                bb.BillboardTiltDegrees = SkyCameraPitchDeg;
                go.transform.rotation = Quaternion.Euler(SkyCameraPitchDeg, 0f, 0f);
                if (s.flipX) go.transform.localScale = new Vector3(-1f, 1f, 1f);
                bb.WorldWidth = s.w;
                bb.WorldHeight = s.h;
                bb.Initialize(spriteId, 0, s.name, s.texPath, 1, 1);
                bb.SetWorldSize(s.w, s.h);

                float alpha = (isStorm ? 0.92f : 0.98f) * s.alphaScale;
                Material mat = bb.SwitchToCutsceneSkyMaterial(
                    skyRemap: isStorm ? 0.88f : 0.0f,
                    tint: isStorm ? new Color(0.80f, 0.86f, 1.00f, alpha) : new Color(1.00f, 1.00f, 1.00f, alpha),
                    glowIntensity: isStorm ? 0.90f : 1.01f,
                    edgeFeather: 0f,
                    pulseStrength: 0f,
                    renderQueueOffset: s.queueOff);
                SetSkyMaterialTextureBilinear(mat);
                if (isStorm && mat != null)
                {
                    mat.SetColor("_ShadowColor", new Color(0.08f, 0.12f, 0.28f, 1f));
                    mat.SetColor("_MidColor", new Color(0.24f, 0.33f, 0.56f, 1f));
                    mat.SetColor("_HighlightColor", new Color(0.72f, 0.82f, 0.98f, 1f));
                }

                // Register in dynamic map with gentle parallax drift & bob
                int key = 9500 + s.queueOff;
                _dynamicSprites[key] = new CutsceneActorRef
                {
                    Id = key,
                    SpriteId = spriteId,
                    Root = go,
                    Billboard = bb,
                    BasePos = pos,
                    IsDynamic = true,
                    IsStatic1x1 = true,
                    BaseAlpha = alpha,
                    DriftSpeedX = isStorm ? -0.20f : (s.flipX ? -0.055f : 0.065f),
                    BobAmpY = isStorm ? 0.038f : 0.022f,
                    BobFreq = isStorm ? (0.85f + s.queueOff * 0.04f) : (0.42f + s.queueOff * 0.02f),
                    BobPhase = s.queueOff * 1.13f,
                    SpawnTime = Time.time,
                };
            }
        }

        private IEnumerator RunSC100SlowZoomRoutine()
        {
            if (_cameraRig == null) yield break;
            ConfigureSkyVistaCamera();
            float startDist = 23.6f;
            float endDist = 20.8f;
            float dur = 7.6f;
            _cameraRig.SetCutsceneDistanceOverride(startDist, snap: true);

            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float ease = u * u * (3f - 2f * u);
                _cameraRig.SetCutsceneDistanceOverride(Mathf.Lerp(startDist, endDist, ease));
                t += Time.deltaTime;
                yield return null;
            }
            _cameraRig.SetCutsceneDistanceOverride(endDist);
            _skyZoomCoroutine = null;
        }

        private IEnumerator AnimateRainbowRevealRoutine(HD2DBillboardSprite bb, Vector3 spireWorldPos, float targetAlpha)
        {
            if (bb == null) yield break;
            HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Heal");
            SpawnRainbowSparkleBurst(spireWorldPos);

            // Warm sunlit diagonal anime God Rays streaming from upper-right across the Rainbow Castle (echoing the App Logo!)
            Material skyRayMat = null;
            var godRayShader = Resources.Load<Shader>("Shaders/NeoPixelGodRay")
                ?? Shader.Find("RainbowEngine/NeoPixelGodRay");
            if (godRayShader != null && _dynamicParent != null)
            {
                ComputeSkyVistaAxes(out Vector3 skyFwd, out Vector3 skyUp, out _, out Vector3 castleCenter, out _);
                skyRayMat = new Material(godRayShader) { name = "SC100_HeavenlyGodRayMat" };
                skyRayMat.SetColor("_BaseColor", new Color(1.00f, 0.94f, 0.74f, 0f));
                skyRayMat.SetFloat("_ShimmerSpeed", 0.30f);
                skyRayMat.SetFloat("_Softness", 2.85f);
                skyRayMat.renderQueue = 3016;

                var beamSpecs = new (float right, float up, float zRot, float w, float h)[]
                {
                    ( 4.6f, 2.8f, -28f, 3.8f, 15.5f),
                    ( 1.2f, 3.6f, -24f, 3.2f, 14.5f),
                    (-3.2f, 2.9f, -20f, 2.8f, 13.5f),
                };
                for (int i = 0; i < beamSpecs.Length; i++)
                {
                    var bs = beamSpecs[i];
                    var beam = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    beam.name = $"SC100_HeavenlyGodRay_{i}";
                    beam.transform.SetParent(_dynamicParent, false);
                    beam.transform.position = castleCenter + Vector3.right * bs.right + skyUp * bs.up + skyFwd * 1.15f;
                    beam.transform.rotation = Quaternion.Euler(SkyCameraPitchDeg, 0f, bs.zRot);
                    beam.transform.localScale = new Vector3(bs.w, bs.h, 1f);
                    var col = beam.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    var mr = beam.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = skyRayMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            // Graceful left-to-right Rainbow Arch sweep across the sunlit sky!
            float dur = 1.15f;
            float t = 0f;
            while (t < dur && bb != null)
            {
                float u = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - u, 2.6f);
                float alpha = targetAlpha * Mathf.Clamp01(u * 1.65f);
                float glow = Mathf.Lerp(1.65f, 1.38f, ease);
                bb.SetCutsceneVisualParams(alpha, ease, glow);
                if (skyRayMat != null)
                    skyRayMat.SetColor("_BaseColor", new Color(1.00f, 0.94f, 0.74f, 0.115f * ease));
                t += Time.deltaTime;
                yield return null;
            }
            if (bb != null) bb.SetCutsceneVisualParams(targetAlpha, 1f, 1.38f);
            if (skyRayMat != null)
                skyRayMat.SetColor("_BaseColor", new Color(1.00f, 0.94f, 0.74f, 0.115f));
        }

        private static Texture2D _sharedWaterMistTex;

        private static Texture2D GetOrCreateWaterMistTexture()
        {
            if (_sharedWaterMistTex != null) return _sharedWaterMistTex;
            const int sz = 16;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "HD2D_CastleWaterMistTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Crisp cel-pixel mist puff (2-step soft pixel falloff)
                    float a = r < 0.45f ? 0.95f : (r < 0.78f ? 0.55f : (r < 0.96f ? 0.22f : 0f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            _sharedWaterMistTex = tex;
            return tex;
        }

        /// <summary>
        /// Attaches a pixel-exact cel-shaded flowing waterfall overlay + airy falling spray mist directly to the
        /// floating castle quad (sprite 30) so both twin waterfalls pour continuously at 60fps in lockstep with castle bobbing.
        /// </summary>
        private void AttachCastleWaterfallEffect(Transform castleRoot, bool isStorm)
        {
            if (castleRoot == null) return;

            var maskTex = Resources.Load<Texture2D>("HD/vfx/castle_waterfall_mask");
            var wfShader = Resources.Load<Shader>("Shaders/HD2DCastleWaterfallFlow")
                ?? Shader.Find("RainbowEngine/HD2DCastleWaterfallFlow");
            if (maskTex != null && wfShader != null)
            {
                maskTex.filterMode = FilterMode.Point;
                maskTex.wrapMode = TextureWrapMode.Clamp;

                var wfGo = new GameObject("SC_CastleWaterfallFlow");
                wfGo.transform.SetParent(castleRoot, false);
                wfGo.transform.localPosition = new Vector3(0f, 0f, -0.025f);
                wfGo.transform.localRotation = Quaternion.identity;

                float hw = SkyCastleWorldSize * 0.5f;
                var mesh = new Mesh { name = "SC_CastleWaterfallQuad" };
                mesh.vertices = new[]
                {
                    new Vector3(-hw, 0f, 0f),
                    new Vector3( hw, 0f, 0f),
                    new Vector3( hw, SkyCastleWorldSize, 0f),
                    new Vector3(-hw, SkyCastleWorldSize, 0f),
                };
                mesh.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                };
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };

                var mf = wfGo.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                var mr = wfGo.AddComponent<MeshRenderer>();
                var mat = new Material(wfShader) { name = isStorm ? "SC102_WaterfallFlowMat" : "SC100_WaterfallFlowMat" };
                mat.SetTexture("_MaskTex", maskTex);
                if (isStorm)
                {
                    mat.SetColor("_DeepColor", new Color(0.24f, 0.36f, 0.64f, 1f));
                    mat.SetColor("_MidColor", new Color(0.52f, 0.69f, 0.94f, 1f));
                    mat.SetColor("_FoamColor", new Color(0.88f, 0.95f, 1.05f, 1f));
                    mat.SetFloat("_FlowSpeed", 0.46f);
                    mat.SetFloat("_Opacity", 0.72f);
                }
                else
                {
                    mat.SetColor("_DeepColor", new Color(0.50f, 0.69f, 0.90f, 1f));
                    mat.SetColor("_MidColor", new Color(0.80f, 0.92f, 1.00f, 1f));
                    mat.SetColor("_FoamColor", new Color(1.06f, 1.09f, 1.12f, 1f));
                    mat.SetFloat("_FlowSpeed", 0.36f);
                    mat.SetFloat("_Opacity", 0.70f);
                }
                mat.renderQueue = 3011; // Above castle (2450) & rainbow (3006), strictly below parting clouds (3030..3037)
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // Airy NeoPixel falling water-mist & droplets trailing gently off both waterfall tips
            var mistShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (mistShader == null) return;

            var mistMat = new Material(mistShader) { name = isStorm ? "SC102_WaterfallMistMat" : "SC100_WaterfallMistMat" };
            var mistTex = GetOrCreateWaterMistTexture();
            if (mistMat.HasProperty("_BaseMap")) mistMat.SetTexture("_BaseMap", mistTex);
            if (mistMat.HasProperty("_MainTex")) mistMat.SetTexture("_MainTex", mistTex);
            if (mistMat.HasProperty("_Surface")) mistMat.SetFloat("_Surface", 1f);
            if (mistMat.HasProperty("_Blend")) mistMat.SetFloat("_Blend", 0f); // Alpha blend
            if (mistMat.HasProperty("_SrcBlend")) mistMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mistMat.HasProperty("_DstBlend")) mistMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mistMat.HasProperty("_ZWrite")) mistMat.SetFloat("_ZWrite", 0f);
            mistMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mistMat.renderQueue = 3012;

            var emitters = new (string name, Vector3 localPos, Vector3 boxScale, float rate, float minSize, float maxSize)[]
            {
                ("SC_CastleMainWaterfallMist", new Vector3(0.245f * SkyCastleWorldSize, 0.115f * SkyCastleWorldSize, -0.04f), new Vector3(0.42f, 0.24f, 0.04f), 14f, 0.07f, 0.20f),
                ("SC_CastleSideWaterfallMist", new Vector3(0.385f * SkyCastleWorldSize, 0.155f * SkyCastleWorldSize, -0.04f), new Vector3(0.14f, 0.18f, 0.04f), 6f,  0.05f, 0.12f),
            };

            Color mistA = isStorm ? new Color(0.68f, 0.80f, 0.98f, 0.56f) : new Color(0.92f, 0.98f, 1.00f, 0.64f);
            Color mistB = isStorm ? new Color(0.46f, 0.60f, 0.88f, 0.44f) : new Color(0.75f, 0.90f, 1.00f, 0.50f);

            foreach (var e in emitters)
            {
                var pGo = new GameObject(e.name);
                pGo.transform.SetParent(castleRoot, false);
                pGo.transform.localPosition = e.localPos;
                pGo.transform.localRotation = Quaternion.identity;

                var ps = pGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.10f, 1.95f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
                main.startSize = new ParticleSystem.MinMaxCurve(e.minSize, e.maxSize);
                main.maxParticles = 64;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startColor = new ParticleSystem.MinMaxGradient(mistA, mistB);

                var em = ps.emission;
                em.rateOverTime = e.rate;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = e.boxScale;

                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(-0.14f, 0.18f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.55f, -0.26f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

                var szLife = ps.sizeOverLifetime;
                szLife.enabled = true;
                szLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.65f),
                    new Keyframe(0.35f, 1.05f),
                    new Keyframe(1f, 1.45f)));

                var colLife = ps.colorOverLifetime;
                colLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.20f), new GradientAlphaKey(0f, 1f) });
                colLife.color = grad;

                var pr = pGo.GetComponent<ParticleSystemRenderer>();
                pr.sharedMaterial = mistMat;
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
        }

        private void SpawnCastleSkyMotes(Transform castleRoot)
        {
            if (castleRoot == null) return;
            var go = new GameObject("SC100_CastleSkyMotes");
            go.transform.SetParent(castleRoot, false);
            go.transform.localPosition = new Vector3(0f, 2.2f, -0.3f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.35f, 1.28f, 0.82f, 0.95f),
                new Color(0.75f, 1.38f, 1.55f, 0.95f));

            var emission = ps.emission;
            emission.rateOverTime = 14f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(7.6f, 4.2f, 2.2f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.95f, 0.98f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureNeoPixelStarParticleRenderer(go, renderQueue: 3115);
        }

        private ParticleSystem SpawnRainbowSparkleBurst(Vector3 centerPos, bool spawnCrownBurst = true)
        {
            if (_dynamicParent == null) return null;

            // 1) Continuous prismatic 4-point star sparkles shimmering gracefully along the wide Rainbow Arch
            ComputeSkyVistaAxes(out Vector3 skyFwdSp, out Vector3 skyUpSp, out _, out _, out _);
            var go = new GameObject("SC100_RainbowSparkles");
            go.transform.SetParent(_dynamicParent, false);
            go.transform.position = centerPos - skyUpSp * 1.55f + skyFwdSp * 0.45f;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.50f);
            main.maxParticles = 110;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var prismGrad = new Gradient();
            prismGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.45f, 0.72f, 1.55f), 0.00f), // Luminous Violet
                    new GradientColorKey(new Color(0.55f, 1.45f, 1.60f), 0.30f), // Radiant Cyan
                    new GradientColorKey(new Color(1.55f, 1.42f, 0.58f), 0.65f), // Sunlit Gold
                    new GradientColorKey(new Color(1.55f, 0.68f, 0.92f), 1.00f), // Rose Coral
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(prismGrad) { mode = ParticleSystemGradientMode.RandomColor };

            var emission = ps.emission;
            emission.rateOverTime = 40f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(11.4f, 2.3f, 1.4f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.22f, 0.62f);
            vel.z = new ParticleSystem.MinMaxCurve(0.05f, 0.20f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.98f, 0.92f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1.0f, 0.22f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureNeoPixelStarParticleRenderer(go, renderQueue: 3118);

            // 2) One-shot golden-white Spire Crown starlight burst right when the Rainbow Arch sweeps over the spire!
            if (spawnCrownBurst)
            {
                var burstGo = new GameObject("SC100_SpireCrownBurst");
                burstGo.transform.SetParent(_dynamicParent, false);
                burstGo.transform.position = centerPos + new Vector3(0f, 0.25f, -0.35f);

                var bps = burstGo.AddComponent<ParticleSystem>();
                var bmain = bps.main;
                bmain.loop = false;
                bmain.duration = 2.0f;
                bmain.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
                bmain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
                bmain.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
                bmain.maxParticles = 40;
                bmain.simulationSpace = ParticleSystemSimulationSpace.World;
                bmain.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1.65f, 1.52f, 0.85f, 1f),
                    new Color(0.85f, 1.58f, 1.65f, 1f));

                var bem = bps.emission;
                bem.rateOverTime = 0f;
                bem.SetBursts(new[] { new ParticleSystem.Burst(0.25f, 28) });

                var bshape = bps.shape;
                bshape.shapeType = ParticleSystemShapeType.Circle;
                bshape.radius = 0.55f;

                var bcol = bps.colorOverLifetime;
                bcol.enabled = true;
                var bgrad = new Gradient();
                bgrad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.96f, 1f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0f, 1f) });
                bcol.color = bgrad;

                ConfigureNeoPixelStarParticleRenderer(burstGo, renderQueue: 3120);
            }

            return ps;
        }

        // ==================== SC102 Seven Rainbow Gems Shatter Choreography ====================
        // Visually mirrors SC100's Floating Rainbow Castle & star-fairy motif while delivering a dramatic storm-shatter climax.

        /// <summary>
        /// Canonical 7-color prismatic palette for SC102's seven scattering Rainbow Gems (NPC IDs 31..37: Red..Violet).
        /// </summary>
        public static Color ResolveSC102RainbowGemColor(int npcId)
        {
            switch (npcId)
            {
                case 31: return new Color(1.00f, 0.23f, 0.31f, 1f); // Ruby Red
                case 32: return new Color(1.00f, 0.56f, 0.14f, 1f); // Amber Orange
                case 33: return new Color(1.00f, 0.89f, 0.22f, 1f); // Sunlit Topaz Yellow
                case 34: return new Color(0.18f, 0.92f, 0.42f, 1f); // Emerald Green
                case 35: return new Color(0.16f, 0.89f, 1.00f, 1f); // Celestial Aquamarine
                case 36: return new Color(0.28f, 0.49f, 1.00f, 1f); // Royal Sapphire Blue
                case 37: return new Color(0.78f, 0.35f, 1.00f, 1f); // Amethyst Violet
                default: return new Color(0.45f, 0.86f, 1.00f, 1f);
            }
        }

        /// <summary>
        /// Radial world-space (X, Z) fan scatter vectors for SC102's seven Rainbow Gems (NPC IDs 31..37),
        /// spreading across all 7 compass arcs instead of bunching 3 gems flat along the bottom edge.
        /// </summary>
        public static Vector2 ResolveSC102GemScatterVector(int npcId)
        {
            switch (npcId)
            {
                case 31: return new Vector2(-17.0f,  8.5f); // NW high sky (Red)
                case 32: return new Vector2(-19.0f,  1.5f); // W horizon (Orange)
                case 33: return new Vector2(-13.5f, -9.5f); // SW continent (Yellow)
                case 34: return new Vector2(  0.0f, -13.5f);// S heartland (Green)
                case 35: return new Vector2( 13.5f, -9.5f); // SE continent (Cyan)
                case 36: return new Vector2( 19.0f,  1.5f); // E horizon (Blue)
                case 37: return new Vector2( 17.0f,  8.5f); // NE high sky (Violet)
                default: return new Vector2(0f, -12.0f);
            }
        }

        private void CacheSC102SkyBackdropMaterial()
        {
            var skyObj = GameObject.Find("HD2D_SkyBackdrop");
            if (skyObj == null) return;
            var mr = skyObj.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial != null)
            {
                _sc102SkyBackdropMat = mr.sharedMaterial;
            }
        }

        private IEnumerator RunSC102StormCameraRoutine()
        {
            if (_cameraRig == null) yield break;
            ConfigureSkyVistaCamera();
            // Mirror SC100's ending distance (20.6f) so players immediately recognize the SAME monumental Rainbow Castle!
            float startDist = 20.8f;
            float tensionDist = 20.0f;
            float lonelyEndDist = 23.6f;
            _cameraRig.SetCutsceneDistanceOverride(startDist, snap: true);

            // Phase 1: Brooding slight push-in while the Rainbow Pillar flickers & overloads
            float t = 0f;
            float phase1Dur = 2.6f;
            while (t < phase1Dur && !_sc102ShatterTriggered)
            {
                float u = Mathf.Clamp01(t / phase1Dur);
                float ease = u * u * (3f - 2f * u);
                _cameraRig.SetCutsceneDistanceOverride(Mathf.Lerp(startDist, tensionDist, ease));
                t += Time.deltaTime;
                yield return null;
            }

            // Hold taut until shatter triggers (in case script timing varies)
            float waitGuard = 0f;
            while (!_sc102ShatterTriggered && waitGuard < 4f)
            {
                waitGuard += Time.deltaTime;
                yield return null;
            }

            // Phase 2: After the 7 gems burst outward and the Rainbow vanishes, slowly pull back to frame the lonely castle in storm clouds
            float pullStartDist = tensionDist;
            float pullDur = 4.2f;
            float pt = 0f;
            while (pt < pullDur)
            {
                float u = Mathf.Clamp01(pt / pullDur);
                float ease = 1f - Mathf.Pow(1f - u, 2.4f);
                _cameraRig.SetCutsceneDistanceOverride(Mathf.Lerp(pullStartDist, lonelyEndDist, ease));
                pt += Time.deltaTime;
                yield return null;
            }
            _cameraRig.SetCutsceneDistanceOverride(lonelyEndDist);
            _skyZoomCoroutine = null;
        }

        private IEnumerator RunSC102StormLightningRoutine(Vector3 castlePos)
        {
            // Atmospheric sheet-lightning flashes in the storm clouds build tension before the single climactic PixelFX strike on the castle!
            yield return new WaitForSeconds(0.75f);
            if (!_sc102ShatterTriggered)
            {
                TriggerSC102LightningPulse(0.54f, 0.22f, castlePos + new Vector3(-5.8f, 0.20f, 3.60f), spawnPixelFxBolt: false);
            }
            yield return new WaitForSeconds(1.05f);
            if (!_sc102ShatterTriggered)
            {
                TriggerSC102LightningPulse(0.64f, 0.22f, castlePos + new Vector3(4.5f, 0.20f, 3.20f), spawnPixelFxBolt: false);
            }
            _sc102StormLightningCoroutine = null;
        }

        private void TriggerSC102LightningPulse(
            float intensity,
            float duration,
            Vector3 boltAnchorWorld,
            bool spawnPixelFxBolt = false,
            float boltHeight = 10.5f,
            bool flipX = false,
            float intensityScale = 1.0f,
            bool behindClouds = false)
        {
            HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Thunder");
            StartCoroutine(LightningFlashRoutine(intensity, duration));
            if (spawnPixelFxBolt)
            {
                StartCoroutine(PlaySC102PixelFxThunderRoutine(boltAnchorWorld, boltHeight, flipX, intensityScale, behindClouds));
            }
        }

        private IEnumerator LightningFlashRoutine(float intensity, float duration)
        {
            if (_sc102SkyBackdropMat == null) CacheSC102SkyBackdropMaterial();

            // Atmospheric sheet-lightning illumination through the storm cloud clefts
            float t = 0f;
            while (t < duration)
            {
                float u = Mathf.Clamp01(t / duration);
                float env = u < 0.35f
                    ? (1f - u / 0.35f) * 0.95f
                    : (u < 0.56f ? ((u - 0.35f) / 0.21f) * 0.78f : (1f - (u - 0.56f) / 0.44f) * 0.78f);
                float flash = Mathf.Clamp01(env) * intensity;
                if (_sc102SkyBackdropMat != null && _sc102SkyBackdropMat.HasProperty("_LightningFlash"))
                {
                    _sc102SkyBackdropMat.SetFloat("_LightningFlash", flash);
                }
                t += Time.deltaTime;
                yield return null;
            }

            if (_sc102SkyBackdropMat != null && _sc102SkyBackdropMat.HasProperty("_LightningFlash"))
            {
                _sc102SkyBackdropMat.SetFloat("_LightningFlash", 0f);
            }
        }

        /// <summary>
        /// Plays the SC102 aerial PixelFX dual-pass lightning flipbook (VFX/Flipbooks/sky_thunder + sky_thunder_glow,
        /// 5x4 grid, 20 frames): pure sky-strike bolt with 360-degree starburst electric tip and zero flat ground impact.
        /// </summary>
        private IEnumerator PlaySC102PixelFxThunderRoutine(Vector3 strikeWorldPos, float worldHeight, bool flipX, float intensityScale, bool behindClouds = false)
        {
            if (_dynamicParent == null) yield break;
            var baseTex = Resources.Load<Texture2D>("VFX/Flipbooks/sky_thunder");
            if (baseTex == null) yield break;
            var glowTex = Resources.Load<Texture2D>("VFX/Flipbooks/sky_thunder_glow");

            baseTex.filterMode = FilterMode.Point;
            if (glowTex != null) glowTex.filterMode = FilterMode.Point;

            var shader = Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("RainbowEngine/HD2DVfxBillboard")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) yield break;

            const int cols = 5;
            const int rows = 4;
            const int totalFrames = 20;
            const float fps = 24f;
            float aspect = 240f / 264f;
            float worldW = worldHeight * aspect;
            // Starburst electric tip sits at y=198/264 = 75% from top => 25% from bottom of quad
            float bottomOffset = -worldHeight * 0.25f;

            var root = new GameObject("SC102_PixelFxSkyThunder");
            root.transform.SetParent(_dynamicParent, false);
            root.transform.position = strikeWorldPos;
            root.transform.rotation = Quaternion.Euler(SkyCameraPitchDeg, 0f, 0f);

            var quadMesh = new Mesh { name = "SC102_PixelFxSkyQuad" };
            quadMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3( 0.5f, 0f, 0f),
                new Vector3( 0.5f, 1f, 0f),
                new Vector3(-0.5f, 1f, 0f),
            };
            quadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            quadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };

            Material BuildLayer(string layerName, Texture2D tex, bool additive, Color tint, int queue, float zOff)
            {
                var go = new GameObject(layerName);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0f, bottomOffset, zOff);
                go.transform.localScale = new Vector3(flipX ? -worldW : worldW, worldHeight, 1f);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = quadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mat = new Material(shader);
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_SrcBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
                mat.SetFloat("_Cull", 0f);
                mat.renderQueue = queue;
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                return mat;
            }

            int baseQueue = behindClouds ? 3014 : 3132;
            int glowQueue = behindClouds ? 3016 : 3134;
            var baseMat = BuildLayer(
                "BaseColor",
                baseTex,
                additive: false,
                tint: new Color(0.98f, 0.99f, 1.00f, Mathf.Clamp01(0.98f * intensityScale)),
                queue: baseQueue,
                zOff: 0f);

            Material glowMat = null;
            if (glowTex != null)
            {
                float g = 2.60f * intensityScale;
                glowMat = BuildLayer(
                    "HdrGlow",
                    glowTex,
                    additive: true,
                    tint: new Color(0.72f * g, 0.92f * g, 1.20f * g, 1f),
                    queue: glowQueue,
                    zOff: -0.02f);
            }

            float cellW = 1f / cols;
            float cellH = 1f / rows;
            float totalDur = totalFrames / fps;
            float elapsed = 0f;

            while (elapsed < totalDur && root != null)
            {
                int frame = Mathf.Clamp(Mathf.FloorToInt(elapsed * fps), 0, totalFrames - 1);
                int colIdx = frame % cols;
                int rowFromTop = frame / cols;
                float uOff = colIdx * cellW;
                float vOff = 1f - (rowFromTop + 1) * cellH;
                var st = new Vector4(cellW, cellH, uOff, vOff);
                baseMat.SetVector("_BaseMap_ST", st);
                if (glowMat != null) glowMat.SetVector("_BaseMap_ST", st);

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (baseMat != null) Destroy(baseMat);
            if (glowMat != null) Destroy(glowMat);
            if (quadMesh != null) Destroy(quadMesh);
            if (root != null) Destroy(root);
        }

        private void TriggerSC102GemShatterClimax(Vector3 towerCenter)
        {
            // 1) Crisp damped screen shake, thunder+shatter SFX & climactic aerial PixelFX sky-thunder striking straight into the Rainbow Castle spire!
            _cameraRig?.TriggerCutsceneShake(0.36f, 0.48f);
            HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Explode");
            TriggerSC102LightningPulse(0.76f, 0.28f, towerCenter + new Vector3(0.0f, 0.55f, 0.65f), spawnPixelFxBolt: true, boltHeight: 12.2f, flipX: false, intensityScale: 1.15f, behindClouds: false);

            // 2) Dual-layer soft prismatic shockwave halo radiating from the Rainbow Castle spire
            StartCoroutine(RunSC102ShockwaveRingRoutine(towerCenter));

            // 3) Vivid 7-color radial starlight shatter burst at the castle crown
            if (_dynamicParent == null) return;
            var burstGo = new GameObject("SC102_GemShatterBurst");
            burstGo.transform.SetParent(_dynamicParent, false);
            burstGo.transform.position = towerCenter + new Vector3(0f, 0.45f, 0.2f);

            var ps = burstGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = 2.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.4f, 7.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.30f, 0.72f);
            main.maxParticles = 96;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shatterGrad = new Gradient();
            shatterGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.90f, 0.45f, 0.55f), 0.00f),
                    new GradientColorKey(new Color(1.90f, 1.55f, 0.38f), 0.28f),
                    new GradientColorKey(new Color(0.38f, 1.85f, 0.92f), 0.55f),
                    new GradientColorKey(new Color(0.45f, 0.92f, 1.95f), 0.78f),
                    new GradientColorKey(new Color(1.55f, 0.62f, 1.95f), 1.00f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(shatterGrad) { mode = ParticleSystemGradientMode.RandomColor };

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 64) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.65f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fadeGrad = new Gradient();
            fadeGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.88f, 0.94f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = fadeGrad;

            ConfigureNeoPixelStarParticleRenderer(burstGo, renderQueue: 3144);
            Destroy(burstGo, 3.2f);
        }

        private IEnumerator RunSC102ShockwaveRingRoutine(Vector3 center)
        {
            if (_dynamicParent == null) yield break;
            var ringTex = Resources.Load<Texture2D>("HD/vfx/neopixel_magic_ring");
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (ringTex == null || shader == null) yield break;
            ringTex.filterMode = FilterMode.Point;
            ringTex.wrapMode = TextureWrapMode.Clamp;

            var root = new GameObject("SC102_NeoPixelPrismShockwave");
            root.transform.SetParent(_dynamicParent, false);
            var cam = Camera.main;
            ComputeSkyVistaAxes(out _, out Vector3 skyUpShock, out _, out _, out _);
            // Center around the castle upper keep & crown so the expanding ring stays cleanly inside the letterbox frame
            Vector3 shockPos = center - skyUpShock * 1.65f;
            if (cam != null)
                shockPos -= cam.transform.forward * 1.4f;
            root.transform.position = shockPos;

            Material CreateRingMat(string matName, Color tint, int queue)
            {
                var mat = new Material(shader) { name = matName };
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", ringTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", ringTex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = queue;
                return mat;
            }

            GameObject CreateRingQuad(string qName, Material mat, float localZ)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = qName;
                q.transform.SetParent(root.transform, false);
                q.transform.localPosition = new Vector3(0f, 0f, localZ);
                var col = q.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                return q;
            }

            var outerMat = CreateRingMat("SC102_ShockOuterMat", new Color(0.75f, 1.35f, 2.05f, 0.85f), 3138);
            var innerMat = CreateRingMat("SC102_ShockInnerMat", new Color(1.95f, 1.72f, 1.15f, 0.90f), 3139);
            var outerQuad = CreateRingQuad("OuterArcaneRing", outerMat, 0.02f);
            var innerQuad = CreateRingQuad("InnerStarRing", innerMat, -0.02f);

            float dur = 0.48f;
            float t = 0f;
            while (t < dur && root != null)
            {
                float u = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - u, 2.6f);
                float fade = (1f - u) * (1f - u);

                if (cam != null)
                    root.transform.rotation = cam.transform.rotation;

                float outerSize = Mathf.Lerp(1.1f, 7.6f, ease);
                float innerSize = Mathf.Lerp(0.75f, 5.4f, ease);
                outerQuad.transform.localScale = new Vector3(outerSize, outerSize, 1f);
                innerQuad.transform.localScale = new Vector3(innerSize, innerSize, 1f);
                outerQuad.transform.localRotation = Quaternion.Euler(0f, 0f, u * 42f);
                innerQuad.transform.localRotation = Quaternion.Euler(0f, 0f, -u * 68f);

                var oc = new Color(Mathf.Lerp(0.70f, 1.25f, u), Mathf.Lerp(1.35f, 0.72f, u), 2.00f, 0.82f * fade);
                var ic = new Color(1.95f, 1.78f, 1.30f, 0.92f * fade);
                if (outerMat.HasProperty("_BaseColor")) outerMat.SetColor("_BaseColor", oc);
                if (outerMat.HasProperty("_Color")) outerMat.SetColor("_Color", oc);
                if (innerMat.HasProperty("_BaseColor")) innerMat.SetColor("_BaseColor", ic);
                if (innerMat.HasProperty("_Color")) innerMat.SetColor("_Color", ic);

                t += Time.deltaTime;
                yield return null;
            }
            if (outerMat != null) Destroy(outerMat);
            if (innerMat != null) Destroy(innerMat);
            if (root != null) Destroy(root);
        }

        private void ExtinguishSC102RainbowAfterShatter(Vector3 rainbowPos)
        {
            // 1) Immediately stop the rising SC100-style rainbow sparkles so zero particles linger after "彩虹也随之消失"
            if (_sc102RainbowSparklesPs != null)
            {
                var em = _sc102RainbowSparklesPs.emission;
                em.enabled = false;
                _sc102RainbowSparklesPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                _sc102RainbowSparklesPs = null;
            }

            // 2) Short, melancholic falling prismatic embers drifting downward as the Rainbow fades away
            if (_dynamicParent != null)
            {
                var emberGo = new GameObject("SC102_RainbowFadeEmbers");
                emberGo.transform.SetParent(_dynamicParent, false);
                emberGo.transform.position = rainbowPos + new Vector3(0f, 1.2f, 0f);

                var ps = emberGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = false;
                main.duration = 1.6f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
                main.maxParticles = 48;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emberGrad = new Gradient();
                emberGrad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.30f, 0.72f, 1.45f), 0.0f),
                        new GradientColorKey(new Color(0.62f, 1.15f, 1.48f), 0.5f),
                        new GradientColorKey(new Color(1.35f, 0.92f, 0.62f), 1.0f),
                    },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.95f, 1f) });
                main.startColor = new ParticleSystem.MinMaxGradient(emberGrad) { mode = ParticleSystemGradientMode.RandomColor };

                var em = ps.emission;
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 32) });

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(3.8f, 2.4f, 2.2f);

                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.x = new ParticleSystem.MinMaxCurve(-0.9f, -0.3f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.10f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.8f, -0.25f);

                var col = ps.colorOverLifetime;
                col.enabled = true;
                var fade = new Gradient();
                fade.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.65f, 0.78f, 1f), 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.55f, 0.45f), new GradientAlphaKey(0f, 1f) });
                col.color = fade;

                ConfigureNeoPixelStarParticleRenderer(emberGo, renderQueue: 3144);
                Destroy(emberGo, 3.0f);
            }

            // 3) Smoothly dim the castle sky halo so the stormy night closes in around the now-rainbowless castle
            StartCoroutine(FadeSC102SkyHaloAfterExtinguish());
        }

        private IEnumerator FadeSC102SkyHaloAfterExtinguish()
        {
            if (_sc102SkyBackdropMat == null) CacheSC102SkyBackdropMaterial();
            if (_sc102SkyBackdropMat == null || !_sc102SkyBackdropMat.HasProperty("_HaloStrength")) yield break;

            float startHalo = _sc102SkyBackdropMat.GetFloat("_HaloStrength");
            float endHalo = 0.08f;
            float dur = 1.65f;
            float t = 0f;
            while (t < dur && _sc102SkyBackdropMat != null)
            {
                float u = Mathf.Clamp01(t / dur);
                _sc102SkyBackdropMat.SetFloat("_HaloStrength", Mathf.Lerp(startHalo, endHalo, u * u * (3f - 2f * u)));
                t += Time.deltaTime;
                yield return null;
            }
            if (_sc102SkyBackdropMat != null) _sc102SkyBackdropMat.SetFloat("_HaloStrength", endHalo);
        }

        private static void AttachSC102RainbowGemVfx(Transform parent, Color gemColor)
        {
            // 1) Sword of Convallaria NeoPixel scrolling energy ribbon (UV scroll + pixel snap + pixel-block tail dissolve!)
            var ribbonGo = new GameObject("SC102_GemCometRibbon");
            ribbonGo.transform.SetParent(parent, false);
            ribbonGo.transform.localPosition = new Vector3(0f, 0.37f, 0.05f);
            var tr = ribbonGo.AddComponent<TrailRenderer>();
            tr.time = 0.88f;
            tr.minVertexDistance = 0.06f;
            tr.startWidth = 0.44f;
            tr.endWidth = 0.03f;
            tr.numCapVertices = 2;
            tr.numCornerVertices = 2;
            tr.textureMode = LineTextureMode.Tile;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var rGrad = new Gradient();
            Color coreBright = Color.Lerp(gemColor, Color.white, 0.32f);
            Color deepTail = new Color(gemColor.r * 0.92f, gemColor.g * 0.92f, gemColor.b * 0.92f);
            rGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(coreBright, 0.00f),
                    new GradientColorKey(gemColor,   0.26f),
                    new GradientColorKey(deepTail,   1.00f),
                },
                new[]
                {
                    new GradientAlphaKey(0.94f, 0.00f),
                    new GradientAlphaKey(0.68f, 0.45f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            tr.colorGradient = rGrad;
            tr.sharedMaterial = GetSharedNeoPixelEnergyTrailMaterial();

            // 2) Ethereal pulsing NeoPixel arcane ring aura wrapping gracefully around the floating star-crystal!
            var coreGo = new GameObject("SC102_GemArcaneRing");
            coreGo.transform.SetParent(parent, false);
            coreGo.transform.localPosition = new Vector3(0f, 0.37f, 0.07f);
            var corePs = coreGo.AddComponent<ParticleSystem>();
            var cMain = corePs.main;
            cMain.loop = true;
            cMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.62f);
            cMain.startSpeed = 0f;
            cMain.startSize = new ParticleSystem.MinMaxCurve(0.84f, 1.02f);
            cMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            cMain.maxParticles = 3;
            cMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            cMain.startColor = new Color(gemColor.r * 1.35f, gemColor.g * 1.35f, gemColor.b * 1.35f, 0.56f);
            var cEm = corePs.emission;
            cEm.rateOverTime = 4.2f;
            var cShape = corePs.shape;
            cShape.enabled = false;
            var cRot = corePs.rotationOverLifetime;
            cRot.enabled = true;
            cRot.z = new ParticleSystem.MinMaxCurve(0.75f);
            var cSize = corePs.sizeOverLifetime;
            cSize.enabled = true;
            cSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.72f),
                new Keyframe(0.55f, 1.05f),
                new Keyframe(1f, 1.24f)));
            var cCol = corePs.colorOverLifetime;
            cCol.enabled = true;
            var cGrad = new Gradient();
            cGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(gemColor, 1f) },
                new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.68f, 0.25f), new GradientAlphaKey(0f, 1f) });
            cCol.color = cGrad;
            ConfigureNeoPixelMagicRingParticleRenderer(coreGo, renderQueue: 3142);

            // 3) Trailing crisp SoC pixel star-sparks fluttering off each comet arc!
            var trailGo = new GameObject("SC102_GemSparkleTrail");
            trailGo.transform.SetParent(parent, false);
            trailGo.transform.localPosition = new Vector3(0f, 0.37f, 0.04f);
            var ps = trailGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.46f);
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(gemColor.r * 1.65f, gemColor.g * 1.65f, gemColor.b * 1.65f, 1f),
                new Color(Mathf.Lerp(gemColor.r, 1f, 0.50f) * 1.60f, Mathf.Lerp(gemColor.g, 1f, 0.50f) * 1.60f, Mathf.Lerp(gemColor.b, 1f, 0.50f) * 1.60f, 1f));

            var em = ps.emission;
            em.rateOverTime = 36f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.28f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(gemColor, 1f) },
                new[] { new GradientAlphaKey(1.0f, 0f), new GradientAlphaKey(0.78f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureNeoPixelStarParticleRenderer(trailGo, renderQueue: 3144);
        }

        private static void AttachFairyTrailParticles(Transform parent, bool isClearBlueSky)
        {
            // 1) Silky HDR cyan-to-gold luminous comet ribbon tracing the Fairy's flight arc!
            var ribbonGo = new GameObject("SC100_FairyRibbon");
            ribbonGo.transform.SetParent(parent, false);
            ribbonGo.transform.localPosition = new Vector3(0f, 0.42f, 0.02f);
            var tr = ribbonGo.AddComponent<TrailRenderer>();
            tr.time = 0.58f;
            tr.minVertexDistance = 0.08f;
            tr.startWidth = 0.36f;
            tr.endWidth = 0.0f;
            tr.numCapVertices = 4;
            tr.numCornerVertices = 4;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var rGrad = new Gradient();
            rGrad.SetKeys(
                isClearBlueSky
                    ? new[]
                    {
                        new GradientColorKey(new Color(0.95f, 1.00f, 1.00f), 0.0f),
                        new GradientColorKey(new Color(0.32f, 0.90f, 1.00f), 0.38f),
                        new GradientColorKey(new Color(1.00f, 0.92f, 0.52f), 1.0f),
                    }
                    : new[]
                    {
                        new GradientColorKey(new Color(0.90f, 0.96f, 1.00f), 0.0f),
                        new GradientColorKey(new Color(0.45f, 0.78f, 1.00f), 0.5f),
                        new GradientColorKey(new Color(1.00f, 0.80f, 0.42f), 1.0f),
                    },
                new[]
                {
                    new GradientAlphaKey(0.88f, 0.0f),
                    new GradientAlphaKey(0.42f, 0.45f),
                    new GradientAlphaKey(0.0f, 1.0f),
                });
            tr.colorGradient = rGrad;
            tr.textureMode = LineTextureMode.Tile;
            tr.sharedMaterial = GetSharedNeoPixelEnergyTrailMaterial();

            // 2) Crisp NeoPixel 4-point celestial star-dust particles fluttering behind the Fairy!
            var go = new GameObject("SC100_FairyTrail");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.42f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.58f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.42f);
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = isClearBlueSky
                ? new ParticleSystem.MinMaxGradient(new Color(0.68f, 1.55f, 1.65f, 1f), new Color(1.60f, 1.48f, 0.78f, 1f))
                : new ParticleSystem.MinMaxGradient(new Color(0.65f, 1.25f, 1.60f, 1f), new Color(1.50f, 1.25f, 0.68f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = 42f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.28f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.96f, 1f), 1f) },
                new[] { new GradientAlphaKey(1.0f, 0f), new GradientAlphaKey(0.75f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureNeoPixelStarParticleRenderer(go, renderQueue: 3144);
        }

        private static Material _sharedCutsceneSparkleMat;
        private static Material _sharedCutsceneRibbonMat;
        private static Material _sharedNeoPixelEnergyTrailMat;
        private static Material _sharedNeoPixelStarMat;
        private static Material _sharedNeoPixelRingMat;

        private static Material GetSharedNeoPixelEnergyTrailMaterial()
        {
            if (_sharedNeoPixelEnergyTrailMat != null) return _sharedNeoPixelEnergyTrailMat;
            var shader = Resources.Load<Shader>("Shaders/NeoPixelVfxTrail")
                ?? Shader.Find("RainbowEngine/NeoPixelVfxTrail");
            if (shader == null) return GetSharedCutsceneRibbonMaterial();

            var mat = new Material(shader) { name = "NeoPixel_EnergyTrailMat" };
            var tex = Resources.Load<Texture2D>("HD/vfx/neopixel_energy_trail");
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Repeat;
                mat.SetTexture("_BaseMap", tex);
            }
            mat.SetColor("_BaseColor", new Color(1.48f, 1.48f, 1.48f, 1f));
            mat.SetFloat("_ScrollSpeed", 1.8f);
            mat.SetFloat("_TileX", 0.55f);
            mat.SetFloat("_PixelSnap", 72f);
            mat.SetFloat("_DissolveStrength", 0.68f);
            mat.SetFloat("_CoreBoost", 0.34f);
            mat.renderQueue = 3143;
            _sharedNeoPixelEnergyTrailMat = mat;
            return _sharedNeoPixelEnergyTrailMat;
        }

        private static void ConfigureNeoPixelStarParticleRenderer(GameObject go, int renderQueue = 3144)
        {
            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr == null) return;
            if (_sharedNeoPixelStarMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
                var mat = new Material(shader) { name = "NeoPixel_StarSparkMat" };
                var tex = Resources.Load<Texture2D>("HD/vfx/neopixel_star_spark");
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = renderQueue;
                _sharedNeoPixelStarMat = mat;
            }
            pr.sharedMaterial = _sharedNeoPixelStarMat;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private static void ConfigureNeoPixelMagicRingParticleRenderer(GameObject go, int renderQueue = 3142)
        {
            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr == null) return;
            if (_sharedNeoPixelRingMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
                var mat = new Material(shader) { name = "NeoPixel_MagicRingMat" };
                var tex = Resources.Load<Texture2D>("HD/vfx/neopixel_magic_ring");
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = renderQueue;
                _sharedNeoPixelRingMat = mat;
            }
            pr.sharedMaterial = _sharedNeoPixelRingMat;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private static Material GetSharedCutsceneRibbonMaterial()
        {
            if (_sharedCutsceneRibbonMat != null) return _sharedCutsceneRibbonMat;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "SC100_FairyRibbonMat" };
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int py = 0; py < 32; py++)
            {
                float dy = Mathf.Abs((py - 15.5f) / 15.5f);
                float a = Mathf.Pow(Mathf.Clamp01(1f - dy), 1.8f);
                for (int px = 0; px < 32; px++)
                {
                    tex.SetPixel(px, py, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3145;
            _sharedCutsceneRibbonMat = mat;
            return _sharedCutsceneRibbonMat;
        }

        private static void ConfigureSoftAdditiveParticleRenderer(GameObject go)
        {
            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr == null) return;
            if (_sharedCutsceneSparkleMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
                var mat = new Material(shader) { name = "SC100_StarSparkleMat" };
                // Crisp 64x64 4-point celestial JRPG star glint texture (far cleaner than round blobs!)
                var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int py = 0; py < 64; py++)
                {
                    for (int px = 0; px < 64; px++)
                    {
                        float dx = (px - 31.5f) / 31.5f;
                        float dy = (py - 31.5f) / 31.5f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float starH = Mathf.Exp(-(Mathf.Abs(dx) * 3.2f + Mathf.Abs(dy) * 16.0f));
                        float starV = Mathf.Exp(-(Mathf.Abs(dy) * 3.2f + Mathf.Abs(dx) * 16.0f));
                        float core = Mathf.Exp(-r * r * 14.0f);
                        float halo = Mathf.Exp(-r * r * 4.5f) * 0.35f;
                        float edge = Mathf.Clamp01((1.0f - r) * 4.0f);
                        float a = Mathf.Clamp01((starH + starV + core + halo) * edge);
                        tex.SetPixel(px, py, new Color(1f, 1f, 1f, a));
                    }
                }
                tex.Apply(false, true);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3150;
                _sharedCutsceneSparkleMat = mat;
            }
            pr.sharedMaterial = _sharedCutsceneSparkleMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private static void ParseAnimGrid(string animType, out int cols, out int rows)
        {
            cols = 1;
            rows = 1;
            if (string.IsNullOrWhiteSpace(animType)) return;
            var parts = animType.Split('*');
            if (parts.Length >= 2)
            {
                if (int.TryParse(parts[0], out int r) && r > 0) rows = r;
                if (int.TryParse(parts[1], out int c) && c > 0) cols = c;
            }
        }

        // =====================================================================
        // SC101 (开场动画2：和平的亚辛大陆) — HD-2D Miniature Montage & Living Town
        // =====================================================================

        private void SetupSC101PeacefulTownMontage()
        {
            ClearSC101MontageVisuals();

            // 1. Intimate handcrafted miniature diorama camera framing + safe edge margin (zero west-wall void!)
            if (_cameraRig != null)
            {
                _cameraRig.SetCutscenePitchOverride(43f, snap: false);
                _cameraRig.SetCutsceneDistanceOverride(17.8f, snap: false);
                _cameraRig.SetCutsceneExtraEdgeMargin(1.6f, snap: true);
            }

            _sc101AtmosphereRoot = new GameObject("SC101_PeacefulTownEnsemble");
            if (_dynamicParent != null) _sc101AtmosphereRoot.transform.SetParent(_dynamicParent, false);

            // 2. Crisp pixel-art emote speech bubbles above conversing & happy villagers across all 3 montage shots:
            //    0 = Music Note (♪), 1 = Warm Heart (♥), 2 = Friendly Chat Dots (···)
            //    (Place garden chat bubble on back-row npc#4 so front-row npc#3's face is never occluded!)
            SpawnSC101EmoteBubble(npcId: 4,  fallbackX: 10f, fallbackY: 15f, iconKind: 1, phaseOffset: 0.4f, cyclePeriod: 3.0f); // Garden path chat ♥
            SpawnSC101EmoteBubble(npcId: 1,  fallbackX: 7f,  fallbackY: 12f, iconKind: 0, phaseOffset: 0.9f, cyclePeriod: 3.4f); // West cottage ♪
            SpawnSC101EmoteBubble(npcId: 5,  fallbackX: 5f,  fallbackY: 24f, iconKind: 1, phaseOffset: 0.2f, cyclePeriod: 3.0f); // Dining cottage A ♥
            SpawnSC101EmoteBubble(npcId: 6,  fallbackX: 6f,  fallbackY: 25f, iconKind: 2, phaseOffset: 1.4f, cyclePeriod: 3.0f); // Dining cottage B ···
            SpawnSC101EmoteBubble(npcId: 8,  fallbackX: 10f, fallbackY: 25f, iconKind: 0, phaseOffset: 0.5f, cyclePeriod: 3.2f); // Hearth table ♪
            SpawnSC101EmoteBubble(npcId: 9,  fallbackX: 11f, fallbackY: 26f, iconKind: 2, phaseOffset: 1.9f, cyclePeriod: 3.2f); // Hearth table ···
            SpawnSC101EmoteBubble(npcId: 11, fallbackX: 30f, fallbackY: 10f, iconKind: 2, phaseOffset: 0.3f, cyclePeriod: 3.1f); // Royal council ···
            SpawnSC101EmoteBubble(npcId: 12, fallbackX: 31f, fallbackY: 11f, iconKind: 0, phaseOffset: 1.6f, cyclePeriod: 3.1f); // Royal council ♪
            SpawnSC101EmoteBubble(npcId: 13, fallbackX: 29f, fallbackY: 18f, iconKind: 1, phaseOffset: 0.9f, cyclePeriod: 3.4f); // East cottage ♥

            // 3. Delicate fluttering pixel butterflies weaving over garden paths, fountains & palace courtyard
            SpawnSC101Butterfly(tileX: 9.8f,  tileY: 14.2f, radiusX: 1.4f, radiusZ: 1.1f, baseY: 1.25f, speed: 1.15f, phase: 0.0f, tint: new Color(1.00f, 0.92f, 0.38f)); // Sunny gold
            SpawnSC101Butterfly(tileX: 11.4f, tileY: 18.2f, radiusX: 1.6f, radiusZ: 1.2f, baseY: 1.35f, speed: 0.95f, phase: 1.7f, tint: new Color(1.00f, 0.80f, 0.90f)); // Sakura pink
            SpawnSC101Butterfly(tileX: 14.5f, tileY: 19.0f, radiusX: 1.7f, radiusZ: 1.3f, baseY: 1.20f, speed: 1.05f, phase: 3.1f, tint: new Color(0.95f, 0.99f, 1.00f)); // Snow white (West fountain)
            SpawnSC101Butterfly(tileX: 18.0f, tileY: 20.5f, radiusX: 1.8f, radiusZ: 1.2f, baseY: 1.30f, speed: 0.92f, phase: 4.4f, tint: new Color(1.00f, 0.92f, 0.42f)); // Sunny gold (Promenade)
            SpawnSC101Butterfly(tileX: 22.5f, tileY: 19.0f, radiusX: 1.7f, radiusZ: 1.3f, baseY: 1.22f, speed: 1.12f, phase: 2.3f, tint: new Color(0.95f, 0.99f, 1.00f)); // Snow white (East fountain)
            SpawnSC101Butterfly(tileX: 26.8f, tileY: 15.5f, radiusX: 1.5f, radiusZ: 1.1f, baseY: 1.28f, speed: 1.00f, phase: 5.2f, tint: new Color(1.00f, 0.82f, 0.92f)); // Sakura pink (East garden)

            // 4. Sparkling sunlight glints dancing across BOTH blue courtyard fountains
            SpawnSC101FountainSparkles("SC101_FountainSparkles_West", 14.5f, 19.0f);
            SpawnSC101FountainSparkles("SC101_FountainSparkles_East", 22.5f, 19.0f);

            // 5. Gentle sunlit morning sakura petals drifting across all 3 montage areas
            SpawnSC101MorningPetals("SC101_MorningPetals_West", 9.0f, 18.0f);
            SpawnSC101MorningPetals("SC101_MorningPetals_East", 25.0f, 14.0f);

            // 6. Subtle organic NPC glances so conversing pairs feel alive instead of frozen statues
            _sc101NpcLifeCoroutine = StartCoroutine(SC101NpcGentleLifeRoutine());
        }

        private void ClearSC101MontageVisuals()
        {
            if (_sc101NpcLifeCoroutine != null)
            {
                StopCoroutine(_sc101NpcLifeCoroutine);
                _sc101NpcLifeCoroutine = null;
            }
            if (_montageFadeCoroutine != null)
            {
                StopCoroutine(_montageFadeCoroutine);
                _montageFadeCoroutine = null;
            }
            if (_sc101AtmosphereRoot != null)
            {
                Destroy(_sc101AtmosphereRoot);
                _sc101AtmosphereRoot = null;
            }
            if (_sc101BubbleCanvas != null)
            {
                Destroy(_sc101BubbleCanvas.gameObject);
                _sc101BubbleCanvas = null;
            }
            if (_montageFadeCanvas != null)
            {
                Destroy(_montageFadeCanvas.gameObject);
                _montageFadeCanvas = null;
                _montageFadeImage = null;
            }
            _sc101Bubbles.Clear();
            _sc101Butterflies.Clear();
        }

        private void EnsureMontageFadeOverlay()
        {
            if (_montageFadeCanvas != null && _montageFadeImage != null) return;
            var go = new GameObject("SC101_MontageFadeCanvas");
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Strictly below letterbox film bars (which sit around 100+) so cinema bars stay solid!
            canvas.sortingOrder = 45;

            var imgGo = new GameObject("FadeCurtain");
            imgGo.transform.SetParent(go.transform, false);
            var rt = imgGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = imgGo.AddComponent<Image>();
            img.color = new Color(0.06f, 0.05f, 0.08f, 0f);
            img.raycastTarget = false;

            _montageFadeCanvas = canvas;
            _montageFadeImage = img;
        }

        private void TriggerSC101MontageFadeOut(float duration)
        {
            EnsureMontageFadeOverlay();
            if (_montageFadeCoroutine != null) StopCoroutine(_montageFadeCoroutine);
            _montageFadeCoroutine = StartCoroutine(MontageFadeRoutine(_montageFadeImage.color.a, 0.92f, duration));
        }

        private void TriggerSC101MontageFadeIn(float duration)
        {
            EnsureMontageFadeOverlay();
            if (_montageFadeCoroutine != null) StopCoroutine(_montageFadeCoroutine);
            _montageFadeImage.color = new Color(0.06f, 0.05f, 0.08f, 0.92f);
            _montageFadeCoroutine = StartCoroutine(MontageFadeRoutine(0.92f, 0f, duration));
        }

        private IEnumerator DelayedSC101FinalFadeOut(float waitSeconds, float fadeDuration)
        {
            float t = 0f;
            while (t < waitSeconds && !_fastForwardRequested)
            {
                t += Time.deltaTime;
                yield return null;
            }
            if (!_fastForwardRequested)
            {
                TriggerSC101MontageFadeOut(fadeDuration);
            }
        }

        private IEnumerator MontageFadeRoutine(float fromAlpha, float toAlpha, float duration)
        {
            float dur = Mathf.Max(0.05f, duration);
            float t = 0f;
            Color c = new Color(0.06f, 0.05f, 0.08f, fromAlpha);
            while (t < dur && _montageFadeImage != null)
            {
                float u = Mathf.Clamp01(t / dur);
                float ease = u * u * (3f - 2f * u);
                c.a = Mathf.Lerp(fromAlpha, toAlpha, ease);
                _montageFadeImage.color = c;
                t += Time.deltaTime;
                yield return null;
            }
            if (_montageFadeImage != null)
            {
                c.a = toAlpha;
                _montageFadeImage.color = c;
            }
            _montageFadeCoroutine = null;
        }

        private Vector3 TileFloatToWorld(float tileX, float tileY, float y)
        {
            return new Vector3(tileX + 0.5f, y, (_map.Height - 1f - tileY) + 0.5f);
        }

        private void EnsureSC101BubbleCanvas()
        {
            if (_sc101BubbleCanvas != null) return;
            var go = new GameObject("SC101_EmoteBubbleCanvas");
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Strictly below montage fade curtain (45) and letterbox film bars (100+)!
            canvas.sortingOrder = 40;
            _sc101BubbleCanvas = canvas;
        }

        private void SpawnSC101EmoteBubble(int npcId, float fallbackX, float fallbackY, int iconKind, float phaseOffset, float cyclePeriod)
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            EnsureSC101BubbleCanvas();

            Vector3 fallbackBase = TileFloatToWorld(fallbackX, fallbackY, 1.25f);
            Transform anchor = null;
            HD2DBillboardSprite anchorBb = null;
            float headHeight = 1.44f;
            if (_sceneNpcs != null && _sceneNpcs.TryGetValue(npcId, out var npcGo) && npcGo != null)
            {
                anchor = npcGo.transform;
                anchorBb = npcGo.GetComponent<HD2DBillboardSprite>();
                if (anchorBb != null && anchorBb.WorldHeight > 0.2f) headHeight = anchorBb.WorldHeight;
            }

            var go = new GameObject($"SC101_EmoteBubble_{npcId}");
            go.transform.SetParent(_sc101BubbleCanvas.transform, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0f); // Bottom-center right at the bubble tail tip!
            rt.sizeDelta = new Vector2(53f, 53f); // +10% larger (from 48px) for crisp readability at 720p!

            var img = go.AddComponent<RawImage>();
            img.texture = GetSharedEmoteBubbleTexture(iconKind);
            img.raycastTarget = false;
            go.SetActive(false);

            _sc101Bubbles.Add(new SC101EmoteBubble
            {
                Root = go,
                Rect = rt,
                Image = img,
                Anchor = anchor,
                AnchorBillboard = anchorBb,
                AnchorHeadHeight = headHeight,
                FallbackPos = fallbackBase,
                PhaseOffset = phaseOffset,
                CyclePeriod = cyclePeriod,
                ActiveDuration = 1.75f,
            });
        }

        private void SpawnSC101Butterfly(float tileX, float tileY, float radiusX, float radiusZ, float baseY, float speed, float phase, Color tint)
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            Vector3 center = TileFloatToWorld(tileX, tileY, baseY);

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = $"SC101_Butterfly_{_sc101Butterflies.Count}";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.Euler(43f, 0f, 0f);

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "SC101_ButterflyMat" };
            var tex = GetSharedButterflyTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3130;

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _sc101Butterflies.Add(new SC101Butterfly
            {
                Root = go.transform,
                Center = center,
                RadiusX = radiusX,
                RadiusZ = radiusZ,
                BaseY = baseY,
                Speed = speed,
                Phase = phase,
                FlapSpeed = 14f + (_sc101Butterflies.Count % 3) * 2.5f,
                BaseScale = 0.42f,
            });
        }

        private void SpawnSC101FountainSparkles(string name, float tileX, float tileY)
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            go.transform.position = TileFloatToWorld(tileX, tileY, 0.22f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.28f);
            main.maxParticles = 28;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.35f, 1.50f, 1.60f, 0.95f),
                new Color(1.50f, 1.45f, 1.10f, 0.95f));

            var emission = ps.emission;
            emission.rateOverTime = 16f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.4f, 0.15f, 1.6f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.96f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureNeoPixelStarParticleRenderer(go, renderQueue: 3120);
        }

        private void SpawnSC101MorningPetals(string name, float tileX, float tileY)
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            go.transform.position = TileFloatToWorld(tileX, tileY, 3.2f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 5.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            main.maxParticles = 36;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.84f, 0.90f, 0.88f),
                new Color(1.00f, 0.97f, 0.82f, 0.85f));

            var emission = ps.emission;
            emission.rateOverTime = 7.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 2.2f, 16f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.32f, 0.65f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.15f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.22f, -0.08f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.94f, 0.96f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.88f, 0.2f), new GradientAlphaKey(0.88f, 0.78f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureSoftAdditiveParticleRenderer(go);
        }

        private IEnumerator SC101NpcGentleLifeRoutine()
        {
            // Gentle living head-glances among chatting villager pairs so nobody looks frozen
            var pairIds = new[] { 3, 4, 5, 6, 8, 9, 11, 12 };
            int step = 0;
            while (_state != null && _state.CurrentSceneId == 101)
            {
                yield return new WaitForSeconds(0.85f);
                if (_sceneNpcs == null) continue;
                int targetId = pairIds[step % pairIds.Length];
                step++;
                if (_sceneNpcs.TryGetValue(targetId, out var go) && go != null)
                {
                    var bb = go.GetComponent<HD2DBillboardSprite>();
                    if (bb != null)
                    {
                        // Subtle lively breathing pulse by nudging localPosition slightly for a frame-cycle
                        StartCoroutine(GentleTalkNodRoutine(go.transform));
                    }
                }
            }
        }

        private static IEnumerator GentleTalkNodRoutine(Transform npc)
        {
            if (npc == null) yield break;
            Vector3 p0 = npc.localPosition;
            float dur = 0.28f;
            float t = 0f;
            while (t < dur && npc != null)
            {
                float hop = Mathf.Sin((t / dur) * Mathf.PI) * 0.085f;
                npc.localPosition = new Vector3(p0.x, p0.y + hop, p0.z);
                t += Time.deltaTime;
                yield return null;
            }
            if (npc != null) npc.localPosition = p0;
        }

        private void SyncSC101BubblesOnCanvasRender()
        {
            if (_sc101Bubbles.Count == 0 || _sc101BubbleCanvas == null) return;
            Camera cam = _cameraRig != null ? _cameraRig.GetComponent<Camera>() : Camera.main;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            float now = Time.time;
            float scaleFactor = Mathf.Max(0.5f, _sc101BubbleCanvas.scaleFactor);
            float canvasH = _sc101BubbleCanvas.pixelRect.height / scaleFactor;
            float uiScale = Mathf.Max(0.5f, canvasH / 720f);

            for (int i = 0; i < _sc101Bubbles.Count; i++)
            {
                var b = _sc101Bubbles[i];
                if (b?.Root == null || b.Rect == null) continue;
                float cycleT = (now + b.PhaseOffset) % b.CyclePeriod;
                if (cycleT > b.ActiveDuration)
                {
                    if (b.Root.activeSelf) b.Root.SetActive(false);
                    continue;
                }

                Vector3 headTop = b.AnchorBillboard != null
                    ? b.AnchorBillboard.GetExactHeadTopWorldPos()
                    : (b.Anchor != null
                        ? b.Anchor.TransformPoint(new Vector3(0f, b.AnchorHeadHeight * 0.94f, 0f))
                        : b.FallbackPos);
                // Normalized viewport projection (0..1) is 100% invariant to DPI scaleFactor, CanvasScaler, and resolution!
                Vector3 vp = cam.WorldToViewportPoint(headTop);
                if (vp.z <= 0.1f || vp.x < -0.04f || vp.x > 1.04f || vp.y < 0.10f || vp.y > 0.89f)
                {
                    if (b.Root.activeSelf) b.Root.SetActive(false);
                    continue;
                }

                if (!b.Root.activeSelf) b.Root.SetActive(true);
                float u = cycleT / b.ActiveDuration;
                float pop = u < 0.18f
                    ? Mathf.Sin((u / 0.18f) * Mathf.PI * 0.62f) * 1.06f
                    : (u > 0.80f ? Mathf.Clamp01((1f - u) / 0.20f) : 1.0f);
                // Subtle gentle breathing bob (2px) from an identical pixel-equal gap right above each sprite's actual hair!
                float bobPx = Mathf.Sin(cycleT * 4.5f) * 2.0f;

                Vector2 anchor = new Vector2(vp.x, vp.y);
                b.Rect.anchorMin = anchor;
                b.Rect.anchorMax = anchor;
                b.Rect.anchoredPosition = new Vector2(0f, (2f + bobPx) * uiScale);
                b.Rect.localScale = Vector3.one * (uiScale * Mathf.Clamp(pop, 0f, 1.12f));
                if (b.Image != null)
                {
                    float alpha = u < 0.12f ? (u / 0.12f) : (u > 0.80f ? (1f - u) / 0.20f : 1f);
                    b.Image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
                }
            }
        }

        private void UpdateSC101LivingEnsemble(float now)
        {
            // 1. Update fluttering pixel butterflies (figure-8 flight + lively wing-flap)
            for (int i = 0; i < _sc101Butterflies.Count; i++)
            {
                var bf = _sc101Butterflies[i];
                if (bf?.Root == null) continue;
                float t = now * bf.Speed + bf.Phase;
                float ox = Mathf.Sin(t) * bf.RadiusX;
                float oz = Mathf.Sin(t * 2f) * 0.55f * bf.RadiusZ;
                float oy = Mathf.Sin(t * 3.1f + 0.6f) * 0.24f;
                bf.Root.position = new Vector3(bf.Center.x + ox, bf.BaseY + oy, bf.Center.z + oz);

                float flap = 0.28f + 0.72f * Mathf.Abs(Mathf.Sin(now * bf.FlapSpeed + bf.Phase));
                bf.Root.localScale = new Vector3(bf.BaseScale * flap, bf.BaseScale, bf.BaseScale);
            }
        }

        private static readonly Texture2D[] _sharedEmoteTextures = new Texture2D[6];
        private static Texture2D _sharedButterflyTexture;
        private static Material _sharedNeoPixelSmokeMat;

        private static Texture2D GetSharedEmoteBubbleTexture(int kind)
        {
            int idx = Mathf.Clamp(kind, 0, 5);
            if (_sharedEmoteTextures[idx] != null) return _sharedEmoteTextures[idx];

            // Crisp 24x24 pixel-art JRPG speech bubble (indigo outline + cream-white fill + colorful icon)
            const int S = 24;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outline = new Color(0.18f, 0.20f, 0.34f, 1f);
            Color fill = new Color(1.00f, 0.99f, 0.95f, 0.96f);
            Color shade = new Color(0.88f, 0.90f, 0.96f, 0.96f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    tex.SetPixel(x, y, clear);
                }
            }

            // Rounded bubble body (x: 3..20, y: 6..21) + petite bottom pointer tail
            for (int y = 6; y <= 21; y++)
            {
                for (int x = 3; x <= 20; x++)
                {
                    bool corner = (x == 3 || x == 20) && (y == 6 || y == 21);
                    if (corner) continue;
                    bool isBorder = (x == 3 || x == 20 || y == 6 || y == 21)
                        || ((x == 4 || x == 19) && (y == 7 || y == 20));
                    if (isBorder) tex.SetPixel(x, y, outline);
                    else tex.SetPixel(x, y, y <= 8 ? shade : fill);
                }
            }
            // Centered petite tail pointing straight down to the NPC's head (x = 11..12)
            tex.SetPixel(10, 6, fill); tex.SetPixel(11, 6, fill); tex.SetPixel(12, 6, fill); tex.SetPixel(13, 6, fill);
            tex.SetPixel(10, 5, outline); tex.SetPixel(11, 5, fill); tex.SetPixel(12, 5, fill); tex.SetPixel(13, 5, outline);
            tex.SetPixel(10, 4, outline); tex.SetPixel(11, 4, fill); tex.SetPixel(12, 4, outline);
            tex.SetPixel(11, 3, outline); tex.SetPixel(12, 3, outline);

            if (idx == 0)
            {
                // Golden-Amber Eighth Music Note (♪)
                Color note = new Color(0.96f, 0.62f, 0.08f, 1f);
                Color hi = new Color(1.00f, 0.84f, 0.25f, 1f);
                int[,] pts = {
                    {8,10},{9,10},{10,10},{8,11},{9,11},{10,11},
                    {10,12},{10,13},{10,14},{10,15},{10,16},{10,17},
                    {11,17},{12,17},{13,18},{14,18},{15,18},
                    {15,17},{15,16},{15,15},{15,14},{15,13},{15,12},
                    {13,11},{14,11},{15,11},{13,12},{14,12}
                };
                for (int i = 0; i < pts.GetLength(0); i++)
                    tex.SetPixel(pts[i, 0], pts[i, 1], i < 3 ? hi : note);
            }
            else if (idx == 1)
            {
                // Warm Rose-Coral Heart (♥)
                Color heart = new Color(0.95f, 0.30f, 0.46f, 1f);
                Color hi = new Color(1.00f, 0.68f, 0.76f, 1f);
                int[,] rows = {
                    {11, 12, 10},
                    {10, 13, 11},
                    {9,  14, 12},
                    {8,  15, 13},
                    {8,  15, 14},
                    {8,  15, 15},
                    {9,  10, 16},
                    {13, 14, 16}
                };
                for (int i = 0; i < rows.GetLength(0); i++)
                {
                    for (int x = rows[i, 0]; x <= rows[i, 1]; x++)
                        tex.SetPixel(x, rows[i, 2], heart);
                }
                tex.SetPixel(9, 15, hi); tex.SetPixel(10, 15, hi);
            }
            else if (idx == 2)
            {
                // Cheerful Sky-Blue 3 Chat Dots (···)
                Color dot = new Color(0.20f, 0.56f, 0.92f, 1f);
                int[] xs = { 7, 11, 15 };
                for (int d = 0; d < xs.Length; d++)
                {
                    for (int dy = 13; dy <= 14; dy++)
                        for (int dx = 0; dx <= 1; dx++)
                            tex.SetPixel(xs[d] + dx, dy, dot);
                }
            }
            else if (idx == 3)
            {
                // Urgent Crimson-Red Exclamation (!)
                Color red = new Color(0.92f, 0.16f, 0.18f, 1f);
                Color hi  = new Color(1.00f, 0.56f, 0.36f, 1f);
                for (int y = 13; y <= 18; y++)
                {
                    tex.SetPixel(11, y, y >= 17 ? hi : red);
                    tex.SetPixel(12, y, red);
                }
                tex.SetPixel(11, 10, red); tex.SetPixel(12, 10, red);
                tex.SetPixel(11, 11, red); tex.SetPixel(12, 11, red);
            }
            else if (idx == 4)
            {
                // Panic Sky-Cyan Sweatdrop (💦)
                Color drop = new Color(0.16f, 0.62f, 0.96f, 1f);
                Color hi   = new Color(0.76f, 0.94f, 1.00f, 1f);
                int[,] rows = {
                    {10, 13, 10},
                    {9,  14, 11},
                    {9,  14, 12},
                    {10, 13, 13},
                    {10, 13, 14},
                    {11, 12, 15},
                    {11, 12, 16},
                    {11, 11, 17}
                };
                for (int i = 0; i < rows.GetLength(0); i++)
                    for (int x = rows[i, 0]; x <= rows[i, 1]; x++)
                        tex.SetPixel(x, rows[i, 2], drop);
                tex.SetPixel(10, 12, hi); tex.SetPixel(10, 13, hi);
            }
            else
            {
                // Chaotic Panic Shock (?!)
                Color qCol = new Color(0.92f, 0.44f, 0.08f, 1f);
                Color eCol = new Color(0.92f, 0.16f, 0.18f, 1f);
                // '?' on left (x 6..10)
                int[,] qPts = {
                    {7,18},{8,18},{9,18},
                    {6,17},{10,17},{10,16},{9,15},{8,14},{8,13},
                    {8,10},{8,11}
                };
                for (int i = 0; i < qPts.GetLength(0); i++)
                    tex.SetPixel(qPts[i, 0], qPts[i, 1], qCol);
                // '!' on right (x 14..15)
                for (int y = 13; y <= 18; y++)
                {
                    tex.SetPixel(14, y, eCol);
                    tex.SetPixel(15, y, eCol);
                }
                tex.SetPixel(14, 10, eCol); tex.SetPixel(15, 10, eCol);
                tex.SetPixel(14, 11, eCol); tex.SetPixel(15, 11, eCol);
            }

            tex.Apply(false, true);
            _sharedEmoteTextures[idx] = tex;
            return tex;
        }

        private static Texture2D GetSharedButterflyTexture()
        {
            if (_sharedButterflyTexture != null) return _sharedButterflyTexture;
            // Crisp 16x16 dual-wing pixel butterfly (white base tinted per butterfly!)
            const int S = 16;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color body = new Color(0.28f, 0.24f, 0.36f, 1f);
            Color wing = new Color(1.00f, 1.00f, 1.00f, 0.96f);
            Color rim = new Color(0.84f, 0.88f, 0.98f, 0.95f);

            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    tex.SetPixel(x, y, clear);

            // Symmetric left & right upper + lower wings
            string[] pat =
            {
                "................",
                "................",
                "..rrr......rrr..",
                ".rwwwr....rwwwr.",
                ".rwwwwr..rwwwwr.",
                ".rwwwwwbbwwwwwr.",
                "..rwwwwbbwwwwr..",
                "...rrrbbbbbbb...",
                "...rwwwbbwwwr...",
                "..rwwwwbbwwwwr..",
                "..rwwwr..rwwwr..",
                "...rrr....rrr...",
                ".......bb.......",
                "................",
                "................",
                "................"
            };
            for (int y = 0; y < S; y++)
            {
                string row = pat[S - 1 - y];
                for (int x = 0; x < S; x++)
                {
                    char c = row[x];
                    if (c == 'b') tex.SetPixel(x, y, body);
                    else if (c == 'w') tex.SetPixel(x, y, wing);
                    else if (c == 'r') tex.SetPixel(x, y, rim);
                }
            }
            tex.Apply(false, true);
            _sharedButterflyTexture = tex;
            return _sharedButterflyTexture;
        }

        // =====================================================================
        // SC103 (开场动画4：大陆陷入混乱) — Sword of Convallaria NeoPixel Siege Chaos
        // Mirrors SC101's exact 3-shot diorama composition on map 29 with blazing dual-pass
        // HDR NeoPixel siege fires, flickering amber light pools, stepped pixel smoke & panic ensemble!
        // =====================================================================

        /// <summary>
        /// Deterministic per-fire visual variation for SC103's 16 blazing building fires so
        /// adjacent flames never animate in lockstep like clones.
        /// </summary>
        public static void ResolveSC103FireParams(int fireIndex, out float worldSize, out float fps, out float phaseOffset, out bool flipX)
        {
            int idx = Mathf.Abs(fireIndex);
            float[] sizePattern = { 1.38f, 1.18f, 1.48f, 1.26f, 1.42f, 1.22f, 1.52f, 1.30f };
            float[] fpsPattern  = { 13.5f, 15.2f, 12.6f, 14.4f, 13.0f, 15.6f, 12.9f, 14.8f };
            worldSize = sizePattern[idx % sizePattern.Length];
            fps = fpsPattern[(idx * 3) % fpsPattern.Length];
            phaseOffset = ((idx * 0.37f) % 1.0f) * 16f;
            flipX = (idx % 2) == 1;
        }

        private void SetupSC103ChaosMontage()
        {
            ClearSC101MontageVisuals();
            ClearSC103SiegeFires();

            // 1. Exact same miniature diorama framing & edge-void protection as SC101 (haunting before/after parallel!)
            if (_cameraRig != null)
            {
                _cameraRig.SetCutscenePitchOverride(43f, snap: false);
                _cameraRig.SetCutsceneDistanceOverride(17.8f, snap: false);
                _cameraRig.SetCutsceneExtraEdgeMargin(1.6f, snap: true);
            }

            _sc101AtmosphereRoot = new GameObject("SC103_SiegeChaosEnsemble");
            if (_dynamicParent != null) _sc101AtmosphereRoot.transform.SetParent(_dynamicParent, false);

            // 2. Real-time flickering warm-amber firelight pools illuminating stone walls & trapped villagers
            //    against the cold slate-indigo night (especially Shot 2 Courtyard Fire Trap, leaving empty Royal Hall eerie & cold!)
            SpawnSC103FireLightPool("SC103_FirePool_WestA",      4.6f, 14.5f, range: 9.0f, intensity: 4.6f, phase: 0.2f);
            SpawnSC103FireLightPool("SC103_FirePool_WestB",      7.0f, 13.2f, range: 7.5f, intensity: 3.6f, phase: 1.7f);
            SpawnSC103FireLightPool("SC103_FirePool_CourtyardA", 5.2f, 26.2f, range: 9.8f, intensity: 5.4f, phase: 0.9f);
            SpawnSC103FireLightPool("SC103_FirePool_CourtyardB", 9.6f, 24.4f, range: 9.5f, intensity: 5.0f, phase: 2.4f);
            SpawnSC103FireLightPool("SC103_FirePool_CourtyardC", 10.6f, 28.6f, range: 8.8f, intensity: 4.6f, phase: 3.8f);
            SpawnSC103FireLightPool("SC103_FirePool_EastA",      25.8f, 15.6f, range: 8.8f, intensity: 4.5f, phase: 1.3f);
            SpawnSC103FireLightPool("SC103_FirePool_EastB",      30.4f, 16.4f, range: 8.5f, intensity: 4.4f, phase: 2.9f);

            // 3. Head-aligned panic pixel bubbles (! / sweatdrop / ?!) mirroring SC101's peaceful bubbles!
            //    (In Shot 2's 2x2 trapped group, place bubbles ONLY on back-row npc#2 & npc#4 so front-row bubbles never cover back-row faces!)
            SpawnSC101EmoteBubble(npcId: 1, fallbackX: 11f, fallbackY: 14f, iconKind: 3, phaseOffset: 0.1f, cyclePeriod: 2.2f); // Shot 1 fleeing villager (!)
            SpawnSC101EmoteBubble(npcId: 2, fallbackX: 11f, fallbackY: 26f, iconKind: 5, phaseOffset: 0.2f, cyclePeriod: 2.4f); // Shot 2 trapped back-left (?!)
            SpawnSC101EmoteBubble(npcId: 4, fallbackX: 12f, fallbackY: 26f, iconKind: 4, phaseOffset: 1.2f, cyclePeriod: 2.4f); // Shot 2 trapped back-right (sweatdrop)
            SpawnSC101EmoteBubble(npcId: 6, fallbackX: 29f, fallbackY: 17f, iconKind: 3, phaseOffset: 0.2f, cyclePeriod: 2.2f); // Shot 3 east fleeing (!)

            // 4. Wind-swept Sword of Convallaria crisp NeoPixel HDR ember storm across all 3 burning quarters!
            SpawnSC103EmberStorm("SC103_EmberStorm_West",      6.0f, 15.0f);
            SpawnSC103EmberStorm("SC103_EmberStorm_Courtyard", 8.5f, 26.5f);
            SpawnSC103EmberStorm("SC103_EmberStorm_East",     28.0f, 15.5f);

            // 5. Frantic panic glances & restrained distant siege-rumble micro camera tremors
            _sc101NpcLifeCoroutine = StartCoroutine(SC103NpcPanicLifeRoutine());
            _sc103SiegeRumbleCoroutine = StartCoroutine(SC103SiegeRumbleRoutine());
        }

        private void ClearSC103SiegeFires()
        {
            for (int i = 0; i < _sc103SiegeFires.Count; i++)
            {
                var inst = _sc103SiegeFires[i];
                if (inst == null) continue;
                if (inst.BaseMat != null) Destroy(inst.BaseMat);
                if (inst.GlowMat != null) Destroy(inst.GlowMat);
            }
            _sc103SiegeFires.Clear();
        }

        private void AttachSC103NeoPixelSiegeFire(Transform parent, int fireIndex, bool spawnSmoke = true)
        {
            if (parent == null) return;
            var baseTex = Resources.Load<Texture2D>("VFX/Flipbooks/siege_fire");
            var glowTex = Resources.Load<Texture2D>("VFX/Flipbooks/siege_fire_glow");
            // Use URP/Unlit first (same as sky_thunder) so _BaseMap_ST UV frame slicing works 100% reliably!
            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (baseTex == null || shader == null) return;

            baseTex.filterMode = FilterMode.Point;
            baseTex.wrapMode = TextureWrapMode.Clamp;
            if (glowTex != null)
            {
                glowTex.filterMode = FilterMode.Bilinear;
                glowTex.wrapMode = TextureWrapMode.Clamp;
            }

            ResolveSC103FireParams(fireIndex, out float worldSize, out float fps, out float phaseOffset, out bool flipX);

            var root = new GameObject($"SC103_NeoPixelFire_{fireIndex}");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, 0.04f, -0.02f);

            Material CreateFireMat(string matName, Texture2D tex, bool additive, Color tint, int queue)
            {
                var mat = new Material(shader) { name = matName };
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = queue;
                return mat;
            }

            Mesh CreateBottomPivotQuad(float width, float height, bool mirroredX)
            {
                float hw = width * 0.5f;
                var m = new Mesh { name = "SC103_FireQuad" };
                m.vertices = new[]
                {
                    new Vector3(-hw, 0f,     0f),
                    new Vector3( hw, 0f,     0f),
                    new Vector3( hw, height, 0f),
                    new Vector3(-hw, height, 0f),
                };
                m.uv = mirroredX
                    ? new[] { new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) }
                    : new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                m.RecalculateNormals();
                return m;
            }

            var quadMesh = CreateBottomPivotQuad(worldSize * 1.12f, worldSize * 1.18f, flipX);
            var baseMat = CreateFireMat("SC103_FireBaseMat", baseTex, additive: false, new Color(1.06f, 1.00f, 0.94f, 0.98f), 3054 + (fireIndex % 4));
            Material glowMat = null;

            GameObject AddQuadLayer(string name, Material mat, float localZ, float scaleMult)
            {
                var q = new GameObject(name);
                q.transform.SetParent(root.transform, false);
                q.transform.localPosition = new Vector3(0f, 0f, localZ);
                q.transform.localScale = Vector3.one * scaleMult;
                var mf = q.AddComponent<MeshFilter>();
                mf.sharedMesh = quadMesh;
                var mr = q.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                return q;
            }

            AddQuadLayer("PixelFlameBase", baseMat, 0f, 1.0f);
            if (glowTex != null)
            {
                glowMat = CreateFireMat("SC103_FireGlowMat", glowTex, additive: true, new Color(1.75f, 0.92f, 0.30f, 0.92f), 3058 + (fireIndex % 4));
                AddQuadLayer("HdrFlameGlow", glowMat, -0.02f, 1.18f);
            }

            var inst = new SC103SiegeFireInstance
            {
                Root = root.transform,
                BaseMat = baseMat,
                GlowMat = glowMat,
                Fps = fps,
                PhaseOffset = phaseOffset,
                LastFrame = -1
            };
            _sc103SiegeFires.Add(inst);
            UpdateSingleSC103Fire(inst, Time.time, Camera.main);

            // Spawn stepped Sword of Convallaria rising pixel smoke plumes above alternate siege fires only (never on palace braziers)
            if (spawnSmoke && fireIndex % 2 == 0)
            {
                SpawnSC103SmokePlume(root.transform, worldSize);
            }
        }

        private void UpdateSC103SiegeFires(float now)
        {
            var cam = _cameraRig != null ? _cameraRig.GetComponent<Camera>() : Camera.main;
            if (cam == null) cam = Camera.main;
            for (int i = 0; i < _sc103SiegeFires.Count; i++)
            {
                UpdateSingleSC103Fire(_sc103SiegeFires[i], now, cam);
            }
        }

        private static void UpdateSingleSC103Fire(SC103SiegeFireInstance inst, float now, Camera cam)
        {
            if (inst?.Root == null || inst.BaseMat == null) return;
            if (cam != null)
            {
                // Upright diorama billboard tilted gently toward the camera (matches HD2DBillboardSprite pitch!)
                Vector3 fwd = cam.transform.forward;
                Vector3 lookDir = new Vector3(fwd.x, fwd.y * 0.42f, fwd.z).normalized;
                inst.Root.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
            }

            const int cols = 4;
            const int rows = 4;
            const int total = 16;
            int frame = Mathf.FloorToInt(now * inst.Fps + inst.PhaseOffset) % total;
            if (frame < 0) frame += total;
            if (frame == inst.LastFrame) return;
            inst.LastFrame = frame;

            int col = frame % cols;
            int rowFromTop = frame / cols;
            float cellW = 1f / cols;
            float cellH = 1f / rows;
            float uOff = col * cellW;
            float vOff = 1f - (rowFromTop + 1) * cellH;
            var st = new Vector4(cellW, cellH, uOff, vOff);
            var scale = new Vector2(cellW, cellH);
            var offset = new Vector2(uOff, vOff);
            if (inst.BaseMat.HasProperty("_BaseMap_ST")) inst.BaseMat.SetVector("_BaseMap_ST", st);
            if (inst.BaseMat.HasProperty("_BaseMap")) { inst.BaseMat.SetTextureScale("_BaseMap", scale); inst.BaseMat.SetTextureOffset("_BaseMap", offset); }
            if (inst.BaseMat.HasProperty("_MainTex")) { inst.BaseMat.SetTextureScale("_MainTex", scale); inst.BaseMat.SetTextureOffset("_MainTex", offset); }
            if (inst.GlowMat != null)
            {
                if (inst.GlowMat.HasProperty("_BaseMap_ST")) inst.GlowMat.SetVector("_BaseMap_ST", st);
                if (inst.GlowMat.HasProperty("_BaseMap")) { inst.GlowMat.SetTextureScale("_BaseMap", scale); inst.GlowMat.SetTextureOffset("_BaseMap", offset); }
                if (inst.GlowMat.HasProperty("_MainTex")) { inst.GlowMat.SetTextureScale("_MainTex", scale); inst.GlowMat.SetTextureOffset("_MainTex", offset); }
            }
        }

        private void SpawnSC103FireLightPool(string name, float tileX, float tileY, float range, float intensity, float phase)
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            var lgo = new GameObject(name);
            lgo.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            lgo.transform.position = TileFloatToWorld(tileX, tileY, 1.35f);

            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.00f, 0.50f, 0.14f); // Vivid NeoPixel fiery amber-orange!
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;

            var flicker = lgo.AddComponent<HD2DLanternFlicker>();
            flicker.BaseIntensity = intensity;
            flicker.Amplitude = 0.24f;
            flicker.Speed = 6.2f + (phase % 1.4f);
            flicker.PhaseOffset = phase;
        }

        private static void SpawnSC103SmokePlume(Transform fireRoot, float fireScale)
        {
            var go = new GameObject("SC103_NeoPixelSmoke");
            go.transform.SetParent(fireRoot, false);
            go.transform.localPosition = new Vector3(0f, fireScale * 0.78f, 0.08f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.38f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.58f, 0.96f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 16;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            // Warm fire-lit ash-brown base rising into cool dark charcoal smoke!
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.36f, 0.22f, 0.18f, 0.66f),
                new Color(0.20f, 0.19f, 0.27f, 0.62f));

            var em = ps.emission;
            em.rateOverTime = 4.2f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.28f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.26f, 0.52f);
            vel.y = new ParticleSystem.MinMaxCurve(0.68f, 1.15f);
            vel.z = new ParticleSystem.MinMaxCurve(0.06f, 0.22f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f),
                new Keyframe(0.55f, 1.35f),
                new Keyframe(1f, 1.85f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.65f, 0.42f, 0.32f), 0.0f),
                    new GradientColorKey(new Color(0.24f, 0.24f, 0.34f), 0.45f),
                    new GradientColorKey(new Color(0.16f, 0.18f, 0.28f), 1.0f),
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.56f, 0.20f),
                    new GradientAlphaKey(0.38f, 0.65f),
                    new GradientAlphaKey(0.0f, 1.0f),
                });
            col.color = grad;

            ConfigureNeoPixelSmokeParticleRenderer(go, renderQueue: 3052);
        }

        private static void ConfigureNeoPixelSmokeParticleRenderer(GameObject go, int renderQueue = 3052)
        {
            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr == null) return;
            if (_sharedNeoPixelSmokeMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
                var mat = new Material(shader) { name = "NeoPixel_SmokePuffMat" };
                var tex = Resources.Load<Texture2D>("HD/vfx/neopixel_smoke_puff");
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f); // Alpha blend for dark smoke!
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = renderQueue;
                _sharedNeoPixelSmokeMat = mat;
            }
            pr.sharedMaterial = _sharedNeoPixelSmokeMat;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private void SpawnSC103EmberStorm(string name, float tileX, float tileY)
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            go.transform.position = TileFloatToWorld(tileX, tileY, 0.85f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
            main.maxParticles = 42;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(2.20f, 1.15f, 0.28f, 1.0f),
                new Color(2.05f, 0.52f, 0.16f, 0.95f));

            var em = ps.emission;
            em.rateOverTime = 16f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(11.5f, 1.2f, 9.5f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            vel.y = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            vel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.65f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.14f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.82f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureNeoPixelStarParticleRenderer(go, renderQueue: 3144);
        }

        private IEnumerator SC103NpcPanicLifeRoutine()
        {
            // Trapped courtyard villagers (NPCs 2..5) glance frantically toward the surrounding flames & tremble
            int[] trapped = { 2, 3, 4, 5 };
            int step = 0;
            while (_sc101AtmosphereRoot != null)
            {
                yield return new WaitForSeconds(0.58f);
                if (_sceneNpcs == null) continue;
                int id = trapped[step % trapped.Length];
                step++;
                if (_sceneNpcs.TryGetValue(id, out var go) && go != null)
                {
                    var bb = go.GetComponent<HD2DBillboardSprite>();
                    if (bb != null)
                    {
                        int[] panicDirs = { 2, 1, 3, 0 };
                        bb.SetDirection(panicDirs[(step + id) % panicDirs.Length]);
                    }
                    StartCoroutine(GentleTalkNodRoutine(go.transform));
                }
            }
        }

        private IEnumerator SC103SiegeRumbleRoutine()
        {
            yield return new WaitForSeconds(2.2f);
            while (_sc101AtmosphereRoot != null)
            {
                _cameraRig?.TriggerCutsceneShake(0.10f, 0.30f);
                yield return new WaitForSeconds(3.2f);
            }
        }

        // =====================================================================
        // SC104 (开场动画5：彩虹城堡王宫·阿达领命) — Sword of Convallaria Royal Sanctuary Ceremony
        // Solemn throne-room framing (zero right-edge void), 6 NeoPixel sacred palace braziers,
        // cathedral God Rays, golden star-dust motes, 4 honor guards, and Ada's golden Oath Aura!
        // =====================================================================

        /// <summary>
        /// Called by HD2DVerticalSliceBootstrap whenever a dialogue line displays during a cutscene.
        /// Drives SC104 solemn royal gestures & Ada's Sword of Convallaria golden Oath Aura!
        /// </summary>
        public void OnDialogueShown(ScriptYield yieldData)
        {
            if (yieldData == null || _state == null || _state.CurrentSceneId != 104) return;
            if (yieldData.SpeakerId == 1)
            {
                if (_sceneNpcs != null && _sceneNpcs.TryGetValue(1, out var kingGo) && kingGo != null)
                    StartCoroutine(GentleTalkNodRoutine(kingGo.transform));
                if (_sceneNpcs != null && _sceneNpcs.TryGetValue(2, out var chanGo) && chanGo != null)
                    chanGo.GetComponent<HD2DBillboardSprite>()?.SetDirection(3);
            }
            else if (!string.IsNullOrEmpty(yieldData.Text) && yieldData.Text.Contains("阿达领命"))
            {
                if (_player != null)
                {
                    StartCoroutine(GentleTalkNodRoutine(_player.transform));
                    StartCoroutine(TriggerSC104AdaOathAuraRoutine(_player.transform.position));
                }
            }
        }

        private void SetupSC104PalaceCommission()
        {
            ClearSC101MontageVisuals();
            ClearSC103SiegeFires();

            // 1. Intimate majestic Royal Throne Room framing (tight close-up + safe edge margin eliminates right-side black wall void!)
            if (_cameraRig != null)
            {
                _cameraRig.SetCutscenePitchOverride(41f, snap: false);
                _cameraRig.SetCutsceneDistanceOverride(16.2f, snap: false);
                _cameraRig.SetCutsceneExtraEdgeMargin(2.4f, snap: true);
                _cameraRig.SetCutsceneLookOverride(TileFloatToWorld(28.5f, 9.4f, 0.55f), snap: true);
            }

            _sc101AtmosphereRoot = new GameObject("SC104_RoyalPalaceCeremony");
            if (_dynamicParent != null) _sc101AtmosphereRoot.transform.SetParent(_dynamicParent, false);

            // 2. 6 Carved Stone Palace Braziers with Dual-Pass HDR NeoPixel Golden Ceremonial Flames + Flickering Warm-Gold Light Pools
            //    Symmetrically perched atop the flanking colonnade stone pillars along the Royal Red Carpet!
            Vector2[] brazierTiles =
            {
                new Vector2(27.25f,  5.9f), // Throne dais left
                new Vector2(30.75f,  5.9f), // Throne dais right
                new Vector2(27.25f,  9.5f), // Mid-hall left
                new Vector2(30.75f,  9.5f), // Mid-hall right
                new Vector2(27.25f, 12.9f), // Entrance colonnade left
                new Vector2(30.75f, 12.9f), // Entrance colonnade right
            };
            for (int i = 0; i < brazierTiles.Length; i++)
            {
                SpawnSC104PalaceBrazier(brazierTiles[i].x, brazierTiles[i].y, i);
            }

            // 3. 4 Ceremonial Royal Palace Guards (HD/sprite/13) standing cleanly at attention along the Red Carpet corridor
            SpawnSC104HonorGuard("SC104_Guard_NW", 28,  8, dir: 1); // Facing East (inward)
            SpawnSC104HonorGuard("SC104_Guard_NE", 30,  8, dir: 3); // Facing West (inward)
            SpawnSC104HonorGuard("SC104_Guard_SW", 28, 11, dir: 1); // Facing East (inward)
            SpawnSC104HonorGuard("SC104_Guard_SE", 30, 11, dir: 3); // Facing West (inward)

            // 4. 3 Whisper-Soft Slanted Sword of Convallaria Cathedral God Rays + Golden NeoPixel Dust Motes
            SpawnSC104CathedralGodRays();
            SpawnSC104SanctuaryGoldDust();

            // 5. Crisp solemn head-aligned exclamation / crown-focus aura on King when commissioning
            TriggerSC101MontageFadeIn(0.55f);
        }

        private void OnSC104AdaMarchStarted(int marchIndex)
        {
            if (_cameraRig == null || _map == null) return;
            if (marchIndex == 1)
            {
                // Entering the Royal Hall: gently glide camera up the red carpet and push in toward the Throne Dais!
                if (_skyZoomCoroutine != null) StopCoroutine(_skyZoomCoroutine);
                _skyZoomCoroutine = StartCoroutine(RunSC104CameraMoveRoutine(
                    fromLook: TileFloatToWorld(28.5f, 9.4f, 0.55f),
                    toLook: TileFloatToWorld(28.8f, 7.6f, 0.60f),
                    fromDist: 16.2f,
                    toDist: 14.0f,
                    duration: 2.6f,
                    fadeOutAtEnd: false));
            }
            else if (marchIndex == 2)
            {
                // Departing on the quest: dignified pull-back + silky fade-out into "阿达追踪宝石下落" narration!
                if (_skyZoomCoroutine != null) StopCoroutine(_skyZoomCoroutine);
                _skyZoomCoroutine = StartCoroutine(RunSC104CameraMoveRoutine(
                    fromLook: TileFloatToWorld(28.8f, 7.6f, 0.60f),
                    toLook: TileFloatToWorld(28.5f, 10.6f, 0.55f),
                    fromDist: 14.0f,
                    toDist: 16.0f,
                    duration: 2.1f,
                    fadeOutAtEnd: true));
            }
        }

        private IEnumerator RunSC104CameraMoveRoutine(
            Vector3 fromLook,
            Vector3 toLook,
            float fromDist,
            float toDist,
            float duration,
            bool fadeOutAtEnd)
        {
            float t = 0f;
            bool fadeTriggered = false;
            while (t < duration && _cameraRig != null)
            {
                float u = Mathf.Clamp01(t / duration);
                float ease = u * u * (3f - 2f * u);
                _cameraRig.SetCutsceneLookOverride(Vector3.Lerp(fromLook, toLook, ease), snap: false);
                _cameraRig.SetCutsceneDistanceOverride(Mathf.Lerp(fromDist, toDist, ease), snap: false);
                if (fadeOutAtEnd && !fadeTriggered && u >= 0.70f)
                {
                    fadeTriggered = true;
                    TriggerSC101MontageFadeOut(0.55f);
                }
                t += Time.deltaTime;
                yield return null;
            }
            if (_cameraRig != null)
            {
                _cameraRig.SetCutsceneLookOverride(toLook, snap: false);
                _cameraRig.SetCutsceneDistanceOverride(toDist, snap: false);
            }
            _skyZoomCoroutine = null;
        }

        private void SpawnSC104PalaceBrazier(float tileX, float tileY, int index)
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            var root = new GameObject($"SC104_PalaceBrazier_{index}");
            root.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            // Sit atop the 0.90m stone colonnade pillars framing the royal red carpet!
            root.transform.position = TileFloatToWorld(tileX, tileY, 0.92f);

            // 1) Carved Stone Palace Brazier billboard (HD BattleArt CastleCourtyard prop)
            var brazierTex = Resources.Load<Texture2D>("BattleArt/CastleCourtyard/arena_prop_brazier");
            if (brazierTex != null)
            {
                var propGo = new GameObject("StoneBrazier");
                propGo.transform.SetParent(root.transform, false);
                propGo.transform.localPosition = Vector3.zero;
                var bb = propGo.AddComponent<HD2DBillboardSprite>();
                bb.CastAndReceiveShadows = false;
                bb.EnableContactShadow = false;
                bb.Initialize(0, 0, "StoneBrazier", "BattleArt/CastleCourtyard/arena_prop_brazier", 1, 1);
                bb.SetWorldSize(0.76f, 0.76f);
            }

            // 2) Crisp Sword of Convallaria Dual-Pass HDR NeoPixel Ceremonial Golden Flame atop the brazier bowl!
            var flameAnchor = new GameObject("CeremonialFlameAnchor");
            flameAnchor.transform.SetParent(root.transform, false);
            flameAnchor.transform.localPosition = new Vector3(0f, 0.44f, -0.04f);
            flameAnchor.transform.localScale = Vector3.one * 0.48f;
            // Ceremonial royal palace braziers burn clean golden flames without battlefield siege smoke
            AttachSC103NeoPixelSiegeFire(flameAnchor.transform, 100 + index, spawnSmoke: false);

            // 3) Warm-Gold Flickering Royal Torchlight Point Pool (every brazier illuminates throne & colonnade!)
            var lgo = new GameObject($"SC104_BrazierLight_{index}");
            lgo.transform.SetParent(root.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.00f, 0.74f, 0.34f); // Regal warm sunlit-amber torchlight
            l.range = 7.2f;
            l.intensity = 3.2f;
            l.shadows = LightShadows.None;
            var flicker = lgo.AddComponent<HD2DLanternFlicker>();
            flicker.BaseIntensity = 3.2f;
            flicker.Amplitude = 0.14f;
            flicker.Speed = 4.6f + (index % 3) * 0.6f;
            flicker.PhaseOffset = index * 1.15f;
        }

        private void SpawnSC104HonorGuard(string name, int tileX, int tileY, int dir)
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            go.transform.position = HD2DMapBuilder.TileToWorld(tileX, tileY, _map.Height, 0.01f);
            var bb = go.AddComponent<HD2DBillboardSprite>();
            bb.Initialize(13, dir, name, null, 2, 4);
            bb.SetDirection(dir);
            bb.IsWalking = false;
        }

        private void SpawnSC104CathedralGodRays()
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            var godRayShader = Resources.Load<Shader>("Shaders/NeoPixelGodRay")
                ?? Shader.Find("RainbowEngine/NeoPixelGodRay");
            if (godRayShader == null) return;

            var rayMat = new Material(godRayShader) { name = "SC104_RoyalCathedralGodRayMat" };
            rayMat.SetColor("_BaseColor", new Color(1.00f, 0.92f, 0.68f, 0.095f));
            rayMat.SetFloat("_ShimmerSpeed", 0.24f);
            rayMat.SetFloat("_Softness", 2.75f);
            rayMat.renderQueue = 3075;

            Vector3[] rayWorldPoints =
            {
                TileFloatToWorld(28.2f,  6.2f, 3.8f),
                TileFloatToWorld(29.4f,  8.6f, 3.9f),
                TileFloatToWorld(28.8f, 11.4f, 3.8f),
            };
            for (int i = 0; i < rayWorldPoints.Length; i++)
            {
                var beam = GameObject.CreatePrimitive(PrimitiveType.Quad);
                beam.name = $"SC104_CathedralGodRay_{i}";
                beam.transform.SetParent(_sc101AtmosphereRoot.transform, false);
                beam.transform.position = rayWorldPoints[i];
                beam.transform.rotation = Quaternion.Euler(30f, 0f, -24f);
                beam.transform.localScale = new Vector3(2.9f + (i == 0 ? 0.6f : 0f), 10.5f, 1f);
                var col = beam.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var mr = beam.GetComponent<MeshRenderer>();
                mr.sharedMaterial = rayMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private void SpawnSC104SanctuaryGoldDust()
        {
            if (_sc101AtmosphereRoot == null || _map == null) return;
            var go = new GameObject("SC104_SanctuaryGoldDust");
            go.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            go.transform.position = TileFloatToWorld(29.0f, 8.5f, 2.2f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.maxParticles = 36;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.65f, 1.42f, 0.72f, 0.85f),
                new Color(1.55f, 1.55f, 1.15f, 0.80f));

            var em = ps.emission;
            em.rateOverTime = 10f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(7.5f, 2.8f, 9.5f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.18f, -0.06f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.92f, 0.65f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.90f, 0.30f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureNeoPixelStarParticleRenderer(go, renderQueue: 3144);
        }

        private IEnumerator TriggerSC104AdaOathAuraRoutine(Vector3 adaWorldPos)
        {
            if (_sc101AtmosphereRoot == null) yield break;
            HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Heal");

            // 1) Crisp Sword of Convallaria NeoPixel golden rising star-sparks around Captain Ada!
            var sparkGo = new GameObject("SC104_AdaOathSparks");
            sparkGo.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            sparkGo.transform.position = adaWorldPos + new Vector3(0f, 0.35f, 0f);
            var ps = sparkGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = 1.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.maxParticles = 28;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.85f, 1.55f, 0.62f, 1f),
                new Color(1.35f, 1.68f, 1.85f, 1f));
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.45f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            vel.y = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.90f, 0.55f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            ConfigureNeoPixelStarParticleRenderer(sparkGo, renderQueue: 3144);
            Destroy(sparkGo, 2.6f);

            // 2) Dignified expanding NeoPixel golden arcane oath ring around Ada's feet on the red carpet!
            var ringTex = Resources.Load<Texture2D>("HD/vfx/neopixel_magic_ring");
            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (ringTex == null || shader == null) yield break;
            ringTex.filterMode = FilterMode.Point;
            ringTex.wrapMode = TextureWrapMode.Clamp;

            var ringMat = new Material(shader) { name = "SC104_AdaOathRingMat" };
            if (ringMat.HasProperty("_BaseMap")) ringMat.SetTexture("_BaseMap", ringTex);
            if (ringMat.HasProperty("_MainTex")) ringMat.SetTexture("_MainTex", ringTex);
            if (ringMat.HasProperty("_Surface")) ringMat.SetFloat("_Surface", 1f);
            if (ringMat.HasProperty("_Blend")) ringMat.SetFloat("_Blend", 2f);
            if (ringMat.HasProperty("_SrcBlend")) ringMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (ringMat.HasProperty("_DstBlend")) ringMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (ringMat.HasProperty("_ZWrite")) ringMat.SetFloat("_ZWrite", 0f);
            ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ringMat.renderQueue = 3136;

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "SC104_AdaOathRing";
            q.transform.SetParent(_sc101AtmosphereRoot.transform, false);
            q.transform.position = adaWorldPos + new Vector3(0f, 0.10f, 0f);
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var qCol = q.GetComponent<Collider>();
            if (qCol != null) Destroy(qCol);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = ringMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            float dur = 0.85f;
            float t = 0f;
            while (t < dur && q != null)
            {
                float u = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - u, 2.4f);
                float fade = Mathf.Sin(u * Mathf.PI);
                float sz = Mathf.Lerp(0.85f, 3.2f, ease);
                q.transform.localScale = new Vector3(sz, sz, 1f);
                q.transform.rotation = Quaternion.Euler(90f, u * 48f, 0f);
                var c = new Color(1.85f, 1.52f, 0.65f, 0.80f * fade);
                if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", c);
                if (ringMat.HasProperty("_Color")) ringMat.SetColor("_Color", c);
                t += Time.deltaTime;
                yield return null;
            }
            if (ringMat != null) Destroy(ringMat);
            if (q != null) Destroy(q);
        }

        // =====================================================================
        // CHAPTER 1 FINALE CINEMATIC DIRECTOR (SC1003 Rainbow Altar Twin-Gem Choreography)
        // =====================================================================
        public void BeginChapter1AltarCinematography(RainbowEngine.Core.Database.ContentDatabase db = null)
        {
            EndChapter1AltarCinematography();
            if (_map == null) return;

            _ch1FinaleVfxRoot = new GameObject("CH1_AltarFinaleVfxRoot");
            if (_dynamicParent != null) _ch1FinaleVfxRoot.transform.SetParent(_dynamicParent, false);

            // 1. Shift altar into dramatic sacred twilight contrast so the two awakened gem pillars blaze unmistakably
            ApplyChapter1AltarTwilightContrast();

            // 2. Hide nearby stray courtyard NPCs (e.g. guard/child outside parapet) for clean cinematic framing
            HideAltarCourtyardBystanders();

            // 3. Place ALL 4 3D pixel party members in heroic formation inside the Rainbow Altar facing the twin gems
            StageChapter1AltarPartyFormation(db);

            // 4. Locate exact 3D SC1003 Rainbow Altar crystal pedestals (CastlePillar_6_6 = Yellow Gem, CastlePillar_8_6 = Green Gem)
            Vector3 yellowBase = TileFloatToWorld(6.0f, 5.75f, 0.02f);
            Vector3 greenBase  = TileFloatToWorld(8.0f, 5.75f, 0.02f);
            Vector3 yellowCrown = TileFloatToWorld(6.0f, 5.05f, 1.80f);
            Vector3 greenCrown  = TileFloatToWorld(8.0f, 5.05f, 1.80f);
            Vector3 centerPos   = TileFloatToWorld(7.0f, 7.10f, 0.45f);

            var yellowPillarGo = GameObject.Find("CastlePillar_6_6");
            if (yellowPillarGo != null)
            {
                yellowBase = yellowPillarGo.transform.position;
                // Pillar tilts +28 deg around X and unit quad goes y=0..1; crown sits right above top rim!
                yellowCrown = yellowPillarGo.transform.TransformPoint(new Vector3(0f, 1.12f, -0.04f));
                ApplyPillarResonanceTint(yellowPillarGo,
                    baseTint: new Color(1.06f, 0.94f, 0.60f, 1f),
                    emission: new Color(0.28f, 0.20f, 0.02f, 1f),
                    rimColor: new Color(1.25f, 0.96f, 0.26f, 1f));
            }
            var greenPillarGo = GameObject.Find("CastlePillar_8_6");
            if (greenPillarGo != null)
            {
                greenBase = greenPillarGo.transform.position;
                greenCrown = greenPillarGo.transform.TransformPoint(new Vector3(0f, 1.12f, -0.04f));
                ApplyPillarResonanceTint(greenPillarGo,
                    baseTint: new Color(0.60f, 1.06f, 0.78f, 1f),
                    emission: new Color(0.03f, 0.25f, 0.11f, 1f),
                    rimColor: new Color(0.26f, 1.25f, 0.62f, 1f));
            }

            SpawnAltarGemResonancePillar(
                "CH1_YellowGemPillar",
                yellowBase,
                yellowCrown,
                mainHdr: new Color(1.08f, 0.76f, 0.10f, 1f),
                coreHdr: new Color(1.30f, 1.06f, 0.42f, 1f),
                crystalColor: new Color(1.00f, 0.84f, 0.16f, 1f),
                lightColor: new Color(1.00f, 0.82f, 0.24f, 1f),
                phaseOffset: 0f);

            SpawnAltarGemResonancePillar(
                "CH1_GreenGemPillar",
                greenBase,
                greenCrown,
                mainHdr: new Color(0.10f, 1.06f, 0.46f, 1f),
                coreHdr: new Color(0.46f, 1.28f, 0.80f, 1f),
                crystalColor: new Color(0.16f, 0.96f, 0.48f, 1f),
                lightColor: new Color(0.20f, 0.95f, 0.52f, 1f),
                phaseOffset: 1.85f);

            SpawnAltarRisingGemMotes(centerPos);
            UpdateChapter1AltarCamera(0, 0f);
        }

        public void UpdateChapter1AltarCamera(int act, float t01)
        {
            if (_cameraRig == null || _map == null) return;
            float u = Mathf.Clamp01(t01);
            float ease = u * u * (3f - 2f * u); // Smooth filmic cubic ease-in-out

            if (act == 0)
            {
                // Act 0: Heroic low-angle crane-in framing all 4 3D pixel heroes comfortably above the unified reading band + blazing twin Yellow/Green sky pillars
                Vector3 fromLook = TileFloatToWorld(7.0f, 9.35f, 0.72f);
                Vector3 toLook   = TileFloatToWorld(7.0f, 8.20f, 1.15f);
                _cameraRig.SetCutsceneUnclamped(true);
                _cameraRig.SetCutsceneLookOverride(Vector3.Lerp(fromLook, toLook, ease), snap: u <= 0.001f);
                _cameraRig.SetCutsceneDistanceOverride(Mathf.Lerp(19.2f, 14.2f, ease), snap: u <= 0.001f);
                _cameraRig.SetCutscenePitchOverride(Mathf.Lerp(42f, 33f, ease), snap: u <= 0.001f);
            }
            else
            {
                // Smooth gentle drift while cross-dissolving into Act 1 Grand Portrait Showcase
                Vector3 fromLook = TileFloatToWorld(7.0f, 8.20f, 1.15f);
                Vector3 toLook   = TileFloatToWorld(7.0f, 7.85f, 1.32f);
                _cameraRig.SetCutsceneUnclamped(true);
                _cameraRig.SetCutsceneLookOverride(Vector3.Lerp(fromLook, toLook, ease), snap: false);
                _cameraRig.SetCutsceneDistanceOverride(Mathf.Lerp(14.2f, 15.2f, ease), snap: false);
                _cameraRig.SetCutscenePitchOverride(Mathf.Lerp(33f, 31f, ease), snap: false);
            }
        }

        public void EndChapter1AltarCinematography()
        {
            _ch1FinaleOrbs.Clear();
            if (_ch1FinaleVfxRoot != null)
            {
                if (Application.isPlaying) Destroy(_ch1FinaleVfxRoot);
                else DestroyImmediate(_ch1FinaleVfxRoot);
                _ch1FinaleVfxRoot = null;
            }
            RestorePillarResonanceTints();
            RestoreAltarCourtyardBystanders();
            RestoreChapter1AltarLighting();
            if (_player != null)
            {
                if (_ch1FinaleSavedPlayerPos)
                {
                    _player.transform.position = _ch1FinaleOrigPlayerPos;
                    if (_player.Billboard != null)
                    {
                        _player.Billboard.SetDirection(_ch1FinaleOrigPlayerDir);
                        _player.Billboard.SetOcclusionSilhouette(_ch1FinaleOrigPlayerOcclusion);
                    }
                    _ch1FinaleSavedPlayerPos = false;
                }
                _player.CutsceneControlled = false;
            }
            _cameraRig?.ClearCutsceneCamera();
        }

        private void ApplyChapter1AltarTwilightContrast()
        {
            if (_ch1FinaleSavedLighting) return;
            _ch1FinaleOrigAmbientSky = RenderSettings.ambientSkyColor;
            _ch1FinaleOrigAmbientEquator = RenderSettings.ambientEquatorColor;
            _ch1FinaleOrigAmbientGround = RenderSettings.ambientGroundColor;

            Light bestSun = null;
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var l in lights)
            {
                if (l != null && l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                {
                    bestSun = l;
                    break;
                }
            }
            _ch1FinaleSunLight = bestSun;
            if (_ch1FinaleSunLight != null)
            {
                _ch1FinaleOrigSunIntensity = _ch1FinaleSunLight.intensity;
                _ch1FinaleOrigSunColor = _ch1FinaleSunLight.color;
                _ch1FinaleSunLight.intensity = Mathf.Max(0.36f, _ch1FinaleOrigSunIntensity * 0.58f);
                _ch1FinaleSunLight.color = Color.Lerp(_ch1FinaleOrigSunColor, new Color(0.68f, 0.76f, 0.98f), 0.38f);
            }

            RenderSettings.ambientSkyColor = Color.Lerp(_ch1FinaleOrigAmbientSky * 0.64f, new Color(0.20f, 0.26f, 0.44f), 0.32f);
            RenderSettings.ambientEquatorColor = Color.Lerp(_ch1FinaleOrigAmbientEquator * 0.62f, new Color(0.18f, 0.22f, 0.38f), 0.32f);
            RenderSettings.ambientGroundColor = _ch1FinaleOrigAmbientGround * 0.60f;
            _ch1FinaleSavedLighting = true;
        }

        private void RestoreChapter1AltarLighting()
        {
            if (!_ch1FinaleSavedLighting) return;
            if (_ch1FinaleSunLight != null)
            {
                _ch1FinaleSunLight.intensity = _ch1FinaleOrigSunIntensity;
                _ch1FinaleSunLight.color = _ch1FinaleOrigSunColor;
                _ch1FinaleSunLight = null;
            }
            RenderSettings.ambientSkyColor = _ch1FinaleOrigAmbientSky;
            RenderSettings.ambientEquatorColor = _ch1FinaleOrigAmbientEquator;
            RenderSettings.ambientGroundColor = _ch1FinaleOrigAmbientGround;
            _ch1FinaleSavedLighting = false;
        }

        private void HideAltarCourtyardBystanders()
        {
            _ch1FinaleHiddenNpcs.Clear();
            if (_sceneNpcs == null) return;
            foreach (var kv in _sceneNpcs)
            {
                var go = kv.Value;
                if (go == null || !go.activeSelf) continue;
                // Hide guard/villager NPCs right around the altar perimeter so the 4 heroes own the ceremonial frame
                var pos = go.transform.position;
                Vector3 altarCenter = TileFloatToWorld(7.0f, 8.5f, 0f);
                if (Mathf.Abs(pos.x - altarCenter.x) <= 10.5f && Mathf.Abs(pos.z - altarCenter.z) <= 8.5f)
                {
                    go.SetActive(false);
                    _ch1FinaleHiddenNpcs.Add(go);
                }
            }
        }

        private void RestoreAltarCourtyardBystanders()
        {
            foreach (var go in _ch1FinaleHiddenNpcs)
            {
                if (go != null) go.SetActive(true);
            }
            _ch1FinaleHiddenNpcs.Clear();
        }

        private void StageChapter1AltarPartyFormation(RainbowEngine.Core.Database.ContentDatabase db)
        {
            if (_ch1FinaleVfxRoot == null) return;

            // Heroic 4-party crescent right inside the Rainbow Altar stone court, facing UP (dir=0) toward the twin gems
            Vector2[] formation =
            {
                new Vector2(6.66f, 10.18f), // Lead (Akai): center-left
                new Vector2(7.34f, 10.22f), // Companion 1 (Lisa): center-right beside Akai
                new Vector2(5.10f,  9.92f), // Companion 2 (Leiman): left flank clear stone tile
                new Vector2(8.90f,  9.92f), // Companion 3 (Aiya): right flank clear stone tile
            };

            if (_player != null)
            {
                _ch1FinaleOrigPlayerPos = _player.transform.position;
                _ch1FinaleOrigPlayerDir = _player.Billboard != null ? _player.Billboard.Direction : 0;
                _ch1FinaleOrigPlayerOcclusion = _player.Billboard != null && _player.Billboard.EnableOcclusionSilhouette;
                _ch1FinaleSavedPlayerPos = true;
                _player.CutsceneControlled = true;
                _player.transform.position = TileFloatToWorld(formation[0].x, formation[0].y, 0.02f);
                if (_player.Billboard != null)
                {
                    _player.Billboard.IsWalking = false;
                    _player.Billboard.SetDirection(0);
                    // Disable exploration wall-occlusion dither silhouette during the 4-hero ceremony so Akai matches his 3 companions cleanly
                    _player.Billboard.SetOcclusionSilhouette(false);
                }
            }

            // Collect companion sprite IDs from active party (excluding lead), falling back to Lisa/Leiman/Aiya
            var companionSprites = new List<int>();
            if (_state?.Party != null && _state.Party.Count > 1)
            {
                for (int i = 1; i < _state.Party.Count && companionSprites.Count < 3; i++)
                {
                    var pm = _state.Party[i];
                    var def = db?.GetActor(pm.ActorId);
                    int spId = def != null && def.SpriteId > 0 ? def.SpriteId : Mathf.Clamp(pm.ActorId, 1, 5);
                    companionSprites.Add(spId);
                }
            }
            int[] defaultCompanions = { 2, 3, 4 };
            for (int i = companionSprites.Count; i < 3; i++)
            {
                companionSprites.Add(defaultCompanions[i]);
            }

            for (int i = 0; i < companionSprites.Count; i++)
            {
                int spId = companionSprites[i];
                var slot = formation[i + 1];
                var cGo = new GameObject($"CH1_AltarHero_{spId}");
                cGo.transform.SetParent(_ch1FinaleVfxRoot.transform, false);
                cGo.transform.position = TileFloatToWorld(slot.x, slot.y, 0.02f);

                var bb = cGo.AddComponent<HD2DBillboardSprite>();
                bb.WorldWidth = 0.96f;
                bb.WorldHeight = 1.44f;
                bb.BillboardTiltDegrees = 28f;
                bb.EnableContactShadow = true;
                bb.CastAndReceiveShadows = true;
                bb.EnableIdleAnim = true;
                bb.IsWalking = false;
                bb.Initialize(spId, 0, $"CH1_AltarHero_{spId}");
            }
        }

        private void UpdateChapter1AltarOrbs(float now)
        {
            var cam = Camera.main;
            for (int i = _ch1FinaleOrbs.Count - 1; i >= 0; i--)
            {
                var orb = _ch1FinaleOrbs[i];
                if (orb?.Root == null) { _ch1FinaleOrbs.RemoveAt(i); continue; }
                float bob = Mathf.Sin(now * 2.1f + orb.Phase) * 0.09f;
                orb.Root.localPosition = orb.BasePos + new Vector3(0f, bob, 0f);
                if (cam != null)
                {
                    orb.Root.rotation = cam.transform.rotation;
                }
                if (orb.Flare != null)
                {
                    float pulse = 0.92f + 0.12f * Mathf.Sin(now * 2.8f + orb.Phase * 1.3f);
                    orb.Flare.localScale = Vector3.one * (2.15f * pulse);
                }
                if (orb.RuneRing != null)
                {
                    orb.RuneRing.localRotation = Quaternion.Euler(90f, now * 18f * (i % 2 == 0 ? 1f : -1f), 0f);
                }
            }
        }

        private void ApplyPillarResonanceTint(GameObject pillarGo, Color baseTint, Color emission, Color rimColor)
        {
            if (pillarGo == null) return;
            var mr = pillarGo.GetComponent<MeshRenderer>();
            if (mr == null || mr.sharedMaterial == null) return;
            var orig = mr.sharedMaterial;
            var clone = new Material(orig) { name = $"{pillarGo.name}_ResonanceMat" };
            if (clone.HasProperty("_BaseColor")) clone.SetColor("_BaseColor", baseTint);
            if (clone.HasProperty("_Color")) clone.SetColor("_Color", baseTint);
            if (clone.HasProperty("_EmissionColor")) clone.SetColor("_EmissionColor", emission);
            if (clone.HasProperty("_ActionRimColor")) clone.SetColor("_ActionRimColor", rimColor);
            if (clone.HasProperty("_ActionRimAmt")) clone.SetFloat("_ActionRimAmt", 0.85f);
            mr.sharedMaterial = clone;
            _ch1FinaleTintedPillars.Add((mr, orig, clone));
        }

        private void RestorePillarResonanceTints()
        {
            foreach (var entry in _ch1FinaleTintedPillars)
            {
                if (entry.mr != null && entry.origMat != null)
                {
                    entry.mr.sharedMaterial = entry.origMat;
                }
                if (entry.cloneMat != null)
                {
                    if (Application.isPlaying) Destroy(entry.cloneMat);
                    else DestroyImmediate(entry.cloneMat);
                }
            }
            _ch1FinaleTintedPillars.Clear();
        }

        private void SpawnAltarGemResonancePillar(
            string name,
            Vector3 worldBase,
            Vector3 worldCrown,
            Color mainHdr,
            Color coreHdr,
            Color crystalColor,
            Color lightColor,
            float phaseOffset)
        {
            if (_ch1FinaleVfxRoot == null) return;

            var anchor = new GameObject(name);
            anchor.transform.SetParent(_ch1FinaleVfxRoot.transform, false);
            anchor.transform.position = worldBase;
            Vector3 localCrown = worldCrown - worldBase;

            // 1. Warm jewel-like HD-2D PointLight positioned right at the pedestal crown illuminating both the pedestal & flagstones
            var lGo = new GameObject("GemLight");
            lGo.transform.SetParent(anchor.transform, false);
            lGo.transform.localPosition = localCrown + new Vector3(0f, 0.15f, -0.20f);
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = lightColor;
            lt.intensity = 3.5f;
            lt.range = 5.2f;
            lt.shadows = LightShadows.None;

            // 2. Single whisper-delicate, translucent rising gem veil emerging cleanly from the glowing pedestal crown
            var beamShader = Resources.Load<Shader>("Shaders/HD2DVolumetricBeam")
                ?? Shader.Find("RainbowEngine/HD2DVolumetricBeam");
            if (beamShader != null)
            {
                var veilOrigin = new GameObject("VeilOrigin");
                veilOrigin.transform.SetParent(anchor.transform, false);
                veilOrigin.transform.localPosition = new Vector3(localCrown.x, localCrown.y - 0.55f, localCrown.z);
                SpawnVolumetricBeamLayer(veilOrigin.transform, "GentleGemVeil", beamShader, rBottom: 0.24f, rTop: 0.58f, height: 3.8f,
                    mainHdr, coreHdr, intensity: 0.22f, fresnel: 2.55f, scrollSpeed: -0.90f, strands: 5.5f, godMode: 0.55f, queue: 3114);
            }

            var vfxShader = Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("RainbowEngine/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default");

            // 3. Pedestal base delicate rotating rune halo + soft Gaussian floor radiance
            Transform runeTf = null;
            if (vfxShader != null)
            {
                var ringTex = Resources.Load<Texture2D>("HD/vfx/neopixel_magic_ring");
                if (ringTex != null)
                {
                    var runeGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    runeGo.name = "BaseRuneHalo";
                    runeGo.transform.SetParent(anchor.transform, false);
                    runeGo.transform.localPosition = new Vector3(0f, 0.10f, 0f);
                    runeGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    runeGo.transform.localScale = new Vector3(1.55f, 1.55f, 1f);
                    var col = runeGo.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    var mat = CreateAdditiveVfxMaterial(vfxShader, $"{name}_RuneMat", ringTex, new Color(mainHdr.r * 0.68f, mainHdr.g * 0.68f, mainHdr.b * 0.68f, 0.48f), 3110);
                    var mr = runeGo.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    runeTf = runeGo.transform;
                }

                var poolGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                poolGo.name = "BaseSoftGlow";
                poolGo.transform.SetParent(anchor.transform, false);
                poolGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                poolGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                poolGo.transform.localScale = new Vector3(2.25f, 2.25f, 1f);
                var pCol = poolGo.GetComponent<Collider>();
                if (pCol != null) Destroy(pCol);
                var poolMat = CreateAdditiveVfxMaterial(vfxShader, $"{name}_PoolMat", GetOrCreateSoftBokehTexture(),
                    new Color(mainHdr.r * 0.62f, mainHdr.g * 0.62f, mainHdr.b * 0.62f, 0.34f), 3108);
                var pMr = poolGo.GetComponent<MeshRenderer>();
                pMr.sharedMaterial = poolMat;
                pMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pMr.receiveShadows = false;

                // 4. Native HD-2D Pixel-Art Faceted Gem floating gracefully RIGHT ABOVE the pedestal crown (100% pixel-matched, zero pasted-vector mismatch!)
                var orbRoot = new GameObject("FloatingPixelGem");
                orbRoot.transform.SetParent(anchor.transform, false);
                orbRoot.transform.localPosition = localCrown;

                // Soft warm crown halo cradling the hovering pixel gem & blending it seamlessly into the glowing pedestal rim
                var haloGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                haloGo.name = "CrystalSoftHalo";
                haloGo.transform.SetParent(orbRoot.transform, false);
                haloGo.transform.localPosition = new Vector3(0f, -0.06f, 0.05f);
                haloGo.transform.localScale = Vector3.one * 1.95f;
                var hCol = haloGo.GetComponent<Collider>();
                if (hCol != null) Destroy(hCol);
                var haloMat = CreateAdditiveVfxMaterial(vfxShader, $"{name}_HaloMat", GetOrCreateSoftBokehTexture(),
                    new Color(mainHdr.r * 0.85f, mainHdr.g * 0.85f, mainHdr.b * 0.85f, 0.52f), 3120);
                var hMr = haloGo.GetComponent<MeshRenderer>();
                hMr.sharedMaterial = haloMat;
                hMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                hMr.receiveShadows = false;

                // Delicate 4-point specular glint pulsing behind the gem facets
                var glintGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                glintGo.name = "CrystalStarGlint";
                glintGo.transform.SetParent(orbRoot.transform, false);
                glintGo.transform.localPosition = new Vector3(0f, 0.04f, 0.02f);
                glintGo.transform.localScale = Vector3.one * 1.05f;
                var gCol = glintGo.GetComponent<Collider>();
                if (gCol != null) Destroy(gCol);
                var glintMat = CreateAdditiveVfxMaterial(vfxShader, $"{name}_GlintMat", GetOrCreateStarGlintTexture(),
                    new Color(coreHdr.r * 0.72f, coreHdr.g * 0.72f, coreHdr.b * 0.72f, 0.46f), 3122);
                var gMr = glintGo.GetComponent<MeshRenderer>();
                gMr.sharedMaterial = glintMat;
                gMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                gMr.receiveShadows = false;

                // Crisp 20x24 Point-filtered pixel-art faceted gem sprite (exact texel density & sel-out aesthetic of HD-2D props & heroes!)
                var pixelGemTex = BuildPixelArtGemTexture(crystalColor);
                var crysGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                crysGo.name = "PixelGemSprite";
                crysGo.transform.SetParent(orbRoot.transform, false);
                crysGo.transform.localPosition = new Vector3(0f, 0f, -0.02f);
                crysGo.transform.localScale = new Vector3(0.56f, 0.68f, 1f);
                var cCol = crysGo.GetComponent<Collider>();
                if (cCol != null) Destroy(cCol);

                var bodyMat = new Material(vfxShader) { name = $"{name}_PixelGemMat" };
                bodyMat.mainTexture = pixelGemTex;
                if (bodyMat.HasProperty("_BaseMap")) bodyMat.SetTexture("_BaseMap", pixelGemTex);
                if (bodyMat.HasProperty("_BaseColor")) bodyMat.SetColor("_BaseColor", new Color(1.12f, 1.12f, 1.12f, 1f));
                if (bodyMat.HasProperty("_SrcBlend")) bodyMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (bodyMat.HasProperty("_DstBlend")) bodyMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                bodyMat.renderQueue = 3124;
                var cMr = crysGo.GetComponent<MeshRenderer>();
                cMr.sharedMaterial = bodyMat;
                cMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                cMr.receiveShadows = false;

                _ch1FinaleOrbs.Add(new Ch1FinaleCrystalOrb
                {
                    Root = orbRoot.transform,
                    Flare = haloGo.transform,
                    RuneRing = runeTf,
                    BasePos = localCrown,
                    Phase = phaseOffset,
                });
            }

            // 5. Exquisite dual-layer gem particles emerging right from the glowing pedestal crown
            var sparkOrigin = new GameObject("SparkleOrigin");
            sparkOrigin.transform.SetParent(anchor.transform, false);
            sparkOrigin.transform.localPosition = localCrown - new Vector3(0f, 0.35f, 0f);
            SpawnPillarStarSparkles(sparkOrigin.transform, $"{name}_Sparkles", crystalColor);
        }

        private static Texture2D BuildPixelArtGemTexture(Color gemHue)
        {
            // Crisp 20x24 Point-filtered HD-2D pixel-art faceted diamond gem with warm sel-out outline & distinct sunlit/shaded facets
            const int W = 20;
            const int H = 24;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "CH1_PixelArtGemTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };

            Color selOut    = new Color(gemHue.r * 0.42f, gemHue.g * 0.42f, gemHue.b * 0.46f, 1f);
            Color deepFacet = new Color(gemHue.r * 0.72f, gemHue.g * 0.72f, gemHue.b * 0.76f, 1f);
            Color midFacet  = new Color(Mathf.Min(1f, gemHue.r * 1.02f), Mathf.Min(1f, gemHue.g * 1.02f), Mathf.Min(1f, gemHue.b * 1.02f), 1f);
            Color brightFac = Color.Lerp(gemHue, new Color(1f, 0.99f, 0.92f, 1f), 0.52f);
            Color specWhite = Color.Lerp(gemHue, Color.white, 0.86f);

            var pixels = new Color[W * H];
            float cx = (W - 1) * 0.5f;
            float cy = (H - 1) * 0.5f;
            float rx = 6.8f;
            float ry = 9.8f;

            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    float d = Mathf.Abs(nx) + Mathf.Abs(ny); // Diamond/octahedron distance
                    if (d > 1.04f)
                    {
                        pixels[y * W + x] = Color.clear;
                        continue;
                    }

                    if (d > 0.84f)
                    {
                        // Soft luminous sel-out pixel border (warmer at top, deeper at bottom — zero muddy black!)
                        pixels[y * W + x] = ny > 0.15f ? midFacet : selOut;
                    }
                    else if (d < 0.44f)
                    {
                        // Inner table facet catching crisp upper-left light
                        if (nx < 0.05f && ny > 0.0f) pixels[y * W + x] = specWhite;
                        else if (ny > -0.15f) pixels[y * W + x] = brightFac;
                        else pixels[y * W + x] = midFacet;
                    }
                    else
                    {
                        // 4 outer bevel facets (top-left bright, top-right mid, bottom-left mid-deep, bottom-right deep)
                        if (nx <= 0f && ny >= 0f) pixels[y * W + x] = brightFac;
                        else if (nx > 0f && ny >= 0f) pixels[y * W + x] = midFacet;
                        else if (nx <= 0f && ny < 0f) pixels[y * W + x] = Color.Lerp(midFacet, deepFacet, 0.45f);
                        else pixels[y * W + x] = deepFacet;
                    }
                }
            }

            // Crisp 2-pixel specular catchlight on top-left crown facet
            pixels[15 * W + 8] = Color.white;
            pixels[16 * W + 9] = Color.white;

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static void SpawnVolumetricBeamLayer(
            Transform parent,
            string name,
            Shader shader,
            float rBottom,
            float rTop,
            float height,
            Color mainHdr,
            Color coreHdr,
            float intensity,
            float fresnel,
            float scrollSpeed,
            float strands,
            float godMode,
            int queue)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.25f, 0f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildOpenBeamCylinderMesh(28, rBottom, rTop, height);

            var mat = new Material(shader) { name = $"{parent.name}_{name}_Mat" };
            if (mat.HasProperty("_MainColor")) mat.SetColor("_MainColor", mainHdr);
            if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", coreHdr);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", mainHdr);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
            if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", fresnel);
            if (mat.HasProperty("_ScrollSpeed")) mat.SetFloat("_ScrollSpeed", scrollSpeed);
            if (mat.HasProperty("_StrandDensity")) mat.SetFloat("_StrandDensity", strands);
            if (mat.HasProperty("_SoftDepthFade")) mat.SetFloat("_SoftDepthFade", 0.35f);
            if (mat.HasProperty("_GodRayBloom")) mat.SetFloat("_GodRayBloom", godMode);
            if (mat.HasProperty("_PrismSpread")) mat.SetFloat("_PrismSpread", 0f);
            mat.renderQueue = queue;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Mesh BuildOpenBeamCylinderMesh(int segments, float radiusBottom, float radiusTop, float height)
        {
            var mesh = new Mesh { name = "CH1_VolumetricBeamCylinder" };
            int cols = segments + 1;
            var verts = new Vector3[cols * 2];
            var norms = new Vector3[cols * 2];
            var uvs = new Vector2[cols * 2];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float ang = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float sz = Mathf.Sin(ang);
                Vector3 n = new Vector3(cx, 0f, sz);

                verts[i] = new Vector3(cx * radiusBottom, 0f, sz * radiusBottom);
                norms[i] = n;
                uvs[i] = new Vector2(u, 0f);

                verts[i + cols] = new Vector3(cx * radiusTop, height, sz * radiusTop);
                norms[i + cols] = n;
                uvs[i + cols] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int b0 = i;
                int b1 = i + 1;
                int t0 = i + cols;
                int t1 = i + 1 + cols;
                tris[ti++] = b0; tris[ti++] = t0; tris[ti++] = b1;
                tris[ti++] = b1; tris[ti++] = t0; tris[ti++] = t1;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateAdditiveVfxMaterial(Shader shader, string matName, Texture2D tex, Color hdrColor, int queue)
        {
            var mat = new Material(shader) { name = matName };
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrColor);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = queue;
            return mat;
        }

        private static void SpawnPillarStarSparkles(Transform parent, string name, Color tint)
        {
            var shader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard");

            // Layer A: Fine swirling jewel firefly motes orbiting gracefully up from the pedestal around the gem
            {
                var moteGo = new GameObject($"{name}_OrbitalMotes");
                moteGo.transform.SetParent(parent, false);
                moteGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);

                var ps = moteGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.duration = 5f;
                main.loop = true;
                main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
                main.maxParticles = 72;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(tint.r, tint.g, tint.b, 0.92f),
                    Color.Lerp(tint, new Color(1f, 0.98f, 0.88f, 0.95f), 0.35f));

                var em = ps.emission;
                em.rateOverTime = 20f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.62f;
                shape.radiusThickness = 0.7f;
                shape.rotation = new Vector3(-90f, 0f, 0f);

                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                vel.y = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(1.0f, 1.85f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);

                var sizeLife = ps.sizeOverLifetime;
                sizeLife.enabled = true;
                sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.25f),
                    new Keyframe(0.22f, 1.0f),
                    new Keyframe(0.75f, 0.72f),
                    new Keyframe(1f, 0f)));

                var colLife = ps.colorOverLifetime;
                colLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.Lerp(tint, Color.white, 0.35f), 0f), new GradientColorKey(tint, 0.65f), new GradientColorKey(tint, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.20f), new GradientAlphaKey(0.75f, 0.72f), new GradientAlphaKey(0f, 1f) });
                colLife.color = new ParticleSystem.MinMaxGradient(grad);

                var pr = moteGo.GetComponent<ParticleSystemRenderer>();
                if (shader != null)
                {
                    pr.sharedMaterial = CreateAdditiveVfxMaterial(shader, $"{name}_MoteMat", GetOrCreateSoftBokehTexture(), Color.white, 3125);
                }
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = false;
                ps.Play();
            }

            // Layer B: Crisp delicate 4-point celestial diamond star glints twinkling around the gem crystal
            {
                var starGo = new GameObject($"{name}_StarGlints");
                starGo.transform.SetParent(parent, false);
                starGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);

                var ps = starGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.duration = 5f;
                main.loop = true;
                main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
                main.maxParticles = 36;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    Color.Lerp(tint, Color.white, 0.45f),
                    new Color(tint.r, tint.g, tint.b, 0.90f));

                var em = ps.emission;
                em.rateOverTime = 11f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.55f;

                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(-0.10f, 0.10f);
                vel.y = new ParticleSystem.MinMaxCurve(0.85f, 1.75f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.10f, 0.10f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);

                var sizeLife = ps.sizeOverLifetime;
                sizeLife.enabled = true;
                sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0f),
                    new Keyframe(0.28f, 1.0f),
                    new Keyframe(0.62f, 0.65f),
                    new Keyframe(1f, 0f)));

                var colLife = ps.colorOverLifetime;
                colLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(tint, 0.6f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0.65f, 0.72f), new GradientAlphaKey(0f, 1f) });
                colLife.color = new ParticleSystem.MinMaxGradient(grad);

                var pr = starGo.GetComponent<ParticleSystemRenderer>();
                if (shader != null)
                {
                    pr.sharedMaterial = CreateAdditiveVfxMaterial(shader, $"{name}_StarMat", GetOrCreateStarGlintTexture(), Color.white, 3127);
                }
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = false;
                ps.Play();
            }
        }

        private void SpawnAltarRisingGemMotes(Vector3 worldCenter)
        {
            if (_ch1FinaleVfxRoot == null) return;
            var go = new GameObject("CH1_AltarPrismaticMotes");
            go.transform.SetParent(_ch1FinaleVfxRoot.transform, false);
            go.transform.position = worldCenter;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 6f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 4.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.86f, 0.28f, 0.65f),
                new Color(0.24f, 0.96f, 0.56f, 0.65f));

            var em = ps.emission;
            em.rateOverTime = 10f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4.2f, 0.45f, 2.8f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
            vel.y = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.22f), new GradientAlphaKey(0.75f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard");
            if (shader != null)
            {
                var mat = CreateAdditiveVfxMaterial(shader, "CH1_AltarMoteMat", GetOrCreateSoftBokehTexture(), Color.white, 3120);
                pr.sharedMaterial = mat;
            }
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ps.Play();
        }

        private static Texture2D _softBokehTex;
        private static Texture2D _starGlintTex;

        private static Texture2D GetOrCreateStarGlintTexture()
        {
            if (_starGlintTex != null) return _starGlintTex;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "CH1_StarGlintTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            float half = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float starH = Mathf.Exp(-(Mathf.Abs(dx) * 2.8f + Mathf.Abs(dy) * 14.0f));
                    float starV = Mathf.Exp(-(Mathf.Abs(dy) * 2.8f + Mathf.Abs(dx) * 14.0f));
                    float core = Mathf.Exp(-r * r * 11.0f);
                    float halo = Mathf.Exp(-r * r * 3.8f) * 0.42f;
                    float edge = Mathf.Clamp01((1.0f - r) * 3.5f);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01((starH + starV + core + halo) * edge) * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _starGlintTex = tex;
            return _starGlintTex;
        }

        private static Texture2D GetOrCreateSoftBokehTexture()
        {
            if (_softBokehTex != null) return _softBokehTex;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "CH1_SoftBokehMoteTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            float half = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Clamp01(1f - r);
                    float glow = edge * edge * (0.45f + 0.55f * Mathf.Exp(-r * r * 5.2f));
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(glow * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _softBokehTex = tex;
            return _softBokehTex;
        }
    }
}
