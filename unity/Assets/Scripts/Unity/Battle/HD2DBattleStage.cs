using System.Collections;
using System.Collections.Generic;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Unity.HD2D;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// Issue #49: 4 ecological combat attack archetypes differentiating all wild monsters & bosses
    /// without altering original damage formulas or AI turn order.
    /// </summary>
    public enum EnemyAttackArchetype
    {
        BeastPounce = 0,
        Aerial = 1,
        CasterRanged = 2,
        HeavySlam = 3,
    }

    /// <summary>
    /// Individual 3D shadow-casting combatant billboard on the HD-2D Battle Stage.
    /// Uses authentic RC1 hero & monster pixel art with soft contact shadow, breathing idle,
    /// ecological attack choreography, HDR white hit-flash + knockback shake, and pixel-locked defeat dissolve.
    /// </summary>
    public enum BossBattlePose
    {
        Idle = 0,
        Charge = 1,
        Strike = 2,
        Release = 3,
        Hurt = 4,
        IntroShroud = 5,
        IntroReveal = 6,
    }

    public sealed class HD2DBattleActorView : MonoBehaviour
    {
        public bool IsPlayer;
        public int Index;
        public Vector3 HomePosition;
        public float BillboardHeight = 1.10f;
        public float BillboardWidth = 0.73f;
        public EnemyAttackArchetype AttackArchetype { get; private set; } = EnemyAttackArchetype.BeastPounce;
        public bool IsArrowAttacker { get; private set; }
        public bool IsBossOrElite { get; private set; }
        public bool IsPerformingAction { get; private set; }
        public void SetPerformingAction(bool performing) => IsPerformingAction = performing;

        private MeshRenderer _renderer;
        private Material _instanceMat;
        private HD2DBillboardSprite _heroSprite;
        private Transform _contactShadow;
        private Material _contactShadowMat;
        private Vector3 _contactShadowBaseScale = Vector3.one;
        private readonly Color _contactShadowBaseColor = new Color(0.05f, 0.04f, 0.09f, 0.92f);
        private Transform _castShadow;
        private Material _castShadowMat;
        private Vector3 _castShadowOffset = Vector3.zero;
        private Vector3 _castShadowBaseScale = Vector3.one;
        private Color _castShadowBaseColor = new Color(0.06f, 0.08f, 0.16f, 0.56f);
        private float _castShadowAngleDeg;
        private Color _baseColor = Color.white;
        private Color _bodyDominantColor = new Color(0.84f, 0.72f, 0.56f, 1f);
        private float _dissolvePixelGrid = 44f;
        private float _idlePhase;
        private bool _isAlive = true;
        private bool _isActing;
        private bool _isActiveTurn;
        private bool _isLowHp;
        private bool _isFlying;
        private float _activeStepOffset;
        private bool _lastKoVisualApplied;
        private readonly List<GameObject> _activeGhosts = new List<GameObject>();

        // Issue #51 Epic Boss Cinema: 12-frame smooth anchor-locked multi-pose state machine, v5 Pure Real-Time 3D Charge VFX, phase rim & intro pulse
        private bool _hasBossPoseSheet;
        private int _bossPoseCols = 12;
        private BossBattlePose _bossCurrentPose = BossBattlePose.Idle;
        private int _bossDisplayedFrame;
        internal bool HasFirstWitchSheet => _hasBossPoseSheet && _bossPoseCols == 12 &&
            _enemyDef?.Id == 16 && _enemyDef.FighterImgId == 16;
        // Cell coordinates are measured from the top-left of the 336 x 294 sheet.
        // The release wrist drops 38 pixels. World Y offsets cannot follow its tilt.
        internal Vector3 WitchBriarOrigin
        {
            get
            {
                Vector2 pad = _bossDisplayedFrame == 9 ? new Vector2(243,119)
                    : _bossDisplayedFrame == 10 ? new Vector2(250,156) : new Vector2(191,119);
                return transform.TransformPoint(new Vector3(pad.x-168,294-pad.y,-5)*(BillboardHeight/294f));
            }
        }
        internal bool IsPointingBriar => HasFirstWitchSheet && _bossCurrentPose == BossBattlePose.Release && _bossDisplayedFrame == 10;
        internal bool IsWitchPalmRaised => _bossCurrentPose == BossBattlePose.Charge && _bossDisplayedFrame == 5;
        private WitchReveal _reveal;
        private Texture _standingWitch, _standingWitchNormal;
        private Vector4 _standingWitchUV;
        private int _exitCel = -1;

        private void EndWitchCels()
        {
            if (_exitCel < 0) return;
            _instanceMat.SetTexture("_BaseMap", _standingWitch);
            _instanceMat.SetTexture("_NormalMap", _standingWitchNormal);
            _instanceMat.SetVector("_BaseMap_ST", _standingWitchUV);
            _standingWitch = _standingWitchNormal = null;
            _exitCel = -1;
        }

        private void StartWitchCels()
        {
            var sheet = Resources.Load<Texture2D>("HD/fighter/boss_battle_16_exit");
            var normals = Resources.Load<Texture2D>("NeoPixelNormals/HD/fighter/boss_battle_16_exit_nrm");
            if (!sheet || !normals) return;
            _standingWitch = _instanceMat.GetTexture("_BaseMap");
            _standingWitchNormal = _instanceMat.GetTexture("_NormalMap");
            _standingWitchUV = _instanceMat.GetVector("_BaseMap_ST");
            _instanceMat.SetTexture("_BaseMap", sheet);
            _instanceMat.SetTexture("_NormalMap", normals);
            _exitCel = 0;
            _instanceMat.SetVector("_BaseMap_ST", WitchFarewell.ExitUV(0));
        }

        internal void EndWitchFarewell()
        {
            if (_exitCel < 0) return;
            EndWitchCels();
            if (!_isAlive) return;
            ResetCombatMaterialFx();
            _isActing = false;
            IsPerformingAction = false;
        }
        private float _unveilTime;
        internal Vector3 RevealPalmWorld => _reveal != null
            ? transform.TransformPoint(_reveal.PalmLocal) : WitchBriarOrigin;
        internal bool IsGatheringWitchFire => _reveal != null && _unveilTime < WitchReveal.TurnDuration;

        private void ClearReveal()
        {
            _reveal?.Dispose();
            _reveal = null;
        }
        private readonly Queue<int> _bossFrameQueue = new Queue<int>();
        private float _bossFrameStepTimer;
        private float _bossLoopTimer;
        private float _bossLevitationY;
        private bool _bossTelegraphActive;
        private Color _bossTelegraphColor = new Color(0.80f, 0.46f, 1.00f, 1f);
        private ParticleSystem _bossTelegraphPs;
        private ParticleSystem _bossTelegraphSparkPs;
        private Material _bossTelegraphMat;
        private Material _bossTelegraphStreakMat;
        private static Texture2D _sharedSoftOrbTex;
        private static Texture2D _sharedStreakTex;
        private int _bossPhaseLevel = 1;
        private Color _bossPhaseRimColor = new Color(0.90f, 0.42f, 0.96f, 1f);
        private float _bossIntroPulseTimer;
        private float _bossIntroPulseDuration = 0.65f;
        private Color _bossIntroPulseColor = new Color(0.95f, 0.72f, 0.36f, 1f);

        private static readonly int ImpactFlashColorId  = Shader.PropertyToID("_ImpactFlashColor");
        private static readonly int ImpactFlashAmtId    = Shader.PropertyToID("_ImpactFlashAmt");
        private static readonly int ActionRimColorId    = Shader.PropertyToID("_ActionRimColor");
        private static readonly int ActionRimAmtId      = Shader.PropertyToID("_ActionRimAmt");
        private static readonly int ImpactShearId       = Shader.PropertyToID("_ImpactShear");
        private static readonly int DesaturateAmtId     = Shader.PropertyToID("_DesaturateAmt");
        private static readonly int DissolveAmtId       = Shader.PropertyToID("_DissolveAmt");
        private static readonly int DissolveEdgeColorId = Shader.PropertyToID("_DissolveEdgeColor");
        private static readonly int DissolvePixelGridId = Shader.PropertyToID("_DissolvePixelGrid");

        public bool IsUsingDedicatedKoSprite => IsPlayer && !_isAlive && _heroSprite != null && _heroSprite.HasLoadedBattleKoTexture;

        /// <summary>
        /// World-space horizontal offset from quad geometric center to actual sprite foot centroid (Issue #94 / Universal Anchor).
        /// For heroes with AutoAnchorFeetToOrigin enabled, boots are auto-centered on local X=0 across ALL poses so this is 0.0f;
        /// for enemies/custom sprites, tracks the measured foot centroid dynamically.
        /// </summary>
        public float VisualFootOffsetX => (IsPlayer && _heroSprite != null)
            ? _heroSprite.CurrentVisualFootWorldOffsetX
            : _enemyVisualFootOffsetX;
        private float _enemyVisualFootOffsetX;

        public bool HasBossPoseSheet => _hasBossPoseSheet;
        public BossBattlePose CurrentBossPose => _bossCurrentPose;
        public float VisualBodyHeight => _hasBossPoseSheet ? BillboardHeight * 0.80f : BillboardHeight;

        public Vector3 FootWorldPos => transform.position + new Vector3(VisualFootOffsetX, 0.04f, 0f);
        public Vector3 CenterWorldPos => transform.position + new Vector3(0f, VisualBodyHeight * 0.52f, 0f);
        public Vector3 TopWorldPos => transform.position + new Vector3(0f, VisualBodyHeight + 0.14f, 0f);

        public void SetActiveTurn(bool active) => _isActiveTurn = active;
        public void SetLowHp(bool lowHp) => _isLowHp = lowHp;

        private void ApplyBossFrameIndex(int frameIdx)
        {
            if (IsPlayer || !_hasBossPoseSheet || _instanceMat == null) return;
            int col = Mathf.Clamp(frameIdx, 0, Mathf.Max(0, _bossPoseCols - 1));
            _bossDisplayedFrame = col;
            float tileX = 1f / Mathf.Max(1, _bossPoseCols);
            _instanceMat.SetVector("_BaseMap_ST", new Vector4(tileX, 1f, col * tileX, 0f));
        }

        private int ResolvePrimaryFrameForBossPose(BossBattlePose pose)
        {
            if (_bossPoseCols >= 12)
            {
                switch (pose)
                {
                    case BossBattlePose.Idle:        return 0;
                    case BossBattlePose.IntroShroud: return 2;  // 2=IntroShroud
                    case BossBattlePose.IntroReveal: return 3;  // 3=IntroReveal
                    case BossBattlePose.Charge:      return 5;  // 4=ToCharge, 5=Lift, 6=Recover
                    case BossBattlePose.Strike:      return 8;  // 7=ToStrike, 8=Strike
                    case BossBattlePose.Release:     return 10; // 9=ToRelease, 10=Release
                    case BossBattlePose.Hurt:        return 11; // 11=Hurt
                    default:                         return 0;
                }
            }
            if (_bossPoseCols >= 10)
            {
                switch (pose)
                {
                    case BossBattlePose.Idle:
                    case BossBattlePose.IntroShroud:
                    case BossBattlePose.IntroReveal: return 0;
                    case BossBattlePose.Charge:      return 3;
                    case BossBattlePose.Strike:      return 6;
                    case BossBattlePose.Release:     return 8;
                    case BossBattlePose.Hurt:        return 9;
                    default:                         return 0;
                }
            }
            return Mathf.Clamp((int)pose, 0, Mathf.Max(0, _bossPoseCols - 1));
        }

        /// <summary>
        /// Smoothly transitions a Giant Multi-Pose Boss between poses using anchored intermediate frames
        /// (12-frame strip: 0-1=Idle, 2=IntroShroud, 3=IntroReveal, 4=ToCharge, 5=Charge, 6=Recover, 7=ToStrike, 8=Strike, 9=ToRelease, 10=Release, 11=Hurt)
        /// so there are zero harsh jump-cuts or torso teleports!
        /// </summary>
        public void SetBossPose(BossBattlePose pose, bool immediate = false)
        {
            if (IsPlayer || !_hasBossPoseSheet || _instanceMat == null) return;
            BossBattlePose prevPose = _bossCurrentPose;
            if (!immediate && prevPose == pose && _bossFrameQueue.Count > 0) return;
            _bossCurrentPose = pose;
            _bossLoopTimer = 0f;
            _bossFrameQueue.Clear();
            _bossFrameStepTimer = 0f;

            int targetFrame = ResolvePrimaryFrameForBossPose(pose);
            if (_reveal != null)
            {
                if (!immediate && pose == BossBattlePose.IntroReveal && prevPose == BossBattlePose.IntroShroud)
                {
                    _unveilTime = 0;
                    return;
                }
                if (!immediate && pose == BossBattlePose.Idle && prevPose == BossBattlePose.IntroReveal &&
                    _unveilTime >= WitchReveal.TurnDuration)
                    return; // Lower the wrist as the camera pulls out.
                ClearReveal();
            }
            if (HasFirstWitchSheet && pose == BossBattlePose.IntroShroud)
            {
                ApplyBossFrameIndex(3);
                _unveilTime = 0;
                _reveal = new WitchReveal(GetComponent<MeshFilter>(),BillboardHeight);
                return;
            }

            if (immediate || _bossPoseCols < 10 || prevPose == pose || pose == BossBattlePose.Hurt
                || pose == BossBattlePose.IntroShroud || pose == BossBattlePose.IntroReveal)
            {
                ApplyBossFrameIndex(targetFrame);
                return;
            }

            int fToCharge = _bossPoseCols >= 12 ? 4 : 2;
            int fChargeA  = _bossPoseCols >= 12 ? 5 : 3;
            int fToStrike = _bossPoseCols >= 12 ? 7 : 5;
            int fStrike   = _bossPoseCols >= 12 ? 8 : 6;
            int fToRel    = _bossPoseCols >= 12 ? 9 : 7;
            int fRelease  = _bossPoseCols >= 12 ? 10 : 8;

            // Bring the wrist across the chest before lifting the fingers.
            if (_bossPoseCols >= 12 && prevPose == BossBattlePose.IntroReveal && pose == BossBattlePose.Idle)
            {
                _bossFrameQueue.Enqueue(4);
                _bossFrameQueue.Enqueue(0);
                ApplyBossFrameIndex(_bossFrameQueue.Dequeue());
                _bossFrameStepTimer = 0.10f;
                return;
            }

            // Enqueue smooth anatomical bridge frames for continuous Octopath-style transition!
            if ((prevPose == BossBattlePose.Idle || prevPose == BossBattlePose.IntroReveal) && pose == BossBattlePose.Charge)
            {
                if (_bossPoseCols >= 12 && prevPose == BossBattlePose.Idle)
                    _bossFrameQueue.Enqueue(3);
                _bossFrameQueue.Enqueue(fToCharge);
                _bossFrameQueue.Enqueue(fChargeA);
            }
            else if (prevPose == BossBattlePose.Charge && pose == BossBattlePose.Idle)
            {
                _bossFrameQueue.Enqueue(fToCharge);
                _bossFrameQueue.Enqueue(0);
            }
            else if (prevPose == BossBattlePose.Charge && pose == BossBattlePose.Release)
            {
                _bossFrameQueue.Enqueue(fToRel);
                _bossFrameQueue.Enqueue(fRelease);
            }
            else if (prevPose == BossBattlePose.Idle && pose == BossBattlePose.Release)
            {
                _bossFrameQueue.Enqueue(fToCharge);
                _bossFrameQueue.Enqueue(fToRel);
                _bossFrameQueue.Enqueue(fRelease);
            }
            else if (prevPose == BossBattlePose.Release && pose == BossBattlePose.Idle)
            {
                // Follow through into the lowered hand. Reversing the cast
                // would lift the arm again just as the storm subsides.
                if (_bossPoseCols >= 12) _bossFrameQueue.Enqueue(6);
                else _bossFrameQueue.Enqueue(fToCharge);
                _bossFrameQueue.Enqueue(0);
            }
            else if (prevPose == BossBattlePose.Release && pose == BossBattlePose.Charge)
            {
                _bossFrameQueue.Enqueue(fToRel);
                _bossFrameQueue.Enqueue(fChargeA);
            }
            else if (pose == BossBattlePose.Strike)
            {
                _bossFrameQueue.Enqueue(fToStrike);
                _bossFrameQueue.Enqueue(fStrike);
            }
            else if (prevPose == BossBattlePose.Strike && pose == BossBattlePose.Idle)
            {
                _bossFrameQueue.Enqueue(fToStrike);
                _bossFrameQueue.Enqueue(0);
            }
            else if (prevPose == BossBattlePose.Strike && pose == BossBattlePose.Charge)
            {
                _bossFrameQueue.Enqueue(fToStrike);
                _bossFrameQueue.Enqueue(fToCharge);
                _bossFrameQueue.Enqueue(fChargeA);
            }
            else
            {
                _bossFrameQueue.Enqueue(targetFrame);
            }

            // Immediately step into the first bridge frame so transitions feel crisp & responsive on frame 1!
            if (_bossFrameQueue.Count > 0)
            {
                ApplyBossFrameIndex(_bossFrameQueue.Dequeue());
                _bossFrameStepTimer = 0.088f;
            }
        }

        private void TickBossPoseAnimation(float dtUnscaled)
        {
            if (!_hasBossPoseSheet || !_isAlive || _instanceMat == null || _exitCel >= 0) return;

            if (_reveal != null)
            {
                if (_bossCurrentPose == BossBattlePose.IntroReveal && _unveilTime < WitchReveal.TurnDuration)
                {
                    _unveilTime = Mathf.Min(WitchReveal.TurnDuration,_unveilTime + dtUnscaled);
                    _reveal.Pose(_unveilTime);
                }
                else if (_bossCurrentPose == BossBattlePose.Idle)
                {
                    _bossLoopTimer += dtUnscaled;
                    if (_bossLoopTimer < WitchReveal.LowerDuration)
                        _reveal.Pose(_unveilTime,_bossLoopTimer/WitchReveal.LowerDuration);
                    else
                    {
                        ClearReveal();
                        ApplyBossFrameIndex(0);
                        _bossLoopTimer = 0;
                    }
                }
                return;
            }
            if (_bossFrameQueue.Count > 0)
            {
                _bossFrameStepTimer -= dtUnscaled;
                if (_bossFrameStepTimer <= 0f)
                {
                    ApplyBossFrameIndex(_bossFrameQueue.Dequeue());
                    _bossFrameStepTimer = 0.088f;
                }
                return;
            }

            if (_bossPoseCols < 10) return;

            int fChargeA = _bossPoseCols >= 12 ? 5 : 3;
            int fChargeB = _bossPoseCols >= 12 ? 6 : 4;

            // Hold the high wrist until the release beat. Frame 6 is recovery on the 12-cell sheet.
            _bossLoopTimer += dtUnscaled;
            if (_bossCurrentPose == BossBattlePose.Idle)
            {
                if (_bossLoopTimer >= 0.44f)
                {
                    _bossLoopTimer = 0f;
                    ApplyBossFrameIndex(_bossDisplayedFrame == 0 ? 1 : 0);
                }
            }
            else if (_bossPoseCols < 12 && _bossCurrentPose == BossBattlePose.Charge)
            {
                if (_bossLoopTimer >= 0.28f)
                {
                    _bossLoopTimer = 0f;
                    ApplyBossFrameIndex(_bossDisplayedFrame == fChargeA ? fChargeB : fChargeA);
                }
            }
        }

        public void BeginBossDefeat(BossCinemaTheme theme)
        {
            EndWitchCels();
            ResetCombatMaterialFx();
            if (!_hasBossPoseSheet) return;
            if (theme.Defeat.Motion == BossExit.NightMoths)
            {
                // Only #16 has a separate, foot-registered defeat strip.
                SetBossPose(BossBattlePose.Idle, immediate: true);
                if (HasFirstWitchSheet) StartWitchCels();
                return;
            }
            SetBossPose(BossBattlePose.Hurt, immediate: true);
        }

        public void SetBossTelegraphAura(bool active, Color elementColor)
        {
            _bossTelegraphActive = active && !IsPlayer && _isAlive;
            _bossTelegraphColor = elementColor;
            // The HUD and a faint rim communicate the upcoming spell. Only the
            // actual cast may change the witch's pose or summon a ground effect.
            if (_hasBossPoseSheet) return;

            if (_bossTelegraphActive)
            {
                EnsureBossTelegraphParticles();
                if (_bossTelegraphMat != null)
                {
                    Color glow = Color.Lerp(elementColor, Color.white, 0.25f);
                    _bossTelegraphMat.SetColor("_BaseColor", new Color(glow.r * 1.35f, glow.g * 1.35f, glow.b * 1.35f, 0.92f));
                }
                if (_bossTelegraphStreakMat != null)
                {
                    Color streakCol = Color.Lerp(elementColor, new Color(0.32f, 0.96f, 0.62f, 1f), 0.22f);
                    _bossTelegraphStreakMat.SetColor("_BaseColor", new Color(streakCol.r * 1.45f, streakCol.g * 1.45f, streakCol.b * 1.45f, 0.95f));
                }
                if (_bossTelegraphPs != null)
                {
                    var main = _bossTelegraphPs.main;
                    Color core = Color.Lerp(elementColor, new Color(0.34f, 0.98f, 0.64f, 1f), 0.35f);
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        new Color(elementColor.r, elementColor.g, elementColor.b, 0.92f),
                        new Color(core.r, core.g, core.b, 0.96f));
                    if (!_bossTelegraphPs.isPlaying) _bossTelegraphPs.Play();
                }
                if (_bossTelegraphSparkPs != null)
                {
                    var sm = _bossTelegraphSparkPs.main;
                    Color em = new Color(0.34f, 0.98f, 0.62f, 0.90f);
                    sm.startColor = new ParticleSystem.MinMaxGradient(
                        new Color(elementColor.r, elementColor.g, elementColor.b, 0.88f),
                        em);
                    if (!_bossTelegraphSparkPs.isPlaying) _bossTelegraphSparkPs.Play();
                }
            }
            else
            {
                if (_bossTelegraphPs != null && _bossTelegraphPs.isPlaying)
                    _bossTelegraphPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (_bossTelegraphSparkPs != null && _bossTelegraphSparkPs.isPlaying)
                    _bossTelegraphSparkPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        public void SetBossPhaseRim(int phaseLevel, Color phaseColor)
        {
            if (_enemyDef != null && !HD2DBossCinemaCatalog.ShowsHealthPhases(_enemyDef.Id)) return;
            _bossPhaseLevel = Mathf.Clamp(phaseLevel, 1, 3);
            _bossPhaseRimColor = phaseColor;
        }

        public void PlayBossIntroPulse(Color accentColor, float duration = 0.72f)
        {
            _bossIntroPulseColor = accentColor;
            _bossIntroPulseDuration = Mathf.Max(0.24f, duration);
            _bossIntroPulseTimer = _bossIntroPulseDuration;
        }

        private static Texture2D GetSoftOrbTexture()
        {
            if (_sharedSoftOrbTex != null) return _sharedSoftOrbTex;
            const int sz = 48;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { name = "BossTelegraphSoftOrb", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (1.25f - 0.25f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
                }
            }
            tex.Apply(false, true);
            _sharedSoftOrbTex = tex;
            return _sharedSoftOrbTex;
        }

        private static Texture2D GetEnergyStreakTexture()
        {
            if (_sharedStreakTex != null) return _sharedStreakTex;
            const int w = 64, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "BossTelegraphStreak", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float hy = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float dy = Mathf.Abs(y - hy) / hy;
                float cross = Mathf.Pow(Mathf.Clamp01(1f - dy), 2.2f);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float along = Mathf.Sin(u * Mathf.PI);
                    along = Mathf.Pow(Mathf.Clamp01(along), 0.75f);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - dy * 1.45f), 2.0f) * along;
                    float a = Mathf.Clamp01(cross * along * 0.85f + core * 0.55f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            _sharedStreakTex = tex;
            return _sharedStreakTex;
        }

        private void EnsureBossTelegraphParticles()
        {
            if (_bossTelegraphPs != null) return;
            var sh = Resources.Load<Shader>("Shaders/HD2DParticleUnlit")
                ?? Shader.Find("RainbowEngine/HD2DParticleUnlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");

            // 1. v4 Centripetal Inward-Pulling Violet-Emerald Energy Filaments (Concept 2!)
            var go = new GameObject("BossTelegraphCentripetalFilaments");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, VisualBodyHeight * 0.64f, -0.06f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.62f, 0.96f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.072f);
            main.maxParticles = 160;
            main.gravityModifier = 0f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = _hasBossPoseSheet ? 74f : 32f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = _hasBossPoseSheet ? 1.48f : 0.85f;
            shape.radiusThickness = 0.18f;

            // Strictly unified Constant curve mode across ALL velocity & orbital axes (v4 zero-warning rule!)
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.14f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(2.65f);
            vel.radial = new ParticleSystem.MinMaxCurve(_hasBossPoseSheet ? -1.85f : -1.25f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.25f), new Keyframe(0.35f, 1.0f), new Keyframe(0.85f, 0.55f), new Keyframe(1f, 0f)));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 0.72f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0.70f, 0.78f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null && sh != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.lengthScale = 1.55f;
                rend.velocityScale = 0.09f;
                var sMat = new Material(sh) { name = "BossTelegraphStreakMat" };
                sMat.SetTexture("_BaseMap", GetEnergyStreakTexture());
                sMat.SetColor("_BaseColor", new Color(1.05f, 0.48f, 1.65f, 0.88f));
                if (sMat.HasProperty("_SrcBlend")) sMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (sMat.HasProperty("_DstBlend")) sMat.SetFloat("_DstBlend", (float)BlendMode.One);
                if (sMat.HasProperty("_ZTest")) sMat.SetFloat("_ZTest", 4f);
                sMat.renderQueue = (int)RenderQueue.Transparent + 35;
                rend.sharedMaterial = sMat;
                _bossTelegraphStreakMat = sMat;
            }
            _bossTelegraphPs = ps;

            // 2. Secondary Fine Rising Arcane Bokeh & Curse Motes (80+ buoyant fine particles)
            var spGo = new GameObject("BossTelegraphRisingSparks");
            spGo.transform.SetParent(transform, false);
            spGo.transform.localPosition = new Vector3(0f, VisualBodyHeight * 0.26f, -0.10f);
            var sps = spGo.AddComponent<ParticleSystem>();
            sps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = sps.main;
            sm.loop = true;
            sm.playOnAwake = false;
            sm.simulationSpace = ParticleSystemSimulationSpace.Local;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.16f, 0.48f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.115f);
            sm.maxParticles = 96;
            sm.gravityModifier = -0.22f;
            var sem = sps.emission;
            sem.enabled = true;
            sem.rateOverTime = _hasBossPoseSheet ? 52f : 22f;
            var ssh = sps.shape;
            ssh.enabled = true;
            ssh.shapeType = ParticleSystemShapeType.Box;
            ssh.scale = new Vector3(_hasBossPoseSheet ? 1.45f : 0.85f, VisualBodyHeight * 0.62f, 0.20f);
            var scol = sps.colorOverLifetime;
            scol.enabled = true;
            scol.color = new ParticleSystem.MinMaxGradient(grad);
            var srend = spGo.GetComponent<ParticleSystemRenderer>();
            if (srend != null && sh != null)
            {
                srend.renderMode = ParticleSystemRenderMode.Billboard;
                var oMat = new Material(sh) { name = "BossTelegraphOrbMat" };
                oMat.SetTexture("_BaseMap", GetSoftOrbTexture());
                oMat.SetColor("_BaseColor", new Color(0.95f, 0.62f, 1.35f, 0.90f));
                if (oMat.HasProperty("_SrcBlend")) oMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (oMat.HasProperty("_DstBlend")) oMat.SetFloat("_DstBlend", (float)BlendMode.One);
                if (oMat.HasProperty("_ZTest")) oMat.SetFloat("_ZTest", 4f);
                oMat.renderQueue = (int)RenderQueue.Transparent + 34;
                srend.sharedMaterial = oMat;
                _bossTelegraphMat = oMat;
            }
            _bossTelegraphSparkPs = sps;

        }

        public void InitHero(int index, int spriteId, Vector3 homePos, float customWorldHeight = 0f, string customBattleSprite = null, int gridCols = 0, int gridRows = 0)
        {
            IsPlayer = true;
            Index = index;
            HomePosition = homePos;
            // Strictly driven by ActorDef.BattleWorldHeight (no hardcoded spriteId/index overrides!)
            BillboardHeight = customWorldHeight > 0.1f ? customWorldHeight : 0.86f;
            BillboardWidth = BillboardHeight * (16f / 24f);
            _idlePhase = index * 1.37f;
            transform.position = homePos;

            _heroSprite = gameObject.AddComponent<HD2DBillboardSprite>();
            _heroSprite.EnableContactShadow = false; // BattleActorView manages its own jump-reactive ContactShadow
            _heroSprite.EnableOcclusionSilhouette = false; // Never ghost battle combatants behind each other during dashes
            _heroSprite.BillboardTiltDegrees = 14f;
            _heroSprite.BillboardRollDegrees = 0f;
            _heroSprite.BattleIdleAnim = true;
            _heroSprite.IdleFrameRate = 1.25f;
            _heroSprite.IdlePhaseOffset = _idlePhase;
            _heroSprite.WorldWidth = BillboardWidth;
            _heroSprite.WorldHeight = BillboardHeight;
            // dir 3 = facing Left toward enemies on the left side of the 16:9 stage
            _heroSprite.AutoAnchorFeetToOrigin = true;
            _heroSprite.Initialize(spriteId > 0 ? spriteId : 1, 3, $"BattleHero_{index}", customBattleSprite, gridCols, gridRows);

            float frameAspect = Mathf.Clamp(_heroSprite.FrameAspect, 0.35f, 2.2f);
            BillboardWidth = BillboardHeight * frameAspect;
            _heroSprite.SetWorldSize(BillboardWidth, BillboardHeight);

            _renderer = GetComponent<MeshRenderer>();
            if (_renderer != null)
            {
                _instanceMat = Application.isPlaying ? _renderer.material : _renderer.sharedMaterial;
                _baseColor = new Color(1.06f, 1.05f, 1.02f, 1f);
                if (_instanceMat != null)
                {
                    _instanceMat.SetColor("_BaseColor", _baseColor);
                    if (_instanceMat.HasProperty("_CombatantColorPreserve"))
                        _instanceMat.SetFloat("_CombatantColorPreserve", 1f);
                }
            }

            float shadowBodyW = (_heroSprite.Cols == 16 && _heroSprite.Rows == 4)
                ? BillboardHeight * (16f / 24f)
                : BillboardWidth;
            AttachContactShadow(Mathf.Clamp(shadowBodyW * 1.16f, 0.65f, 1.15f));
        }

        private ActorDef _enemyDef;

        public void SetEnemyDef(ActorDef def)
        {
            _enemyDef = def;
            _isFlying = IsFlyingEnemyName(def != null ? def.Name : null);
            AttackArchetype = ResolveEnemyArchetype(def);
            IsArrowAttacker = IsArrowArchetype(def);
            if (def != null && def.IsBoss) IsBossOrElite = true;
        }

        public static EnemyAttackArchetype ResolveEnemyArchetype(ActorDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.Name)) return EnemyAttackArchetype.BeastPounce;
            string n = def.Name;

            // 1. Caster / Ranged (archers, witches, mages, priests, elemental spirits — stay at range & fire bolt/arrow!)
            if (n.Contains("弓") || n.Contains("女巫") || n.Contains("巫师") || n.Contains("法师") ||
                n.Contains("法王") || n.Contains("祭司") || n.Contains("巴拉姆") || n.Contains("迪奥斯") ||
                n.Contains("地灵") || n == "精灵" || n == "财")
            {
                return EnemyAttackArchetype.CasterRanged;
            }

            // 2. Aerial / Hover Swoopers (wasps, moths, bats, birds, ghosts, flame spirits, wing demons)
            if (n.Contains("蜂") || n.Contains("蛾") || n.Contains("蝠") || n.Contains("鸟") ||
                n.Contains("幽灵") || n.Contains("炎灵") || n.Contains("风月魔") || n.Contains("恶魔使者") ||
                n.Contains("守护神"))
            {
                return EnemyAttackArchetype.Aerial;
            }

            // 3. Heavy / Juggernaut Slammers (treants, guardians, towering generals, dark knights/lords, boars, berserkers)
            if (n.Contains("树精") || n.Contains("守护者") || n.Contains("扎鲁") || n.Contains("将军") ||
                n.Contains("卫兵队长") || n.Contains("黑暗骑士") || n.Contains("精灵王") || n.Contains("索蒙") ||
                n.Contains("魔神") || n.Contains("野猪") || n.Contains("狂暴") || n.Contains("复古兽") ||
                n == "猛")
            {
                return EnemyAttackArchetype.HeavySlam;
            }

            // 4. Default nimble grounded hunters & beasts (worms, wolves, spiders, snakes, scorpions, toads, soldiers)
            return EnemyAttackArchetype.BeastPounce;
        }

        public static bool IsArrowArchetype(ActorDef def)
        {
            return def != null && !string.IsNullOrEmpty(def.Name) && def.Name.Contains("弓");
        }

        private static bool IsFlyingEnemyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.Contains("蜂") || name.Contains("蛾") || name.Contains("蝠") ||
                   name.Contains("鸟") || name.Contains("幽灵") || name.Contains("炎灵") ||
                   name.Contains("女巫") || name.Contains("恶魔使者") || name.Contains("魔神") ||
                   name.Contains("守护神") || name.Contains("风月魔");
        }

        private void OnEnable()
        {
            HD2DSpriteSource.OnAssetModeChanged += HandleAssetModeChanged;
        }

        private void OnDisable()
        {
            ClearReveal();
            HD2DSpriteSource.OnAssetModeChanged -= HandleAssetModeChanged;
        }

        private void HandleAssetModeChanged(bool _)
        {
            if (IsPlayer)
            {
                if (_heroSprite != null)
                {
                    SyncContactShadowAltitude(0f);
                }
                return;
            }
            if (_enemyDef == null || _instanceMat == null) return;
            ClearReveal();
            Texture2D tex = null;
            Texture2D nrm = null;
            if (IsBossOrElite && HD2DBossCinemaCatalog.IsEnabledFor(_enemyDef.Id) && _enemyDef.FighterImgId > 0)
            {
                var bossSheet = HD2DSpriteSource.LoadBossBattlePoseSheet(_enemyDef.FighterImgId);
                if (bossSheet.Texture != null)
                {
                    _hasBossPoseSheet = true;
                    _bossPoseCols = Mathf.Max(1, bossSheet.Cols);
                    tex = bossSheet.Texture;
                    nrm = bossSheet.NormalMap;
                }
                else
                {
                    _hasBossPoseSheet = false;
                    _bossPoseCols = 1;
                }
            }
            if (tex == null)
            {
                var f = HD2DSpriteSource.LoadFighter(_enemyDef);
                tex = f.Texture;
                nrm = f.NormalMap;
            }
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                _instanceMat.SetTexture("_BaseMap", tex);
                if (_hasBossPoseSheet)
                {
                    SetBossPose(_bossCurrentPose);
                    _enemyVisualFootOffsetX = 0f;
                }
                else
                {
                    _instanceMat.SetVector("_BaseMap_ST", new Vector4(1f, 1f, 0f, 0f));
                    _enemyVisualFootOffsetX = HD2DBillboardSprite.MeasureTextureFootCenterOffsetX(
                        tex, 1, 1, 0, 0, bottomBandFraction: 0.18f, useFullBody: _isFlying) * BillboardWidth;
                }
                SyncContactShadowAltitude(0f);
            }
            if (_instanceMat.HasProperty("_HasNormalMap"))
            {
                if (nrm != null)
                {
                    _instanceMat.SetTexture("_NormalMap", nrm);
                    _instanceMat.SetFloat("_HasNormalMap", 1f);
                }
                else
                {
                    _instanceMat.SetFloat("_HasNormalMap", 0f);
                }
            }
        }

        public void InitEnemy(int index, Texture2D fighterTex, Vector3 homePos, bool isBossOrElite = false, float customWorldHeight = 0f, float pixelScale = 1f, Texture2D normalMap = null)
        {
            IsPlayer = false;
            Index = index;
            HomePosition = homePos;
            IsBossOrElite = isBossOrElite;
            _idlePhase = index * 1.6f + 0.4f;
            transform.position = homePos;

            float aspect = 1f;
            float targetH = customWorldHeight > 0.1f ? customWorldHeight : (isBossOrElite ? 1.55f : 0.80f);
            _hasBossPoseSheet = false;
            _bossPoseCols = 1;
            _bossPhaseLevel = 1;
            _bossCurrentPose = BossBattlePose.Idle;

            // Issue #51 Giant HD-2D Multi-Pose Boss Sheet (1:1 Hero texel density @ ~65.1 px/m -> towering ~2.1m+ Boss!)
            if (isBossOrElite && _enemyDef != null && HD2DBossCinemaCatalog.IsEnabledFor(_enemyDef.Id) && _enemyDef.FighterImgId > 0)
            {
                var bossSheet = HD2DSpriteSource.LoadBossBattlePoseSheet(_enemyDef.FighterImgId);
                if (bossSheet.Texture != null)
                {
                    _hasBossPoseSheet = true;
                    _bossPoseCols = Mathf.Max(1, bossSheet.Cols);
                    fighterTex = bossSheet.Texture;
                    normalMap = bossSheet.NormalMap ?? normalMap;
                    pixelScale = bossSheet.PixelScale;
                }
            }

            if (fighterTex != null && fighterTex.height > 0)
            {
                fighterTex.filterMode = FilterMode.Point;
                if (_hasBossPoseSheet)
                {
                    float cellW = (float)fighterTex.width / _bossPoseCols;
                    float cellH = fighterTex.height;
                    aspect = cellW / cellH;
                    // Keep the authored world height independent of close-up texture resolution.
                    float logicalCellHeight = _enemyDef.FighterImgId == 16 ? 168f : cellH;
                    targetH = customWorldHeight > 0.1f ? customWorldHeight : Mathf.Clamp(logicalCellHeight / 65.1f, 2.30f, 3.40f);
                    _dissolvePixelGrid = 72f;
                    _bodyDominantColor = SampleDominantBodyColor(fighterTex, true);
                }
                else
                {
                    aspect = (float)fighterTex.width / fighterTex.height;
                    float artH = fighterTex.height / Mathf.Max(1f, pixelScale);
                    _dissolvePixelGrid = Mathf.Clamp(artH, 28f, 64f);
                    _bodyDominantColor = SampleDominantBodyColor(fighterTex, isBossOrElite);
                    if (customWorldHeight <= 0.1f)
                    {
                        if (isBossOrElite && artH >= 49)
                            targetH = Mathf.Clamp(artH / 31.0f, 1.52f, 1.90f);
                        else if (artH < 34)
                            targetH = Mathf.Clamp(artH / 35.0f, 0.72f, 0.92f);
                        else
                            targetH = Mathf.Clamp(artH / 36.0f, 1.02f, 1.34f);
                    }
                }
            }
            BillboardHeight = targetH;
            float targetW = targetH * aspect;
            BillboardWidth = targetW;
            _enemyVisualFootOffsetX = (_hasBossPoseSheet || fighterTex == null)
                ? 0f
                : HD2DBillboardSprite.MeasureTextureFootCenterOffsetX(
                    fighterTex, 1, 1, 0, 0, bottomBandFraction: 0.18f, useFullBody: _isFlying) * targetW;

            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildQuadMesh(targetW, targetH);

            _renderer = gameObject.AddComponent<MeshRenderer>();
            var shader = Shader.Find("RainbowEngine/NeoPixelSpriteLit")
                ?? Resources.Load<Shader>("Shaders/NeoPixelSpriteLit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            _instanceMat = new Material(shader) { name = $"NeoPixel_BattleEnemyMat_{index}" };
            if (fighterTex != null) _instanceMat.SetTexture("_BaseMap", fighterTex);
            if (_hasBossPoseSheet) SetBossPose(BossBattlePose.Idle);
            if (_instanceMat.HasProperty("_HasNormalMap"))
            {
                if (normalMap != null)
                {
                    _instanceMat.SetTexture("_NormalMap", normalMap);
                    _instanceMat.SetFloat("_HasNormalMap", 1f);
                    _instanceMat.SetFloat("_NormalStrength", 0.90f);
                }
                else
                {
                    _instanceMat.SetFloat("_HasNormalMap", 0f);
                }
                _instanceMat.SetFloat("_RimStrength", isBossOrElite ? 0.38f : 0.32f);
                _instanceMat.SetFloat("_SpecStrength", isBossOrElite ? 0.26f : 0.20f);
                _instanceMat.SetFloat("_AmbientLift", 0.03f);
            }
            if (_instanceMat.HasProperty("_CombatantColorPreserve"))
                _instanceMat.SetFloat("_CombatantColorPreserve", 1f);
            _baseColor = Color.white;
            _instanceMat.SetColor("_BaseColor", _baseColor);
            if (_instanceMat.HasProperty("_Smoothness")) _instanceMat.SetFloat("_Smoothness", 0.08f);
            if (_instanceMat.HasProperty("_Metallic")) _instanceMat.SetFloat("_Metallic", 0f);
            if (_instanceMat.HasProperty("_AlphaClip")) _instanceMat.SetFloat("_AlphaClip", 1f);
            _instanceMat.SetFloat("_Cutoff", 0.42f);
            if (_instanceMat.HasProperty("_Cull")) _instanceMat.SetFloat("_Cull", 0f);
            _instanceMat.EnableKeyword("_ALPHATEST_ON");
            _instanceMat.renderQueue = (int)RenderQueue.AlphaTest;

            _renderer.sharedMaterial = _instanceMat;
            _renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
            _renderer.receiveShadows = true;
            transform.rotation = Quaternion.Euler(14f, 0f, 0f);

            float contactShadowW = _hasBossPoseSheet
                ? Mathf.Clamp(VisualBodyHeight * 0.64f, 1.10f, 1.65f)
                : Mathf.Clamp(targetW * 0.94f, 0.84f, 1.85f);
            AttachContactShadow(contactShadowW);
        }

        private void AttachContactShadow(float size)
        {
            var sh = new GameObject("ContactShadow");
            sh.transform.SetParent(transform, false);
            // Flat ground-aligned contact ellipse cleanly above floor decals (y=0.032), centered under actual sprite shoes;
            // Enemies tilt their root by +14 deg around X, so counter-rotate enemy shadows by -14 deg while keeping heroes flat!
            sh.transform.localPosition = new Vector3(VisualFootOffsetX, 0.032f, 0.04f);
            sh.transform.localRotation = Quaternion.Euler(IsPlayer ? 90f : (90f - 14f), 0f, 0f);
            _contactShadowBaseScale = new Vector3(size * 1.14f, size * 0.58f, 1f);
            sh.transform.localScale = _contactShadowBaseScale;
            _contactShadow = sh.transform;

            var mf = sh.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildCenteredUnitQuad();
            var mr = sh.AddComponent<MeshRenderer>();
            var shader = Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.SetTexture("_BaseMap", JRPGUiArt.ContactShadowTexture);
            mat.SetColor("_BaseColor", _contactShadowBaseColor);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent - 5;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            _contactShadowMat = mat;
        }

        private static Color SampleDominantBodyColor(Texture2D tex, bool isBoss)
        {
            Color fallback = isBoss ? new Color(0.76f, 0.42f, 0.88f, 1f) : new Color(0.86f, 0.74f, 0.52f, 1f);
            if (tex == null || !tex.isReadable || tex.width < 4 || tex.height < 4) return fallback;
            float rSum = 0f, gSum = 0f, bSum = 0f;
            int count = 0;
            int stepX = Mathf.Max(1, tex.width / 10);
            int stepY = Mathf.Max(1, tex.height / 10);
            for (int y = tex.height / 5; y < tex.height * 4 / 5; y += stepY)
            {
                for (int x = tex.width / 5; x < tex.width * 4 / 5; x += stepX)
                {
                    Color c = tex.GetPixel(x, y);
                    if (c.a > 0.65f && (c.r + c.g + c.b) > 0.25f)
                    {
                        rSum += c.r;
                        gSum += c.g;
                        bSum += c.b;
                        count++;
                    }
                }
            }
            if (count <= 0) return fallback;
            return new Color(rSum / count, gSum / count, bSum / count, 1f);
        }

        /// <summary>
        /// Attaches a soft directional ground cast shadow derived directly from the active arena's main directional light angle,
        /// anchoring heroes and bosses solidly onto sun-drenched stone, wet limestone, moss, or twilight carpet.
        /// </summary>
        public void AttachDirectionalCastShadow(Vector3 sunEuler, Color shadowTint, float opacity)
        {
            if (_castShadow != null)
            {
                Destroy(_castShadow.gameObject);
                _castShadow = null;
            }
            if (opacity <= 0.02f) return;

            // Light rays travel along Quaternion.Euler(sunEuler) * Vector3.forward; cast shadow projects along (ray.x, ray.z)
            Vector3 ray = Quaternion.Euler(sunEuler) * Vector3.forward;
            Vector2 dirXZ = new Vector2(ray.x, ray.z);
            if (dirXZ.sqrMagnitude < 0.0001f) dirXZ = new Vector2(0.8f, 0.6f);
            dirXZ.Normalize();

            float pitchRad = Mathf.Clamp(Mathf.Abs(sunEuler.x) * Mathf.Deg2Rad, 0.28f, 1.25f);
            float stretch = Mathf.Clamp(1.0f / Mathf.Tan(pitchRad), 0.72f, 2.35f);
            float shadowLen = Mathf.Clamp(VisualBodyHeight * stretch * 0.72f, 0.68f, 3.05f);
            float bodyWidthForShadow = (IsPlayer && _heroSprite != null && _heroSprite.Cols == 16 && _heroSprite.Rows == 4)
                ? BillboardHeight * (16f / 24f)
                : (_hasBossPoseSheet ? VisualBodyHeight * 0.60f : BillboardWidth);
            float shadowWid = Mathf.Clamp(bodyWidthForShadow * 0.74f, 0.56f, 1.55f);

            var go = new GameObject($"{gameObject.name}_DirCastShadow");
            go.transform.SetParent(transform.parent, false);
            _castShadowOffset = new Vector3(dirXZ.x * (shadowLen * 0.42f), 0f, dirXZ.y * (shadowLen * 0.42f));
            _castShadowAngleDeg = Mathf.Atan2(dirXZ.x, dirXZ.y) * Mathf.Rad2Deg;
            _castShadowBaseScale = new Vector3(shadowWid, shadowLen, 1f);
            _castShadowBaseColor = new Color(shadowTint.r, shadowTint.g, shadowTint.b, Mathf.Clamp01(opacity));

            go.transform.position = new Vector3(transform.position.x + VisualFootOffsetX + _castShadowOffset.x, HomePosition.y + 0.008f, transform.position.z + _castShadowOffset.z);
            go.transform.rotation = Quaternion.Euler(90f, _castShadowAngleDeg, 0f);
            go.transform.localScale = _castShadowBaseScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildCenteredUnitQuad();
            var mr = go.AddComponent<MeshRenderer>();
            var shader = Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            _castShadowMat = new Material(shader) { name = "BattleDirectionalCastShadowMat" };
            _castShadowMat.SetTexture("_BaseMap", JRPGUiArt.ContactShadowTexture);
            _castShadowMat.SetColor("_BaseColor", _castShadowBaseColor);
            _castShadowMat.SetFloat("_Surface", 1f);
            _castShadowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _castShadowMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _castShadowMat.SetFloat("_ZWrite", 0f);
            _castShadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _castShadowMat.renderQueue = (int)RenderQueue.Transparent - 8;
            mr.sharedMaterial = _castShadowMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _castShadow = go.transform;
        }

        private void SyncDirectionalCastShadow(float altitude = 0f)
        {
            if (_castShadow == null) return;
            bool visible = _isAlive && gameObject.activeSelf;
            if (_castShadow.gameObject.activeSelf != visible)
                _castShadow.gameObject.SetActive(visible);
            if (!visible) return;

            float lift = Mathf.Max(0f, altitude);
            float scaleF = Mathf.Clamp(1f - lift * 0.28f, 0.62f, 1f);
            _castShadow.position = new Vector3(
                transform.position.x + VisualFootOffsetX + _castShadowOffset.x * (1f + lift * 0.35f),
                HomePosition.y + 0.008f,
                transform.position.z + _castShadowOffset.z * (1f + lift * 0.35f));
            _castShadow.localScale = new Vector3(_castShadowBaseScale.x * scaleF, _castShadowBaseScale.y * scaleF, 1f);
            if (_castShadowMat != null)
            {
                float alphaScale = Mathf.Clamp(1f - lift * 0.45f, 0.40f, 1f);
                _castShadowMat.SetColor("_BaseColor", new Color(
                    _castShadowBaseColor.r, _castShadowBaseColor.g, _castShadowBaseColor.b, _castShadowBaseColor.a * alphaScale));
            }
        }

        private void OnDestroy()
        {
            if (_castShadow != null)
            {
                Destroy(_castShadow.gameObject);
                _castShadow = null;
            }
            for (int i = 0; i < _activeGhosts.Count; i++)
            {
                if (_activeGhosts[i] != null) Destroy(_activeGhosts[i]);
            }
            _activeGhosts.Clear();
        }

        private void SetCombatMaterialFx(Color flashCol, float flashAmt, Color rimCol, float rimAmt, float shear)
        {
            if (_instanceMat == null) return;
            if (_instanceMat.HasProperty(ImpactFlashColorId)) _instanceMat.SetColor(ImpactFlashColorId, flashCol);
            if (_instanceMat.HasProperty(ImpactFlashAmtId)) _instanceMat.SetFloat(ImpactFlashAmtId, Mathf.Clamp01(flashAmt));
            if (_instanceMat.HasProperty(ActionRimColorId)) _instanceMat.SetColor(ActionRimColorId, rimCol);
            if (_instanceMat.HasProperty(ActionRimAmtId)) _instanceMat.SetFloat(ActionRimAmtId, Mathf.Max(0f, rimAmt));
            if (_instanceMat.HasProperty(ImpactShearId)) _instanceMat.SetFloat(ImpactShearId, Mathf.Clamp(shear, -0.35f, 0.35f));
        }

        public void ResetCombatMaterialFx()
        {
            if (_instanceMat == null) return;
            if (_instanceMat.HasProperty(ImpactFlashAmtId)) _instanceMat.SetFloat(ImpactFlashAmtId, 0f);
            if (_instanceMat.HasProperty(ActionRimAmtId)) _instanceMat.SetFloat(ActionRimAmtId, 0f);
            if (_instanceMat.HasProperty(ImpactShearId)) _instanceMat.SetFloat(ImpactShearId, 0f);
            if (_instanceMat.HasProperty(DissolveAmtId)) _instanceMat.SetFloat(DissolveAmtId, 0f);
            if (_instanceMat.HasProperty(BossErosionId)) _instanceMat.SetVector(BossErosionId, Vector4.zero);
            _instanceMat.SetColor("_BaseColor", _baseColor);
            if (_contactShadowMat != null) _contactShadowMat.SetColor("_BaseColor", _contactShadowBaseColor);
            if (_castShadowMat != null) _castShadowMat.SetColor("_BaseColor", _castShadowBaseColor);
            transform.localScale = Vector3.one;
            if (_heroSprite != null) _heroSprite.BillboardRollDegrees = 0f;
            else if (_isAlive) transform.rotation = Quaternion.Euler(14f, 0f, 0f);
        }

        private void SyncContactShadowAltitude(float altitude)
        {
            if (_contactShadow == null) return;
            float lift = Mathf.Max(0f, altitude);
            bool useKoSprite = IsPlayer && !_isAlive && _heroSprite != null && _heroSprite.HasLoadedBattleKoTexture;
            _contactShadow.localPosition = new Vector3(useKoSprite ? 0f : VisualFootOffsetX, 0.032f - lift, 0.04f);
            float scaleF = Mathf.Clamp(1f - lift * 0.42f, 0.52f, 1f);
            Vector3 baseScale = useKoSprite
                ? new Vector3(_contactShadowBaseScale.x * 1.50f, _contactShadowBaseScale.y * 0.92f, 1f)
                : _contactShadowBaseScale;
            _contactShadow.localScale = new Vector3(baseScale.x * scaleF, baseScale.y * scaleF, 1f);
        }

        private void SpawnAfterimageGhost(Color tint, float lifetime = 0.19f, float shear = 0f, float initialAlpha = 0.54f)
        {
            if (!Application.isPlaying || _instanceMat == null) return;
            Texture tex = _heroSprite != null ? _heroSprite.ActiveTexture : _instanceMat.GetTexture("_BaseMap");
            Mesh srcMesh = _heroSprite != null ? _heroSprite.ActiveQuadMesh : GetComponent<MeshFilter>()?.sharedMesh;
            if (tex == null || srcMesh == null) return;

            var go = new GameObject($"{gameObject.name}_Afterimage");
            go.transform.SetParent(transform.parent, false);
            go.transform.position = transform.position + new Vector3(0f, 0f, 0.03f);
            go.transform.rotation = transform.rotation;
            go.transform.localScale = transform.localScale;

            var mesh = new Mesh { name = "BattleAfterimageQuad" };
            var verts = srcMesh.vertices;
            if (Mathf.Abs(shear) > 0.001f)
            {
                for (int i = 0; i < verts.Length; i++)
                {
                    verts[i].x += shear * verts[i].y;
                }
            }
            mesh.vertices = verts;
            mesh.uv = srcMesh.uv;
            mesh.triangles = srcMesh.triangles;
            mesh.RecalculateNormals();

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var shader = Shader.Find("RainbowEngine/HD2DVfxBillboard")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "BattleAfterimageMat" };
            mat.SetTexture("_BaseMap", tex);
            if (_instanceMat.HasProperty("_BaseMap_ST"))
                mat.SetVector("_BaseMap_ST", _instanceMat.GetVector("_BaseMap_ST"));
            Color ghostRgb = Color.Lerp(tint, new Color(0.28f, 0.62f, 1.0f, 1f), 0.35f) * 1.15f;
            mat.SetColor("_BaseColor", new Color(ghostRgb.r, ghostRgb.g, ghostRgb.b, initialAlpha));
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent + 6;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _activeGhosts.Add(go);
            StartCoroutine(FadeAndDestroyGhost(go, mesh, mat, ghostRgb, initialAlpha, Mathf.Max(0.06f, lifetime)));
        }

        private IEnumerator FadeAndDestroyGhost(GameObject go, Mesh mesh, Material mat, Color rgb, float startAlpha, float duration)
        {
            float t = 0f;
            while (t < duration && go != null && mat != null)
            {
                float u = t / duration;
                float a = startAlpha * (1f - u) * (1f - u);
                mat.SetColor("_BaseColor", new Color(rgb.r, rgb.g, rgb.b, a));
                t += Time.deltaTime;
                yield return null;
            }
            _activeGhosts.Remove(go);
            if (go != null) Destroy(go);
            if (mesh != null) Destroy(mesh);
            if (mat != null) Destroy(mat);
        }

        private void ApplyHeroKoVisualState()
        {
            bool hasDedicatedKo = _heroSprite != null && _heroSprite.HasLoadedBattleKoTexture;
            _lastKoVisualApplied = hasDedicatedKo;

            if (_heroSprite != null)
            {
                _heroSprite.BattleIdleAnim = false;
                _heroSprite.IsWalking = false;
                float frameAspect = Mathf.Clamp(_heroSprite.FrameAspect, 0.35f, 2.2f);
                BillboardWidth = BillboardHeight * frameAspect;
                _heroSprite.SetWorldSize(BillboardWidth, BillboardHeight);
                _heroSprite.BillboardTiltDegrees = hasDedicatedKo ? 14f : 58f;
                _heroSprite.BillboardRollDegrees = 0f;
            }

            if (_instanceMat != null)
            {
                _baseColor = hasDedicatedKo
                    ? new Color(0.76f, 0.76f, 0.76f, 1f)
                    : new Color(0.56f, 0.56f, 0.56f, 1f);
                _instanceMat.SetColor("_BaseColor", _baseColor);
                if (_instanceMat.HasProperty(DesaturateAmtId))
                    _instanceMat.SetFloat(DesaturateAmtId, 1.0f);
                if (_heroSprite != null) _heroSprite.SetActiveTurnAura(false);
                if (_instanceMat.HasProperty(ImpactFlashAmtId)) _instanceMat.SetFloat(ImpactFlashAmtId, 0f);
                if (_instanceMat.HasProperty(ActionRimAmtId)) _instanceMat.SetFloat(ActionRimAmtId, 0f);
                if (_instanceMat.HasProperty(ImpactShearId)) _instanceMat.SetFloat(ImpactShearId, 0f);
            }

            transform.rotation = Quaternion.Euler(hasDedicatedKo ? 14f : 58f, 0f, 0f);
            SyncContactShadowAltitude(0f);
        }

        private void Update()
        {
            if (!_isAlive)
            {
                if (IsPlayer && _heroSprite != null && _heroSprite.HasLoadedBattleKoTexture != _lastKoVisualApplied)
                {
                    // Live F8 HD <-> Retro swap while a hero is KO'd!
                    ApplyHeroKoVisualState();
                }
                SyncDirectionalCastShadow();
                return;
            }

            float t = Time.time;
            if (IsPlayer)
            {
                bool hasHero16Sheet = _heroSprite != null
                    && ((_heroSprite.Cols == 16 && _heroSprite.Rows == 4)
                        || _heroSprite.HasLoadedBattlePoseTexture
                        || _heroSprite.HasLoadedBattleKoTexture);
                if (hasHero16Sheet)
                {
                    // 16x4 HD heroes AND 8x1 HD battle pose sheets MUST stay 1:1 pixel-locked with feet planted
                    // (NEVER fall back to rubber squash/stretch pulsing while casting or attacking!)
                    transform.localScale = Vector3.one;
                    _heroSprite.BattleIdleAnim = !_isActing;
                    _heroSprite.Hero16IdleFrameRate = _isActiveTurn ? 8.4f : (_isLowHp ? 5.2f : 7.2f);
                    _heroSprite.BillboardTiltDegrees = _isLowHp ? 20f : 14f;
                    if (!_isActing)
                    {
                        _heroSprite.BillboardRollDegrees = 0f;
                        float targetStep = _isActiveTurn ? -0.18f : 0f;
                        _activeStepOffset = Mathf.Lerp(_activeStepOffset, targetStep, 1f - Mathf.Exp(-9f * Time.deltaTime));
                        transform.position = HomePosition + new Vector3(_activeStepOffset, 0f, 0f);
                    }
                }
                else
                {
                    // Legacy 4x4 / Retro 3x4 hero combat-ready idle: volume-preserving breathing + stance sway
                    float breathSpeed = _isActiveTurn ? 3.8f : (_isLowHp ? 1.9f : 2.8f);
                    float ampY = _isActiveTurn ? 0.036f : (_isLowHp ? 0.042f : 0.028f);
                    float breath = Mathf.Sin(t * breathSpeed + _idlePhase);
                    float scaleY = 1f + breath * ampY;
                    float scaleX = 1f - breath * (ampY * 0.48f);
                    transform.localScale = new Vector3(scaleX, scaleY, 1f);

                    if (_heroSprite != null)
                    {
                        _heroSprite.BattleIdleAnim = !_isActing;
                        _heroSprite.IdleFrameRate = _isActiveTurn ? 1.80f : (_isLowHp ? 0.75f : 1.25f);
                        _heroSprite.BillboardTiltDegrees = _isLowHp ? 22f : 14f;
                        float swayAmp = _isLowHp ? 2.4f : (_isActiveTurn ? 1.9f : 1.3f);
                        if (!_isActing)
                            _heroSprite.BillboardRollDegrees = Mathf.Sin(t * 1.55f + _idlePhase) * swayAmp;
                    }

                    if (!_isActing)
                    {
                        float targetStep = _isActiveTurn ? -0.18f : 0f;
                        _activeStepOffset = Mathf.Lerp(_activeStepOffset, targetStep, 1f - Mathf.Exp(-9f * Time.deltaTime));
                        float bobY = Mathf.Max(0f, breath) * (_isActiveTurn ? 0.030f : 0.014f);
                        transform.position = HomePosition + new Vector3(_activeStepOffset, bobY, 0f);
                    }
                }

                if (_heroSprite != null)
                {
                    _heroSprite.SetActiveTurnAura(_isActiveTurn && !_isActing);
                }

                if (_instanceMat != null && !_isActing)
                {
                    if (_isLowHp)
                    {
                        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.8f + _idlePhase);
                        _instanceMat.SetColor("_BaseColor", Color.Lerp(_baseColor, new Color(1.14f, 0.80f, 0.74f, 1f), pulse * 0.36f));
                        if (_instanceMat.HasProperty(ActionRimColorId))
                            _instanceMat.SetColor(ActionRimColorId, new Color(1.35f, 0.24f, 0.18f, 1f));
                        if (_instanceMat.HasProperty(ActionRimAmtId))
                            _instanceMat.SetFloat(ActionRimAmtId, 0.25f + pulse * 0.42f);
                    }
                    else
                    {
                        _instanceMat.SetColor("_BaseColor", _baseColor);
                        if (_instanceMat.HasProperty(ActionRimAmtId))
                            _instanceMat.SetFloat(ActionRimAmtId, 0f);
                    }
                }
                float heroAlt = Mathf.Max(0f, transform.position.y - HomePosition.y);
                SyncContactShadowAltitude(heroAlt);
                SyncDirectionalCastShadow(heroAlt);
                return;
            }

            // Enemy combat idle: crisp 10-frame anchor-locked Giant Boss state machine vs legacy flying/grounded mobs
            if (_hasBossPoseSheet)
            {
                TickBossPoseAnimation(Time.unscaledDeltaTime);
                // Keep giant pixel-locked Boss 1:1 razor-sharp (zero rubber squash/stretch!).
                // Smoothly ease levitation altitude ONLY while holding Charge pose — ZERO vertical snap!
                transform.localScale = Vector3.one;
                float targetLiftY = (!_isActing && _bossCurrentPose == BossBattlePose.Charge)
                    ? (0.12f + Mathf.Sin(t * 2.8f + _idlePhase) * 0.038f)
                    : 0f;
                _bossLevitationY = Mathf.MoveTowards(_bossLevitationY, targetLiftY, Time.unscaledDeltaTime * 0.52f);

                if (!_isActing)
                {
                    transform.position = HomePosition + new Vector3(0f, _bossLevitationY, 0f);
                    transform.rotation = Quaternion.Euler(14f, 0f, 0f);
                    SyncContactShadowAltitude(_bossLevitationY);
                    SyncDirectionalCastShadow(_bossLevitationY);
                }

            }
            else if (_isFlying)
            {
                float hoverWave = Mathf.Sin(t * 2.9f + _idlePhase);
                float hoverY = 0.16f + hoverWave * 0.11f;
                float flap = Mathf.Sin(t * 5.8f + _idlePhase);
                transform.localScale = new Vector3(1f - flap * 0.022f, 1f + flap * 0.032f, 1f);
                if (!_isActing)
                {
                    transform.position = HomePosition + new Vector3(0f, hoverY, 0f);
                    transform.rotation = Quaternion.Euler(14f, 0f, Mathf.Sin(t * 1.8f + _idlePhase) * 2.6f);
                }
                if (_contactShadow != null)
                {
                    float groundDelta = _isActing ? 0f : -hoverY;
                    _contactShadow.localPosition = new Vector3(0f, 0.032f + groundDelta, 0.04f);
                    float shadowFactor = Mathf.Clamp(1f - hoverY * 0.65f, 0.68f, 1f);
                    _contactShadow.localScale = _contactShadowBaseScale * shadowFactor;
                }
                SyncDirectionalCastShadow(Mathf.Max(0f, transform.position.y - HomePosition.y));
            }
            else
            {
                float breathe = Mathf.Sin(t * 2.7f + _idlePhase);
                transform.localScale = new Vector3(1f - breathe * 0.018f, 1f + breathe * 0.036f, 1f);
                if (!_isActing)
                {
                    transform.rotation = Quaternion.Euler(14f, 0f, Mathf.Sin(t * 1.5f + _idlePhase) * 1.8f);
                }
                SyncDirectionalCastShadow(Mathf.Max(0f, transform.position.y - HomePosition.y));
            }

            // Issue #51 Boss Cinema idle edge-rim (telegraph pulse / phase aura / intro flare) — preserves front albedo 100%!
            if (_bossIntroPulseTimer > 0f)
            {
                _bossIntroPulseTimer = Mathf.Max(0f, _bossIntroPulseTimer - Time.unscaledDeltaTime);
                if (!_hasBossPoseSheet)
                {
                    float u = 1f - (_bossIntroPulseTimer / Mathf.Max(0.05f, _bossIntroPulseDuration));
                    float swell = Mathf.Sin(u * Mathf.PI) * 0.065f;
                    transform.localScale = new Vector3(
                        transform.localScale.x * (1f + swell * 0.55f),
                        transform.localScale.y * (1f + swell),
                        1f);
                }
            }

            if (_instanceMat != null && !_isActing && _rimPulseCo == null)
            {
                float rimAmt = 0f;
                Color rimCol = Color.clear;

                if (_bossPhaseLevel >= 2)
                {
                    float phasePulse = 0.5f + 0.5f * Mathf.Sin(t * (_bossPhaseLevel >= 3 ? 4.4f : 2.8f) + _idlePhase);
                    rimAmt = _bossPhaseLevel >= 3 ? (0.34f + phasePulse * 0.24f) : (0.18f + phasePulse * 0.16f);
                    rimCol = _bossPhaseRimColor;
                }

                if (_bossTelegraphActive)
                {
                    float tPulse = 0.5f + 0.5f * Mathf.Sin(t * 5.2f + _idlePhase);
                    float teleAmt = _hasBossPoseSheet ? 0.09f + tPulse * 0.15f : 0.34f + tPulse * 0.44f;
                    if (teleAmt >= rimAmt)
                    {
                        rimAmt = teleAmt;
                        rimCol = _bossTelegraphColor;
                    }
                }

                if (_bossIntroPulseTimer > 0f)
                {
                    float u = 1f - (_bossIntroPulseTimer / Mathf.Max(0.05f, _bossIntroPulseDuration));
                    float env = Mathf.Sin(u * Mathf.PI);
                    float introAmt = env * 0.92f;
                    if (introAmt > rimAmt)
                    {
                        rimAmt = introAmt;
                        rimCol = _bossIntroPulseColor;
                    }
                }

                if (_instanceMat.HasProperty(ActionRimAmtId))
                {
                    if (rimAmt > 0.01f && _instanceMat.HasProperty(ActionRimColorId))
                        _instanceMat.SetColor(ActionRimColorId, rimCol);
                    _instanceMat.SetFloat(ActionRimAmtId, rimAmt);
                }
            }
        }

        public void SetAlive(bool alive)
        {
            _isAlive = alive;
            if (!alive)
            {
                EndWitchCels();
                ClearReveal();
                _isActing = false;
                IsPerformingAction = false;
                _bossTelegraphActive = false;
                _bossLevitationY = 0f;
                _bossIntroPulseTimer = 0f;
                if (_bossTelegraphPs != null) _bossTelegraphPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_bossTelegraphSparkPs != null) _bossTelegraphSparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_castShadow != null) _castShadow.gameObject.SetActive(false);
                if (!IsPlayer)
                {
                    ResetCombatMaterialFx();
                    gameObject.SetActive(false);
                }
                else
                {
                    _isActiveTurn = false;
                    _activeStepOffset = 0f;
                    transform.localScale = Vector3.one;
                    transform.position = HomePosition;
                    if (_heroSprite != null)
                    {
                        _heroSprite.SetBattleKo(true);
                    }
                    ApplyHeroKoVisualState();
                }
            }
            else
            {
                _isActing = false;
                IsPerformingAction = false;
                gameObject.SetActive(true);
                _baseColor = new Color(1.06f, 1.05f, 1.02f, 1f);
                if (_heroSprite != null)
                {
                    _heroSprite.SetBattleKo(false);
                    _lastKoVisualApplied = false;
                    float frameAspect = Mathf.Clamp(_heroSprite.FrameAspect, 0.35f, 2.2f);
                    BillboardWidth = BillboardHeight * frameAspect;
                    _heroSprite.SetWorldSize(BillboardWidth, BillboardHeight);
                    _heroSprite.BattleIdleAnim = true;
                    _heroSprite.BillboardTiltDegrees = _isLowHp ? 20f : 14f;
                    _heroSprite.BillboardRollDegrees = 0f;
                }
                if (_instanceMat != null)
                {
                    if (_instanceMat.HasProperty(DesaturateAmtId)) _instanceMat.SetFloat(DesaturateAmtId, 0f);
                }
                ResetCombatMaterialFx();
                transform.position = HomePosition;
                transform.rotation = Quaternion.Euler(14f, 0f, 0f);
                SyncContactShadowAltitude(0f);
            }
        }

        private bool _guardPoseHeld;
        private Coroutine _rimPulseCo;

        /// <summary>
        /// Switch a player hero to one of their dedicated 8-pose HD-2D battle sprites (battle_{id}.png)
        /// with exact 1:1 world pixel density and grounded boots.
        /// </summary>
        public void SetBattlePose(HeroBattlePose pose)
        {
            if (!_isAlive) return;
            if (IsPlayer)
            {
                if (_heroSprite != null) _heroSprite.SetBattlePose(pose);
                return;
            }
            if (!_hasBossPoseSheet) return;
            switch (pose)
            {
                case HeroBattlePose.AttackWindup:
                case HeroBattlePose.CastChant:
                    SetBossPose(BossBattlePose.Charge);
                    break;
                case HeroBattlePose.AttackStrike:
                    SetBossPose(BossBattlePose.Strike);
                    break;
                case HeroBattlePose.CastRelease:
                case HeroBattlePose.Victory:
                    SetBossPose(BossBattlePose.Release);
                    break;
                case HeroBattlePose.Hurt:
                    SetBossPose(BossBattlePose.Hurt);
                    break;
                default:
                    SetBossPose(BossBattlePose.Idle);
                    break;
            }
        }

        public void SetGuardPoseHeld(bool held)
        {
            _guardPoseHeld = held;
            if (!IsPlayer || !_isAlive || _heroSprite == null) return;
            _heroSprite.SetBattlePose(held ? HeroBattlePose.Guard : HeroBattlePose.Idle);
        }

        public void RestoreIdleOrGuardPose()
        {
            if (!_isAlive) return;
            if (IsPlayer)
            {
                if (_heroSprite != null) _heroSprite.SetBattlePose(_guardPoseHeld ? HeroBattlePose.Guard : HeroBattlePose.Idle);
                return;
            }
            if (_hasBossPoseSheet)
            {
                SetBossPose(BossBattlePose.Idle);
            }
        }

        /// <summary>
        /// Drives a directional chromatic rim-light bounce on this combatant (preserving true albedo)
        /// when an elemental VFX blooms nearby!
        /// </summary>
        public void PulseVfxRim(Color rimCol, float duration, float peakStrength)
        {
            if (!_isAlive || _instanceMat == null || peakStrength <= 0.01f) return;
            if (_rimPulseCo != null) StopCoroutine(_rimPulseCo);
            _rimPulseCo = StartCoroutine(PulseVfxRimRoutine(rimCol, Mathf.Max(0.12f, duration), peakStrength));
        }

        private IEnumerator PulseVfxRimRoutine(Color rimCol, float duration, float peakStrength)
        {
            float t = 0f;
            Color hdrRim = new Color(rimCol.r * 1.45f, rimCol.g * 1.45f, rimCol.b * 1.45f, 1f);
            while (t < duration && _isAlive && _instanceMat != null)
            {
                float u = Mathf.Clamp01(t / duration);
                float env = u < 0.22f ? (u / 0.22f) : Mathf.Pow(1f - (u - 0.22f) / 0.78f, 1.45f);
                if (!_isActing)
                {
                    SetCombatMaterialFx(Color.white, 0f, hdrRim, peakStrength * env, 0f);
                }
                else if (_instanceMat.HasProperty(ActionRimColorId) && _instanceMat.HasProperty(ActionRimAmtId))
                {
                    _instanceMat.SetColor(ActionRimColorId, hdrRim);
                    _instanceMat.SetFloat(ActionRimAmtId, Mathf.Max(_instanceMat.GetFloat(ActionRimAmtId), peakStrength * env));
                }
                t += Time.deltaTime;
                yield return null;
            }
            if (!_isActing && _isAlive) ResetCombatMaterialFx();
            _rimPulseCo = null;
        }

        public IEnumerator DashToStrikePos(Vector3 targetPos, bool isJumpSlam, float speedScale)
        {
            return DashToStrikePos(targetPos, isJumpSlam, speedScale, null);
        }

        public IEnumerator DashToStrikePos(Vector3 targetPos, bool isJumpSlam, float speedScale, Color? accentColor)
        {
            _isActing = true;
            IsPerformingAction = true;
            SetBattlePose(HeroBattlePose.AttackWindup);
            float fwdX = IsPlayer ? -1f : 1f;
            Color rimCol = accentColor ?? new Color(1.0f, 0.90f, 0.54f, 1f);
            Vector3 startPos = transform.position;
            Vector3 windupPos = startPos + new Vector3(-fwdX * (isJumpSlam ? 0.28f : 0.20f), 0f, 0f);
            Vector3 strikePos = Vector3.Lerp(HomePosition, targetPos, 0.72f);
            strikePos.y = HomePosition.y;

            // Phase 1: Anticipation pullback (coiled spring + crisp outer combat rim gleam)
            float windupDur = (isJumpSlam ? 0.115f : 0.090f) / speedScale;
            float t = 0f;
            while (t < windupDur)
            {
                float u = Mathf.Clamp01(t / windupDur);
                float ease = 1f - (1f - u) * (1f - u);
                transform.position = Vector3.Lerp(startPos, windupPos, ease);
                SetCombatMaterialFx(Color.white, 0f, rimCol, ease * (isJumpSlam ? 1.15f : 0.80f), -fwdX * 0.12f * ease);
                t += Time.deltaTime;
                yield return null;
            }

            // Phase 2: Explosive ease-out dash with 3 crisp tinted pixel afterimages
            if (_heroSprite != null) _heroSprite.IsWalking = true;
            float dashTime = (isJumpSlam ? 0.225f : 0.165f) / speedScale;
            float arcHeight = isJumpSlam ? 0.86f : 0.24f;
            bool g1 = false, g2 = false, g3 = false;
            t = 0f;
            while (t < dashTime)
            {
                float u = Mathf.Clamp01(t / dashTime);
                float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                Vector3 p = Vector3.Lerp(windupPos, strikePos, easeOut);
                float lift = Mathf.Sin(u * Mathf.PI) * arcHeight;
                p.y = HomePosition.y + lift;
                transform.position = p;

                float dashShear = fwdX * (isJumpSlam ? 0.19f : 0.16f) * Mathf.Sin(Mathf.Clamp01(u * 0.85f + 0.15f) * Mathf.PI * 0.5f);
                SetCombatMaterialFx(Color.white, 0f, rimCol, isJumpSlam ? 1.25f : 0.90f, dashShear);
                SyncContactShadowAltitude(lift);
                SyncDirectionalCastShadow(lift);

                if (!g1 && u >= 0.16f) { g1 = true; SpawnAfterimageGhost(rimCol, 0.22f / speedScale, dashShear, 0.56f); }
                if (!g2 && u >= 0.42f) { g2 = true; SpawnAfterimageGhost(rimCol, 0.22f / speedScale, dashShear, 0.62f); }
                if (!g3 && u >= 0.68f) { g3 = true; SpawnAfterimageGhost(rimCol, 0.22f / speedScale, dashShear, 0.66f); }

                t += Time.deltaTime;
                yield return null;
            }
            transform.position = strikePos;
            SyncContactShadowAltitude(0f);
            SyncDirectionalCastShadow(0f);
            if (_heroSprite != null) _heroSprite.IsWalking = false;
        }

        /// <summary>
        /// Issue #49: 4 ecological monster attack movements so bats, wolves, mages/archers, and treants/giants
        /// each strike with unmistakable silhouette, arc, and tempo instead of identical linear dashes.
        /// </summary>
        public IEnumerator PlayArchetypeAttackWindup(Vector3 targetPos, float speedScale, Color? accentColor, HD2DBattleVfxSystem vfx)
        {
            _isActing = true;
            IsPerformingAction = true;
            float spd = Mathf.Max(0.5f, speedScale);
            float fwdX = IsPlayer ? -1f : 1f;
            Color rimCol = accentColor ?? new Color(1.0f, 0.88f, 0.48f, 1f);
            Vector3 startPos = transform.position;
            Vector3 strikePos = Vector3.Lerp(HomePosition, targetPos, 0.72f);
            strikePos.y = HomePosition.y;

            // Giant Multi-Pose Bosses stay firmly anchored on their throne spot (Octopath II style — ZERO horizontal sliding or snap!):
            // smoothly transition Idle/Charge -> ToStrike -> Strike while keeping boots grounded!
            if (!IsPlayer && _hasBossPoseSheet)
            {
                SetBossPose(_enemyDef.FighterImgId == 16 ? BossBattlePose.Charge : BossBattlePose.Strike);
                float windDur = 0.24f / spd;
                float t = 0f;
                Vector3 anchorEnd = HomePosition + new Vector3(fwdX * 0.08f, 0f, 0f);
                while (t < windDur)
                {
                    float u = Mathf.Clamp01(t / windDur);
                    float ease = u * u * (3f - 2f * u);
                    _bossLevitationY = Mathf.MoveTowards(_bossLevitationY, 0f, Time.deltaTime * 0.9f);
                    Vector3 p = Vector3.Lerp(startPos, anchorEnd, ease);
                    p.y = HomePosition.y + _bossLevitationY;
                    transform.position = p;
                    transform.localScale = Vector3.one;
                    SetCombatMaterialFx(Color.white, u > 0.65f ? 0.06f * (1f - u) : 0f, rimCol * 1.15f, Mathf.Lerp(0.35f, 1.15f, ease), 0f);
                    SyncContactShadowAltitude(_bossLevitationY);
                    SyncDirectionalCastShadow(_bossLevitationY);
                    t += Time.deltaTime;
                    yield return null;
                }
                _bossLevitationY = 0f;
                transform.position = anchorEnd;
                yield break;
            }

            switch (AttackArchetype)
            {
                case EnemyAttackArchetype.Aerial:
                {
                    // Phase 1: Ascend high into the air with swept-back wing bank
                    Color windRim = Color.Lerp(rimCol, new Color(0.55f, 0.94f, 1.0f, 1f), 0.45f);
                    Vector3 apexPos = HomePosition + new Vector3(-fwdX * 0.36f, 0.94f, 0f);
                    float riseDur = 0.165f / spd;
                    float t = 0f;
                    while (t < riseDur)
                    {
                        float u = Mathf.Clamp01(t / riseDur);
                        float ease = 1f - (1f - u) * (1f - u);
                        Vector3 p = Vector3.Lerp(startPos, apexPos, ease);
                        transform.position = p;
                        transform.rotation = Quaternion.Euler(14f, 0f, fwdX * 14f * ease);
                        transform.localScale = new Vector3(1f + 0.06f * ease, 1f - 0.05f * ease, 1f);
                        SetCombatMaterialFx(Color.white, 0f, windRim, ease * 1.15f, -fwdX * 0.10f * ease);
                        float lift = Mathf.Max(0f, p.y - HomePosition.y);
                        SyncContactShadowAltitude(lift);
                        SyncDirectionalCastShadow(lift);
                        t += Time.deltaTime;
                        yield return null;
                    }

                    // Phase 2: High-speed diagonal swoop dive-slash with 4 wind-streak afterimages
                    Vector3 swoopTarget = strikePos + new Vector3(0f, 0.14f, 0f);
                    float diveDur = 0.185f / spd;
                    bool g1 = false, g2 = false, g3 = false, g4 = false;
                    t = 0f;
                    while (t < diveDur)
                    {
                        float u = Mathf.Clamp01(t / diveDur);
                        float accel = u * u * (2.2f - 1.2f * u);
                        Vector3 p = Vector3.Lerp(apexPos, swoopTarget, Mathf.Clamp01(accel));
                        // Slight swooping under-curve so the dive feels aerodynamic
                        p.y -= Mathf.Sin(u * Mathf.PI) * 0.16f;
                        transform.position = p;
                        float diveShear = fwdX * 0.24f * Mathf.Sin(u * Mathf.PI * 0.72f + 0.25f);
                        transform.rotation = Quaternion.Euler(14f, 0f, -fwdX * 18f * u);
                        transform.localScale = new Vector3(1.10f, 0.92f, 1f);
                        SetCombatMaterialFx(Color.white, 0f, windRim, 1.35f, diveShear);
                        float lift = Mathf.Max(0f, p.y - HomePosition.y);
                        SyncContactShadowAltitude(lift);
                        SyncDirectionalCastShadow(lift);
                        if (!g1 && u >= 0.12f) { g1 = true; SpawnAfterimageGhost(windRim, 0.22f / spd, diveShear, 0.56f); }
                        if (!g2 && u >= 0.34f) { g2 = true; SpawnAfterimageGhost(windRim, 0.22f / spd, diveShear, 0.62f); }
                        if (!g3 && u >= 0.56f) { g3 = true; SpawnAfterimageGhost(windRim, 0.22f / spd, diveShear, 0.66f); }
                        if (!g4 && u >= 0.78f) { g4 = true; SpawnAfterimageGhost(windRim, 0.20f / spd, diveShear, 0.70f); }
                        t += Time.deltaTime;
                        yield return null;
                    }
                    transform.position = swoopTarget;
                    transform.localScale = Vector3.one;
                    transform.rotation = Quaternion.Euler(14f, 0f, -fwdX * 8f);
                    SyncContactShadowAltitude(0.14f);
                    SyncDirectionalCastShadow(0.14f);
                    yield break;
                }

                case EnemyAttackArchetype.BeastPounce:
                {
                    // Phase 1: Predatory low squat & coil directly into the dirt with dust kick
                    if (vfx != null) vfx.SpawnFloorDustPuff(FootWorldPos, 0.95f, IsPlayer);
                    Vector3 coilPos = HomePosition + new Vector3(-fwdX * 0.26f, 0f, 0f);
                    float coilDur = 0.125f / spd;
                    float t = 0f;
                    while (t < coilDur)
                    {
                        float u = Mathf.Clamp01(t / coilDur);
                        float ease = 1f - (1f - u) * (1f - u);
                        transform.position = Vector3.Lerp(startPos, coilPos, ease);
                        transform.localScale = new Vector3(1f + 0.24f * ease, 1f - 0.26f * ease, 1f);
                        SetCombatMaterialFx(Color.white, 0f, rimCol, ease * 0.95f, -fwdX * 0.16f * ease);
                        t += Time.deltaTime;
                        yield return null;
                    }

                    // Phase 2: Explosive low-arc predatory pounce lunge with horizontal stretch
                    float pounceDur = 0.165f / spd;
                    bool g1 = false, g2 = false, g3 = false;
                    t = 0f;
                    while (t < pounceDur)
                    {
                        float u = Mathf.Clamp01(t / pounceDur);
                        float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                        Vector3 p = Vector3.Lerp(coilPos, strikePos, easeOut);
                        float lift = Mathf.Sin(u * Mathf.PI) * 0.36f;
                        p.y = HomePosition.y + lift;
                        transform.position = p;
                        float stretch = Mathf.Sin(u * Mathf.PI);
                        transform.localScale = new Vector3(1f + 0.18f * stretch, 1f - 0.13f * stretch, 1f);
                        float pShear = fwdX * 0.22f * Mathf.Clamp01(u * 1.15f);
                        SetCombatMaterialFx(Color.white, 0f, rimCol, 1.15f, pShear);
                        SyncContactShadowAltitude(lift);
                        SyncDirectionalCastShadow(lift);
                        if (!g1 && u >= 0.15f) { g1 = true; SpawnAfterimageGhost(rimCol, 0.20f / spd, pShear, 0.56f); }
                        if (!g2 && u >= 0.42f) { g2 = true; SpawnAfterimageGhost(rimCol, 0.20f / spd, pShear, 0.62f); }
                        if (!g3 && u >= 0.70f) { g3 = true; SpawnAfterimageGhost(rimCol, 0.18f / spd, pShear, 0.66f); }
                        t += Time.deltaTime;
                        yield return null;
                    }
                    transform.position = strikePos;
                    transform.localScale = Vector3.one;
                    SyncContactShadowAltitude(0f);
                    SyncDirectionalCastShadow(0f);
                    yield break;
                }

                case EnemyAttackArchetype.CasterRanged:
                {
                    // Stay in backline formation: archers pull back tautly to draw bow, casters levitate & charge arcane aura!
                    Color arcaneRim = IsArrowAttacker
                        ? new Color(0.75f, 1.0f, 0.48f, 1f)
                        : Color.Lerp(rimCol, new Color(0.82f, 0.44f, 1.0f, 1f), 0.55f);
                    Vector3 poisePos = IsArrowAttacker
                        ? HomePosition + new Vector3(-fwdX * 0.24f, 0.02f, 0f)
                        : HomePosition + new Vector3(fwdX * 0.34f, 0.30f, 0f);
                    float poiseDur = (IsArrowAttacker ? 0.17f : 0.22f) / spd;
                    bool ghost = false;
                    float t = 0f;
                    while (t < poiseDur)
                    {
                        float u = Mathf.Clamp01(t / poiseDur);
                        float ease = Mathf.SmoothStep(0f, 1f, u);
                        Vector3 p = Vector3.Lerp(startPos, poisePos, ease);
                        transform.position = p;
                        float shear = IsArrowAttacker ? (-fwdX * 0.14f * ease) : (fwdX * 0.05f * ease);
                        float rimAmt = Mathf.Lerp(0.25f, 1.05f, ease);
                        SetCombatMaterialFx(Color.white, 0f, arcaneRim * 1.15f, rimAmt, shear);
                        float lift = Mathf.Max(0f, p.y - HomePosition.y);
                        SyncContactShadowAltitude(lift);
                        SyncDirectionalCastShadow(lift);
                        if (!ghost && u >= 0.52f)
                        {
                            ghost = true;
                            SpawnAfterimageGhost(arcaneRim, 0.22f / spd, shear, 0.48f);
                        }
                        t += Time.deltaTime;
                        yield return null;
                    }
                    transform.position = poisePos;
                    yield break;
                }

                case EnemyAttackArchetype.HeavySlam:
                {
                    // Phase 1: Heavy seismic crouch with double floor dust coil
                    Color slamRim = Color.Lerp(rimCol, new Color(1.0f, 0.56f, 0.22f, 1f), 0.45f);
                    if (vfx != null) vfx.SpawnFloorDustPuff(FootWorldPos, 1.35f, IsPlayer);
                    Vector3 crouchPos = HomePosition + new Vector3(-fwdX * 0.30f, 0f, 0f);
                    float crouchDur = 0.155f / spd;
                    float t = 0f;
                    while (t < crouchDur)
                    {
                        float u = Mathf.Clamp01(t / crouchDur);
                        float ease = 1f - (1f - u) * (1f - u);
                        transform.position = Vector3.Lerp(startPos, crouchPos, ease);
                        transform.localScale = new Vector3(1f + 0.18f * ease, 1f - 0.20f * ease, 1f);
                        SetCombatMaterialFx(Color.white, 0f, slamRim, ease * 1.30f, -fwdX * 0.12f * ease);
                        t += Time.deltaTime;
                        yield return null;
                    }

                    // Phase 2: Towering high-gravity leap with slow hang-time apex & brutal accelerating downward slam!
                    float leapDur = 0.275f / spd;
                    bool g1 = false, g2 = false, g3 = false;
                    t = 0f;
                    while (t < leapDur)
                    {
                        float u = Mathf.Clamp01(t / leapDur);
                        // Asymmetric vertical arc: quick launch, menacing apex hang at u~0.42, violent downward drop!
                        float lift = u < 0.55f
                            ? Mathf.Sin((u / 0.55f) * Mathf.PI * 0.5f) * 1.18f
                            : Mathf.Cos(((u - 0.55f) / 0.45f) * Mathf.PI * 0.5f) * 1.18f;
                        float horiz = u < 0.55f
                            ? Mathf.SmoothStep(0f, 0.62f, u / 0.55f)
                            : Mathf.Lerp(0.62f, 1f, Mathf.Pow((u - 0.55f) / 0.45f, 1.35f));
                        Vector3 p = Vector3.Lerp(crouchPos, strikePos, horiz);
                        p.y = HomePosition.y + lift;
                        transform.position = p;
                        transform.localScale = u < 0.65f
                            ? new Vector3(0.94f, 1.10f, 1f)
                            : Vector3.Lerp(new Vector3(0.94f, 1.10f, 1f), new Vector3(1.16f, 0.84f, 1f), (u - 0.65f) / 0.35f);
                        float shear = fwdX * 0.18f * u;
                        SetCombatMaterialFx(Color.white, u > 0.72f ? 0.18f : 0f, slamRim, 1.45f, shear);
                        SyncContactShadowAltitude(lift);
                        SyncDirectionalCastShadow(lift);
                        if (!g1 && u >= 0.25f) { g1 = true; SpawnAfterimageGhost(slamRim, 0.24f / spd, shear, 0.52f); }
                        if (!g2 && u >= 0.56f) { g2 = true; SpawnAfterimageGhost(slamRim, 0.24f / spd, shear, 0.62f); }
                        if (!g3 && u >= 0.80f) { g3 = true; SpawnAfterimageGhost(slamRim, 0.20f / spd, shear, 0.72f); }
                        t += Time.deltaTime;
                        yield return null;
                    }
                    transform.position = strikePos;
                    transform.localScale = Vector3.one;
                    SyncContactShadowAltitude(0f);
                    SyncDirectionalCastShadow(0f);
                    yield break;
                }
            }
        }

        /// <summary>
        /// Synchronized melee collision punch at HitTime: attacker rams forward into contact,
        /// locks in hitstop alongside the target's white flash, then springs back on collision recoil!
        /// </summary>
        public IEnumerator PlayCollisionImpactThrust(Vector3 targetPos, Color accentCol, bool isCrit, float hitstop, float speedScale)
        {
            if (!_isAlive) yield break;
            SetBattlePose(HeroBattlePose.AttackStrike);
            float fwdX = IsPlayer ? -1f : 1f;
            Vector3 contactBase = transform.position;
            Vector3 ramPos = contactBase + new Vector3(fwdX * (isCrit ? 0.34f : 0.24f), isCrit ? 0.04f : 0f, 0f);
            float ramShear = fwdX * (isCrit ? 0.24f : 0.18f);

            // Instant kinetic ram into target
            SpawnAfterimageGhost(accentCol, 0.15f / speedScale, ramShear, isCrit ? 0.62f : 0.48f);
            transform.position = ramPos;
            SetCombatMaterialFx(
                Color.Lerp(accentCol, Color.white, 0.75f) * 1.9f,
                isCrit ? 0.40f : 0.20f,
                accentCol * 1.35f,
                isCrit ? 2.0f : 1.45f,
                ramShear);

            // Synchronized hitstop freeze with target!
            float freezeDur = Mathf.Max(isCrit ? 0.068f : 0.036f, hitstop) / speedScale;
            yield return new WaitForSeconds(freezeDur);

            // Elastic collision recoil bounce-back
            Vector3 bouncePos = contactBase + new Vector3(-fwdX * (isCrit ? 0.18f : 0.12f), 0f, 0f);
            float recoilDur = (isCrit ? 0.12f : 0.09f) / speedScale;
            float t = 0f;
            while (t < recoilDur)
            {
                float u = Mathf.Clamp01(t / recoilDur);
                float ease = 1f - (1f - u) * (1f - u);
                transform.position = Vector3.Lerp(ramPos, bouncePos, ease);
                SetCombatMaterialFx(
                    Color.white,
                    Mathf.Lerp(isCrit ? 0.22f : 0.08f, 0f, u),
                    accentCol,
                    Mathf.Lerp(1.35f, 0.15f, u),
                    Mathf.Lerp(ramShear * 0.5f, -fwdX * 0.05f, ease));
                t += Time.deltaTime;
                yield return null;
            }
            transform.position = bouncePos;
            SetCombatMaterialFx(Color.white, 0f, accentCol, 0f, 0f);
        }

        public IEnumerator StepForwardCast(float speedScale)
        {
            return StepForwardCast(speedScale, null, false);
        }

        public IEnumerator StepForwardCast(float speedScale, Color? accentColor, bool isUltimate,
            HeroBattlePose chargePose = HeroBattlePose.CastChant)
        {
            _isActing = true;
            IsPerformingAction = true;
            float fwdX = IsPlayer ? -1f : 1f;
            Color rimCol = accentColor ?? new Color(0.55f, 0.88f, 1.0f, 1f);

            // Giant Multi-Pose Bosses stay majestically anchored on their home throne (zero sliding or Y drop-snap!)
            if (!IsPlayer && _hasBossPoseSheet)
            {
                SetBossPose(BossBattlePose.Charge);
                float bossDur = (isUltimate ? 0.24f : 0.18f) / Mathf.Max(0.5f, speedScale);
                float bt = 0f;
                while (bt < bossDur)
                {
                    float u = Mathf.Clamp01(bt / bossDur);
                    float ease = Mathf.SmoothStep(0f, 1f, u);
                    _bossLevitationY = Mathf.MoveTowards(_bossLevitationY, 0.12f, Time.deltaTime * 0.55f);
                    transform.position = HomePosition + new Vector3(0f, _bossLevitationY, 0f);
                    SetCombatMaterialFx(Color.white, 0f, rimCol * 1.18f, Mathf.Lerp(0.35f, isUltimate ? 1.15f : 0.85f, ease), 0f);
                    SyncContactShadowAltitude(_bossLevitationY);
                    SyncDirectionalCastShadow(_bossLevitationY);
                    bt += Time.deltaTime;
                    yield return null;
                }
                yield break;
            }

            Vector3 startPos = new Vector3(transform.position.x, HomePosition.y, HomePosition.z);
            // Clean compact step forward (0.40u) so casters stay in their own lane without overlapping Akai,
            // strictly planted at HomePosition.y (0f hop, 0f shear, real walk stride into locked CastChant pose!).
            Vector3 castPos = HomePosition + new Vector3(fwdX * 0.40f, 0f, 0f);
            float dur = (isUltimate ? 0.16f : 0.13f) / speedScale;

            if (IsPlayer && _heroSprite != null)
            {
                _heroSprite.SetBattlePose(HeroBattlePose.Idle);
                _heroSprite.BattleIdleAnim = false;
                _heroSprite.IsWalking = true;
            }

            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float ease = Mathf.SmoothStep(0f, 1f, u);
                Vector3 p = Vector3.Lerp(startPos, castPos, ease);
                p.y = HomePosition.y;
                transform.position = p;
                float rimAmt = Mathf.Lerp(0.18f, isUltimate ? 1.05f : 0.78f, ease);
                SetCombatMaterialFx(Color.white, 0f, rimCol * 1.18f, rimAmt, 0f);
                SyncContactShadowAltitude(0f);
                SyncDirectionalCastShadow(0f);
                t += Time.deltaTime;
                yield return null;
            }
            transform.position = castPos;
            if (IsPlayer && _heroSprite != null)
            {
                _heroSprite.IsWalking = false;
            }
            SetBattlePose(chargePose);
            SetCombatMaterialFx(Color.white, 0f, rimCol * 1.18f, isUltimate ? 1.05f : 0.78f, 0f);
            SyncContactShadowAltitude(0f);
            SyncDirectionalCastShadow(0f);
        }

        /// <summary>
        /// Grounded elemental release surge when unleashing a spell/skill/ultimate —
        /// boots remain 100% locked on the floor (zero back-and-forth sliding or shear jitter!).
        /// </summary>
        public IEnumerator PlayCastReleasePulse(Color accentCol, bool isUltimate, float speedScale,
            HeroBattlePose releasePose = HeroBattlePose.CastRelease)
        {
            if (!_isAlive) yield break;
            if (!IsPlayer && _hasBossPoseSheet)
            {
                // Preserve Strike pose for ranged basic bolts; smoothly sweep Charge -> ToRelease -> Release for spells!
                if (_bossCurrentPose != BossBattlePose.Strike)
                {
                    SetBossPose(BossBattlePose.Release);
                }
                float bDur = (isUltimate ? 0.28f : 0.22f) / Mathf.Max(0.5f, speedScale);
                float bt = 0f;
                float startX = transform.position.x;
                while (bt < bDur)
                {
                    float u = Mathf.Clamp01(bt / bDur);
                    _bossLevitationY = Mathf.MoveTowards(_bossLevitationY, 0f, Time.deltaTime * 0.85f);
                    transform.position = new Vector3(startX, HomePosition.y + _bossLevitationY, HomePosition.z);
                    float flash = Mathf.Lerp(isUltimate ? 0.05f : 0.03f, 0f, u);
                    float rim = Mathf.Lerp(isUltimate ? 1.20f : 0.92f, 0.20f, u);
                    SetCombatMaterialFx(Color.Lerp(accentCol, Color.white, 0.35f) * 1.15f, flash, accentCol * 1.22f, rim, 0f);
                    SyncContactShadowAltitude(_bossLevitationY);
                    SyncDirectionalCastShadow(_bossLevitationY);
                    bt += Time.deltaTime;
                    yield return null;
                }
                SetCombatMaterialFx(Color.white, 0f, accentCol, 0.16f, 0f);
                yield break;
            }

            SetBattlePose(releasePose);
            Vector3 lockedPos = new Vector3(transform.position.x, HomePosition.y, HomePosition.z);
            transform.position = lockedPos;
            float dur = (isUltimate ? 0.22f : 0.16f) / speedScale;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                transform.position = lockedPos;
                float flash = Mathf.Lerp(isUltimate ? 0.05f : 0.03f, 0f, u);
                float rim = Mathf.Lerp(isUltimate ? 1.20f : 0.88f, 0.18f, u);
                SetCombatMaterialFx(Color.Lerp(accentCol, Color.white, 0.35f) * 1.15f, flash, accentCol * 1.22f, rim, 0f);
                t += Time.deltaTime;
                yield return null;
            }
            transform.position = lockedPos;
            SetCombatMaterialFx(Color.white, 0f, accentCol, 0.16f, 0f);
        }

        // One pose writer while the storm is active. Set the rotation before the
        // wand anchor is read, with no scale changes or translation at the boots.
        internal void ShowStormChant(bool raised, Color light, float intensity, float lean)
        {
            if (!_isAlive || !_isActing || !_heroSprite) return;
            SetBattlePose(raised ? HeroBattlePose.CastRelease : HeroBattlePose.CastChant);
            _heroSprite.BillboardRollDegrees = lean;
            _heroSprite.transform.rotation = Quaternion.Euler(_heroSprite.BillboardTiltDegrees, 0f, lean);
            SetCombatMaterialFx(Color.white, 0f, light * 1.2f, .16f + intensity, 0f);
        }

        public IEnumerator ReturnHome(float speedScale, HeroBattlePose releasePose = HeroBattlePose.CastRelease)
        {
            if (!IsPlayer && _hasBossPoseSheet)
            {
                Vector3 sPos = transform.position;
                float retDur = 0.16f / Mathf.Max(0.5f, speedScale);
                RestoreIdleOrGuardPose();
                float bt = 0f;
                while (bt < retDur)
                {
                    float u = Mathf.SmoothStep(0f, 1f, bt / retDur);
                    const float goalY = 0f;
                    _bossLevitationY = Mathf.MoveTowards(_bossLevitationY, goalY, Time.deltaTime * 0.65f);
                    float x = Mathf.Lerp(sPos.x, HomePosition.x, u);
                    float z = Mathf.Lerp(sPos.z, HomePosition.z, u);
                    transform.position = new Vector3(x, HomePosition.y + _bossLevitationY, z);
                    SyncContactShadowAltitude(_bossLevitationY);
                    SyncDirectionalCastShadow(_bossLevitationY);
                    bt += Time.deltaTime;
                    yield return null;
                }
                transform.position = new Vector3(HomePosition.x, HomePosition.y + _bossLevitationY, HomePosition.z);
                ResetCombatMaterialFx();
                _isActing = false;
                IsPerformingAction = false;
                yield break;
            }

            Vector3 startPos = transform.position;
            // The selected hero steps forward before acting. The return ends at HomePosition,
            // so the idle controller must resume with zero displacement, not that old step.
            if (IsPlayer) _activeStepOffset = 0f;
            if (Vector3.SqrMagnitude(startPos - HomePosition) < 0.0004f)
            {
                transform.position = HomePosition;
                ResetCombatMaterialFx();
                RestoreIdleOrGuardPose();
                SyncContactShadowAltitude(0f);
                SyncDirectionalCastShadow(0f);
                _isActing = false;
                IsPerformingAction = false;
                yield break;
            }

            float dist = Vector3.Distance(startPos, HomePosition);
            bool isMeleeLeapBack = dist > 1.2f;
            bool castRecovery = !isMeleeLeapBack && IsPlayer && _heroSprite != null
                && _heroSprite.HasLoadedBattlePoseTexture && _heroSprite.CurrentBattlePose == releasePose;
            float retTime = (isMeleeLeapBack || castRecovery ? 0.18f : 0.13f) / speedScale;
            float arcHeight = isMeleeLeapBack ? 0.20f : 0.0f;
            float fwdX = IsPlayer ? -1f : 1f;

            // Lower the staff through the grounded chant pose during the backstep. A forward
            // walk cycle would pop the hand and staff out of existence on the very first frame.
            if (!isMeleeLeapBack && IsPlayer && _heroSprite != null)
            {
                if (!castRecovery) RestoreIdleOrGuardPose();
                _heroSprite.BattleIdleAnim = false;
                _heroSprite.IsWalking = !castRecovery;
            }

            float t = 0f;
            while (t < retTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / retTime);
                if (castRecovery)
                {
                    // Switch sheets while still moving, so the narrower idle silhouette
                    // is already settled by the time the final footfall lands.
                    if (u >= .72f)
                    {
                        RestoreIdleOrGuardPose();
                        castRecovery = false;
                    }
                    else if (u >= .07f && _heroSprite.CurrentBattlePose == releasePose)
                        SetBattlePose(HeroBattlePose.CastChant);
                }
                Vector3 p = Vector3.Lerp(startPos, HomePosition, u);
                float lift = Mathf.Sin(u * Mathf.PI) * arcHeight;
                p.y = HomePosition.y + lift;
                transform.position = p;
                SetCombatMaterialFx(Color.white, 0f, Color.white, 0f, isMeleeLeapBack ? (-fwdX * 0.06f * (1f - u)) : 0f);
                SyncContactShadowAltitude(lift);
                SyncDirectionalCastShadow(lift);
                t += Time.deltaTime;
                yield return null;
            }
            transform.position = HomePosition;
            if (IsPlayer && _heroSprite != null)
            {
                _heroSprite.IsWalking = false;
            }
            ResetCombatMaterialFx();
            RestoreIdleOrGuardPose();
            SyncContactShadowAltitude(0f);
            SyncDirectionalCastShadow(0f);
            _isActing = false;
            IsPerformingAction = false;
        }

        public IEnumerator LungeToAndBack(Vector3 targetPos, System.Action onImpact, float speedScale)
        {
            yield return DashToStrikePos(targetPos, false, speedScale);
            onImpact?.Invoke();
            yield return new WaitForSeconds(0.11f / speedScale);
            yield return ReturnHome(speedScale);
        }

        public IEnumerator StepCastPose(System.Action onCast, float speedScale)
        {
            yield return StepForwardCast(speedScale);
            onCast?.Invoke();
            yield return new WaitForSeconds(0.24f / speedScale);
            yield return ReturnHome(speedScale);
        }

        public IEnumerator PlayHitFlashAndKnockback(bool isCrit, float speedScale, float hitstop = 0f,
            Color? impactAccent = null, float flashGain = 1f, float recoil = 1f,
            float recoverBy = float.PositiveInfinity, bool stormHit = false, bool witchHit = false)
        {
            if (_instanceMat == null) yield break;
            bool wasActing = _isActing;
            _isActing = true;
            // Keep her stance through the impact and the transition to moths.
            bool keepPose = HasFirstWitchSheet;
            if (!keepPose) SetBattlePose(HeroBattlePose.Hurt);
            float baseLiftY = _hasBossPoseSheet ? _bossLevitationY : 0f;
            float weightScale = _hasBossPoseSheet ? 0.36f : 1f;
            float knockDir = IsPlayer ? 1f : -1f;
            float knockAmt = (isCrit ? 0.44f : 0.25f) * weightScale * recoil;
            float hopH = _hasBossPoseSheet ? 0f : (isCrit ? 0.12f : 0.045f) * recoil;
            float peakShear = knockDir * (isCrit ? 0.22f : 0.15f) * weightScale * recoil;
            float peakRoll = -knockDir * (isCrit ? 12.5f : 7.5f) * (_hasBossPoseSheet ? 0.26f : 1f) * recoil;
            float dur = (isCrit ? 0.30f : 0.21f) / speedScale;

            Color elemRim = impactAccent ?? new Color(1.0f, 0.34f, 0.24f, 1f);
            Color peakFlashCol = isCrit ? new Color(2.5f, 2.25f, 1.45f, 1f) : new Color(2.25f, 2.25f, 2.25f, 1f);
            Color tailFlashCol = Color.Lerp(elemRim, new Color(1.55f, 0.32f, 0.26f, 1f), 0.42f);

            // A simultaneous four-person storm hit needs silhouettes legible through the wind.
            if (stormHit)
            {
                peakFlashCol = new Color(0.73f, 0.58f, 1.18f);
                tailFlashCol = new Color(0.36f, 0.16f, 0.78f);
            }
            else if (witchHit)
            {
                peakFlashCol = Color.Lerp(elemRim, new Color(0.97f,0.77f,1f), 0.56f);
                tailFlashCol = Color.Lerp(elemRim, new Color(0.36f,0.12f,0.52f), 0.58f);
            }
            // Match the normal hit timing and colour. The larger silhouette
            // would clip to white at full intensity and hide the strike.
            float flashScale = stormHit ? 0.18f : witchHit ? 0.145f : keepPose ? Mathf.Min(0.105f, flashGain) : flashGain;
            SetCombatMaterialFx(peakFlashCol, flashScale * (isCrit ? 0.96f : 0.88f), elemRim * 1.45f, isCrit ? 1.85f : 1.25f, peakShear);
            if (_heroSprite != null) _heroSprite.BillboardRollDegrees = peakRoll;
            else transform.rotation = Quaternion.Euler(14f, 0f, peakRoll);
            transform.position = HomePosition + new Vector3(knockDir * knockAmt * 0.72f, baseLiftY + hopH, 0f);
            SyncContactShadowAltitude(baseLiftY + hopH);
            SyncDirectionalCastShadow(baseLiftY + hopH);

            // Guaranteed tactile hitstop freeze even on standard attacks!
            float effectiveHitstop = Mathf.Max(isCrit ? 0.068f : 0.036f, hitstop);
            if (float.IsPositiveInfinity(recoverBy))
                yield return new WaitForSeconds(effectiveHitstop / speedScale);
            else
            {
                float resumeAt = Mathf.Min(recoverBy, Time.time + effectiveHitstop / speedScale);
                while (Time.time < resumeAt) yield return null;
                dur = Mathf.Min(dur, recoverBy - Time.time);
            }

            float t = 0f;
            while (t < dur && Time.time < recoverBy)
            {
                float u = Mathf.Clamp01(t / dur);
                float damp = 1f - u;
                float shake = Mathf.Sin(u * Mathf.PI * (isCrit ? 6f : 5f)) * damp * knockAmt;
                float lift = baseLiftY + Mathf.Sin(Mathf.Clamp01(u * 1.35f) * Mathf.PI) * hopH * damp;
                transform.position = HomePosition + new Vector3(knockDir * knockAmt * damp + shake * 0.42f, lift, 0f);
                SyncContactShadowAltitude(lift);
                SyncDirectionalCastShadow(lift);

                // Two-stage material flash: crisp white hitstop -> brief elemental/crimson scorch tail -> true albedo
                if (u < 0.24f)
                {
                    float w = 1f - (u / 0.24f);
                    SetCombatMaterialFx(
                        Color.Lerp(tailFlashCol, peakFlashCol, w),
                        flashScale * Mathf.Lerp(0.42f, isCrit ? 0.94f : 0.84f, w),
                        elemRim * 1.35f,
                        Mathf.Lerp(1.30f, isCrit ? 1.80f : 1.25f, w),
                        peakShear * damp);
                }
                else
                {
                    float tailU = (u - 0.24f) / 0.76f;
                    float tailDecay = (1f - tailU) * (1f - tailU);
                    SetCombatMaterialFx(
                        tailFlashCol,
                        flashScale * 0.38f * tailDecay,
                        elemRim * 1.20f,
                        1.15f * tailDecay,
                        peakShear * damp * 0.75f);
                }

                float roll = peakRoll * damp * Mathf.Cos(u * Mathf.PI * 1.5f);
                if (_heroSprite != null) _heroSprite.BillboardRollDegrees = roll;
                else transform.rotation = Quaternion.Euler(14f, 0f, roll);

                t += Time.deltaTime;
                yield return null;
            }
            transform.position = HomePosition + new Vector3(0f, baseLiftY, 0f);
            SyncContactShadowAltitude(baseLiftY);
            SyncDirectionalCastShadow(baseLiftY);
            ResetCombatMaterialFx();
            if (!keepPose) RestoreIdleOrGuardPose();
            _isActing = wasActing;
        }

        /// <summary>
        /// Crisp evade sidestep with translucent cool afterimage when an attack misses.
        /// </summary>
        public IEnumerator PlayEvadeSidestep(float speedScale)
        {
            if (!_isAlive) yield break;
            bool wasActing = _isActing;
            _isActing = true;
            float backDir = IsPlayer ? 1f : -1f;
            Vector3 evadePos = HomePosition + new Vector3(backDir * 0.36f, 0.04f, 0.14f);
            Color evadeTint = new Color(0.60f, 0.88f, 1.0f, 1f);
            SpawnAfterimageGhost(evadeTint, 0.20f / speedScale, backDir * 0.12f, 0.50f);

            float outDur = 0.09f / speedScale;
            float t = 0f;
            while (t < outDur)
            {
                float u = Mathf.Clamp01(t / outDur);
                float ease = 1f - (1f - u) * (1f - u);
                transform.position = Vector3.Lerp(HomePosition, evadePos, ease);
                SetCombatMaterialFx(Color.white, 0f, evadeTint, 0.75f * (1f - u * 0.5f), backDir * 0.14f * ease);
                t += Time.deltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.09f / speedScale);

            float backDur = 0.12f / speedScale;
            t = 0f;
            while (t < backDur)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / backDur);
                transform.position = Vector3.Lerp(evadePos, HomePosition, u);
                SetCombatMaterialFx(Color.white, 0f, evadeTint, 0.35f * (1f - u), backDir * 0.14f * (1f - u));
                t += Time.deltaTime;
                yield return null;
            }
            transform.position = HomePosition;
            ResetCombatMaterialFx();
            _isActing = wasActing;
        }

        /// <summary>
        /// Warm emerald / golden silhouette rim shimmer + subtle buoyant hop on Heal / Buff / Revive.
        /// </summary>
        public IEnumerator PlaySupportShimmer(Color shimmerCol, float speedScale, bool forestMend = false)
        {
            if (!_isAlive || _instanceMat == null) yield break;
            bool wasActing = _isActing;
            _isActing = true;
            float dur = 0.28f / speedScale;
            float t = 0f;
            while (t < dur)
            {
                float u = Mathf.Clamp01(t / dur);
                float wave = Mathf.Sin(u * Mathf.PI);
                float lift = wave * 0.075f;
                transform.position = HomePosition + new Vector3(_activeStepOffset, lift, 0f);
                SetCombatMaterialFx(Color.Lerp(shimmerCol, Color.white, 0.5f) * 1.4f, wave * (forestMend ? 0.045f : 0.26f),
                    shimmerCol * 1.35f, wave * (forestMend ? 1.08f : 1.55f), 0f);
                SyncContactShadowAltitude(lift);
                SyncDirectionalCastShadow(lift);
                t += Time.deltaTime;
                yield return null;
            }
            transform.position = HomePosition + new Vector3(_activeStepOffset, 0f, 0f);
            SyncContactShadowAltitude(0f);
            SyncDirectionalCastShadow(0f);
            ResetCombatMaterialFx();
            _isActing = wasActing;
        }

        /// <summary>
        /// Fatal collapse transition into the dedicated HD-2D KO sprite (heroes) or pixel-locked ember dissolve (enemies).
        /// </summary>
        private static readonly int BossErosionId = Shader.PropertyToID("_BossErosion");

        // The sprite, shadow and particles share a single unscaled clock through the slow-motion ramp.
        public void SetBossDefeatProgress(BossCinemaTheme theme, float progress)
        {
            if (IsPlayer || _instanceMat == null) return;
            _isActing = true;
            IsPerformingAction = true;
            bool nightMoths = _hasBossPoseSheet && theme.Defeat.Motion == BossExit.NightMoths;
            float u = nightMoths ? WitchFarewell.Erosion(progress) : Mathf.InverseLerp(0.10f, 0.76f, progress);
            float recoil = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 4f));
            Color edge = theme.PrimaryColor;
            if (nightMoths)
            {
                if (_exitCel >= 0)
                {
                    int cel = WitchFarewell.ExitCel(progress);
                    if (cel != _exitCel)
                    {
                        _exitCel = cel;
                        _instanceMat.SetVector("_BaseMap_ST", WitchFarewell.ExitUV(cel));
                    }
                }
                // The lean and fall are drawn in the cels. No extra transform
                // rotation, which would make the planted boot slide.
                float flash = Mathf.SmoothStep(1,0,progress * WitchFarewell.Duration / 0.11f);
                float pulse = WitchFarewell.HeartLight(progress);
                SetCombatMaterialFx(Color.Lerp(edge, new Color(1.45f, 1f, 1.8f), flash),
                    0.076f*flash + 0.023f*pulse, theme.RimShiftColor, 0.48f + 1.9f*flash + 0.78f*pulse, 0);
            }
            else
            {
                SetCombatMaterialFx(edge, 0.16f * recoil, theme.RimShiftColor, 0.6f + 0.8f * recoil, -0.06f * recoil);
            }
            if (_instanceMat.HasProperty(BossErosionId))
            {
                var front = theme.Defeat.Front;
                if (nightMoths) front.w = 2;
                _instanceMat.SetVector(BossErosionId, front);
                _instanceMat.SetColor(DissolveEdgeColorId, edge);
                _instanceMat.SetFloat(DissolvePixelGridId, nightMoths ? 456f : (_hasBossPoseSheet ? 198f : 124f));
                _instanceMat.SetFloat(DissolveAmtId, u);
            }
            float shadow = 1f - Mathf.SmoothStep(0f, 1f, u);
            if (_contactShadowMat != null) _contactShadowMat.SetColor("_BaseColor", _contactShadowBaseColor * shadow);
            if (_castShadowMat != null) _castShadowMat.SetColor("_BaseColor", _castShadowBaseColor * shadow);
        }

        public IEnumerator PlayDefeatCollapse(float speedScale, System.Action onLanded = null, bool isCritKill = false, HD2DBattleVfxSystem vfx = null)
        {
            _isActing = true;
            if (!IsPlayer) IsPerformingAction = true;
            float spd = Mathf.Max(0.5f, speedScale);
            float knockDir = IsPlayer ? 1f : -1f;

            if (!IsPlayer && _instanceMat != null && _instanceMat.HasProperty(DissolveAmtId))
            {
                // Issue #49 Enemy Pixel-Locked Dissolve:
                // 1) Crisp fatal flash + crit-kill micro freeze frame
                Color emberCol = IsBossOrElite
                    ? new Color(1.65f, 0.44f, 1.95f, 1f)
                    : new Color(1.85f, 1.08f, 0.34f, 1f);
                if (_instanceMat.HasProperty(DissolveEdgeColorId)) _instanceMat.SetColor(DissolveEdgeColorId, emberCol);
                if (_instanceMat.HasProperty(DissolvePixelGridId)) _instanceMat.SetFloat(DissolvePixelGridId, _dissolvePixelGrid);

                float flashDur = (isCritKill ? 0.145f : 0.085f) / spd;
                float t = 0f;
                Vector3 basePos = transform.position;
                while (t < flashDur)
                {
                    float u = Mathf.Clamp01(t / flashDur);
                    float jitter = Mathf.Sin(t * 78f) * (isCritKill ? 0.048f : 0.028f) * (1f - u);
                    transform.position = basePos + new Vector3(knockDir * 0.08f * u + jitter, 0f, 0f);
                    SetCombatMaterialFx(
                        isCritKill ? new Color(2.4f, 2.15f, 1.35f, 1f) : new Color(2.0f, 1.7f, 1.2f, 1f),
                        _hasBossPoseSheet ? Mathf.Lerp(0.16f, 0.08f, u) : Mathf.Lerp(isCritKill ? 0.92f : 0.65f, 0.18f, u),
                        emberCol * 1.25f,
                        Mathf.Lerp(2.0f, 1.15f, u),
                        knockDir * 0.14f * (1f - u * 0.5f));
                    t += Time.deltaTime;
                    yield return null;
                }

                // 2) Synchronized pixel-fragment rising embers + 1:1 pixel-snapped Shader erosion + shadow fadeout!
                if (vfx != null)
                {
                    vfx.SpawnMonsterDissolveEmbers(
                        CenterWorldPos,
                        BillboardWidth,
                        BillboardHeight,
                        _bodyDominantColor,
                        emberCol,
                        isCritKill,
                        IsBossOrElite,
                        spd);
                }

                float dissolveDur = (IsBossOrElite ? 0.62f : 0.46f) / spd;
                Vector3 dissolveStartPos = transform.position;
                t = 0f;
                while (t < dissolveDur)
                {
                    float u = Mathf.Clamp01(t / dissolveDur);
                    float eased = u * u * (2.2f - 1.2f * u);
                    _instanceMat.SetFloat(DissolveAmtId, Mathf.Clamp01(eased));

                    float microShudder = Mathf.Sin(t * 52f) * 0.022f * (1f - u);
                    float etherealRise = u * 0.12f;
                    transform.position = dissolveStartPos + new Vector3(microShudder, etherealRise, 0f);
                    SetCombatMaterialFx(
                        emberCol,
                        Mathf.Lerp(_hasBossPoseSheet ? 0.08f : 0.18f, 0f, u),
                        emberCol * 1.2f,
                        Mathf.Lerp(1.25f, 0.35f, u),
                        knockDir * 0.08f * (1f - u));

                    // Fade contact shadow & directional cast shadow cleanly to 0 alongside pixel erosion!
                    float shadowAlpha = Mathf.Clamp01(1f - u * 1.15f);
                    if (_contactShadowMat != null)
                    {
                        _contactShadowMat.SetColor("_BaseColor", new Color(
                            _contactShadowBaseColor.r, _contactShadowBaseColor.g, _contactShadowBaseColor.b,
                            _contactShadowBaseColor.a * shadowAlpha));
                    }
                    if (_castShadowMat != null)
                    {
                        _castShadowMat.SetColor("_BaseColor", new Color(
                            _castShadowBaseColor.r, _castShadowBaseColor.g, _castShadowBaseColor.b,
                            _castShadowBaseColor.a * shadowAlpha));
                    }

                    t += Time.deltaTime;
                    yield return null;
                }

                _instanceMat.SetFloat(DissolveAmtId, 1f);
                SetAlive(false);
                onLanded?.Invoke();
                yield break;
            }

            float slumpDur = 0.13f / spd;
            float st = 0f;
            while (st < slumpDur)
            {
                float u = Mathf.Clamp01(st / slumpDur);
                float ease = u * u;
                transform.position = HomePosition + new Vector3(knockDir * 0.14f * ease, 0f, 0f);
                SetCombatMaterialFx(new Color(1.6f, 0.45f, 0.40f, 1f), (1f - u) * 0.40f, new Color(1.0f, 0.30f, 0.24f, 1f), (1f - u) * 0.90f, knockDir * 0.22f * ease);
                float roll = -knockDir * 16f * ease;
                if (_heroSprite != null) _heroSprite.BillboardRollDegrees = roll;
                else transform.rotation = Quaternion.Euler(14f, 0f, roll);
                st += Time.deltaTime;
                yield return null;
            }

            SetAlive(false);
            onLanded?.Invoke();

            // Subtle floor-thud settle bounce on the newly swapped HD-2D fallen hero sprite!
            if (IsPlayer && IsUsingDedicatedKoSprite)
            {
                float settleDur = 0.085f / spd;
                st = 0f;
                while (st < settleDur)
                {
                    float u = Mathf.Clamp01(st / settleDur);
                    float thudY = Mathf.Sin(u * Mathf.PI) * 0.055f;
                    transform.position = HomePosition + new Vector3(0f, thudY, 0f);
                    st += Time.deltaTime;
                    yield return null;
                }
                transform.position = HomePosition;
            }
        }

        private static Mesh BuildQuadMesh(float w, float h)
        {
            var m = new Mesh { name = "BattleEnemyQuad" };
            float hw = w * 0.5f;
            m.vertices = new[]
            {
                new Vector3(-hw, 0f, 0f),
                new Vector3( hw, 0f, 0f),
                new Vector3( hw, h,  0f),
                new Vector3(-hw, h,  0f),
            };
            m.normals = new[]
            {
                new Vector3(0f, 0.32f, -0.95f),
                new Vector3(0f, 0.32f, -0.95f),
                new Vector3(0f, 0.32f, -0.95f),
                new Vector3(0f, 0.32f, -0.95f),
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.uv = new[]
            {
                new Vector2(0.005f, 0.005f),
                new Vector2(0.995f, 0.005f),
                new Vector2(0.995f, 0.995f),
                new Vector2(0.005f, 0.995f),
            };
            return m;
        }

        internal static Mesh BuildCenteredUnitQuad()
        {
            var m = new Mesh { name = "UnitCenteredQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            m.RecalculateNormals();
            return m;
        }
    }

    /// <summary>
    /// 1:1 Reference-Fidelity Multi-Depth 3D HD-2D Castle Balcony Battle Arena:
    /// - Foreground low stone balustrade + flanking square corner piers + descending red-carpet staircase
    /// - Midground weathered sandstone flagstone courtyard + horizontal crimson-gold royal carpet runner
    /// - Background TRUE 3D crenellated stone battlement parapet (open sky gaps between merlons!)
    /// - 4 tall carved 3D cylindrical stone columns + 2 outer brick castle archway piers casting long diagonal sunset shadows
    /// - 4 roaring stone fire braziers (2 foreground + 2 rear) with flickering flames, sparks & warm URP Point Lights
    /// - Backlit golden-peach twilight sunset sky + distant Rainbow Castle spires + floating circular bokeh orbs
    /// - Precision Bokeh DepthOfField locking focus onto combatants while softening foreground stairs & distant castle!
    /// </summary>
    public sealed class HD2DBattleStage : MonoBehaviour
    {
        public static readonly Vector3 StageOrigin = new Vector3(0f, -120f, 0f);

        public readonly List<HD2DBattleActorView> HeroViews = new List<HD2DBattleActorView>();
        public readonly List<HD2DBattleActorView> EnemyViews = new List<HD2DBattleActorView>();

        private GameObject _stageRoot;
        private GameObject _targetRing;
        private GameObject _activeHeroRing;
        private BattleSession _session;
        private Camera _mainCam;
        private HD2DCameraRig _exploreCamRig;
        private Vector3 _savedCamPos;
        private Quaternion _savedCamRot;
        private float _savedCamFov;
        private DepthOfField _globalDof;
        private bool _savedDofActive;
        private DepthOfFieldMode _savedDofMode = DepthOfFieldMode.Off;
        private float _savedDofFocus = 23.5f;
        private float _savedDofFocal = 32f;
        private float _savedDofAperture = 7.5f;
        private bool _hasSavedDof;

        private SplitToning _globalSplitToning;
        private Color _savedSplitShadows;
        private Color _savedSplitHighlights;
        private float _savedSplitBalance;
        private bool _hasSavedSplitToning;

        private ColorAdjustments _globalColorAdj;
        private float _savedExposure;
        private float _savedContrast;
        private float _savedSaturation;
        private bool _hasSavedColorAdj;

        private Bloom _globalBloom;
        private bool _savedBloomActive;
        private float _savedBloomThreshold;
        private float _savedBloomIntensity;
        private float _savedBloomScatter;
        private Color _savedBloomTint;
        private bool _hasSavedBloom;

        private Vignette _globalVignette;
        private bool _savedVigActive;
        private float _savedVigIntensity;
        private Color _savedVigColor;
        private float _savedVigSmoothness;
        private bool _hasSavedVignette;

        private ChromaticAberration _globalChromatic;
        private bool _savedChromaticActive;
        private float _savedChromaticIntensity;
        private bool _hasSavedChromatic;

        // Baseline arena PostFX values for dynamic cinematic spell Bloom / ChromaticAberration / Vignette breathing
        private float _arenaBloomBaseIntensity = 0.45f;
        private float _arenaBloomBaseScatter = 0.65f;
        private float _arenaVigBaseIntensity = 0.25f;
        private Color _arenaVigBaseColor = new Color(0.06f, 0.06f, 0.14f, 1f);
        private Color _arenaSpriteRimColorBase = new Color(0.95f, 0.85f, 0.65f, 0.90f);
        private float _arenaSpriteRimBoostBase = 0.34f;
        private Color _arenaHorizonHazeColorBase = new Color(0.30f, 0.40f, 0.50f, 0.35f);

        // Issue #51 Epic Boss Cinema atmosphere escalation (rim + haze + vignette ONLY, never washes out character albedo!)
        private int _bossPhaseLevel = 1;
        private float _bossPhaseBlendCur;
        private float _bossPhaseBlendTarget;
        private Color _bossPhaseRimShift = new Color(0.86f, 0.44f, 1.00f, 1f);
        private Color _bossPhaseHazeShift = new Color(0.32f, 0.14f, 0.48f, 0.50f);
        private float _postFxPulseElapsed;
        private float _postFxPulseDuration;
        private float _postFxBloomBoost;
        private float _postFxScatterBoost;
        private float _postFxChromaticBoost;
        private float _postFxVignetteBoost;

        private struct DynamicVfxLightSlot
        {
            public bool Active;
            public Vector3 WorldPos;
            public Color Color;
            public float Intensity;
            public float Range;
            public float ExpireAt;
        }
        private readonly DynamicVfxLightSlot[] _dynamicVfxLights = new DynamicVfxLightSlot[2];

        // Global shader property IDs for Convallaria-grade Battle Stage Lighting Director
        private static readonly int BattleStageFxEnabledId     = Shader.PropertyToID("_BattleStageFxEnabled");
        private static readonly int BattleStageOriginId        = Shader.PropertyToID("_BattleStageOrigin");
        private static readonly int BattlePoolCenterRadiusId   = Shader.PropertyToID("_BattlePoolCenterRadius");
        private static readonly int BattlePoolParamsId         = Shader.PropertyToID("_BattlePoolParams");
        private static readonly int BattleGoboParamsId         = Shader.PropertyToID("_BattleGoboParams");
        private static readonly int BattleGoboAccentColorId    = Shader.PropertyToID("_BattleGoboAccentColor");
        private static readonly int BattleHorizonHazeColorId   = Shader.PropertyToID("_BattleHorizonHazeColor");
        private static readonly int BattleHorizonHazeParamsId  = Shader.PropertyToID("_BattleHorizonHazeParams");
        private static readonly int BattleSpriteRimColorId     = Shader.PropertyToID("_BattleSpriteRimColor");
        private static readonly int BattleSpriteRimBoostId     = Shader.PropertyToID("_BattleSpriteRimBoost");
        private static readonly int BattleVfxLight0PosId       = Shader.PropertyToID("_BattleVfxLight0Pos");
        private static readonly int BattleVfxLight0ColorId     = Shader.PropertyToID("_BattleVfxLight0Color");
        private static readonly int BattleVfxLight1PosId       = Shader.PropertyToID("_BattleVfxLight1Pos");
        private static readonly int BattleVfxLight1ColorId     = Shader.PropertyToID("_BattleVfxLight1Color");
        private Vector4 _arenaHorizonHazeParamsBase = new Vector4(2.8f, 8.4f, 3.4f, 1f);

        private Vector4 _savedSpriteDirectTint;
        private Vector4 _savedSpriteIndirectTint;
        private float _savedRealTimeShadowInt;
        private bool _hasSavedSpriteGlobals;
        private bool _savedFog;
        private AmbientMode _savedAmbientMode;
        private Color _savedAmbientSky;
        private Color _savedAmbientEquator;
        private Color _savedAmbientGround;
        private readonly List<Light> _pausedDirLights = new List<Light>();

        private Vector3 _camBasePos;
        private Vector3 _camBaseLook;
        private Vector3 _camDesiredPos;
        private Vector3 _camDesiredLook;
        private float _portraitCanopyLift;
        private bool _portraitFraming;
        private float _camDesiredFov = 28.0f;
        private readonly BattleCameraShake _cameraShake = new BattleCameraShake();
        private bool _active;

        private Vector3 _defaultCamPos;
        private Vector3 _defaultCamLook;
        private float _defaultFov = 28.0f;
        private float _skillFov = 27.5f;
        private float _critFov = 27.0f;

        // Octopath-style Battlefield Spotlight Dimming & Dramatic Lighting Control
        private Light _arenaSunLight;
        private Light _arenaFillLight;
        private float _arenaSunBaseIntensity = 1.92f;
        private float _arenaFillBaseIntensity = 0.46f;
        private Material _arenaSkyMat;
        private Color _arenaSkyBaseColor = Color.white;
        private sealed class ArenaDynamicLightEntry
        {
            public Light Light;
            public Transform Tf;
            public Vector3 BaseLocalPos;
            public float BaseIntensity;
            public Color BaseColor;
            public Color AltColor;
            public float FlickerAmp;
            public float FlickerFreq;
            public float Phase;
            public float PosJitter;
            public Material HaloMat;
            public Color HaloBaseColor;
            public bool IsThunderRim;
        }

        private readonly List<ArenaDynamicLightEntry> _arenaPointLights = new();
        private readonly List<(Material mat, Color baseColor)> _arenaGodRayMats = new();

        private sealed class AmbientScrollLayer
        {
            public Material Mat;
            public Color BaseColor;
            public Vector2 UvSpeed;
            public Vector2 UvOffset;
            public float PulseAmp;
            public float PulseFreq;
            public float Phase;
        }

        private sealed class AmbientBirdEntry
        {
            public Transform Tf;
            public Material Mat;
            public Color BaseColor;
            public float MinX;
            public float MaxX;
            public float BaseY;
            public float Z;
            public float Speed;
            public float BobAmp;
            public float BobFreq;
            public float FlapFreq;
            public float Phase;
            public float BaseW;
            public float BaseH;
        }

        private sealed class AmbientSwayEntry
        {
            public Transform Tf;
            public Vector3 BasePos;
            public float BaseTiltX;
            public float SwayXDeg;
            public float SwayZDeg;
            public float BobY;
            public float Freq;
            public float Phase;
            public Material OptionalMat;
            public Color BaseColor;
        }

        private sealed class AmbientRiftPulse
        {
            public Material Mat;
            public Color BaseColor;
            public float Period;
            public float Phase;
            public float PeakAlpha;
            public float BaseAlpha;
        }

        private enum MeshWaveMode
        {
            CanopyRustle,
            BottomPinnedFoliage,
            TopPinnedBanner,
        }

        private sealed class AmbientMeshWaveEntry
        {
            public Mesh Mesh;
            public Vector3[] BaseVerts;
            public Vector3[] WorkVerts;
            public Vector2[] Uvs;
            public float[] Weights;
            public MeshWaveMode Mode;
            public float AmpX;
            public float AmpY;
            public float AmpZ;
            public float Freq;
            public float Phase;
        }

        private sealed class AmbientFireflyEntry
        {
            public Transform Tf;
            public Material Mat;
            public Vector3 Center;
            public Color BaseColor;
            public float RadiusX;
            public float RadiusY;
            public float RadiusZ;
            public float Speed;
            public float Phase;
            public float BaseSize;
        }

        private sealed class AmbientWaterDripEntry
        {
            public Transform DropTf;
            public Material DropMat;
            public Transform RippleTf;
            public Material RippleMat;
            public Vector3 GroundPos;
            public float StartY;
            public float Period;
            public float Phase;
            public float FallDur;
            public float RippleDur;
            public Color Color;
        }

        private sealed class AmbientButterflyEntry
        {
            public Transform Tf;
            public Material Mat;
            public Vector3 Center;
            public Color BaseColor;
            public float SpanX;
            public float SpanY;
            public float Speed;
            public float Phase;
            public float BaseW;
            public float BaseH;
        }

        private sealed class AmbientLightningEntry
        {
            public Material Mat;
            public Color BaseColor;
            public float Phase;
            public float Period;
        }

        private sealed class ForegroundFramePropEntry
        {
            public Transform Transform;
            public bool RightCorner;
            public float SizeY;
            public float InsetX;
            public float InsetY;
            public float ZStage;
        }

        private readonly List<AmbientScrollLayer> _ambientScrollLayers = new();
        private readonly List<AmbientBirdEntry> _ambientBirds = new();
        private readonly List<AmbientSwayEntry> _ambientSways = new();
        private readonly List<AmbientRiftPulse> _ambientRiftPulses = new();
        private readonly List<AmbientMeshWaveEntry> _ambientMeshWaves = new();
        private readonly List<AmbientFireflyEntry> _ambientFireflies = new();
        private readonly List<AmbientWaterDripEntry> _ambientWaterDrips = new();
        private readonly List<AmbientButterflyEntry> _ambientButterflies = new();
        private readonly List<AmbientLightningEntry> _ambientLightnings = new();
        private readonly List<ForegroundFramePropEntry> _fgFrameProps = new();
        private Vector3 _arenaSunEuler = new Vector3(32f, -44f, 0f);

        private void ClearAmbientMotion()
        {
            _ambientScrollLayers.Clear();
            _ambientBirds.Clear();
            _ambientSways.Clear();
            _ambientRiftPulses.Clear();
            _ambientMeshWaves.Clear();
            _ambientFireflies.Clear();
            _ambientWaterDrips.Clear();
            _ambientButterflies.Clear();
            _ambientLightnings.Clear();
            _fgFrameProps.Clear();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (!_active || _mainCam == null || cam != _mainCam || _fgFrameProps.Count == 0) return;
            // Anchor foreground bokeh corner props strictly to the FIXED default wide camera pose & FOV
            // (adapting only to viewport aspect ratio), NEVER to dynamic skill/ultimate camera zoom or pan!
            // That way foreground vines/chains stay physically grounded in 3D space and naturally glide out
            // of frame during camera push-ins instead of creeping inward like a scaling overlay border.
            Vector3 defaultDir = _defaultCamLook - _defaultCamPos;
            Quaternion defaultRot = defaultDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(defaultDir.normalized, Vector3.up)
                : cam.transform.rotation;
            float aspect = cam.targetTexture != null && cam.targetTexture.height > 0
                ? (float)cam.targetTexture.width / cam.targetTexture.height
                : cam.aspect;
            float anchorFov = _defaultFov > 5f ? _defaultFov : cam.fieldOfView;
            UpdateForegroundFramePropAnchors(_defaultCamPos, defaultRot, anchorFov, aspect);
        }

        private sealed class VfxPulseLightEntry
        {
            public Light Light;
            public float PeakIntensity;
            public float Duration;
            public float Elapsed;
        }
        private readonly List<VfxPulseLightEntry> _vfxPulseLights = new();
        private Color _arenaAmbientSkyBase;
        private Color _arenaAmbientEqBase;
        private Color _arenaAmbientGndBase;
        private float _dimTarget;
        private float _dimCurrent;

        public Camera BattleCamera => _mainCam;
        public int ResolvedArenaId { get; private set; }
        public float CurrentArenaDimming => _dimCurrent;
        public float TargetArenaDimming => _dimTarget;

        /// <summary>
        /// Resolves the visual battle arena ID while preserving 100% original bgId mappings in scenes.json:
        /// <summary>
        /// Resolves the effective HD-2D arena ID:
        /// - Chapter 4 Four Dark Altars (#27-#30), Shadow General Somon (#23), and Final Boss Demon God Somon (#10)
        ///   on bg=6 automatically elevate into DarkDemonHall (arenaId=7), while Sanctuary Guardian (#24) stays in AncientTemple (6).
        /// - Chapter 1 Forest Guardian (#13) and Witch Boss (#16 / #25) on bg=1 automatically elevate into MistyForest (arenaId=8).
        /// </summary>
        public static int ResolveEffectiveArenaId(BattleSession session, int requestedBgId)
        {
            if (requestedBgId == 7 || requestedBgId == 8) return requestedBgId;
            if (session != null && session.Enemies != null)
            {
                if (requestedBgId == 6)
                {
                    for (int i = 0; i < session.Enemies.Count; i++)
                    {
                        int id = session.Enemies[i].ActorId;
                        if (id == 10 || id == 23 || (id >= 27 && id <= 30))
                            return 7;
                    }
                }
                else if (requestedBgId == 1)
                {
                    for (int i = 0; i < session.Enemies.Count; i++)
                    {
                        int id = session.Enemies[i].ActorId;
                        if (id == 13 || id == 16 || id == 25)
                            return 8;
                    }
                }
            }
            return requestedBgId;
        }

        public void OpenStage(ContentDatabase db, BattleSession session, int biomeMappicId, HD2DCameraRig exploreRig)
        {
            CloseStage();
            _session = session;

            _exploreCamRig = exploreRig;
            _mainCam = Camera.main;
            if (_mainCam != null)
            {
                _savedCamPos = _mainCam.transform.position;
                _savedCamRot = _mainCam.transform.rotation;
                _savedCamFov = _mainCam.fieldOfView;
            }
            if (_exploreCamRig != null) _exploreCamRig.enabled = false;

            _savedFog = RenderSettings.fog;
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbientSky = RenderSettings.ambientSkyColor;
            _savedAmbientEquator = RenderSettings.ambientEquatorColor;
            _savedAmbientGround = RenderSettings.ambientGroundColor;

            int effectiveArenaId = ResolveEffectiveArenaId(session, biomeMappicId);
            var cfg = db != null ? db.BattleConfig : null;
            var arenaTheme = ResolveArenaTheme(cfg, effectiveArenaId);
            ResolvedArenaId = arenaTheme != null && arenaTheme.Id > 0 ? arenaTheme.Id : effectiveArenaId;

            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            _arenaAmbientSkyBase = ToColor(arenaTheme.AmbientSky, new Color(0.58f, 0.62f, 0.84f));
            _arenaAmbientEqBase = ToColor(arenaTheme.AmbientEquator, new Color(0.88f, 0.70f, 0.56f));
            _arenaAmbientGndBase = ToColor(arenaTheme.AmbientGround, new Color(0.48f, 0.36f, 0.32f));
            RenderSettings.ambientSkyColor = _arenaAmbientSkyBase;
            RenderSettings.ambientEquatorColor = _arenaAmbientEqBase;
            RenderSettings.ambientGroundColor = _arenaAmbientGndBase;
            _dimTarget = 0f;
            _dimCurrent = 0f;
            _arenaSkyMat = null;
            _arenaPointLights.Clear();
            _arenaGodRayMats.Clear();
            ClearAmbientMotion();
            _vfxPulseLights.Clear();

            _stageRoot = new GameObject("HD2D_BattleArena_Stage");
            _stageRoot.transform.position = StageOrigin;

            PauseExplorationDirectionalLights();
            BuildArenaDiorama(_stageRoot.transform, arenaTheme, ResolvedArenaId);
            SpawnCombatants(db, session);
            AttachCombatantDirectionalShadows(ResolvedArenaId);
            BuildMagicFloorRings(_stageRoot.transform);

            Vector3 camOffset = cfg != null ? ToVec3(cfg.CameraDefaultPos, new Vector3(0.0f, 3.85f, -13.20f)) : new Vector3(0.0f, 3.85f, -13.20f);
            Vector3 lookOffset = cfg != null ? ToVec3(cfg.CameraDefaultLook, new Vector3(0.0f, 0.72f, 0.35f)) : new Vector3(0.0f, 0.72f, 0.35f);
            _defaultFov = cfg != null && cfg.CameraDefaultFov > 5f ? cfg.CameraDefaultFov : 28.0f;
            _skillFov = cfg != null && cfg.CameraSkillFov > 5f ? cfg.CameraSkillFov : 27.5f;
            _critFov = cfg != null && cfg.CameraCritFov > 5f ? cfg.CameraCritFov : 27.0f;

            _defaultCamPos = StageOrigin + camOffset;
            _defaultCamLook = StageOrigin + lookOffset;
            _camBasePos = _defaultCamPos;
            _camBaseLook = _defaultCamLook;
            _cameraShake.Reset();
            ResetCameraToWide();

            if (_mainCam != null)
            {
                // Subtle establishing push-in from +1.6 deg wider FOV during the 0.38s encounter reveal
                _mainCam.transform.position = _defaultCamPos + new Vector3(0f, 0.24f, -0.55f);
                _mainCam.transform.LookAt(_defaultCamLook);
                _mainCam.fieldOfView = _camDesiredFov + 1.6f;
                Vector3 defDir = _defaultCamLook - _defaultCamPos;
                Quaternion defRot = defDir.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(defDir.normalized, Vector3.up)
                    : _mainCam.transform.rotation;
                UpdateForegroundFramePropAnchors(_defaultCamPos, defRot, _defaultFov, _mainCam.aspect);
            }

            _savedSpriteDirectTint = Shader.GetGlobalVector(NeoPixelSpriteLightScope.DirectTintId);
            _savedSpriteIndirectTint = Shader.GetGlobalVector(NeoPixelSpriteLightScope.IndirectTintId);
            _savedRealTimeShadowInt = Shader.GetGlobalFloat(NeoPixelSpriteLightScope.RealTimeShadowId);
            _hasSavedSpriteGlobals = true;

            AcquireAndConfigureBattleDof();
            ApplyHD2DArenaAtmosphere(ResolvedArenaId);
            _active = true;
        }

        public void CloseStage()
        {
            _active = false;
            _session = null;
            RestoreExplorationDof();
            if (_hasSavedSpriteGlobals)
            {
                Shader.SetGlobalVector(NeoPixelSpriteLightScope.DirectTintId, _savedSpriteDirectTint);
                Shader.SetGlobalVector(NeoPixelSpriteLightScope.IndirectTintId, _savedSpriteIndirectTint);
                Shader.SetGlobalFloat(NeoPixelSpriteLightScope.RealTimeShadowId, _savedRealTimeShadowInt);
                _hasSavedSpriteGlobals = false;
            }
            ClearBattleStageShaderGlobals();
            RestoreExplorationDirectionalLights();
            if (_stageRoot != null)
            {
                RenderSettings.fog = _savedFog;
                RenderSettings.ambientMode = _savedAmbientMode;
                RenderSettings.ambientSkyColor = _savedAmbientSky;
                RenderSettings.ambientEquatorColor = _savedAmbientEquator;
                RenderSettings.ambientGroundColor = _savedAmbientGround;
                Destroy(_stageRoot);
                _stageRoot = null;
            }
            _arenaSkyMat = null;
            _arenaPointLights.Clear();
            _arenaGodRayMats.Clear();
            ClearAmbientMotion();
            _vfxPulseLights.Clear();
            HeroViews.Clear();
            EnemyViews.Clear();
            _activeHeroIdx = -1;
            _targetEnemyIdx = -1;
            if (_mainCam != null && _exploreCamRig != null)
            {
                _mainCam.transform.position = _savedCamPos;
                _mainCam.transform.rotation = _savedCamRot;
                _mainCam.fieldOfView = _savedCamFov;
                _exploreCamRig.enabled = true;
                _exploreCamRig.SnapToTarget();
            }
        }

        private void PauseExplorationDirectionalLights()
        {
            _pausedDirLights.Clear();
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].enabled && lights[i].type == LightType.Directional)
                {
                    lights[i].enabled = false;
                    _pausedDirLights.Add(lights[i]);
                }
            }
        }

        private void RestoreExplorationDirectionalLights()
        {
            for (int i = 0; i < _pausedDirLights.Count; i++)
            {
                if (_pausedDirLights[i] != null) _pausedDirLights[i].enabled = true;
            }
            _pausedDirLights.Clear();
        }

        private void AcquireAndConfigureBattleDof()
        {
            _hasSavedDof = false;
            _globalDof = null;
            _hasSavedSplitToning = false;
            _globalSplitToning = null;
            _hasSavedColorAdj = false;
            _globalColorAdj = null;
            _hasSavedBloom = false;
            _globalBloom = null;
            _hasSavedVignette = false;
            _globalVignette = null;
            _hasSavedChromatic = false;
            _globalChromatic = null;
            _postFxPulseDuration = 0f;
            _postFxPulseElapsed = 0f;
            _dynamicVfxLights[0].Active = false;
            _dynamicVfxLights[1].Active = false;
            var volumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                var v = volumes[i];
                if (v == null || !v.isGlobal || v.sharedProfile == null) continue;
                if (!_hasSavedDof && v.sharedProfile.TryGet(out DepthOfField dof))
                {
                    _globalDof = dof;
                    _savedDofActive = dof.active;
                    _savedDofMode = dof.mode.value;
                    _savedDofFocus = dof.focusDistance.value;
                    _savedDofFocal = dof.focalLength.value;
                    _savedDofAperture = dof.aperture.value;
                    _hasSavedDof = true;

                    // Focus dead-on the combat lane (~13.8m) so Layer 0 foreground frames (~7.4m) & Layer 4 sky (~27m) receive velvety Octopath Bokeh while fighters stay razor-sharp!
                    dof.active = true;
                    dof.mode.Override(DepthOfFieldMode.Bokeh);
                    dof.focusDistance.Override(Vector3.Distance(_defaultCamPos, StageOrigin + new Vector3(0f, 0.55f, 0.0f)));
                    dof.focalLength.Override(40f);
                    dof.aperture.Override(7.4f);
                }
                if (!_hasSavedSplitToning && v.sharedProfile.TryGet(out SplitToning st))
                {
                    _globalSplitToning = st;
                    _savedSplitShadows = st.shadows.value;
                    _savedSplitHighlights = st.highlights.value;
                    _savedSplitBalance = st.balance.value;
                    _hasSavedSplitToning = true;
                }
                if (!_hasSavedColorAdj && v.sharedProfile.TryGet(out ColorAdjustments ca))
                {
                    _globalColorAdj = ca;
                    _savedExposure = ca.postExposure.value;
                    _savedContrast = ca.contrast.value;
                    _savedSaturation = ca.saturation.value;
                    _hasSavedColorAdj = true;
                }
                if (!_hasSavedBloom && v.sharedProfile.TryGet(out Bloom bl))
                {
                    _globalBloom = bl;
                    _savedBloomActive = bl.active;
                    _savedBloomThreshold = bl.threshold.value;
                    _savedBloomIntensity = bl.intensity.value;
                    _savedBloomScatter = bl.scatter.value;
                    _savedBloomTint = bl.tint.value;
                    _hasSavedBloom = true;
                }
                if (!_hasSavedVignette && v.sharedProfile.TryGet(out Vignette vig))
                {
                    _globalVignette = vig;
                    _savedVigActive = vig.active;
                    _savedVigIntensity = vig.intensity.value;
                    _savedVigColor = vig.color.value;
                    _savedVigSmoothness = vig.smoothness.value;
                    _hasSavedVignette = true;
                }
                if (!_hasSavedChromatic && v.sharedProfile.TryGet(out ChromaticAberration ca2))
                {
                    _globalChromatic = ca2;
                    _savedChromaticActive = ca2.active;
                    _savedChromaticIntensity = ca2.intensity.value;
                    _hasSavedChromatic = true;
                }
                if (_hasSavedDof && _hasSavedSplitToning && _hasSavedColorAdj && _hasSavedBloom && _hasSavedVignette && _hasSavedChromatic) return;
            }
        }

        private static void ClearBattleStageShaderGlobals()
        {
            Shader.SetGlobalFloat(BattleStageFxEnabledId, 0f);
            Shader.SetGlobalVector(BattleSpriteRimColorId, Vector4.zero);
            Shader.SetGlobalFloat(BattleSpriteRimBoostId, 0f);
            Shader.SetGlobalVector(BattleHorizonHazeColorId, Vector4.zero);
            Shader.SetGlobalVector(BattleGoboParamsId, Vector4.zero);
            Shader.SetGlobalVector(BattleGoboAccentColorId, Vector4.zero);
            Shader.SetGlobalVector(BattleVfxLight0PosId, Vector4.zero);
            Shader.SetGlobalVector(BattleVfxLight0ColorId, Vector4.zero);
            Shader.SetGlobalVector(BattleVfxLight1PosId, Vector4.zero);
            Shader.SetGlobalVector(BattleVfxLight1ColorId, Vector4.zero);
        }

        private void ApplyHD2DArenaAtmosphere(int arenaId)
        {
            // Per-biome Convallaria-grade Cinema Lighting Director:
            // Trilight Ambient + Sprite Direct/Indirect Decoupling + SplitToning + ColorAdj + Bloom + Vignette
            // + Stage Pool of Light + World-Space Gobo Projection + Horizon Depth Veil + Arena Rim Fusion
            Color sky, eq, gnd;
            Vector4 directTint, indirectTint;
            Color splitSh, splitHi;
            float splitBal, exp, con, sat, shadowInt;
            float bloomThresh, bloomInt, bloomScat;
            Color bloomTint;
            float vigInt, vigSmooth;
            Color vigColor;
            Vector4 poolCenterRad, poolParams, goboParams, hazeParams;
            Color goboAccent, hazeColor, spriteRimColor;
            float spriteRimBoost;

            switch (arenaId)
            {
                case 1: // MeadowField — golden-afternoon pastoral chiaroscuro: lush cool oak shade left, radiant golden clearing right!
                    sky = new Color(0.28f, 0.46f, 0.78f);
                    eq = new Color(0.42f, 0.48f, 0.52f);
                    gnd = new Color(0.14f, 0.18f, 0.16f);
                    directTint = new Vector4(1.58f, 1.48f, 1.34f, 0.92f);
                    indirectTint = new Vector4(0.60f, 0.70f, 0.82f, 0.90f);
                    splitSh = new Color(0.20f, 0.48f, 0.94f, 1f);
                    splitHi = new Color(1.00f, 0.82f, 0.52f, 1f);
                    splitBal = 16f;
                    exp = 0.04f; con = 10f; sat = 8f; shadowInt = 0.88f;
                    bloomThresh = 1.02f; bloomInt = 0.34f; bloomScat = 0.62f; bloomTint = new Color(1.00f, 0.94f, 0.78f, 1f);
                    vigInt = 0.19f; vigSmooth = 0.44f; vigColor = new Color(0.07f, 0.15f, 0.22f, 1f);
                    poolCenterRad = new Vector4(0.85f, 0.05f, 5.7f, 3.6f);
                    poolParams = new Vector4(0.34f, 0.64f, -1.15f, 0.34f);
                    goboParams = new Vector4(1f, 0.90f, 0.52f, 0f);
                    goboAccent = Color.clear;
                    hazeColor = new Color(0.76f, 0.88f, 0.92f, 0.32f);
                    hazeParams = new Vector4(3.0f, 8.8f, 3.4f, 1f);
                    spriteRimColor = new Color(1.00f, 0.88f, 0.56f, 0.88f);
                    spriteRimBoost = 0.26f;
                    break;
                case 2: // CavernDepths — dramatic overhead cerulean fissure spotlight x pulsing sapphire crystals x warm adventurer torch!
                    sky = new Color(0.13f, 0.24f, 0.48f);
                    eq = new Color(0.20f, 0.30f, 0.52f);
                    gnd = new Color(0.06f, 0.08f, 0.20f);
                    directTint = new Vector4(1.68f, 1.56f, 1.44f, 0.90f);
                    indirectTint = new Vector4(0.62f, 0.78f, 1.08f, 0.88f);
                    splitSh = new Color(0.20f, 0.38f, 0.86f, 1f);
                    splitHi = new Color(1.00f, 0.74f, 0.40f, 1f);
                    splitBal = 6f;
                    exp = 0.12f; con = 13f; sat = 8f; shadowInt = 0.90f;
                    bloomThresh = 0.94f; bloomInt = 0.44f; bloomScat = 0.66f; bloomTint = new Color(0.76f, 0.92f, 1.00f, 1f);
                    vigInt = 0.34f; vigSmooth = 0.46f; vigColor = new Color(0.04f, 0.08f, 0.22f, 1f);
                    poolCenterRad = new Vector4(-0.40f, 0.28f, 5.2f, 3.1f);
                    poolParams = new Vector4(0.28f, 0.48f, -0.90f, 0.46f);
                    goboParams = new Vector4(3f, 0.84f, 0.70f, 0f);
                    goboAccent = Color.clear;
                    hazeColor = new Color(0.14f, 0.36f, 0.56f, 0.44f);
                    hazeParams = new Vector4(2.8f, 7.8f, 3.6f, 1f);
                    spriteRimColor = new Color(0.46f, 0.88f, 1.00f, 0.92f);
                    spriteRimBoost = 0.34f;
                    break;
                case 6: // AncientTemple — monumental cathedral sunbeams x slanted colonnade pillar shadows x polished marble sheen!
                    sky = new Color(0.25f, 0.43f, 0.82f);
                    eq = new Color(0.38f, 0.42f, 0.58f);
                    gnd = new Color(0.13f, 0.16f, 0.30f);
                    directTint = new Vector4(1.56f, 1.48f, 1.34f, 0.92f);
                    indirectTint = new Vector4(0.60f, 0.70f, 0.86f, 0.90f);
                    splitSh = new Color(0.18f, 0.44f, 0.98f, 1f);
                    splitHi = new Color(1.00f, 0.82f, 0.50f, 1f);
                    splitBal = 12f;
                    exp = 0.00f; con = 11f; sat = 7f; shadowInt = 0.88f;
                    bloomThresh = 1.02f; bloomInt = 0.34f; bloomScat = 0.64f; bloomTint = new Color(1.00f, 0.94f, 0.78f, 1f);
                    vigInt = 0.18f; vigSmooth = 0.42f; vigColor = new Color(0.08f, 0.14f, 0.30f, 1f);
                    poolCenterRad = new Vector4(-0.15f, 0.12f, 6.2f, 3.6f);
                    poolParams = new Vector4(0.22f, 0.60f, -1.05f, 0.34f);
                    goboParams = new Vector4(5f, 0.88f, 0.20f, 0f);
                    goboAccent = Color.clear;
                    hazeColor = new Color(0.84f, 0.90f, 0.98f, 0.36f);
                    hazeParams = new Vector4(2.9f, 8.4f, 3.4f, 1f);
                    spriteRimColor = new Color(1.00f, 0.92f, 0.66f, 0.88f);
                    spriteRimBoost = 0.28f;
                    break;
                case 7: // DarkDemonHall — apocalyptic eclipse obsidian sanctuary x crisp readable heroes & vivid crimson-violet rim!
                    sky = new Color(0.19f, 0.09f, 0.34f);
                    eq = new Color(0.28f, 0.13f, 0.32f);
                    gnd = new Color(0.09f, 0.04f, 0.16f);
                    directTint = new Vector4(1.86f, 1.56f, 1.50f, 0.92f);
                    indirectTint = new Vector4(0.76f, 0.62f, 0.96f, 0.88f);
                    splitSh = new Color(0.28f, 0.14f, 0.52f, 1f);
                    splitHi = new Color(1.00f, 0.88f, 0.86f, 1f);
                    splitBal = -4f;
                    exp = 0.12f; con = 13f; sat = 4f; shadowInt = 0.88f;
                    bloomThresh = 0.96f; bloomInt = 0.42f; bloomScat = 0.66f; bloomTint = new Color(1.00f, 0.78f, 0.88f, 1f);
                    vigInt = 0.34f; vigSmooth = 0.48f; vigColor = new Color(0.14f, 0.03f, 0.16f, 1f);
                    poolCenterRad = new Vector4(-0.15f, 0.12f, 5.6f, 3.3f);
                    poolParams = new Vector4(0.34f, 0.48f, -0.95f, 0.48f);
                    goboParams = new Vector4(6f, 0.88f, 0.85f, 0f);
                    goboAccent = new Color(0.96f, 0.18f, 0.34f, 0.18f);
                    hazeColor = new Color(0.46f, 0.12f, 0.36f, 0.44f);
                    hazeParams = new Vector4(2.7f, 7.8f, 3.4f, 1f);
                    spriteRimColor = new Color(1.00f, 0.36f, 0.62f, 0.96f);
                    spriteRimBoost = 0.48f;
                    break;
                case 8: // MistyForest — Princess-Mononoke luminous moonlit teal canopy dapples x warm amber spirit lantern contrast!
                    sky = new Color(0.14f, 0.28f, 0.36f);
                    eq = new Color(0.22f, 0.36f, 0.42f);
                    gnd = new Color(0.09f, 0.17f, 0.21f);
                    directTint = new Vector4(1.60f, 1.78f, 1.84f, 0.92f);
                    indirectTint = new Vector4(0.60f, 0.82f, 0.90f, 0.90f);
                    splitSh = new Color(0.12f, 0.32f, 0.48f, 1f);
                    splitHi = new Color(1.00f, 0.90f, 0.62f, 1f);
                    splitBal = 6f;
                    exp = 0.14f; con = 11f; sat = 7f; shadowInt = 0.86f;
                    bloomThresh = 0.94f; bloomInt = 0.40f; bloomScat = 0.66f; bloomTint = new Color(0.92f, 0.98f, 0.90f, 1f);
                    vigInt = 0.26f; vigSmooth = 0.46f; vigColor = new Color(0.03f, 0.10f, 0.16f, 1f);
                    poolCenterRad = new Vector4(-0.15f, 0.28f, 6.0f, 3.7f);
                    poolParams = new Vector4(0.32f, 0.62f, -1.05f, 0.32f);
                    goboParams = new Vector4(2f, 0.82f, 0.55f, 0f);
                    goboAccent = Color.clear;
                    hazeColor = new Color(0.26f, 0.56f, 0.58f, 0.42f);
                    hazeParams = new Vector4(2.7f, 8.2f, 3.2f, 1f);
                    spriteRimColor = new Color(0.58f, 0.96f, 1.00f, 0.92f);
                    spriteRimBoost = 0.34f;
                    break;
                default: // CastleCourtyard — 19° golden-hour sunset raking light x roaring braziers x clean hero colors + gold sunset rim!
                    sky = new Color(0.18f, 0.18f, 0.44f);
                    eq = new Color(0.30f, 0.26f, 0.46f);
                    gnd = new Color(0.10f, 0.08f, 0.22f);
                    directTint = new Vector4(1.82f, 1.56f, 1.28f, 0.92f);
                    indirectTint = new Vector4(0.66f, 0.68f, 0.92f, 0.88f);
                    splitSh = new Color(0.28f, 0.34f, 0.82f, 1f);
                    splitHi = new Color(1.00f, 0.86f, 0.68f, 1f);
                    splitBal = -2f;
                    exp = 0.07f; con = 12f; sat = 5f; shadowInt = 0.88f;
                    bloomThresh = 0.98f; bloomInt = 0.38f; bloomScat = 0.64f; bloomTint = new Color(1.00f, 0.86f, 0.68f, 1f);
                    vigInt = 0.28f; vigSmooth = 0.44f; vigColor = new Color(0.10f, 0.06f, 0.20f, 1f);
                    poolCenterRad = new Vector4(0.0f, 0.05f, 6.0f, 3.4f);
                    poolParams = new Vector4(0.22f, 0.56f, -1.00f, 0.42f);
                    goboParams = new Vector4(4f, 0.80f, 0.25f, 0f);
                    goboAccent = Color.clear;
                    hazeColor = new Color(0.90f, 0.56f, 0.38f, 0.34f);
                    hazeParams = new Vector4(2.9f, 8.6f, 3.4f, 1f);
                    spriteRimColor = new Color(1.00f, 0.76f, 0.34f, 0.94f);
                    spriteRimBoost = 0.38f;
                    break;
            }

            _arenaAmbientSkyBase = sky;
            _arenaAmbientEqBase = eq;
            _arenaAmbientGndBase = gnd;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = eq;
            RenderSettings.ambientGroundColor = gnd;

            Shader.SetGlobalVector(NeoPixelSpriteLightScope.DirectTintId, directTint);
            Shader.SetGlobalVector(NeoPixelSpriteLightScope.IndirectTintId, indirectTint);
            Shader.SetGlobalFloat(NeoPixelSpriteLightScope.RealTimeShadowId, shadowInt);

            _arenaHorizonHazeParamsBase = hazeParams;
            _arenaHorizonHazeColorBase = hazeColor;
            _arenaSpriteRimColorBase = spriteRimColor;
            _arenaSpriteRimBoostBase = spriteRimBoost;
            _arenaVigBaseColor = vigColor;
            _bossPhaseLevel = 1;
            _bossPhaseBlendCur = 0f;
            _bossPhaseBlendTarget = 0f;

            Shader.SetGlobalFloat(BattleStageFxEnabledId, 1f);
            Shader.SetGlobalVector(BattleStageOriginId, new Vector4(StageOrigin.x, StageOrigin.y, StageOrigin.z, 1f));
            Shader.SetGlobalVector(BattlePoolCenterRadiusId, poolCenterRad);
            Shader.SetGlobalVector(BattlePoolParamsId, poolParams);
            Shader.SetGlobalVector(BattleGoboParamsId, goboParams);
            Shader.SetGlobalVector(BattleGoboAccentColorId, goboAccent);
            Shader.SetGlobalVector(BattleHorizonHazeColorId, hazeColor);
            Shader.SetGlobalVector(BattleHorizonHazeParamsId, hazeParams);
            Shader.SetGlobalVector(BattleSpriteRimColorId, spriteRimColor);
            Shader.SetGlobalFloat(BattleSpriteRimBoostId, spriteRimBoost);

            if (_hasSavedSplitToning && _globalSplitToning != null)
            {
                _globalSplitToning.shadows.Override(splitSh);
                _globalSplitToning.highlights.Override(splitHi);
                _globalSplitToning.balance.Override(splitBal);
            }
            if (_hasSavedColorAdj && _globalColorAdj != null)
            {
                _globalColorAdj.postExposure.Override(exp);
                _globalColorAdj.contrast.Override(con);
                _globalColorAdj.saturation.Override(sat);
            }
            if (_hasSavedBloom && _globalBloom != null)
            {
                _arenaBloomBaseIntensity = bloomInt;
                _arenaBloomBaseScatter = bloomScat;
                _globalBloom.active = true;
                _globalBloom.threshold.Override(bloomThresh);
                _globalBloom.intensity.Override(bloomInt);
                _globalBloom.scatter.Override(bloomScat);
                _globalBloom.tint.Override(bloomTint);
            }
            if (_hasSavedVignette && _globalVignette != null)
            {
                _arenaVigBaseIntensity = vigInt;
                _globalVignette.active = vigInt > 0.01f;
                _globalVignette.intensity.Override(vigInt);
                _globalVignette.color.Override(vigColor);
                _globalVignette.smoothness.Override(vigSmooth);
            }
            if (_hasSavedChromatic && _globalChromatic != null)
            {
                _globalChromatic.active = false;
                _globalChromatic.intensity.Override(0f);
            }
        }

        private void RestoreExplorationDof()
        {
            if (_hasSavedDof && _globalDof != null)
            {
                _globalDof.active = _savedDofActive;
                _globalDof.mode.Override(_savedDofMode);
                _globalDof.focusDistance.Override(_savedDofFocus);
                _globalDof.focalLength.Override(_savedDofFocal);
                _globalDof.aperture.Override(_savedDofAperture);
            }
            _hasSavedDof = false;
            _globalDof = null;

            if (_hasSavedSplitToning && _globalSplitToning != null)
            {
                _globalSplitToning.shadows.Override(_savedSplitShadows);
                _globalSplitToning.highlights.Override(_savedSplitHighlights);
                _globalSplitToning.balance.Override(_savedSplitBalance);
            }
            _hasSavedSplitToning = false;
            _globalSplitToning = null;

            if (_hasSavedColorAdj && _globalColorAdj != null)
            {
                _globalColorAdj.postExposure.Override(_savedExposure);
                _globalColorAdj.contrast.Override(_savedContrast);
                _globalColorAdj.saturation.Override(_savedSaturation);
            }
            _hasSavedColorAdj = false;
            _globalColorAdj = null;

            if (_hasSavedBloom && _globalBloom != null)
            {
                _globalBloom.active = _savedBloomActive;
                _globalBloom.threshold.Override(_savedBloomThreshold);
                _globalBloom.intensity.Override(_savedBloomIntensity);
                _globalBloom.scatter.Override(_savedBloomScatter);
                _globalBloom.tint.Override(_savedBloomTint);
            }
            _hasSavedBloom = false;
            _globalBloom = null;

            if (_hasSavedVignette && _globalVignette != null)
            {
                _globalVignette.active = _savedVigActive;
                _globalVignette.intensity.Override(_savedVigIntensity);
                _globalVignette.color.Override(_savedVigColor);
                _globalVignette.smoothness.Override(_savedVigSmoothness);
            }
            _hasSavedVignette = false;
            _globalVignette = null;

            if (_hasSavedChromatic && _globalChromatic != null)
            {
                _globalChromatic.active = _savedChromaticActive;
                _globalChromatic.intensity.Override(_savedChromaticIntensity);
            }
            _hasSavedChromatic = false;
            _globalChromatic = null;
            _postFxPulseDuration = 0f;
            _dynamicVfxLights[0].Active = false;
            _dynamicVfxLights[1].Active = false;
        }

        private float _targetRingBaseSize = 2.05f;
        private int _targetEnemyIdx = -1;
        private int _activeHeroIdx = -1;

        public void SetTargetHighlight(int enemyIndex)
        {
            _targetEnemyIdx = enemyIndex;
            if (_targetRing == null) return;
            if (enemyIndex >= 0 && enemyIndex < EnemyViews.Count && EnemyViews[enemyIndex].gameObject.activeSelf)
            {
                var ev = EnemyViews[enemyIndex];
                _targetRing.SetActive(true);
                _targetRing.transform.position = new Vector3(
                    ev.HomePosition.x + ev.VisualFootOffsetX,
                    ev.HomePosition.y + 0.045f,
                    ev.HomePosition.z);
                _targetRingBaseSize = Mathf.Clamp(ev.BillboardWidth * 1.24f, 1.10f, 1.85f);
            }
            else
            {
                _targetRing.SetActive(false);
            }
        }

        public void SetActiveHeroHighlight(int heroIndex)
        {
            _activeHeroIdx = heroIndex;
            for (int i = 0; i < HeroViews.Count; i++)
            {
                HeroViews[i].SetActiveTurn(i == heroIndex);
            }
            if (_activeHeroRing == null) return;
            if (heroIndex >= 0 && heroIndex < HeroViews.Count)
            {
                var hv = HeroViews[heroIndex];
                _activeHeroRing.SetActive(true);
                _activeHeroRing.transform.position = new Vector3(
                    hv.transform.position.x + hv.VisualFootOffsetX,
                    hv.HomePosition.y + 0.045f,
                    hv.HomePosition.z);
            }
            else
            {
                _activeHeroRing.SetActive(false);
            }
        }

        public void FocusCameraOnAction(Vector3 attackerPos, Vector3 targetPos, bool isCrit)
        {
            float midX = Mathf.Lerp(attackerPos.x, targetPos.x, 0.65f);
            float biasX = Mathf.Clamp((midX - StageOrigin.x) * (isCrit ? 0.14f : 0.09f), -0.42f, 0.42f);
            float pushZ = isCrit ? 0.36f : 0.20f;
            float dropY = isCrit ? -0.07f : -0.04f;
            _camDesiredPos = _defaultCamPos + new Vector3(biasX * 0.50f, dropY, pushZ);
            _camDesiredLook = _defaultCamLook + new Vector3(biasX, isCrit ? 0.08f : 0.04f, 0f);
            _camDesiredFov = isCrit
                ? Mathf.Max(25.2f, _defaultFov - 1.5f)
                : Mathf.Max(26.0f, _defaultFov - 0.9f);
        }

        /// <summary>
        /// FF × Octopath HD-2D Wide-Spectacle Skill Framing:
        /// Large spells (Meteor, Triple Thunder) & Ultimates (Dark Singularity, Rainbow Nova) pull slightly
        /// WIDER (+FOV, negative pushZ) instead of zooming in so 100% of towering VFX, sky descents,
        /// orbiting 3D gems, all 4 heroes, and all enemies stay completely unclipped inside the 16:9 frame!
        /// </summary>
        public void FocusCameraOnSkillImpact(Vector3 focusWorldPos, bool isAoe, bool isUltimate)
        {
            if (isUltimate || isAoe)
            {
                float biasX = Mathf.Clamp((focusWorldPos.x - StageOrigin.x) * 0.06f, -0.22f, 0.22f);
                float pullBackZ = isUltimate ? -0.36f : -0.24f;
                float liftLookY = isUltimate ? 0.24f : 0.16f;
                _camDesiredPos = _defaultCamPos + new Vector3(biasX * 0.45f, 0.06f, pullBackZ);
                _camDesiredLook = _defaultCamLook + new Vector3(biasX, liftLookY, 0f);
                _camDesiredFov = _defaultFov + (isUltimate ? 1.8f : 1.1f);
                return;
            }

            // Single-target Tier 1-3 magic: hold wide neutral framing so neither target VFX nor far-right heroes clip!
            float targetBiasX = Mathf.Clamp((focusWorldPos.x - StageOrigin.x) * 0.07f, -0.26f, 0.26f);
            _camDesiredPos = _defaultCamPos + new Vector3(targetBiasX * 0.45f, 0.02f, -0.10f);
            _camDesiredLook = _defaultCamLook + new Vector3(targetBiasX, 0.10f, 0f);
            _camDesiredFov = _defaultFov + 0.5f;
        }

        /// <summary>
        /// Support & Holy Revive Framing: gentle hero-side framing keeping all 4 party members cleanly in frame.
        /// </summary>
        public void FocusCameraOnSupport(Vector3 targetWorldPos, bool isRevive)
        {
            float biasX = Mathf.Clamp((targetWorldPos.x - StageOrigin.x) * (isRevive ? 0.12f : 0.08f), -0.24f, 0.36f);
            float pushZ = isRevive ? -0.06f : 0.08f;
            float lookLiftY = isRevive ? 0.16f : 0.06f;
            _camDesiredPos = _defaultCamPos + new Vector3(biasX * 0.50f, 0.02f, pushZ);
            _camDesiredLook = _defaultCamLook + new Vector3(biasX, lookLiftY, 0f);
            _camDesiredFov = isRevive ? (_defaultFov + 0.6f) : Mathf.Max(26.4f, _defaultFov - 0.6f);
        }

        /// <summary>
        /// Wide Cinematic Ultimate Chant Framing: stays wide (+0.9° FOV) with subtle heroic tilt toward the
        /// caster so both the casting hero + magic circle AND the target arena remain fully visible with zero jump.
        /// </summary>
        public void FocusCameraOnUltimate(Vector3 focusWorldPos)
        {
            Vector3 bias = new Vector3(Mathf.Clamp((focusWorldPos.x - StageOrigin.x) * 0.08f, -0.26f, 0.26f), 0.14f, 0f);
            _camDesiredPos = _defaultCamPos + new Vector3(bias.x * 0.48f, 0.03f, -0.18f);
            _camDesiredLook = _defaultCamLook + bias;
            _camDesiredFov = _defaultFov + 0.9f;
        }

        /// <summary>
        /// Smoothly dims battlefield lighting (0 = normal sunlit twilight, 0.72 = dramatic Octopath Ultimate spotlight).
        /// </summary>
        public void SetArenaDimming(float dimAmount)
        {
            _dimTarget = Mathf.Clamp(dimAmount, 0f, 0.82f);
        }

        /// <summary>
        /// Issue #51 Boss Intro Showcase Framing: dramatic low-angle push-in placing the Boss majestically on
        /// the left golden third while keeping full vertical silhouette + right-side breathing room for the title plate.
        /// </summary>
        public void FocusCameraOnBossIntro(Vector3 bossCenterWorldPos, float bossHeight, bool revealCloseup = false)
        {
            _portraitFraming = true;
            // Dramatic cinematic push-in framing the towering Boss on the left golden third
            // while keeping full soaring hair/cloak cleanly inside the velvet letterbox bars!
            bool isGiant = bossHeight >= 1.95f;
            float bossDx = bossCenterWorldPos.x - StageOrigin.x;
            float lookBiasX = Mathf.Clamp(bossDx * 0.62f + 0.88f, -2.05f, 0.30f);
            float lookY = Mathf.Clamp(bossCenterWorldPos.y - StageOrigin.y + (isGiant ? 0.24f : 0.10f), 0.72f, 1.65f);
            float pushZ = isGiant ? 1.75f : (bossHeight >= 1.75f ? 2.45f : 3.05f);
            _camDesiredPos = _defaultCamPos + new Vector3(bossDx * 0.46f + 0.30f, isGiant ? -0.42f : -0.78f, pushZ);
            _camDesiredLook = _defaultCamLook + new Vector3(lookBiasX, lookY - 0.68f, 0f);
            _camDesiredFov = Mathf.Max(isGiant ? 22.8f : 20.5f, _defaultFov - (isGiant ? 4.4f : 6.2f));
            if (revealCloseup)
            {
                // Keep the fighter at combat scale. Reframe around the boots
                // and shoulder line so the full seal fits below the cloak.
                _camDesiredPos += new Vector3(-0.30f, -0.26f, 0.75f);
                _camDesiredLook += new Vector3(-0.56f, -0.26f, 0f);
                _camDesiredFov *= 0.79f;
            }
        }

        /// <summary>
        /// Issue #51 Boss 50%/25% Phase Escalation Punch-In: snappy cinematic focus on the Boss power surge.
        /// </summary>
        public void FocusCameraOnBossPhaseShift(Vector3 bossCenterWorldPos)
        {
            float lookBiasX = Mathf.Clamp((bossCenterWorldPos.x - StageOrigin.x) * 0.34f, -1.15f, 0.40f);
            float centerRelY = bossCenterWorldPos.y - StageOrigin.y;
            float lookBiasY = Mathf.Clamp(0.14f + Mathf.Max(0f, centerRelY - 0.72f) * 0.55f, 0.14f, 0.44f);
            _camDesiredPos = _defaultCamPos + new Vector3(lookBiasX * 0.45f, -0.10f, 0.55f);
            _camDesiredLook = _defaultCamLook + new Vector3(lookBiasX, lookBiasY, 0f);
            _camDesiredFov = Mathf.Max(25.0f, _defaultFov - 1.9f);
        }

        // Keep the ambient simulation running. Limit the apparent size of
        // bright leaves and fireflies only for the witch's close-up, so a
        // random foreground mote cannot cover the dying flame.
        private List<(ParticleSystemRenderer particles, float cap)> _witchBackdrop;

        private void QuietWitchBackdrop(float seconds)
        {
            if (!_stageRoot) return;
            if (_witchBackdrop == null)
            {
                _witchBackdrop = new List<(ParticleSystemRenderer, float)>(2);
                foreach (var name in new[] { "MistyForestFireflies", "MistyForestDriftingLeaves" })
                {
                    var layer = _stageRoot.transform.Find(name);
                    if (layer && layer.TryGetComponent(out ParticleSystemRenderer particles))
                        _witchBackdrop.Add((particles, particles.maxParticleSize));
                }
            }
            float close = Mathf.SmoothStep(0,1,Mathf.InverseLerp(0f,0.72f,seconds))
                * Mathf.SmoothStep(1,0,Mathf.InverseLerp(WitchFarewell.Duration-0.40f,WitchFarewell.Duration,seconds));
            float cap = Mathf.Lerp(0.062f,0.0016f,close);
            foreach (var layer in _witchBackdrop)
                if (layer.particles) layer.particles.maxParticleSize = Mathf.Min(layer.cap,cap);
        }

        internal void EndWitchDeparture()
        {
            if (_witchBackdrop != null)
            {
                foreach (var layer in _witchBackdrop)
                    if (layer.particles) layer.particles.maxParticleSize = layer.cap;
                _witchBackdrop = null;
            }
            SetArenaDimming(0f);
        }

        /// <summary>
        /// Hold the witch at combat scale as the moths fly into the forest.
        /// </summary>
        public void FollowWitchDeparture(Vector3 bossCenterWorldPos, float progress)
        {
            // Stay on the clasp while the wings open. Follow the first moth up after the flock separates.
            FocusCameraOnBossIntro(bossCenterWorldPos, 2f, revealCloseup: true);
            float seconds = progress * WitchFarewell.Duration;
            QuietWitchBackdrop(seconds);
            // Wait for the first downstroke, then crane towards the gap in the
            // canopy. Follow the climb, never the side-to-side wing strokes.
            float lift = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(WitchFarewell.LeadLift + 0.50f, WitchFarewell.Crest + 0.55f, seconds));
            // Pass the foreground willow on its right while the first wings
            // rise. Its tips leave the gap before the flame reaches the moth.
            float slide = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(WitchFarewell.LeadLift - 0.15f, WitchFarewell.Crest - 0.88f, seconds));
            // Keep the ground steady through the stepped fall. Following too
            // early pulls the still head back up between consecutive cels.
            // Ease in as her knees land, then lift with the wings.
            float dip = Mathf.SmoothStep(0,1,Mathf.InverseLerp(WitchFarewell.Kneel - 0.08f,2.42f,seconds))
                      * Mathf.SmoothStep(1,0,Mathf.InverseLerp(WitchFarewell.LeadLift - 0.36f,WitchFarewell.EndTime + 0.22f,seconds));
            // Settle the frame at the crest. Let the first slip and the catch
            // play against a steady branch before panning down to the embers.
            float follow = Mathf.InverseLerp(WitchFarewell.Slip,WitchFarewell.Duration - 0.18f,seconds);
            float fall = Mathf.SmoothStep(0f,1.02f,follow);
            float pan = 0.68f*WitchFarewell.Crossing(seconds);
            _camDesiredLook += new Vector3(-1.23f - 0.30f*slide + pan, 0.035f - dip*0.23f + 2.10f*lift - fall, 0);
            _camDesiredPos += new Vector3(-0.36f + 1.78f*slide, 0.22f*lift - 0.16f*fall, 0.08f);
            // Let the flock open the frame. Leave travel room for the
            // last wing instead of pushing in again during the fall.
            float open = Mathf.InverseLerp(WitchFarewell.Unseal - 0.04f,WitchFarewell.Unseal + 0.56f,seconds);
            _camDesiredFov *= Mathf.SmoothStep(0.94f,0.964f,open);
            float darkness = Mathf.SmoothStep(0.81f,0f,Mathf.InverseLerp(WitchFarewell.Slip,WitchFarewell.Duration - 0.04f,seconds));
            SetArenaDimming(darkness);
        }

        public void FocusCameraOnBossFinisher(Vector3 bossCenterWorldPos, bool witchPortrait = false)
        {
            if (witchPortrait)
            {
                FocusCameraOnBossIntro(bossCenterWorldPos, 2f);
                _camDesiredLook += new Vector3(-0.23f, 0.05f, 0f);
                _camDesiredFov -= 1.0f;
                return;
            }
            float lookBiasX = Mathf.Clamp((bossCenterWorldPos.x - StageOrigin.x) * 0.48f, -1.55f, 0.40f);
            float centerRelY = bossCenterWorldPos.y - StageOrigin.y;
            float lookBiasY = Mathf.Clamp(0.16f + Mathf.Max(0f, centerRelY - 0.72f) * 0.62f, 0.16f, 0.50f);
            _camDesiredPos = _defaultCamPos + new Vector3(lookBiasX * 0.52f, -0.12f, 0.90f);
            _camDesiredLook = _defaultCamLook + new Vector3(lookBiasX, lookBiasY, 0f);
            _camDesiredFov = Mathf.Max(24.0f, _defaultFov - 2.9f);
        }

        /// <summary>
        /// Issue #51 Persistent Boss Phase Atmosphere Escalation (Phase 2 @ 50% HP, Phase 3 @ 25% HP):
        /// Strictly modulates decoupled edge-rim color/boost, horizon haze, and theatrical vignette ONLY —
        /// NEVER stains character DirectTint/IndirectTint so hero & Boss front albedos remain 100% vivid!
        /// </summary>
        public void SetBossPhaseAtmosphere(int phaseLevel, Color rimShift, Color hazeShift)
        {
            _bossPhaseLevel = Mathf.Clamp(phaseLevel, 1, 3);
            _bossPhaseRimShift = rimShift;
            _bossPhaseHazeShift = hazeShift;
            _bossPhaseBlendTarget = _bossPhaseLevel >= 3 ? 1.0f : (_bossPhaseLevel == 2 ? 0.52f : 0f);
        }

        /// <summary>
        /// Restore the original arena light after the boss leaves.
        /// </summary>
        public void RestoreBossArenaLighting()
        {
            _bossPhaseBlendTarget = 0f;
        }

        public void ResetCameraToWide()
        {
            _portraitFraming = false;
            _camDesiredPos = _defaultCamPos;
            _camDesiredLook = _defaultCamLook;
            _camDesiredFov = _defaultFov;
        }

        public void TriggerCameraShake(float intensity, float duration = 0.10f)
        {
            _cameraShake.Shake(intensity, duration);
        }

        public void TriggerCameraImpact(Vector2 displacement, float duration, float hold = 0f)
        {
            _cameraShake.Impact(displacement, duration, hold);
        }

        /// <summary>
        /// NeoPixel dynamic spell/explosion point-light pulse: illuminates nearby pixel character normal maps
        /// and micro-relief battle flagstones in real time with the skill's element color!
        /// </summary>
        public void PulseVfxLight(Vector3 worldPos, Color color, float peakIntensity = 14f, float range = 7.5f, float duration = 0.55f)
        {
            if (!_active || _stageRoot == null) return;
            var go = new GameObject("NeoPixel_VfxPulseLight");
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.position = worldPos + new Vector3(0f, 0.55f, -0.65f);
            var lt = go.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = color;
            lt.range = Mathf.Max(3.5f, range);
            lt.intensity = peakIntensity * 0.45f;
            lt.shadows = LightShadows.None;
            _vfxPulseLights.Add(new VfxPulseLightEntry
            {
                Light = lt,
                PeakIntensity = Mathf.Max(1f, peakIntensity),
                Duration = Mathf.Max(0.16f, duration),
                Elapsed = 0f,
            });
        }

        /// <summary>
        /// Drives a real-time tracked VFX light slot (0 or 1) directly into _BattleVfxLight0/1 globals,
        /// bypassing URP's 4-additional-light per-object limit so spells, meteors, slashes, and orbiting gems
        /// authentically illuminate 3D flagstones, wet stone highlights, and character normal rims every frame!
        /// </summary>
        public void SetDynamicVfxLight(int slot, Vector3 worldPos, Color color, float intensity, float range = 10.5f, float ttlSeconds = 0.28f, bool localLight = false)
        {
            if (!_active || slot < 0 || slot >= _dynamicVfxLights.Length) return;
            if (intensity <= 0.01f)
            {
                _dynamicVfxLights[slot].Active = false;
                return;
            }
            _dynamicVfxLights[slot] = new DynamicVfxLightSlot
            {
                Active = true,
                WorldPos = worldPos,
                Color = color,
                Intensity = Mathf.Clamp(intensity, 0f, 32f),
                Range = Mathf.Max(localLight ? 0.12f : 3.2f, range),
                ExpireAt = Time.time + Mathf.Clamp(ttlSeconds, 0.08f, 1.5f),
            };
        }

        public void ClearDynamicVfxLight(int slot)
        {
            if (slot < 0 || slot >= _dynamicVfxLights.Length) return;
            _dynamicVfxLights[slot].Active = false;
        }

        /// <summary>
        /// Triggers a controlled FF/Octopath cinematic post-processing impact pulse (luminous Bloom swell,
        /// razor-subtle Chromatic Aberration lens shock, and theatrical Vignette framing) that decays smoothly to baseline.
        /// </summary>
        public void PulseCinematicPostFx(
            float bloomIntensityBoost = 0.14f,
            float bloomScatterBoost = 0.02f,
            float chromaticBoost = 0.10f,
            float vignetteBoost = 0.10f,
            float duration = 0.36f)
        {
            if (!_active) return;
            // Tight, crisp HDR bloom accent only — NEVER crank scatter into foggy vaseline blur!
            _postFxBloomBoost = Mathf.Max(_postFxBloomBoost * 0.35f, Mathf.Clamp(bloomIntensityBoost, 0f, 0.22f));
            _postFxScatterBoost = Mathf.Max(_postFxScatterBoost * 0.35f, Mathf.Clamp(bloomScatterBoost, 0f, 0.04f));
            _postFxChromaticBoost = Mathf.Max(_postFxChromaticBoost * 0.35f, Mathf.Clamp(chromaticBoost, 0f, 0.16f));
            _postFxVignetteBoost = Mathf.Max(_postFxVignetteBoost * 0.35f, Mathf.Clamp(vignetteBoost, 0f, 0.18f));
            _postFxPulseDuration = Mathf.Clamp(duration, 0.12f, 1.20f);
            _postFxPulseElapsed = 0f;
        }

        /// <summary>
        /// Drives directional chromatic edge-rim bounce on all nearby combatants (preserving character albedo!)
        /// when an elemental VFX explodes or blooms at worldPos.
        /// </summary>
        public void PulseVfxRimAround(Vector3 worldPos, Color rimCol, float radius = 4.2f, float duration = 0.55f, float peakStrength = 1.65f)
        {
            if (!_active || peakStrength <= 0.01f) return;
            float r = Mathf.Max(1.2f, radius);
            void ApplyToList(List<HD2DBattleActorView> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var v = list[i];
                    if (v == null || !v.gameObject.activeSelf) continue;
                    float dist = Vector3.Distance(v.CenterWorldPos, worldPos);
                    if (dist <= r)
                    {
                        float atten = Mathf.Clamp01(1f - (dist / r) * 0.65f);
                        v.PulseVfxRim(rimCol, duration, peakStrength * atten);
                    }
                }
            }
            ApplyToList(HeroViews);
            ApplyToList(EnemyViews);
        }

        private Coroutine _vfxDimCo;

        /// <summary>
        /// Smoothly engages Octopath-style arena spotlight dimming for a VFX burst and releases cleanly afterward.
        /// </summary>
        public void RequestVfxArenaDim(float dimAmount, float holdSeconds, float fadeSeconds = 0.25f)
        {
            if (!_active || dimAmount <= 0.02f) return;
            if (_vfxDimCo != null) StopCoroutine(_vfxDimCo);
            _vfxDimCo = StartCoroutine(VfxArenaDimRoutine(Mathf.Clamp(dimAmount, 0f, 0.78f), Mathf.Max(0.15f, holdSeconds)));
        }

        private IEnumerator VfxArenaDimRoutine(float dimAmount, float holdSeconds)
        {
            float prevTarget = _dimTarget;
            SetArenaDimming(Mathf.Max(prevTarget, dimAmount));
            yield return new WaitForSeconds(holdSeconds);
            SetArenaDimming(prevTarget);
            _vfxDimCo = null;
        }

        private Coroutine _skyFlashCo;

        /// <summary>
        /// Brief high-altitude directional & ambient illumination flash (lightning strike, mega-explosion, boss shatter).
        /// </summary>
        public void PulseSkyFlash(Color flashColor, float intensity, float duration = 0.14f)
        {
            if (!_active || intensity <= 0.05f) return;
            if (_skyFlashCo != null) StopCoroutine(_skyFlashCo);
            _skyFlashCo = StartCoroutine(SkyFlashRoutine(flashColor, Mathf.Clamp(intensity, 0.1f, 3.0f), Mathf.Clamp(duration, 0.06f, 0.45f)));
        }

        private IEnumerator SkyFlashRoutine(Color flashColor, float intensity, float duration)
        {
            // Keep sky/sun pulse subtle & cool-neutral so fire/meteor impacts NEVER wash the whole screen muddy yellow!
            Color safeCol = Color.Lerp(flashColor, Color.white, 0.72f);
            float cappedInt = Mathf.Clamp(intensity, 0.1f, 1.0f);
            float t = 0f;
            while (t < duration)
            {
                float u = Mathf.Clamp01(t / duration);
                float env = (1f - u) * (1f - u);
                if (_arenaSunLight != null)
                {
                    float baseInt = _arenaSunBaseIntensity * Mathf.Lerp(0.16f, 1f, 1f - _dimCurrent);
                    _arenaSunLight.intensity = baseInt + cappedInt * 0.75f * env;
                }
                if (_arenaSkyMat != null)
                {
                    Color baseCol = Color.Lerp(
                        new Color(_arenaSkyBaseColor.r * 0.14f, _arenaSkyBaseColor.g * 0.16f, _arenaSkyBaseColor.b * 0.28f, _arenaSkyBaseColor.a),
                        _arenaSkyBaseColor,
                        1f - _dimCurrent);
                    Color flashTint = Color.Lerp(baseCol, new Color(
                        Mathf.Clamp01(baseCol.r + safeCol.r * 0.22f),
                        Mathf.Clamp01(baseCol.g + safeCol.g * 0.22f),
                        Mathf.Clamp01(baseCol.b + safeCol.b * 0.24f),
                        baseCol.a), Mathf.Clamp01(env * cappedInt * 0.28f));
                    _arenaSkyMat.SetColor("_BaseColor", flashTint);
                }
                t += Time.deltaTime;
                yield return null;
            }
            // Restore clean lighting based on current dimming
            float k = 1f - _dimCurrent;
            if (_arenaSunLight != null) _arenaSunLight.intensity = _arenaSunBaseIntensity * Mathf.Lerp(0.16f, 1f, k);
            if (_arenaSkyMat != null)
            {
                Color skyDimmed = new Color(_arenaSkyBaseColor.r * 0.14f, _arenaSkyBaseColor.g * 0.16f, _arenaSkyBaseColor.b * 0.28f, _arenaSkyBaseColor.a);
                _arenaSkyMat.SetColor("_BaseColor", Color.Lerp(skyDimmed, _arenaSkyBaseColor, k));
            }
            _skyFlashCo = null;
        }

        public void SetAllAliveHeroesVictoryPose()
        {
            for (int i = 0; i < HeroViews.Count; i++)
            {
                var hv = HeroViews[i];
                if (hv != null)
                {
                    hv.SetGuardPoseHeld(false);
                    hv.SetBattlePose(HeroBattlePose.Victory);
                }
            }
        }

        private void LateUpdate()
        {
            if (!_active || _mainCam == null) return;

            float dt = Time.deltaTime;
            float camDt = Time.timeScale < 0.95f && HD2DBossCinemaCatalog.HasAnyCinemaBoss(_session) ? Time.unscaledDeltaTime : dt;
            // Crisp theatrical HD-2D diorama camera easing (snappy impact arrival, zero sway; unscaled during 0.18x slow-mo!)
            float smoothPos = 1f - Mathf.Exp(-6.8f * camDt);
            _portraitCanopyLift = Mathf.Lerp(_portraitCanopyLift, _portraitFraming ? 0.42f : 0f, smoothPos);
            _camBasePos = Vector3.Lerp(_camBasePos, _camDesiredPos, smoothPos);
            _camBaseLook = Vector3.Lerp(_camBaseLook, _camDesiredLook, smoothPos);
            _mainCam.fieldOfView = Mathf.Lerp(_mainCam.fieldOfView, _camDesiredFov, smoothPos);

            // Issue #51 Boss Phase Atmosphere & Victory Sky-Clearing (strictly decoupled rim + haze + vignette!)
            bool bossAtmoDirty = false;
            if (Mathf.Abs(_bossPhaseBlendCur - _bossPhaseBlendTarget) > 0.002f)
            {
                _bossPhaseBlendCur = Mathf.Lerp(_bossPhaseBlendCur, _bossPhaseBlendTarget, 1f - Mathf.Exp(-3.4f * camDt));
                bossAtmoDirty = true;
            }
            if (bossAtmoDirty)
            {
                Color phaseRim = Color.Lerp(_arenaSpriteRimColorBase, _bossPhaseRimShift, _bossPhaseBlendCur * 0.62f);
                float finalRimBoost = _arenaSpriteRimBoostBase + _bossPhaseBlendCur * 0.16f;
                Shader.SetGlobalVector(BattleSpriteRimColorId, phaseRim);
                Shader.SetGlobalFloat(BattleSpriteRimBoostId, Mathf.Clamp(finalRimBoost, 0.18f, 0.62f));

                Color phaseHaze = Color.Lerp(_arenaHorizonHazeColorBase, _bossPhaseHazeShift, _bossPhaseBlendCur * 0.58f);
                Shader.SetGlobalVector(BattleHorizonHazeColorId, phaseHaze);

                if (_arenaSunLight != null && _dimCurrent < 0.05f)
                {
                    _arenaSunLight.intensity = _arenaSunBaseIntensity * (1f - _bossPhaseBlendCur * 0.08f);
                }
                if (_hasSavedVignette && _globalVignette != null && _postFxPulseDuration <= 0.001f)
                {
                    float vig = Mathf.Clamp(_arenaVigBaseIntensity + _bossPhaseBlendCur * 0.085f, 0.10f, 0.48f);
                    _globalVignette.active = vig > 0.01f;
                    _globalVignette.intensity.Override(vig);
                }
            }

            // Smooth Octopath-style Battlefield Spotlight Dimming (Ambient + Sun + Sky Backdrop + Point Lights)
            if (Mathf.Abs(_dimCurrent - _dimTarget) > 0.002f)
            {
                _dimCurrent = Mathf.Lerp(_dimCurrent, _dimTarget, 1f - Mathf.Exp(-8.5f * dt));
                float k = 1f - _dimCurrent;
                Color coolShadow = new Color(0.09f, 0.11f, 0.22f);
                RenderSettings.ambientSkyColor = Color.Lerp(coolShadow, _arenaAmbientSkyBase, k);
                RenderSettings.ambientEquatorColor = Color.Lerp(coolShadow * 0.85f, _arenaAmbientEqBase, k);
                RenderSettings.ambientGroundColor = Color.Lerp(coolShadow * 0.65f, _arenaAmbientGndBase, k);
                if (_arenaSunLight != null) _arenaSunLight.intensity = _arenaSunBaseIntensity * Mathf.Lerp(0.16f, 1f, k);
                if (_arenaFillLight != null) _arenaFillLight.intensity = _arenaFillBaseIntensity * Mathf.Lerp(0.30f, 1f, k);
                if (_arenaSkyMat != null)
                {
                    Color skyDimmed = new Color(
                        _arenaSkyBaseColor.r * 0.14f,
                        _arenaSkyBaseColor.g * 0.16f,
                        _arenaSkyBaseColor.b * 0.28f,
                        _arenaSkyBaseColor.a);
                    _arenaSkyMat.SetColor("_BaseColor", Color.Lerp(skyDimmed, _arenaSkyBaseColor, k));
                }
                float ptScale = Mathf.Lerp(0.16f, 1f, k);
                for (int i = 0; i < _arenaPointLights.Count; i++)
                {
                    var entry = _arenaPointLights[i];
                    if (entry.Light != null) entry.Light.intensity = entry.BaseIntensity * ptScale;
                }
                Shader.SetGlobalVector(BattleHorizonHazeParamsId, new Vector4(
                    _arenaHorizonHazeParamsBase.x,
                    _arenaHorizonHazeParamsBase.y,
                    _arenaHorizonHazeParamsBase.z,
                    Mathf.Lerp(0.12f, 1f, k)));
                float rayScale = Mathf.Lerp(0.06f, 1f, k);
                for (int i = 0; i < _arenaGodRayMats.Count; i++)
                {
                    var gr = _arenaGodRayMats[i];
                    if (gr.mat != null)
                        gr.mat.SetColor("_BaseColor", new Color(gr.baseColor.r, gr.baseColor.g, gr.baseColor.b, gr.baseColor.a * rayScale));
                }
            }

            UpdateAmbientMotion(dt);

            // Update NeoPixel transient dynamic skill VFX point lights (fast punchy flash -> smooth decay!)
            // AND broadcast top-2 brightest active spell lights via decoupled shader globals so combatants & stage
            // genuinely receive rich directional orange/cyan/gold spell bounce even when static braziers stay color-preserved!
            Vector4 best0Pos = Vector4.zero, best0Col = Vector4.zero;
            Vector4 best1Pos = Vector4.zero, best1Col = Vector4.zero;
            float best0Score = 0f, best1Score = 0f;

            for (int i = _vfxPulseLights.Count - 1; i >= 0; i--)
            {
                var p = _vfxPulseLights[i];
                if (p.Light == null)
                {
                    _vfxPulseLights.RemoveAt(i);
                    continue;
                }
                p.Elapsed += dt;
                float u = p.Elapsed / p.Duration;
                if (u >= 1f)
                {
                    Destroy(p.Light.gameObject);
                    _vfxPulseLights.RemoveAt(i);
                    continue;
                }
                float env = u < 0.16f
                    ? Mathf.Lerp(0.45f, 1f, u / 0.16f)
                    : Mathf.Pow(1f - (u - 0.16f) / 0.84f, 1.8f);
                float curInt = p.PeakIntensity * env;
                p.Light.intensity = curInt;

                float normInt = Mathf.Clamp(curInt / 10.5f, 0f, 2.35f);
                if (normInt > best0Score)
                {
                    best1Score = best0Score; best1Pos = best0Pos; best1Col = best0Col;
                    best0Score = normInt;
                    Vector3 lp = p.Light.transform.position;
                    Color lc = p.Light.color;
                    best0Pos = new Vector4(lp.x, lp.y, lp.z, Mathf.Max(4.0f, p.Light.range));
                    best0Col = new Vector4(lc.r, lc.g, lc.b, normInt);
                }
                else if (normInt > best1Score)
                {
                    best1Score = normInt;
                    Vector3 lp = p.Light.transform.position;
                    Color lc = p.Light.color;
                    best1Pos = new Vector4(lp.x, lp.y, lp.z, Mathf.Max(4.0f, p.Light.range));
                    best1Col = new Vector4(lc.r, lc.g, lc.b, normInt);
                }
            }

            // Merge live tracked dynamic VFX lights (moving meteors, orbiting rainbow gems, slashes, spatial rifts)
            float nowT = Time.time;
            for (int d = 0; d < _dynamicVfxLights.Length; d++)
            {
                var dl = _dynamicVfxLights[d];
                if (!dl.Active) continue;
                if (nowT > dl.ExpireAt)
                {
                    _dynamicVfxLights[d].Active = false;
                    continue;
                }
                float normInt = Mathf.Clamp(dl.Intensity / 9.2f, 0f, 2.55f);
                if (normInt > best0Score)
                {
                    best1Score = best0Score; best1Pos = best0Pos; best1Col = best0Col;
                    best0Score = normInt;
                    best0Pos = new Vector4(dl.WorldPos.x, dl.WorldPos.y, dl.WorldPos.z, dl.Range);
                    best0Col = new Vector4(dl.Color.r, dl.Color.g, dl.Color.b, normInt);
                }
                else if (normInt > best1Score)
                {
                    best1Score = normInt;
                    best1Pos = new Vector4(dl.WorldPos.x, dl.WorldPos.y, dl.WorldPos.z, dl.Range);
                    best1Col = new Vector4(dl.Color.r, dl.Color.g, dl.Color.b, normInt);
                }
            }

            Shader.SetGlobalVector(BattleVfxLight0PosId, best0Pos);
            Shader.SetGlobalVector(BattleVfxLight0ColorId, best0Col);
            Shader.SetGlobalVector(BattleVfxLight1PosId, best1Pos);
            Shader.SetGlobalVector(BattleVfxLight1ColorId, best1Col);

            // Smooth FF/Octopath cinematic post-processing impact pulse (Bloom swell + subtle lens Chromatic Aberration + Vignette)
            if (_postFxPulseDuration > 0.001f)
            {
                _postFxPulseElapsed += camDt;
                float pu = Mathf.Clamp01(_postFxPulseElapsed / _postFxPulseDuration);
                float env = pu < 0.14f
                    ? Mathf.SmoothStep(0f, 1f, pu / 0.14f)
                    : Mathf.Pow(1f - (pu - 0.14f) / 0.86f, 1.85f);
                float bossVigBase = _bossPhaseBlendCur > 0f
                    ? Mathf.Clamp(_arenaVigBaseIntensity + _bossPhaseBlendCur * 0.085f, 0.10f, 0.48f)
                    : _arenaVigBaseIntensity;
                if (_hasSavedBloom && _globalBloom != null)
                {
                    _globalBloom.intensity.Override(_arenaBloomBaseIntensity + _postFxBloomBoost * env);
                    _globalBloom.scatter.Override(Mathf.Clamp(_arenaBloomBaseScatter + _postFxScatterBoost * env, 0.25f, 0.88f));
                }
                if (_hasSavedChromatic && _globalChromatic != null)
                {
                    float caVal = _postFxChromaticBoost * Mathf.Pow(1f - pu, 2.3f);
                    _globalChromatic.active = caVal > 0.004f;
                    _globalChromatic.intensity.Override(caVal);
                }
                if (_hasSavedVignette && _globalVignette != null)
                {
                    float vVal = Mathf.Clamp(bossVigBase + _postFxVignetteBoost * env, 0f, 0.58f);
                    _globalVignette.active = vVal > 0.01f;
                    _globalVignette.intensity.Override(vVal);
                }
                if (pu >= 1f)
                {
                    _postFxPulseDuration = 0f;
                    _postFxBloomBoost = 0f;
                    _postFxScatterBoost = 0f;
                    _postFxChromaticBoost = 0f;
                    _postFxVignetteBoost = 0f;
                    if (_hasSavedBloom && _globalBloom != null)
                    {
                        _globalBloom.intensity.Override(_arenaBloomBaseIntensity);
                        _globalBloom.scatter.Override(_arenaBloomBaseScatter);
                    }
                    if (_hasSavedChromatic && _globalChromatic != null)
                    {
                        _globalChromatic.active = false;
                        _globalChromatic.intensity.Override(0f);
                    }
                    if (_hasSavedVignette && _globalVignette != null)
                    {
                        _globalVignette.active = bossVigBase > 0.01f;
                        _globalVignette.intensity.Override(bossVigBase);
                    }
                }
            }

            // 100% rock-steady idle camera (ZERO sinusoidal swaying or bobbing; parallax only during deliberate skill/ultimate pushes!)
            // Compute clean base orientation BEFORE adding transient micro-shake (shake NEVER mutates base pose or twists rotation!)
            Quaternion baseRot = Quaternion.LookRotation((_camBaseLook - _camBasePos).normalized, Vector3.up);

            Vector2 shake = _cameraShake.Tick(dt);
            _mainCam.transform.position = _camBasePos + baseRot * new Vector3(shake.x, shake.y, 0f);
            _mainCam.transform.rotation = baseRot;
            // Keep foreground corner props anchored to the fixed default wide camera (only adapting to aspect changes),
            // so camera zoom/pan never drags foreground chains/vines inward across characters or VFX!
            Vector3 fgDir = _defaultCamLook - _defaultCamPos;
            Quaternion fgRot = fgDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(fgDir.normalized, Vector3.up)
                : baseRot;
            UpdateForegroundFramePropAnchors(_defaultCamPos, fgRot, _defaultFov, _mainCam.aspect);

            float pulse = 1f + Mathf.Sin(Time.time * 4.5f) * 0.06f;
            if (_targetRing != null && _targetRing.activeSelf)
            {
                if (_targetEnemyIdx >= 0 && _targetEnemyIdx < EnemyViews.Count && EnemyViews[_targetEnemyIdx].gameObject.activeSelf)
                {
                    var ev = EnemyViews[_targetEnemyIdx];
                    _targetRing.transform.position = new Vector3(
                        ev.HomePosition.x + ev.VisualFootOffsetX,
                        ev.HomePosition.y + 0.045f,
                        ev.HomePosition.z);
                }
                _targetRing.transform.localScale = new Vector3(_targetRingBaseSize * pulse, _targetRingBaseSize * pulse, 1f);
                _targetRing.transform.rotation = Quaternion.Euler(90f, Time.time * 32f, 0f);
            }
            if (_activeHeroRing != null && _activeHeroRing.activeSelf)
            {
                if (_activeHeroIdx >= 0 && _activeHeroIdx < HeroViews.Count)
                {
                    var hv = HeroViews[_activeHeroIdx];
                    _activeHeroRing.transform.position = new Vector3(
                        hv.transform.position.x + hv.VisualFootOffsetX,
                        hv.HomePosition.y + 0.045f,
                        hv.HomePosition.z);
                }
                _activeHeroRing.transform.localScale = new Vector3(0.86f * pulse, 0.86f * pulse, 1f);
                _activeHeroRing.transform.rotation = Quaternion.Euler(90f, -Time.time * 26f, 0f);
            }

            if (_session != null && _session.Heroes != null)
            {
                int n = Mathf.Min(HeroViews.Count, _session.Heroes.Count);
                for (int i = 0; i < n; i++)
                {
                    var h = _session.Heroes[i];
                    bool lowHp = h.IsAlive && h.MaxHp > 0 && (float)h.Hp / h.MaxHp <= 0.30f;
                    HeroViews[i].SetLowHp(lowHp);
                }
            }
        }

        private void SpawnCombatants(ContentDatabase db, BattleSession session)
        {
            var cfg = db != null ? db.BattleConfig : null;
            int eCount = session.Enemies.Count;
            List<float[]> enemySlots = null;
            if (cfg != null && cfg.EnemyFormations != null)
                cfg.EnemyFormations.TryGetValue(eCount.ToString(), out enemySlots);

            for (int i = 0; i < eCount; i++)
            {
                var enemy = session.Enemies[i];
                var def = db.GetActor(enemy.ActorId);
                // BattleSprite, else HD remaster (HD/fighter/battle_{id}), else the original fighter image.
                var fighter = HD2DSpriteSource.LoadFighter(def);
                Texture2D fTex = fighter.Texture;

                Vector3 fallbackPos = new Vector3(
                    eCount == 1 ? -2.35f : -2.62f + i * 1.15f,
                    0.02f,
                    eCount == 1 ? -0.10f : -0.35f + i * 0.55f);
                Vector3 localPos = (enemySlots != null && i < enemySlots.Count)
                    ? ToVec3(enemySlots[i], fallbackPos)
                    : fallbackPos;
                Vector3 pos = StageOrigin + localPos;

                // Strictly honor ActorDef.IsBoss (zero hardcoded MaxHp or texture-size overrides!)
                bool isBossOrElite = def != null && def.IsBoss;
                float customH = def != null ? def.BattleWorldHeight : 0f;
                var go = new GameObject($"Enemy_{i}_{enemy.Name}");
                go.transform.SetParent(_stageRoot.transform, false);
                var view = go.AddComponent<HD2DBattleActorView>();
                view.SetEnemyDef(def);
                view.InitEnemy(i, fTex, pos, isBossOrElite, customH, fighter.PixelScale, fighter.NormalMap);
                EnemyViews.Add(view);
            }

            int hCount = session.Heroes.Count;
            List<float[]> heroSlots = null;
            if (cfg != null && cfg.HeroFormations != null)
                cfg.HeroFormations.TryGetValue(hCount.ToString(), out heroSlots);

            for (int i = 0; i < hCount; i++)
            {
                var hero = session.Heroes[i];
                var def = db.GetActor(hero.ActorId);
                int spriteId = def != null && def.SpriteId > 0 ? def.SpriteId : (i + 1);
                float customH = def != null ? def.BattleWorldHeight : 0f;

                Vector3 fallbackPos = new Vector3(1.45f + i * 0.72f, 0.02f, 0.36f - i * 0.42f);
                Vector3 localPos = (heroSlots != null && i < heroSlots.Count)
                    ? ToVec3(heroSlots[i], fallbackPos)
                    : fallbackPos;
                Vector3 pos = StageOrigin + localPos;

                var go = new GameObject($"Hero_{i}_{hero.Name}");
                go.transform.SetParent(_stageRoot.transform, false);
                var view = go.AddComponent<HD2DBattleActorView>();
                view.InitHero(i, spriteId, pos, customH,
                    def != null ? def.BattleSprite : null,
                    def != null ? def.SpriteGridCols : 0,
                    def != null ? def.SpriteGridRows : 0);
                if (!hero.IsAlive) view.SetAlive(false);
                HeroViews.Add(view);
            }
        }

        private static RainbowEngine.Core.Models.BattleArenaThemeDef ResolveArenaTheme(RainbowEngine.Core.Models.BattleConfig cfg, int biomeId)
        {
            if (cfg != null && cfg.Arenas != null && cfg.Arenas.Count > 0)
            {
                for (int i = 0; i < cfg.Arenas.Count; i++)
                {
                    if (cfg.Arenas[i].Id == biomeId) return cfg.Arenas[i];
                }
                for (int i = 0; i < cfg.Arenas.Count; i++)
                {
                    if (cfg.Arenas[i].Id == 3) return cfg.Arenas[i];
                }
                return cfg.Arenas[0];
            }
            return new RainbowEngine.Core.Models.BattleArenaThemeDef { Id = biomeId, Name = "Default" };
        }

        private static Color ToColor(float[] rgb, Color fallback)
        {
            if (rgb == null || rgb.Length < 3) return fallback;
            return new Color(rgb[0], rgb[1], rgb[2], rgb.Length >= 4 ? rgb[3] : 1f);
        }

        private static Vector3 ToVec3(float[] xyz, Vector3 fallback)
        {
            if (xyz == null || xyz.Length < 3) return fallback;
            return new Vector3(xyz[0], xyz[1], xyz[2]);
        }

        private void BuildMagicFloorRings(Transform parent)
        {
            // Razor-sharp 512x512 anisotropic geometric double-ring floor indicators (controlled luminance so Bloom never blurs lines!)
            _targetRing = CreateRuneRing("TargetMagicRing", parent, new Color(1.04f, 0.86f, 0.34f, 0.94f));
            // Issue #96 (Option 2A): luminous crystalline ice-cyan floor ring matching active card 1.2px frame & refined hero aura
            _activeHeroRing = CreateRuneRing("ActiveHeroMagicRing", parent, new Color(0.96f, 1.18f, 1.30f, 0.96f));
        }

        private static GameObject CreateRuneRing(string name, Transform parent, Color ringColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
            var mr = go.AddComponent<MeshRenderer>();

            var shader = Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.SetTexture("_BaseMap", JRPGUiArt.MagicRingTexture);
            mat.SetColor("_BaseColor", ringColor);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private void BuildArenaDiorama(Transform parent, RainbowEngine.Core.Models.BattleArenaThemeDef theme, int biomeMappicId)
        {
            int arenaId = theme != null && theme.Id > 0 ? theme.Id : biomeMappicId;
            switch (arenaId)
            {
                case 1:
                    BuildMeadowFieldDiorama(parent, theme);
                    return;
                case 2:
                    BuildCavernDepthsDiorama(parent, theme);
                    return;
                case 6:
                    BuildAncientTempleDiorama(parent, theme);
                    return;
                case 7:
                    BuildDarkDemonHallDiorama(parent, theme);
                    return;
                case 8:
                    BuildMistyForestDiorama(parent, theme);
                    return;
                default:
                    BuildCastleBalconyDiorama(parent, theme, biomeMappicId);
                    return;
            }
        }

        private static GameObject CreateStageBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool castShadow = true, Vector3? euler = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            if (euler.HasValue) g.transform.localRotation = Quaternion.Euler(euler.Value);
            Destroy(g.GetComponent<Collider>());
            var mr = g.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return g;
        }

        private static GameObject CreateStageCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool castShadow = true, Vector3? euler = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            if (euler.HasValue) g.transform.localRotation = Quaternion.Euler(euler.Value);
            Destroy(g.GetComponent<Collider>());
            var mr = g.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return g;
        }

        private void SetupArenaLights(
            Transform parent,
            Vector3 sunEuler,
            Color sunColor,
            float sunIntensity,
            float shadowStrength,
            Vector3 fillEuler,
            Color fillColor,
            float fillIntensity)
        {
            _arenaSunEuler = sunEuler;
            var sunGo = new GameObject("ArenaMainSun");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(sunEuler);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = shadowStrength;
            _arenaSunLight = sun;
            _arenaSunBaseIntensity = sun.intensity;

            var fillGo = new GameObject("ArenaBounceFill");
            fillGo.transform.SetParent(parent, false);
            fillGo.transform.rotation = Quaternion.Euler(fillEuler);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = fillColor;
            // Keep single primary directional key light dominant; bounce fill stays ultra-subtle so shadows stay rich!
            fill.intensity = fillIntensity * 0.22f;
            fill.shadows = LightShadows.None;
            _arenaFillLight = fill;
            _arenaFillBaseIntensity = fill.intensity;
        }

        private static Texture2D _propShadowTex;

        private static Texture2D GetSoftPropShadowTexture()
        {
            if (_propShadowTex != null) return _propShadowTex;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.18f, 1.0f, r));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply();
            _propShadowTex = tex;
            return _propShadowTex;
        }

        /// <summary>
        /// Anchors upright HD-2D billboard props (trees, fences, bushes, crystals, braziers) firmly onto the 3D floor
        /// with a soft shaded contact shadow pool so props never look pasted on or floating.
        /// </summary>
        private static void SpawnPropContactShadow(Transform parent, Shader unlitShader, string name, Vector3 localPos, float width, float depth, Color shadowColor)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localPos.x, 0.017f, localPos.z);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(width, depth, 1f);
            Destroy(go.GetComponent<Collider>());
            var mat = new Material(unlitShader) { name = $"{name}_Mat" };
            mat.SetTexture("_BaseMap", GetSoftPropShadowTexture());
            mat.SetColor("_BaseColor", shadowColor);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent - 9;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BuildHorizonQuad(Transform parent, Shader unlitShader, Texture2D skyTex, int fallbackBiomeId, Color skyTint, float yCenter, float width, float height)
        {
            var sky = new GameObject("BattleSkyHorizon");
            sky.transform.SetParent(parent, false);
            sky.transform.localPosition = new Vector3(0f, yCenter, 14.0f);
            sky.transform.localScale = new Vector3(width, height, 1f);
            sky.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
            var smr = sky.AddComponent<MeshRenderer>();
            var skyMat = new Material(unlitShader) { name = "BattleSkyHorizonMat" };
            skyMat.SetTexture("_BaseMap", skyTex != null ? skyTex : CreatePaintedHorizonTexture(fallbackBiomeId));
            skyMat.SetColor("_BaseColor", skyTint);
            smr.sharedMaterial = skyMat;
            smr.shadowCastingMode = ShadowCastingMode.Off;
            _arenaSkyMat = skyMat;
            _arenaSkyBaseColor = skyTint;
        }

        private static void SpawnAtmosphericParticles(Transform parent, Shader unlitShader, string name, Color color, Vector3 center, Vector3 boxSize, float rate, float minSize, float maxSize, float gravityMod = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.gravityModifier = gravityMod;
            main.startColor = color;
            main.maxParticles = 32;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard") ?? unlitShader ?? Shader.Find("Sprites/Default"));
            mat.SetTexture("_BaseMap", JRPGUiArt.BokehOrbTexture);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            psr.sharedMaterial = mat;
            ps.Play();
        }

        private static Material CreateNeoPixelStageMat(
            string name,
            Texture2D albedo,
            string normalResourcePath,
            Vector2 tileScale,
            Color tint,
            float smoothness,
            float normalStrength,
            float specStrength,
            Color shadowTint)
        {
            var shader = Shader.Find("RainbowEngine/NeoPixelStageLit")
                ?? Resources.Load<Shader>("Shaders/NeoPixelStageLit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            if (albedo != null)
            {
                albedo.wrapMode = TextureWrapMode.Repeat;
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTextureScale("_BaseMap", tileScale);
            }
            mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_HasNormalMap"))
            {
                var nrm = !string.IsNullOrEmpty(normalResourcePath)
                    ? HD2DSpriteSource.LoadNormal(normalResourcePath, true)
                    : null;
                if (nrm != null)
                {
                    nrm.wrapMode = TextureWrapMode.Repeat;
                    mat.SetTexture("_NormalMap", nrm);
                    mat.SetFloat("_HasNormalMap", 1f);
                    mat.SetFloat("_NormalStrength", normalStrength);
                }
                else
                {
                    mat.SetFloat("_HasNormalMap", 0f);
                }
                mat.SetFloat("_SpecStrength", specStrength);
                mat.SetColor("_ShadowTint", shadowTint);
            }
            return mat;
        }

        private static Material CreateNeoPixelStageDecalMat(
            string name,
            Texture2D albedo,
            Color tint,
            float smoothness,
            float specStrength,
            Color shadowTint,
            int renderQueueOffset = -10)
        {
            var mat = CreateNeoPixelStageMat(name, albedo, null, Vector2.one, tint, smoothness, 0f, specStrength, shadowTint);
            if (albedo != null) albedo.wrapMode = TextureWrapMode.Clamp;
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent + renderQueueOffset;
            return mat;
        }

        private Material SpawnSoftLightHalo(Transform parent, Shader unlitShader, string name, Vector3 localPos, float size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size, size, 1f);
            Destroy(go.GetComponent<Collider>());
            var mat = new Material(unlitShader) { name = $"{name}_Mat" };
            mat.SetTexture("_BaseMap", GetSoftRadialGlowTexture());
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 12;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mat;
        }

        private void RegisterDynamicLight(
            Light pt,
            Color baseColor,
            Color altColor,
            float baseIntensity,
            float flickerAmp,
            float flickerFreq,
            float phase,
            float posJitter = 0f,
            Material haloMat = null,
            Color haloBaseColor = default,
            bool isThunderRim = false)
        {
            if (pt == null) return;
            _arenaPointLights.Add(new ArenaDynamicLightEntry
            {
                Light = pt,
                Tf = pt.transform,
                BaseLocalPos = pt.transform.localPosition,
                BaseIntensity = baseIntensity,
                BaseColor = baseColor,
                AltColor = altColor,
                FlickerAmp = flickerAmp,
                FlickerFreq = flickerFreq,
                Phase = phase,
                PosJitter = posJitter,
                HaloMat = haloMat,
                HaloBaseColor = haloBaseColor,
                IsThunderRim = isThunderRim,
            });
        }

        private void SpawnArenaGodRays(Transform parent, Color beamColor, float tiltZ, Vector3[] localPositions, Vector2[] sizes)
        {
            var shader = Shader.Find("RainbowEngine/NeoPixelGodRay") ?? Resources.Load<Shader>("Shaders/NeoPixelGodRay");
            if (shader == null || localPositions == null || sizes == null) return;
            // Silky multi-strand Tyndall sunbeams/moonbeams via Screen blend (clearly atmospheric without clipping white!)
            Color softBeam = new Color(beamColor.r, beamColor.g, beamColor.b, Mathf.Min(beamColor.a * 0.90f, 0.34f));
            var mat = new Material(shader) { name = "NeoPixel_ArenaGodRayMat" };
            mat.SetColor("_BaseColor", softBeam);
            mat.SetFloat("_ShimmerSpeed", 0.30f);
            mat.SetFloat("_Softness", 2.25f);
            _arenaGodRayMats.Add((mat, softBeam));

            int count = Mathf.Min(localPositions.Length, sizes.Length);
            for (int i = 0; i < count; i++)
            {
                var beam = GameObject.CreatePrimitive(PrimitiveType.Quad);
                beam.name = $"ArenaGodRay_{i}";
                beam.transform.SetParent(parent, false);
                beam.transform.localPosition = localPositions[i];
                beam.transform.localRotation = Quaternion.Euler(8f, 0f, tiltZ);
                beam.transform.localScale = new Vector3(sizes[i].x, sizes[i].y, 1f);
                Destroy(beam.GetComponent<Collider>());
                var mr = beam.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static Texture2D _ambientCloudBandTex;
        private static Texture2D _ambientWaterfallTex;
        private static Texture2D _ambientBirdTex;
        private static Texture2D _ambientShardTex;
        private static Texture2D _ambientRadialGlowTex;
        private static Texture2D _ambientLeafTex;

        private static Texture2D GetPaintedLeafTexture()
        {
            if (_ambientLeafTex != null) return _ambientLeafTex;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            for (int y = 0; y < sz; y++)
            {
                float ny = ((float)y / (sz - 1)) * 2f - 1f; // -1 stem .. +1 tip
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((float)x / (sz - 1)) * 2f - 1f;
                    // Graceful curved anime leaf silhouette (pointed tip, tapered base, slight S-curve)
                    float curveX = nx - 0.10f * Mathf.Sin(ny * 2.2f);
                    float width = ny > -0.78f && ny < 0.88f
                        ? Mathf.Sin(Mathf.Clamp01((ny + 0.78f) / 1.66f) * Mathf.PI) * 0.50f
                        : 0f;
                    // Add tiny organic oak-leaf lobe undulation
                    width *= 0.88f + 0.12f * Mathf.Sin((ny + 0.78f) * 9.5f);
                    float dist = Mathf.Abs(curveX) - width;
                    if (ny <= -0.78f || ny >= 0.88f || dist > 0.09f)
                    {
                        tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                        continue;
                    }
                    float alpha = Mathf.Clamp01(1f - Mathf.Max(0f, dist) / 0.08f);
                    // Crisp dark hand-inked cel outline around leaf perimeter + subtle center vein
                    bool isOutline = dist > -0.055f;
                    bool isVein = Mathf.Abs(curveX) < 0.032f && ny > -0.70f && ny < 0.65f;
                    Color col;
                    if (isOutline)
                        col = new Color(0.14f, 0.24f, 0.11f, alpha);
                    else if (isVein)
                        col = new Color(0.76f, 0.88f, 0.42f, alpha);
                    else if (curveX < 0.02f)
                        col = new Color(0.94f, 0.98f, 0.64f, alpha); // sunlit cel half (tinted by particle startColor)
                    else
                        col = new Color(0.68f, 0.82f, 0.50f, alpha); // shaded cel half
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            _ambientLeafTex = tex;
            return _ambientLeafTex;
        }

        private static void SpawnDriftingOakLeaves(
            Transform parent, Shader unlitShader, string name,
            Vector3 emitterCenter, Vector3 emitterBox, float rate,
            Color? leafColorA = null, Color? leafColorB = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = emitterCenter;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.2f, 7.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.25f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0f;
            main.maxParticles = 18;
            main.startColor = new ParticleSystem.MinMaxGradient(
                leafColorA ?? new Color(0.72f, 0.92f, 0.40f, 0.92f),
                leafColorB ?? new Color(0.98f, 0.86f, 0.38f, 0.90f));

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = emitterBox;

            // Gentle breeze carrying detached oak leaves rightward & slowly downward across the sunlit meadow
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0.95f, 1.55f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.42f, -0.22f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.12f);

            // Organic air-current flutter (curving & lifting softly like real leaves in a breeze!)
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.42f);
            noise.frequency = 0.55f;
            noise.scrollSpeed = 0.35f;
            noise.damping = true;
            noise.octaveCount = 2;

            // Lazy leaf tumbling rotation
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.45f, 1.45f);

            // Smooth fade-in from canopy shadow & fade-out near ground
            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.92f, 0.12f),
                    new GradientAlphaKey(0.88f, 0.78f),
                    new GradientAlphaKey(0f, 1f),
                });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? unlitShader)
            {
                name = $"{name}_Mat",
            };
            mat.SetTexture("_BaseMap", GetPaintedLeafTexture());
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent - 4;
            psr.sharedMaterial = mat;
            ps.Play();
        }

        private static Texture2D GetSoftCloudBandTexture()
        {
            if (_ambientCloudBandTex != null) return _ambientCloudBandTex;
            const int w = 256;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
            };
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                // Smooth top & bottom envelope fading cleanly to 0 so cloud ribbons never show quad seams
                float envV = Mathf.Sin(v * Mathf.PI);
                envV = envV * envV;
                for (int x = 0; x < w; x++)
                {
                    float ang = (float)x / w * Mathf.PI * 2f;
                    // Seamless periodic painterly cloud billows (zero horizontal seam!)
                    float n1 = 0.5f + 0.5f * Mathf.Sin(ang * 2f + v * 3.1f);
                    float n2 = 0.5f + 0.5f * Mathf.Sin(ang * 3f - v * 4.7f + 1.4f);
                    float n3 = 0.5f + 0.5f * Mathf.Sin(ang * 5f + v * 6.3f + 2.7f);
                    float puff = n1 * 0.50f + n2 * 0.32f + n3 * 0.18f;
                    float a = Mathf.Clamp01((puff - 0.24f) / 0.62f) * envV;
                    // Subtle sunlit top vs soft shaded belly
                    float shade = Mathf.Lerp(0.84f, 1.0f, v);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            }
            tex.Apply();
            _ambientCloudBandTex = tex;
            return _ambientCloudBandTex;
        }

        private static Texture2D GetWaterfallShimmerTexture()
        {
            if (_ambientWaterfallTex != null) return _ambientWaterfallTex;
            const int w = 64;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapModeU = TextureWrapMode.Clamp,
                wrapModeV = TextureWrapMode.Repeat,
            };
            for (int y = 0; y < h; y++)
            {
                float angY = (float)y / h * Mathf.PI * 2f;
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / (w - 1);
                    float envU = Mathf.Sin(u * Mathf.PI);
                    envU = envU * envU;
                    float streak1 = 0.5f + 0.5f * Mathf.Sin(u * 19f + Mathf.Sin(angY * 2f) * 0.7f);
                    float streak2 = 0.5f + 0.5f * Mathf.Sin(angY * 4f + u * 29f + 1.1f);
                    float mist = 0.42f + 0.36f * streak1 + 0.22f * streak2;
                    float a = Mathf.Clamp01(mist) * envU;
                    tex.SetPixel(x, y, new Color(0.86f, 0.97f, 1f, a));
                }
            }
            tex.Apply();
            _ambientWaterfallTex = tex;
            return _ambientWaterfallTex;
        }

        private static Texture2D GetDistantBirdSilTexture()
        {
            if (_ambientBirdTex != null) return _ambientBirdTex;
            const int w = 64;
            const int h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            for (int y = 0; y < h; y++)
            {
                float ny = ((float)y / (h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((float)x / (w - 1)) * 2f - 1f;
                    float ax = Mathf.Abs(nx);
                    // Graceful curved gull/swallow V-wing silhouette
                    float arch = -0.18f + 0.56f * Mathf.Sin(Mathf.Clamp01(ax / 0.92f) * Mathf.PI * 0.82f);
                    float thickness = Mathf.Lerp(0.18f, 0.055f, ax);
                    float dist = Mathf.Abs(ny - arch);
                    float a = ax > 0.95f ? 0f : Mathf.Clamp01(1f - (dist - thickness * 0.45f) / (thickness * 0.85f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _ambientBirdTex = tex;
            return _ambientBirdTex;
        }

        private static Texture2D GetFloatingShardRockTexture()
        {
            if (_ambientShardTex != null) return _ambientShardTex;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            for (int y = 0; y < sz; y++)
            {
                float ny = ((float)y / (sz - 1)) * 2f - 1f; // -1 bottom, +1 top
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((float)x / (sz - 1)) * 2f - 1f;
                    // Faceted angular floating stone fragment (wide flat top, tapered craggy underside)
                    float halfW = ny > 0.1f
                        ? Mathf.Lerp(0.76f, 0.46f, (ny - 0.1f) / 0.9f)
                        : Mathf.Lerp(0.76f, 0.12f, (0.1f - ny) / 1.1f);
                    float crag = 0.08f * Mathf.Sin(ny * 9.5f + 0.6f);
                    float dx = Mathf.Abs(nx) - (halfW + crag);
                    float dy = Mathf.Max(ny - 0.62f, -0.84f - ny);
                    float d = Mathf.Max(dx, dy);
                    float a = Mathf.Clamp01(1f - d / 0.09f);
                    float shade = ny > 0.25f ? 1.0f : (nx < 0.05f ? 0.78f : 0.62f);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            }
            tex.Apply();
            _ambientShardTex = tex;
            return _ambientShardTex;
        }

        private static Texture2D GetSoftRadialGlowTexture()
        {
            if (_ambientRadialGlowTex != null) return _ambientRadialGlowTex;
            const int sz = 128;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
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
                    float a = Mathf.Clamp01(1f - r);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * a));
                }
            }
            tex.Apply();
            _ambientRadialGlowTex = tex;
            return _ambientRadialGlowTex;
        }

        private static Material CreateAmbientTransparentMat(Shader unlitShader, string name, Texture2D tex, Color color, Vector2 tiling, bool additive = false, int queueOffset = -15)
        {
            var mat = new Material(unlitShader) { name = name };
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            return mat;
        }

        private void SpawnDistantScrollLayer(
            Transform parent, Shader unlitShader, string name, Texture2D tex,
            Vector3 localPos, Vector2 size, Color color, Vector2 tiling, Vector2 uvSpeed,
            bool additive = false, float pulseAmp = 0f, float pulseFreq = 0.4f, float phase = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
            var mr = go.AddComponent<MeshRenderer>();
            var mat = CreateAmbientTransparentMat(unlitShader, $"{name}_Mat", tex, color, tiling, additive, -15);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _ambientScrollLayers.Add(new AmbientScrollLayer
            {
                Mat = mat,
                BaseColor = color,
                UvSpeed = uvSpeed,
                UvOffset = new Vector2(phase * 0.37f, 0f),
                PulseAmp = pulseAmp,
                PulseFreq = pulseFreq,
                Phase = phase,
            });
        }

        private void SpawnDistantBirdFlock(
            Transform parent, Shader unlitShader, string prefix, Color tint,
            int count, float minX, float maxX, float baseY, float z, float baseSpeed, float scale = 0.52f)
        {
            var tex = GetDistantBirdSilTexture();
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"{prefix}_{i}");
                go.transform.SetParent(parent, false);
                float startX = Mathf.Lerp(minX, maxX, (i + 0.35f) / Mathf.Max(1, count));
                float yOff = (i % 3 - 1) * 0.48f;
                float s = scale * Mathf.Lerp(0.76f, 1.16f, (i * 0.37f) % 1f);
                go.transform.localPosition = new Vector3(startX, baseY + yOff, z + (i % 2) * 0.4f);
                go.transform.localScale = new Vector3(s, s * 0.48f, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
                var mr = go.AddComponent<MeshRenderer>();
                var mat = CreateAmbientTransparentMat(unlitShader, $"{prefix}_Mat_{i}", tex, tint, Vector2.one, false, -14);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _ambientBirds.Add(new AmbientBirdEntry
                {
                    Tf = go.transform,
                    Mat = mat,
                    BaseColor = tint,
                    MinX = minX,
                    MaxX = maxX,
                    BaseY = baseY + yOff,
                    Z = z + (i % 2) * 0.4f,
                    Speed = baseSpeed * Mathf.Lerp(0.84f, 1.18f, (i * 0.53f) % 1f),
                    BobAmp = 0.14f + (i % 2) * 0.06f,
                    BobFreq = 0.55f + i * 0.11f,
                    FlapFreq = 3.2f + i * 0.45f,
                    Phase = i * 1.9f,
                    BaseW = s,
                    BaseH = s * 0.48f,
                });
            }
        }

        private void SpawnFloatingDistantShard(
            Transform parent, Shader unlitShader, string name,
            Vector3 localPos, Vector2 size, Color tint, float bobY, float freq, float phase)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
            var mr = go.AddComponent<MeshRenderer>();
            var mat = CreateAmbientTransparentMat(unlitShader, $"{name}_Mat", GetFloatingShardRockTexture(), tint, Vector2.one, false, -14);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _ambientSways.Add(new AmbientSwayEntry
            {
                Tf = go.transform,
                BasePos = localPos,
                BaseTiltX = 0f,
                SwayXDeg = 0f,
                SwayZDeg = 0f,
                BobY = bobY,
                Freq = freq,
                Phase = phase,
                OptionalMat = mat,
                BaseColor = tint,
            });
        }

        /// <summary>
        /// Replaces a billboard's 4-vertex quad with a subdivided vertex-pinned mesh so ONLY leaves or hanging cloth ripple,
        /// while solid tree trunks, ground roots, and banner iron crossbars remain 100% immovable (zero rigid cardboard rocking!).
        /// </summary>
        private void AttachLayeredMeshWave(
            GameObject propGo, MeshWaveMode mode, int cols, int rows,
            float ampX, float ampY, float ampZ, float freq, float phase)
        {
            if (propGo == null) return;
            var mf = propGo.GetComponent<MeshFilter>();
            if (mf == null) return;

            int vx = Mathf.Max(2, cols) + 1;
            int vy = Mathf.Max(2, rows) + 1;
            int count = vx * vy;
            var baseVerts = new Vector3[count];
            var workVerts = new Vector3[count];
            var normals = new Vector3[count];
            var uvs = new Vector2[count];
            var weights = new float[count];
            var tris = new int[cols * rows * 6];
            Vector3 propNormal = new Vector3(0f, 0.42f, -0.907f);

            int idx = 0;
            for (int iy = 0; iy < vy; iy++)
            {
                float fy = (float)iy / rows; // 0 bottom .. 1 top
                float uvY = Mathf.Lerp(0.005f, 0.995f, fy);
                for (int ix = 0; ix < vx; ix++)
                {
                    float fx = (float)ix / cols; // 0 left .. 1 right
                    float uvX = Mathf.Lerp(0.005f, 0.995f, fx);
                    var v = new Vector3(fx - 0.5f, fy, 0f);
                    baseVerts[idx] = v;
                    workVerts[idx] = v;
                    normals[idx] = propNormal;
                    uvs[idx] = new Vector2(uvX, uvY);

                    float w;
                    switch (mode)
                    {
                        case MeshWaveMode.CanopyRustle:
                        {
                            // Tree canopy overlay: gentle outer-crown rustle, zero pull near branch crotch
                            float topW = Mathf.SmoothStep(0.32f, 0.88f, fy);
                            float edgeW = 0.55f + 0.45f * Mathf.Abs(fx - 0.5f) * 2f;
                            w = topW * edgeW;
                            break;
                        }
                        case MeshWaveMode.BottomPinnedFoliage:
                        {
                            // Grounded bushes: bottom 32% strictly 0.000 pinned to turf (zero seesaw or lift!)
                            float u = Mathf.SmoothStep(0.32f, 0.94f, fy);
                            w = u * u;
                            break;
                        }
                        case MeshWaveMode.TopPinnedBanner:
                        default:
                        {
                            // Hanging banner: top iron crossbar & mounting loops (v >= 0.84) strictly 0.000 bolted to stone!
                            float u = Mathf.SmoothStep(0.84f, 0.04f, fy);
                            w = u * u;
                            break;
                        }
                    }
                    weights[idx] = w;
                    idx++;
                }
            }

            int ti = 0;
            for (int iy = 0; iy < rows; iy++)
            {
                for (int ix = 0; ix < cols; ix++)
                {
                    int bl = iy * vx + ix;
                    int br = bl + 1;
                    int tl = bl + vx;
                    int tr = tl + 1;
                    tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
                    tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                }
            }

            var mesh = new Mesh { name = $"HD2D_LayeredWaveMesh_{propGo.name}" };
            mesh.MarkDynamic();
            mesh.vertices = workVerts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;

            _ambientMeshWaves.Add(new AmbientMeshWaveEntry
            {
                Mesh = mesh,
                BaseVerts = baseVerts,
                WorkVerts = workVerts,
                Uvs = uvs,
                Weights = weights,
                Mode = mode,
                AmpX = ampX,
                AmpY = ampY,
                AmpZ = ampZ,
                Freq = freq,
                Phase = phase,
            });
        }

        private void SpawnDistantRiftPulse(
            Transform parent, Shader unlitShader, string name,
            Vector3 localPos, Vector2 size, Color color, float baseAlpha, float peakAlpha, float period, float phase)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
            var mr = go.AddComponent<MeshRenderer>();
            Color initCol = new Color(color.r, color.g, color.b, baseAlpha);
            var mat = CreateAmbientTransparentMat(unlitShader, $"{name}_Mat", GetSoftRadialGlowTexture(), initCol, Vector2.one, true, -14);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _ambientRiftPulses.Add(new AmbientRiftPulse
            {
                Mat = mat,
                BaseColor = color,
                BaseAlpha = baseAlpha,
                PeakAlpha = peakAlpha,
                Period = Mathf.Max(2f, period),
                Phase = phase,
            });
        }

        private void AttachCombatantDirectionalShadows(int arenaId)
        {
            Color tint;
            float opacity;
            switch (arenaId)
            {
                case 1: tint = new Color(0.05f, 0.14f, 0.10f, 1f); opacity = 0.56f; break; // Meadow emerald-cool sun shadow
                case 8: tint = new Color(0.02f, 0.08f, 0.13f, 1f); opacity = 0.58f; break; // Misty teal moonlight shadow
                case 2: tint = new Color(0.02f, 0.05f, 0.16f, 1f); opacity = 0.56f; break; // Cavern steep indigo shadow
                case 6: tint = new Color(0.08f, 0.14f, 0.30f, 1f); opacity = 0.60f; break; // Temple cerulean cathedral shadow
                case 7: tint = new Color(0.04f, 0.01f, 0.09f, 1f); opacity = 0.66f; break; // DemonHall long eclipse shadow
                default: tint = new Color(0.08f, 0.05f, 0.18f, 1f); opacity = 0.64f; break; // Castle long sunset violet shadow
            }

            for (int i = 0; i < HeroViews.Count; i++)
                if (HeroViews[i] != null) HeroViews[i].AttachDirectionalCastShadow(_arenaSunEuler, tint, opacity);
            for (int i = 0; i < EnemyViews.Count; i++)
                if (EnemyViews[i] != null) EnemyViews[i].AttachDirectionalCastShadow(_arenaSunEuler, tint, opacity);
        }

        private static Mesh _fgTopLeftQuad;
        private static Mesh _fgTopRightQuad;

        public static Quaternion ForegroundFramePropRotation => Quaternion.Euler(13f, 0f, 0f);

        /// <summary>
        /// Computes the stage-local corner position for a Layer 0 foreground framing quad at z = zStage so its outer
        /// vertical edge (both top and bottom vertices) and top edge stay sealed outside the camera frustum across
        /// any screen aspect ratio (4:3, 16:10, 16:9, 19.5:9 mobile, 21:9 ultrawide), FOV, or camera pan/reveal.
        /// </summary>
        public static Vector3 ComputeForegroundCornerLocalPosition(
            Vector3 camPosLocal, Quaternion camRot, float fovDeg, float aspect,
            bool rightCorner, float sizeY, float insetX, float insetY,
            float zStage = -5.58f, float overscan = 0.035f)
        {
            float safeAspect = Mathf.Clamp(aspect > 0.01f ? aspect : (16f / 9f), 1.0f, 3.6f);
            float safeFov = Mathf.Clamp(fovDeg > 1f ? fovDeg : 28f, 10f, 90f);
            float tanHalfV = Mathf.Tan(safeFov * 0.5f * Mathf.Deg2Rad);
            float tanHalfH = tanHalfV * safeAspect;

            Vector3 IntersectPlaneZ(float vxNorm, float vyNorm, float targetZ)
            {
                float ndcX = vxNorm * 2f - 1f;
                float ndcY = vyNorm * 2f - 1f;
                Vector3 dir = camRot * new Vector3(ndcX * tanHalfH, ndcY * tanHalfV, 1f);
                if (Mathf.Abs(dir.z) < 0.0001f)
                    return new Vector3(rightCorner ? 3.52f : -3.52f, 4.08f, targetZ);
                float t = (targetZ - camPosLocal.z) / dir.z;
                return camPosLocal + dir * t;
            }

            float vxEdge = rightCorner ? (1f + overscan) : -overscan;
            Vector3 hitTop = IntersectPlaneZ(vxEdge, 1f + overscan, zStage);

            // Account for the quad's +13 deg X tilt so the bottom-outer vertex also stays sealed outside the viewport!
            Vector3 botDelta = ForegroundFramePropRotation * new Vector3(0f, -Mathf.Max(0.1f, sizeY), 0f);
            Vector3 hitBot = IntersectPlaneZ(vxEdge, 0.35f, zStage + botDelta.z);

            float outwardX = Mathf.Min(0f, insetX);
            float outwardY = Mathf.Min(0f, insetY);
            float cornerX = rightCorner
                ? Mathf.Max(hitTop.x, hitBot.x) - outwardX
                : Mathf.Min(hitTop.x, hitBot.x) + outwardX;
            float cornerY = hitTop.y - outwardY;
            return new Vector3(cornerX, cornerY, zStage);
        }

        private void UpdateForegroundFramePropAnchors(Vector3 camPosWorld, Quaternion camRot, float fovDeg, float aspect)
        {
            if (_fgFrameProps.Count == 0) return;
            Vector3 camPosLocal = camPosWorld - StageOrigin;
            for (int i = 0; i < _fgFrameProps.Count; i++)
            {
                var entry = _fgFrameProps[i];
                if (entry == null || entry.Transform == null) continue;
                entry.Transform.localPosition = ComputeForegroundCornerLocalPosition(
                    camPosLocal, camRot, fovDeg, aspect,
                    entry.RightCorner, entry.SizeY, entry.InsetX, entry.InsetY, entry.ZStage) + Vector3.up * _portraitCanopyLift;
            }
        }

        /// <summary>
        /// Spawns a Layer 0 Foreground Bokeh Framing silhouette prop anchored cleanly into the upper-left or upper-right
        /// corner in front of the focal plane (z ≈ -5.55), writing to depth (AlphaTest, ShadowCastingMode.Off) so URP Bokeh DOF
        /// softens it authentically and dynamically tracks the camera frustum edge across all aspect ratios without ever showing a seam!
        /// </summary>
        private void SpawnForegroundFrameProp(
            Transform parent, string name, string resourcePath,
            bool rightCorner, float sizeX, float sizeY,
            float insetX = 0f, float insetY = 0f, float zStage = -5.58f)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            if (_fgTopLeftQuad == null)
            {
                _fgTopLeftQuad = new Mesh { name = "HD2D_FgTopLeftQuad" };
                _fgTopLeftQuad.vertices = new[]
                {
                    new Vector3(0f, -1f, 0f),
                    new Vector3(1f, -1f, 0f),
                    new Vector3(1f,  0f, 0f),
                    new Vector3(0f,  0f, 0f),
                };
                _fgTopLeftQuad.normals = new[]
                {
                    new Vector3(0f, 0.25f, -0.968f),
                    new Vector3(0f, 0.25f, -0.968f),
                    new Vector3(0f, 0.25f, -0.968f),
                    new Vector3(0f, 0.25f, -0.968f),
                };
                _fgTopLeftQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _fgTopLeftQuad.uv = new[]
                {
                    new Vector2(0.002f, 0.002f),
                    new Vector2(0.998f, 0.002f),
                    new Vector2(0.998f, 0.998f),
                    new Vector2(0.002f, 0.998f),
                };
            }
            if (_fgTopRightQuad == null)
            {
                _fgTopRightQuad = new Mesh { name = "HD2D_FgTopRightQuad" };
                _fgTopRightQuad.vertices = new[]
                {
                    new Vector3(-1f, -1f, 0f),
                    new Vector3( 0f, -1f, 0f),
                    new Vector3( 0f,  0f, 0f),
                    new Vector3(-1f,  0f, 0f),
                };
                _fgTopRightQuad.normals = new[]
                {
                    new Vector3(0f, 0.25f, -0.968f),
                    new Vector3(0f, 0.25f, -0.968f),
                    new Vector3(0f, 0.25f, -0.968f),
                    new Vector3(0f, 0.25f, -0.968f),
                };
                _fgTopRightQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                // Horizontally mirror UVs so top-left artwork anchors cleanly into the top-right screen corner!
                _fgTopRightQuad.uv = new[]
                {
                    new Vector2(0.998f, 0.002f),
                    new Vector2(0.002f, 0.002f),
                    new Vector2(0.002f, 0.998f),
                    new Vector2(0.998f, 0.998f),
                };
            }

            Vector3 initCamLocal = new Vector3(0f, 3.85f, -13.20f);
            Quaternion initCamRot = Quaternion.LookRotation((new Vector3(0f, 0.72f, 0.35f) - initCamLocal).normalized, Vector3.up);
            float initFov = _mainCam != null && _mainCam.fieldOfView > 5f ? _mainCam.fieldOfView : 28f;
            float initAspect = _mainCam != null && _mainCam.aspect > 0.1f ? _mainCam.aspect : (16f / 9f);
            Vector3 initialPos = ComputeForegroundCornerLocalPosition(
                initCamLocal, initCamRot, initFov, initAspect, rightCorner, sizeY, insetX, insetY, zStage);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = initialPos;
            go.transform.localRotation = ForegroundFramePropRotation;
            go.transform.localScale = new Vector3(sizeX, sizeY, 1f);

            _fgFrameProps.Add(new ForegroundFramePropEntry
            {
                Transform = go.transform,
                RightCorner = rightCorner,
                SizeY = sizeY,
                InsetX = insetX,
                InsetY = insetY,
                ZStage = zStage,
            });

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = rightCorner ? _fgTopRightQuad : _fgTopLeftQuad;
            var mr = go.AddComponent<MeshRenderer>();

            var shader = Shader.Find("RainbowEngine/NeoPixelSpriteLit")
                ?? Resources.Load<Shader>("Shaders/NeoPixelSpriteLit")
                ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader) { name = $"{name}_FgMat" };
            mat.SetTexture("_BaseMap", tex);
            var nrm = HD2DSpriteSource.LoadPropNormal(resourcePath);
            if (mat.HasProperty("_HasNormalMap"))
            {
                if (nrm != null)
                {
                    mat.SetTexture("_NormalMap", nrm);
                    mat.SetFloat("_HasNormalMap", 1f);
                    mat.SetFloat("_NormalStrength", 0.72f);
                }
                else mat.SetFloat("_HasNormalMap", 0f);
                mat.SetFloat("_RimStrength", 0.42f);
                mat.SetFloat("_SpecStrength", 0.14f);
                mat.SetFloat("_AmbientLift", 0.02f);
            }
            mat.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.96f, 1f));
            mat.SetFloat("_Cutoff", 0.38f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_OcclusionSilhouette")) mat.SetFloat("_OcclusionSilhouette", 0f);
            if (mat.HasProperty("_CharacterStencilWrite")) mat.SetFloat("_CharacterStencilWrite", 0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest + 2;

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>
        /// Spawns a crisp 2-band hand-drawn anime cel-shaded living flame using RainbowEngine/NeoPixelCelFlame
        /// so braziers, adventurer torches, sacred urns, and demon beacons burn with true dynamic tongues instead of static paint.
        /// </summary>
        private static void SpawnLivingCelFlame(
            Transform parent, string name, Vector3 localPos,
            float width, float height,
            Color coreCol, Color midCol, Color tipCol,
            float speed = 4.6f, float windLean = 0.16f, float phase = 0f)
        {
            var shader = Shader.Find("RainbowEngine/NeoPixelCelFlame")
                ?? Resources.Load<Shader>("Shaders/NeoPixelCelFlame");
            if (shader == null) return;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            go.transform.localScale = new Vector3(width, height, 1f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildBottomCenteredUnitQuad();
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(shader) { name = $"{name}_CelFlameMat" };
            mat.SetColor("_CoreColor", coreCol);
            mat.SetColor("_MidColor", midCol);
            mat.SetColor("_TipColor", tipCol);
            mat.SetFloat("_Speed", speed);
            mat.SetFloat("_WindLean", windLean);
            mat.SetFloat("_Phase", phase);
            mat.SetFloat("_Intensity", 0.96f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Mesh _bottomCenteredQuad;
        private static Mesh BuildBottomCenteredUnitQuad()
        {
            if (_bottomCenteredQuad != null) return _bottomCenteredQuad;
            _bottomCenteredQuad = new Mesh { name = "HD2D_BottomCenteredQuad" };
            _bottomCenteredQuad.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3( 0.5f, 0f, 0f),
                new Vector3( 0.5f, 1f, 0f),
                new Vector3(-0.5f, 1f, 0f),
            };
            _bottomCenteredQuad.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            _bottomCenteredQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _bottomCenteredQuad.RecalculateNormals();
            return _bottomCenteredQuad;
        }

        private static Texture2D _butterflyTex;
        private static Texture2D GetPaintedButterflyTexture()
        {
            if (_butterflyTex != null) return _butterflyTex;
            const int w = 48, h = 36;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float ax = Mathf.Abs(nx);
                    // Upper & lower butterfly wing silhouettes with crisp dark ink outline
                    float upper = Mathf.Sqrt(Mathf.Pow((ax - 0.44f) / 0.48f, 2f) + Mathf.Pow((ny - 0.24f) / 0.52f, 2f));
                    float lower = Mathf.Sqrt(Mathf.Pow((ax - 0.34f) / 0.34f, 2f) + Mathf.Pow((ny + 0.36f) / 0.38f, 2f));
                    float body = Mathf.Sqrt(Mathf.Pow(ax / 0.08f, 2f) + Mathf.Pow(ny / 0.52f, 2f));
                    float d = Mathf.Min(Mathf.Min(upper, lower), body);
                    if (d > 1.02f) { tex.SetPixel(x, y, Color.clear); continue; }
                    float a = 1f - Mathf.SmoothStep(0.86f, 1.02f, d);
                    Color col = body < 0.92f
                        ? new Color(0.24f, 0.16f, 0.10f, a)
                        : (d > 0.78f ? new Color(0.38f, 0.24f, 0.10f, a) : Color.Lerp(new Color(1.0f, 0.94f, 0.62f, a), new Color(1.0f, 0.74f, 0.28f, a), ax));
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            _butterflyTex = tex;
            return _butterflyTex;
        }

        private void SpawnMeadowButterflies(Transform parent, Shader unlitShader)
        {
            var tex = GetPaintedButterflyTexture();
            Vector3[] centers = { new Vector3(-3.35f, 1.25f, 2.35f), new Vector3(3.75f, 1.15f, 2.45f), new Vector3(-0.35f, 1.55f, 3.10f) };
            Color[] tints = { new Color(1.00f, 0.90f, 0.46f, 0.92f), new Color(1.00f, 0.98f, 0.88f, 0.88f), new Color(0.98f, 0.78f, 0.42f, 0.86f) };
            for (int i = 0; i < centers.Length; i++)
            {
                var go = new GameObject($"MeadowButterfly_{i}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = centers[i];
                go.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
                var mr = go.AddComponent<MeshRenderer>();
                var mat = CreateAmbientTransparentMat(unlitShader, $"MeadowButterflyMat_{i}", tex, tints[i], Vector2.one, false, -11);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _ambientButterflies.Add(new AmbientButterflyEntry
                {
                    Tf = go.transform,
                    Mat = mat,
                    Center = centers[i],
                    BaseColor = tints[i],
                    SpanX = 0.85f + i * 0.22f,
                    SpanY = 0.34f + (i % 2) * 0.12f,
                    Speed = 0.68f + i * 0.14f,
                    Phase = i * 2.15f,
                    BaseW = 0.22f - i * 0.015f,
                    BaseH = 0.17f - i * 0.01f,
                });
            }
        }

        private void SpawnLanternFireflies(Transform parent, Shader unlitShader, Vector3 lanternCenter, int count = 7)
        {
            var tex = JRPGUiArt.BokehOrbTexture;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"MistyLanternFirefly_{i}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = lanternCenter;
                go.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
                var mr = go.AddComponent<MeshRenderer>();
                Color col = (i % 2 == 0)
                    ? new Color(1.00f, 0.90f, 0.42f, 0.88f)
                    : new Color(0.68f, 1.00f, 0.72f, 0.84f);
                var mat = CreateAmbientTransparentMat(unlitShader, $"MistyFireflyMat_{i}", tex, col, Vector2.one, true, -11);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _ambientFireflies.Add(new AmbientFireflyEntry
                {
                    Tf = go.transform,
                    Mat = mat,
                    Center = lanternCenter + new Vector3(0f, 0.25f + (i % 3) * 0.22f, -0.35f),
                    BaseColor = col,
                    RadiusX = 0.85f + (i % 4) * 0.42f,
                    RadiusY = 0.36f + (i % 3) * 0.18f,
                    RadiusZ = 0.45f + (i % 2) * 0.30f,
                    Speed = 0.48f + (i % 4) * 0.16f,
                    Phase = i * 1.18f,
                    BaseSize = 0.10f + (i % 3) * 0.032f,
                });
            }
        }

        private static Texture2D _waterRippleTex;
        private static Texture2D GetWaterRippleRingTexture()
        {
            if (_waterRippleTex != null) return _waterRippleTex;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float r = Mathf.Sqrt(Mathf.Pow((x - half) / half, 2f) + Mathf.Pow((y - half) / half, 2f));
                    float outer = Mathf.Exp(-Mathf.Pow((r - 0.84f) * 11f, 2f));
                    float inner = Mathf.Exp(-Mathf.Pow((r - 0.52f) * 10f, 2f)) * 0.55f;
                    float a = Mathf.Clamp01(outer + inner) * (r < 0.98f ? 1f : 0f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _waterRippleTex = tex;
            return _waterRippleTex;
        }

        private void SpawnCavernWaterDrips(Transform parent, Shader unlitShader)
        {
            Vector3[] spots =
            {
                new Vector3(-1.35f, 0.022f, 1.35f),
                new Vector3( 0.85f, 0.022f, 0.95f),
                new Vector3(-3.15f, 0.022f, 2.20f),
            };
            float[] periods = { 3.4f, 4.1f, 4.8f };
            var ringTex = GetWaterRippleRingTexture();
            var dropTex = JRPGUiArt.BokehOrbTexture;

            for (int i = 0; i < spots.Length; i++)
            {
                Color c = new Color(0.62f, 0.92f, 1.00f, 0.72f);
                var dropGo = new GameObject($"CavernWaterDrop_{i}");
                dropGo.transform.SetParent(parent, false);
                dropGo.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
                var dmr = dropGo.AddComponent<MeshRenderer>();
                var dMat = CreateAmbientTransparentMat(unlitShader, $"CavernDropMat_{i}", dropTex, c, Vector2.one, true, -11);
                dmr.sharedMaterial = dMat;
                dmr.shadowCastingMode = ShadowCastingMode.Off;

                var ripGo = new GameObject($"CavernWaterRipple_{i}");
                ripGo.transform.SetParent(parent, false);
                ripGo.transform.localPosition = spots[i];
                ripGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ripGo.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
                var rmr = ripGo.AddComponent<MeshRenderer>();
                var rMat = CreateAmbientTransparentMat(unlitShader, $"CavernRippleMat_{i}", ringTex, c, Vector2.one, true, -10);
                rmr.sharedMaterial = rMat;
                rmr.shadowCastingMode = ShadowCastingMode.Off;

                _ambientWaterDrips.Add(new AmbientWaterDripEntry
                {
                    DropTf = dropGo.transform,
                    DropMat = dMat,
                    RippleTf = ripGo.transform,
                    RippleMat = rMat,
                    GroundPos = spots[i],
                    StartY = 4.65f,
                    Period = periods[i],
                    Phase = i * 1.45f,
                    FallDur = 0.62f,
                    RippleDur = 0.95f,
                    Color = c,
                });
            }
        }

        /// <summary>
        /// Soft atmospheric cloud sheet-lightning glow synchronized to DemonDistantThunderRimLight,
        /// illuminating the crisp hand-painted violet lightning already inside arena_sky_demon.png
        /// without superimposing a mismatched low-res procedural lightning polyline.
        /// </summary>
        private void SpawnDemonSkySheetFlash(Transform parent, Shader unlitShader, Vector3 localPos, Vector2 size, Color flashTint, float phase)
        {
            var go = new GameObject("DemonSkySheetFlash");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = HD2DBattleActorView.BuildCenteredUnitQuad();
            var mr = go.AddComponent<MeshRenderer>();
            Color c = new Color(flashTint.r, flashTint.g, flashTint.b, 0f);
            var mat = CreateAmbientTransparentMat(unlitShader, "DemonSkySheetFlashMat", GetSoftRadialGlowTexture(), c, Vector2.one, true, -14);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _ambientLightnings.Add(new AmbientLightningEntry
            {
                Mat = mat,
                BaseColor = flashTint,
                Phase = phase,
                Period = 6.4f,
            });
        }

        private void UpdateAmbientMotion(float dt)
        {
            float t = Time.time;
            float dimFade = Mathf.Lerp(1f, 0.14f, _dimCurrent);
            float ptDimScale = Mathf.Lerp(0.16f, 1f, 1f - _dimCurrent);

            // Living dynamic arena point lights (organic brazier/lantern fire flicker, crystal harmonic pulse, distant thunder rim!)
            for (int i = 0; i < _arenaPointLights.Count; i++)
            {
                var dl = _arenaPointLights[i];
                if (dl.Light == null) continue;
                float mod;
                float colMix;
                if (dl.IsThunderRim)
                {
                    float cyc = ((t + dl.Phase) % 6.4f) / 6.4f;
                    float flash = cyc < 0.08f ? Mathf.Sin((cyc / 0.08f) * Mathf.PI) : 0f;
                    float echo = (cyc > 0.11f && cyc < 0.17f) ? Mathf.Sin(((cyc - 0.11f) / 0.06f) * Mathf.PI) * 0.55f : 0f;
                    float pulse = Mathf.Clamp01(flash + echo);
                    mod = 0.25f + pulse * 1.45f;
                    colMix = pulse;
                }
                else
                {
                    float w1 = Mathf.Sin(t * dl.FlickerFreq + dl.Phase);
                    float w2 = Mathf.Sin(t * dl.FlickerFreq * 2.31f + dl.Phase * 1.7f + 0.9f);
                    float wave = w1 * 0.65f + w2 * 0.35f;
                    mod = 1f + wave * dl.FlickerAmp;
                    colMix = wave * 0.5f + 0.5f;
                    if (dl.PosJitter > 0.0001f && dl.Tf != null)
                    {
                        dl.Tf.localPosition = dl.BaseLocalPos + new Vector3(
                            Mathf.Sin(t * dl.FlickerFreq * 1.4f + dl.Phase) * dl.PosJitter,
                            Mathf.Cos(t * dl.FlickerFreq * 1.9f + dl.Phase) * dl.PosJitter * 0.7f,
                            0f);
                    }
                }
                dl.Light.intensity = dl.BaseIntensity * mod * ptDimScale;
                dl.Light.color = Color.Lerp(dl.BaseColor, dl.AltColor, colMix);
                if (dl.HaloMat != null)
                {
                    float haloMod = Mathf.Clamp(0.82f + (mod - 1f) * 0.85f, 0.45f, 1.35f);
                    dl.HaloMat.SetColor("_BaseColor", new Color(
                        dl.HaloBaseColor.r,
                        dl.HaloBaseColor.g,
                        dl.HaloBaseColor.b,
                        dl.HaloBaseColor.a * haloMod * dimFade));
                }
            }

            for (int i = 0; i < _ambientScrollLayers.Count; i++)
            {
                var l = _ambientScrollLayers[i];
                if (l.Mat == null) continue;
                l.UvOffset += l.UvSpeed * dt;
                l.UvOffset.x -= Mathf.Floor(l.UvOffset.x);
                l.UvOffset.y -= Mathf.Floor(l.UvOffset.y);
                l.Mat.SetTextureOffset("_BaseMap", l.UvOffset);
                float pulse = l.PulseAmp > 0f ? (1f + Mathf.Sin(t * l.PulseFreq + l.Phase) * l.PulseAmp) : 1f;
                l.Mat.SetColor("_BaseColor", new Color(l.BaseColor.r, l.BaseColor.g, l.BaseColor.b, l.BaseColor.a * pulse * dimFade));
            }

            for (int i = 0; i < _ambientBirds.Count; i++)
            {
                var b = _ambientBirds[i];
                if (b.Tf == null) continue;
                Vector3 pos = b.Tf.localPosition;
                pos.x += b.Speed * dt;
                if (b.Speed > 0f && pos.x > b.MaxX) pos.x = b.MinX;
                else if (b.Speed < 0f && pos.x < b.MinX) pos.x = b.MaxX;
                pos.y = b.BaseY + Mathf.Sin(t * b.BobFreq + b.Phase) * b.BobAmp;
                pos.z = b.Z;
                b.Tf.localPosition = pos;
                float flap = 0.70f + 0.34f * Mathf.Sin(t * b.FlapFreq + b.Phase);
                b.Tf.localScale = new Vector3(b.BaseW, b.BaseH * flap, 1f);
                if (b.Mat != null)
                    b.Mat.SetColor("_BaseColor", new Color(b.BaseColor.r, b.BaseColor.g, b.BaseColor.b, b.BaseColor.a * dimFade));
            }

            for (int i = 0; i < _ambientSways.Count; i++)
            {
                var s = _ambientSways[i];
                if (s.Tf == null) continue;
                float wave = Mathf.Sin(t * s.Freq + s.Phase);
                float wave2 = Mathf.Sin(t * s.Freq * 1.63f + s.Phase * 1.3f);
                if (s.BobY > 0.0001f)
                    s.Tf.localPosition = new Vector3(s.BasePos.x, s.BasePos.y + wave * s.BobY, s.BasePos.z);
                if (s.SwayXDeg > 0.001f || s.SwayZDeg > 0.001f)
                    s.Tf.localRotation = Quaternion.Euler(s.BaseTiltX + wave2 * s.SwayXDeg, 0f, wave * s.SwayZDeg);
                if (s.OptionalMat != null)
                    s.OptionalMat.SetColor("_BaseColor", new Color(s.BaseColor.r, s.BaseColor.g, s.BaseColor.b, s.BaseColor.a * dimFade));
            }

            for (int i = 0; i < _ambientRiftPulses.Count; i++)
            {
                var r = _ambientRiftPulses[i];
                if (r.Mat == null) continue;
                float cyc = ((t + r.Phase) % r.Period) / r.Period;
                // Calm smooth swell peaking briefly once per period (atmospheric, never harsh strobe!)
                float env = cyc < 0.24f ? Mathf.Sin((cyc / 0.24f) * Mathf.PI) : 0f;
                env *= env;
                float a = Mathf.Lerp(r.BaseAlpha, r.PeakAlpha, env) * dimFade;
                r.Mat.SetColor("_BaseColor", new Color(r.BaseColor.r, r.BaseColor.g, r.BaseColor.b, a));
            }

            for (int i = 0; i < _ambientMeshWaves.Count; i++)
            {
                var mw = _ambientMeshWaves[i];
                if (mw.Mesh == null) continue;
                var bv = mw.BaseVerts;
                var wv = mw.WorkVerts;
                var uvs = mw.Uvs;
                var ws = mw.Weights;
                int n = bv.Length;
                float tf = t * mw.Freq + mw.Phase;

                if (mw.Mode == MeshWaveMode.TopPinnedBanner)
                {
                    // Natural gusting twilight breeze envelope (swells and relaxes smoothly every ~5s, iron bar remains bolted!)
                    float gustEnv = 0.72f + 0.42f * Mathf.Sin(t * 0.68f + mw.Phase * 1.3f) + 0.18f * Mathf.Sin(t * 1.55f + mw.Phase);
                    for (int k = 0; k < n; k++)
                    {
                        float w = ws[k];
                        if (w <= 0.0001f) { wv[k] = bv[k]; continue; }
                        float u = uvs[k].x;
                        float v = uvs[k].y;
                        // Downward-traveling silk cloth wave along the hanging tapestry
                        float travel = tf - v * 6.4f + u * 2.2f;
                        float dx = Mathf.Sin(travel * 0.72f + 0.8f) * mw.AmpX * w * gustEnv;
                        float dy = Mathf.Cos(travel) * mw.AmpY * w * gustEnv;
                        float dz = Mathf.Sin(travel) * mw.AmpZ * w * gustEnv;
                        wv[k] = new Vector3(bv[k].x + dx, bv[k].y + dy, bv[k].z + dz);
                    }
                }
                else
                {
                    for (int k = 0; k < n; k++)
                    {
                        float w = ws[k];
                        if (w <= 0.0001f) { wv[k] = bv[k]; continue; }
                        float u = uvs[k].x;
                        float v = uvs[k].y;
                        // Soft multi-cluster organic leaf rustle (never rocks trunk or grounded base!)
                        float gust = Mathf.Sin(tf + u * 3.8f + v * 2.6f);
                        float flutter = Mathf.Sin(tf * 1.85f - u * 6.2f + v * 4.1f);
                        float dx = (gust * 0.72f + flutter * 0.28f) * mw.AmpX * w;
                        float dy = flutter * mw.AmpY * w;
                        float dz = gust * mw.AmpZ * w;
                        wv[k] = new Vector3(bv[k].x + dx, bv[k].y + dy, bv[k].z + dz);
                    }
                }
                mw.Mesh.vertices = wv;
            }

            // Orbiting warm-lantern fireflies (Lissajous drift + individual bioluminescent breathing!)
            for (int i = 0; i < _ambientFireflies.Count; i++)
            {
                var ff = _ambientFireflies[i];
                if (ff.Tf == null) continue;
                float u = t * ff.Speed + ff.Phase;
                ff.Tf.localPosition = ff.Center + new Vector3(
                    Mathf.Sin(u) * ff.RadiusX + Mathf.Cos(u * 1.7f) * ff.RadiusX * 0.25f,
                    Mathf.Sin(u * 1.35f + 0.8f) * ff.RadiusY,
                    Mathf.Cos(u * 0.85f) * ff.RadiusZ);
                float glow = 0.25f + 0.75f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2.35f + ff.Phase * 2.1f), 2f);
                float sz = ff.BaseSize * (0.78f + 0.36f * glow);
                ff.Tf.localScale = new Vector3(sz, sz, 1f);
                if (ff.Mat != null)
                    ff.Mat.SetColor("_BaseColor", new Color(ff.BaseColor.r, ff.BaseColor.g, ff.BaseColor.b, ff.BaseColor.a * glow * dimFade));
            }

            // Cavern subterranean falling water droplets + expanding wet-stone ripple rings!
            for (int i = 0; i < _ambientWaterDrips.Count; i++)
            {
                var wd = _ambientWaterDrips[i];
                if (wd.DropTf == null || wd.RippleTf == null) continue;
                float cyc = (t + wd.Phase) % wd.Period;
                if (cyc < wd.FallDur)
                {
                    float f = cyc / wd.FallDur;
                    float y = Mathf.Lerp(wd.StartY, wd.GroundPos.y + 0.05f, f * f);
                    wd.DropTf.localPosition = new Vector3(wd.GroundPos.x, y, wd.GroundPos.z);
                    wd.DropTf.localScale = new Vector3(0.045f, 0.14f + f * 0.08f, 1f);
                    wd.DropMat.SetColor("_BaseColor", new Color(wd.Color.r, wd.Color.g, wd.Color.b, wd.Color.a * Mathf.SmoothStep(0f, 0.15f, f) * dimFade));
                    wd.RippleMat.SetColor("_BaseColor", new Color(wd.Color.r, wd.Color.g, wd.Color.b, 0f));
                }
                else
                {
                    wd.DropMat.SetColor("_BaseColor", new Color(wd.Color.r, wd.Color.g, wd.Color.b, 0f));
                    float rf = (cyc - wd.FallDur) / wd.RippleDur;
                    if (rf < 1f)
                    {
                        float sc = Mathf.Lerp(0.16f, 1.08f, 1f - Mathf.Pow(1f - rf, 1.8f));
                        wd.RippleTf.localScale = new Vector3(sc, sc * 0.72f, 1f);
                        float ra = Mathf.Pow(1f - rf, 1.4f) * wd.Color.a * 0.85f * dimFade;
                        wd.RippleMat.SetColor("_BaseColor", new Color(wd.Color.r, wd.Color.g, wd.Color.b, ra));
                    }
                    else
                    {
                        wd.RippleMat.SetColor("_BaseColor", new Color(wd.Color.r, wd.Color.g, wd.Color.b, 0f));
                    }
                }
            }

            // Fluttering painted meadow butterflies weaving gently above wildflower beds!
            for (int i = 0; i < _ambientButterflies.Count; i++)
            {
                var bf = _ambientButterflies[i];
                if (bf.Tf == null) continue;
                float u = t * bf.Speed + bf.Phase;
                float dx = Mathf.Sin(u) * bf.SpanX;
                float dy = Mathf.Sin(u * 2.15f + 0.5f) * bf.SpanY + Mathf.Abs(Mathf.Sin(t * 7.4f + bf.Phase)) * 0.04f;
                float dz = Mathf.Cos(u * 0.8f) * 0.35f;
                bf.Tf.localPosition = bf.Center + new Vector3(dx, dy, dz);
                float wing = 0.28f + 0.72f * Mathf.Abs(Mathf.Sin(t * 9.5f + bf.Phase));
                float tiltZ = Mathf.Cos(u) * 16f;
                bf.Tf.localRotation = Quaternion.Euler(14f, 0f, tiltZ);
                bf.Tf.localScale = new Vector3(bf.BaseW * wing, bf.BaseH, 1f);
                if (bf.Mat != null)
                    bf.Mat.SetColor("_BaseColor", new Color(bf.BaseColor.r, bf.BaseColor.g, bf.BaseColor.b, bf.BaseColor.a * dimFade));
            }

            // Synchronized distant Demon Hall eclipse sky lightning fork flash!
            for (int i = 0; i < _ambientLightnings.Count; i++)
            {
                var lt = _ambientLightnings[i];
                if (lt.Mat == null) continue;
                float cyc = ((t + lt.Phase) % lt.Period) / lt.Period;
                float flash = cyc < 0.08f ? Mathf.Sin((cyc / 0.08f) * Mathf.PI) : 0f;
                float echo = (cyc > 0.11f && cyc < 0.17f) ? Mathf.Sin(((cyc - 0.11f) / 0.06f) * Mathf.PI) * 0.60f : 0f;
                float a = Mathf.Clamp01(flash + echo) * lt.BaseColor.a * dimFade;
                lt.Mat.SetColor("_BaseColor", new Color(lt.BaseColor.r, lt.BaseColor.g, lt.BaseColor.b, a));
            }
        }

        /// <summary>
        /// bgId = 1 · Original effect/1.png 1:1 HD-2D Upgrade: Sunlit Emerald Meadow, Dirt Trail, Flanking Oaks & Distant Alpine Horizon.
        /// </summary>
        private void BuildMeadowFieldDiorama(Transform parent, RainbowEngine.Core.Models.BattleArenaThemeDef theme)
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Resources.Load<Shader>("Shaders/NeoPixelStageLit")
                ?? Shader.Find("Standard");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");

            string floorPath = !string.IsNullOrEmpty(theme?.FloorTex) ? theme.FloorTex : "BattleArt/MeadowField/arena_floor_meadow";
            var grassTex = Resources.Load<Texture2D>(floorPath);
            var skyTex = Resources.Load<Texture2D>(!string.IsNullOrEmpty(theme?.SkyTex) ? theme.SkyTex : "BattleArt/MeadowField/arena_sky_meadow");

            var meadowMat = CreateNeoPixelStageMat(
                "MeadowGrassMat", grassTex, floorPath, new Vector2(5.8f, 3.6f),
                ToColor(theme?.StoneTint, new Color(0.92f, 0.95f, 0.88f)),
                0.08f, 0.52f, 0.08f, new Color(0.34f, 0.50f, 0.64f, 1f));

            var woodMat = CreateNeoPixelStageMat(
                "MeadowFenceWoodMat", null, null, Vector2.one,
                new Color(0.38f, 0.26f, 0.16f),
                0.08f, 0.0f, 0.08f, new Color(0.36f, 0.48f, 0.64f, 1f));

            // 1. EXPANSIVE SHADED FOREST-MEADOW GRASSLAND DECK (seamless foreground, zero dark trench!)
            CreateStageBox(parent, "MeadowMainGround", new Vector3(0f, -0.40f, -0.25f), new Vector3(23.5f, 0.80f, 11.40f), meadowMat, false);

            // 2. ORGANIC SHADED WOODLAND EARTH TRAIL (uses NeoPixelStageLit decal so oak canopy & cloud shadows sweep across the road!)
            var pathGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            pathGo.name = "MeadowDirtTrail";
            pathGo.transform.SetParent(parent, false);
            pathGo.transform.localPosition = new Vector3(0f, 0.014f, -0.06f);
            pathGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pathGo.transform.localScale = new Vector3(21.0f, 3.05f, 1f);
            Destroy(pathGo.GetComponent<Collider>());
            var pathMat = CreateNeoPixelStageDecalMat(
                "MeadowDirtTrailMat", CreateMeadowDirtPathTexture(),
                new Color(1.06f, 1.02f, 0.96f, 0.92f),
                0.06f, 0.05f, new Color(0.36f, 0.46f, 0.62f, 1f), -12);
            var pmr = pathGo.GetComponent<MeshRenderer>();
            pmr.sharedMaterial = pathMat;
            pmr.shadowCastingMode = ShadowCastingMode.Off;
            pmr.receiveShadows = true;

            // 3. ASYMMETRIC WOODLAND TRAIL COMPOSITION (Sheltered Left Oak Grove + Rustic Pasture Fence <-> Open Right Alpine Valley + Roadside Signpost!)
            Color meadowCanopyShadow = new Color(0.05f, 0.14f, 0.09f, 0.56f);
            // Weathered pasture fence curves ONLY along the left-rear woodland edge (breaks left/right symmetry!)
            float[] fenceXs = { -4.25f, -2.55f, -0.95f };
            for (int i = 0; i < fenceXs.Length; i++)
            {
                Vector3 fPos = new Vector3(fenceXs[i], -0.04f, 3.92f + i * 0.14f);
                SpawnPropContactShadow(parent, unlitShader, $"MeadowFenceShadow_{i}", fPos, 1.85f, 0.72f, new Color(0.05f, 0.14f, 0.09f, 0.48f));
                var fGo = new GameObject($"MeadowCelFence_{i}");
                fGo.transform.SetParent(parent, false);
                fGo.transform.localPosition = fPos;
                var fpb = fGo.AddComponent<HD2DPropBillboard>();
                fpb.Initialize("BattleArt/MeadowField/arena_prop_meadow_fence", 1.65f, 1.45f, 14f, false);
            }

            // Right-rear asymmetric landmark: Hand-painted rustic wooden crossroad signpost & mossy milestone boulder
            {
                Vector3 spPos = new Vector3(4.95f, -0.06f, 3.05f);
                SpawnPropContactShadow(parent, unlitShader, "MeadowSignpost_Shadow", new Vector3(spPos.x, 0f, spPos.z - 0.06f), 2.15f, 0.95f, new Color(0.05f, 0.14f, 0.09f, 0.56f));
                var spGo = new GameObject("MeadowRoadSignpost");
                spGo.transform.SetParent(parent, false);
                spGo.transform.localPosition = spPos;
                var spb = spGo.AddComponent<HD2DPropBillboard>();
                spb.Initialize("BattleArt/MeadowField/arena_prop_meadow_signpost", 2.05f, 2.15f, 15f, false);
            }

            // 4. CONTINUOUS LAYERED WOODLAND HEDGEROW BANK (alternating distinct cel bush & wild-rose briar variants — ZERO copy-paste!)
            void SpawnMeadowBush(string name, string resPath, Vector3 pos, float w, float h, float tilt = 13f)
            {
                SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", pos, Mathf.Abs(w) * 1.05f, 1.15f, new Color(0.05f, 0.14f, 0.09f, 0.50f));
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize(resPath, w, h, tilt, false);
            }
            const string bushA = "BattleArt/MeadowField/arena_prop_meadow_bush";
            const string bushB = "BattleArt/MeadowField/arena_prop_meadow_bush_var";
            // Stepped organic bush ridge higher on the wooded left, airy & varied across the open right valley
            SpawnMeadowBush("MeadowHedge_FarL",  bushA, new Vector3(-6.25f, -0.08f, 4.95f),  3.70f, 3.95f, 12f);
            SpawnMeadowBush("MeadowHedge_MidL",  bushB, new Vector3(-3.55f, -0.08f, 4.78f),  3.55f, 3.25f, 12f);
            SpawnMeadowBush("MeadowHedge_CtrL",  bushA, new Vector3(-1.15f, -0.10f, 5.08f), -3.20f, 3.15f, 12f);
            SpawnMeadowBush("MeadowHedge_CtrR",  bushB, new Vector3( 1.45f, -0.12f, 5.02f), -3.45f, 2.75f, 12f);
            SpawnMeadowBush("MeadowHedge_MidR",  bushA, new Vector3( 3.85f, -0.12f, 4.96f),  3.35f, 2.85f, 12f);
            SpawnMeadowBush("MeadowHedge_FarR",  bushB, new Vector3( 6.35f, -0.10f, 4.88f),  3.75f, 3.20f, 12f);

            // 4b. LAYER 1 ROADSIDE WILDFLOWERS & MOSSY FIELDSTONES (grounds dirt trail organically, 100% clear of fighter slots!)
            void SpawnMeadowWildflowers(string name, Vector3 pos, float w, float h)
            {
                SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.04f), Mathf.Abs(w) * 0.92f, 0.56f, new Color(0.05f, 0.14f, 0.09f, 0.42f));
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/MeadowField/arena_prop_meadow_wildflowers", w, h, 17f, false);
            }
            SpawnMeadowWildflowers("MeadowWildflowers_RearL", new Vector3(-3.95f, -0.05f,  2.55f),  1.45f, 1.15f);
            SpawnMeadowWildflowers("MeadowWildflowers_RearC", new Vector3( 1.25f, -0.05f,  3.25f), -1.32f, 1.04f);
            SpawnMeadowWildflowers("MeadowWildflowers_RearR", new Vector3( 5.45f, -0.05f,  2.25f),  1.52f, 1.20f);

            void SpawnMeadowTree(string name, Vector3 pos, float w, float h, float tilt = 16f, bool addShadow = true)
            {
                if (addShadow)
                    SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.10f), Mathf.Abs(w) * 1.02f, Mathf.Abs(w) * 0.50f, meadowCanopyShadow);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/MeadowField/arena_prop_meadow_tree", w, h, tilt, false);
            }
            // Crisp undistorted woodland oaks on the LEFT flank + Layer 0 foreground bokeh oak bough!
            SpawnMeadowTree("MeadowOak_GrandL",  new Vector3(-5.55f, -0.08f, 3.40f),  4.10f, 4.35f, 14f, true);
            SpawnMeadowTree("MeadowOak_FarL",    new Vector3(-7.45f, -0.10f, 4.55f), -4.55f, 4.75f, 12f, true);
            SpawnMeadowTree("MeadowShrub_ForeL", new Vector3(-6.35f, -0.42f, -1.80f), 2.15f, 1.90f, 18f, false);

            // LAYER 0 FOREGROUND BOKEH FRAME: sunlit backlit oak bough extending gently from upper-left screen corner!
            SpawnForegroundFrameProp(parent, "MeadowFgCanopy_L", "BattleArt/MeadowField/arena_prop_meadow_fg_canopy",
                false, 2.28f, 2.16f, -0.05f, -0.08f);

            // Real hand-inked cel-shaded oak leaves detaching gently from the left canopy + fluttering meadow butterflies!
            SpawnDriftingOakLeaves(parent, unlitShader, "MeadowDriftingOakLeaves",
                new Vector3(-5.10f, 3.05f, 3.20f), new Vector3(3.4f, 1.6f, 1.8f), 2.1f);
            SpawnMeadowButterflies(parent, unlitShader);

            // 5. COHESIVE PENCIL-CEL ALPINE VALLEY & CONTINUOUS PINE TREELINE HORIZON
            BuildHorizonQuad(parent, unlitShader, skyTex, 1, ToColor(theme?.SkyTint, new Color(0.96f, 0.97f, 0.98f, 1f)), 2.25f, 37.5f, 16.4f);

            // 5b. MULTI-PLANE DISTANT LIVING AMBIENT LAYERS (mid-far sunlit valley haze + drifting alpine clouds + gliding swallows)
            SpawnDistantScrollLayer(parent, unlitShader, "MeadowValleyHaze_MidFar", GetSoftCloudBandTexture(),
                new Vector3(0f, 1.30f, 7.8f), new Vector2(32.0f, 2.8f), new Color(1.0f, 0.97f, 0.86f, 0.16f),
                new Vector2(2.6f, 1.0f), new Vector2(0.015f, 0f), false, 0.08f, 0.35f, 0.9f);
            SpawnDistantScrollLayer(parent, unlitShader, "MeadowDistantClouds_High", GetSoftCloudBandTexture(),
                new Vector3(0f, 5.15f, 12.6f), new Vector2(36.0f, 4.2f), new Color(1.0f, 0.98f, 0.92f, 0.24f),
                new Vector2(2.2f, 1.0f), new Vector2(0.011f, 0f), false, 0f, 0f, 0.2f);
            SpawnDistantScrollLayer(parent, unlitShader, "MeadowDistantClouds_Mid", GetSoftCloudBandTexture(),
                new Vector3(0f, 3.55f, 11.6f), new Vector2(34.0f, 3.1f), new Color(0.95f, 0.98f, 1.0f, 0.16f),
                new Vector2(2.8f, 1.0f), new Vector2(0.018f, 0f), false, 0f, 0f, 1.7f);
            SpawnDistantBirdFlock(parent, unlitShader, "MeadowSwallow", new Color(0.24f, 0.34f, 0.44f, 0.36f),
                4, -7.5f, 13.5f, 4.85f, 11.2f, 0.62f, 0.44f);

            // 6. WARM SUNLIT POLLEN MOTES + NEOPIXEL SLANTED WOODLAND SUNBEAMS
            SpawnAtmosphericParticles(parent, unlitShader, "MeadowPollenMotes",
                new Color(1.85f, 1.65f, 0.96f, 0.44f),
                new Vector3(0f, 2.4f, 3.5f), new Vector3(14f, 3.8f, 5.5f), 4.6f, 0.09f, 0.22f, -0.02f);
            SpawnArenaGodRays(parent, new Color(1.0f, 0.92f, 0.64f, 0.34f), -32f,
                new[] { new Vector3(-4.2f, 3.1f, 3.7f), new Vector3(-1.0f, 3.2f, 4.2f), new Vector3(2.2f, 3.0f, 4.8f) },
                new[] { new Vector2(4.2f, 10.6f), new Vector2(3.8f, 10.0f), new Vector2(3.0f, 9.0f) });

            // 7. RADIANT GOLDEN-AFTERNOON PASTORAL KEY + COOL ALPINE SKY FILL
            SetupArenaLights(parent,
                new Vector3(31f, -44f, 0f), new Color(1.00f, 0.94f, 0.78f), 1.54f, 0.82f,
                new Vector3(26f, 136f, 0f), new Color(0.48f, 0.72f, 1.00f), 0.62f);
        }

        /// <summary>
        /// bgId = 2 · Original effect/2.png 1:1 HD-2D Upgrade: Subterranean Stalactite Cavern, Glowing Crystals & Moody Rim Lighting.
        /// </summary>
        private void BuildCavernDepthsDiorama(Transform parent, RainbowEngine.Core.Models.BattleArenaThemeDef theme)
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Resources.Load<Shader>("Shaders/NeoPixelStageLit")
                ?? Shader.Find("Standard");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");

            string floorPath = !string.IsNullOrEmpty(theme?.FloorTex) ? theme.FloorTex : "BattleArt/CavernDepths/arena_floor_cavern";
            string rockPath = !string.IsNullOrEmpty(theme?.WallTex) ? theme.WallTex : "BattleArt/CavernDepths/arena_rock_cavern";
            var floorTex = Resources.Load<Texture2D>(floorPath);
            var rockTex = Resources.Load<Texture2D>(rockPath);
            var skyTex = Resources.Load<Texture2D>(!string.IsNullOrEmpty(theme?.SkyTex) ? theme.SkyTex : "BattleArt/CavernDepths/arena_sky_cavern");
            Color caveShadow = new Color(0.16f, 0.24f, 0.50f, 1f);

            var floorMat = CreateNeoPixelStageMat(
                "CavernFloorMat", floorTex, floorPath, new Vector2(3.8f, 2.1f),
                ToColor(theme?.StoneTint, new Color(0.90f, 0.92f, 0.98f)),
                0.44f, 0.95f, 0.56f, caveShadow);

            var rockMat = CreateNeoPixelStageMat(
                "CavernRockWallMat", rockTex != null ? rockTex : floorTex, rockTex != null ? rockPath : floorPath, new Vector2(1.4f, 1.2f),
                new Color(0.84f, 0.86f, 0.94f),
                0.18f, 0.85f, 0.34f, caveShadow);

            var darkCeilingMat = CreateNeoPixelStageMat(
                "CavernCeilingMat", rockTex, rockPath, new Vector2(2.2f, 1.0f),
                new Color(0.36f, 0.40f, 0.50f),
                0.10f, 0.70f, 0.16f, caveShadow);

            // 1. RUGGED SUBTERRANEAN LIMESTONE CAVERN FLOOR
            CreateStageBox(parent, "CavernMainFloor", new Vector3(0f, -0.40f, 0.75f), new Vector3(20.0f, 0.80f, 8.60f), floorMat, false);
            CreateStageBox(parent, "CavernForeDrop", new Vector3(0f, -1.05f, -4.75f), new Vector3(20.0f, 0.65f, 3.80f), darkCeilingMat, false);

            // 2. FOREGROUND JAGGED ROCK LEDGES (HD-2D foreground bokeh depth!)
            CreateStageBox(parent, "CavernForeRock_L", new Vector3(-4.6f, 0.18f, -3.15f), new Vector3(3.4f, 0.48f, 0.85f), rockMat, false, new Vector3(6f, 12f, -4f));
            CreateStageBox(parent, "CavernForeRock_R", new Vector3( 4.6f, 0.18f, -3.15f), new Vector3(3.4f, 0.48f, 0.85f), rockMat, false, new Vector3(-5f, -14f, 5f));

            // 3. ORGANIC JAGGED LIMESTONE CAVERN RIM & BOULDER FOOTING (replaces sharp rectangular blocks & dissolves straight floor edge!)
            void SpawnCavernRock(string name, Vector3 pos, float w, float h, float tilt = 12f, bool addShadow = true)
            {
                if (addShadow)
                {
                    float sw = Mathf.Abs(w) * 0.96f;
                    SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.14f), sw, Mathf.Min(sw * 0.30f, 1.35f), new Color(0.02f, 0.04f, 0.12f, 0.64f));
                }
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/CavernDepths/arena_prop_cavern_rock", w, h, tilt, false);
            }
            // Stepped organic cavern rock-rim ridge framing the glowing stalactite chasm (high on flanks, continuous jagged lip across center!)
            SpawnCavernRock("CavernRim_Left",    new Vector3(-4.65f, -0.14f, 4.78f),  6.30f, 3.75f, 12f);
            SpawnCavernRock("CavernRim_CenterL", new Vector3(-0.75f, -0.14f, 4.86f),  4.65f, 2.40f, 12f);
            SpawnCavernRock("CavernRim_CenterR", new Vector3( 1.25f, -0.16f, 4.88f), -4.35f, 2.25f, 12f);
            SpawnCavernRock("CavernRim_Right",   new Vector3( 4.65f, -0.14f, 4.78f), -6.30f, 3.75f, 12f);

            // Hand-drawn jagged subterranean stalagmite/stalactite rock columns (REPLACES ugly smooth Unity Cylinders!)
            void SpawnCavernColumn(string name, Vector3 pos, float w, float h)
            {
                SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.14f), Mathf.Abs(w) * 0.92f, 1.35f, new Color(0.02f, 0.04f, 0.12f, 0.70f));
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/CavernDepths/arena_prop_cavern_pillar", w, h, 10f, false);
            }
            SpawnCavernColumn("CavernPillar_OuterL", new Vector3(-6.95f, -0.14f, 2.95f),  4.45f, 6.25f);
            SpawnCavernColumn("CavernPillar_OuterR", new Vector3( 7.05f, -0.14f, 2.85f), -4.15f, 6.05f);
            SpawnCavernRock("CavernPillarBase_L", new Vector3(-6.15f, -0.10f, 3.35f),  3.45f, 2.55f, 14f);
            SpawnCavernRock("CavernPillarBase_R", new Vector3( 6.15f, -0.10f, 3.35f), -3.45f, 2.55f, 14f);

            // LAYER 0 FOREGROUND BOKEH FRAME: Dark jagged subterranean ceiling overhang & hanging stalactites!
            SpawnForegroundFrameProp(parent, "CavernFgStalactites_L", "BattleArt/CavernDepths/arena_prop_cavern_fg_stalactites",
                false, 2.48f, 2.02f, -0.06f, -0.08f);
            SpawnForegroundFrameProp(parent, "CavernFgStalactites_R", "BattleArt/CavernDepths/arena_prop_cavern_fg_stalactites",
                true,  1.72f, 1.44f, -0.04f, -0.10f);

            // 4. ASYMMETRIC LEFT CRYSTAL MINERAL VEIN + PHYSICAL RIGHT ADVENTURER IRON TORCH (cold sapphire left x warm firelight right!)
            void SpawnCrystalCluster(string name, Vector3 pos, float scale, float lightIntensity)
            {
                var root = new GameObject(name);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = pos;

                var pGo = new GameObject("CrystalProp");
                pGo.transform.SetParent(root.transform, false);
                pGo.transform.localPosition = new Vector3(0f, -0.06f, 0f);
                var pb = pGo.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/CavernDepths/arena_prop_crystal", 1.95f * scale, 1.85f * scale, 16f, false);
                SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", pos, 2.05f * scale, 1.10f * scale, new Color(0.02f, 0.05f, 0.14f, 0.66f));

                var ltGo = new GameObject("CrystalPointLight");
                ltGo.transform.SetParent(root.transform, false);
                ltGo.transform.localPosition = new Vector3(0f, 1.15f * scale, -0.55f);
                var pt = ltGo.AddComponent<Light>();
                pt.type = LightType.Point;
                Color cryColA = new Color(0.20f, 0.78f, 1.00f);
                Color cryColB = new Color(0.46f, 0.94f, 1.00f);
                pt.color = cryColA;
                pt.range = 8.6f + scale * 1.4f;
                pt.intensity = lightIntensity;
                Color haloCol = new Color(0.32f, 0.86f, 1.00f, 0.28f);
                var haloMat = SpawnSoftLightHalo(root.transform, unlitShader, $"{name}_Halo",
                    new Vector3(0f, 0.95f * scale, -0.25f), 1.72f * scale, haloCol);
                RegisterDynamicLight(pt, cryColA, cryColB, lightIntensity, 0.22f, 1.45f, pos.x * 0.7f, 0f, haloMat, haloCol);
            }
            // Dramatic pulsing crystal vein on LEFT flank + single small diagonal counter-crystal bottom-right!
            SpawnCrystalCluster("CaveCrystal_VeinMain", new Vector3(-5.15f, 0.0f,  2.95f), 1.28f, 10.2f);
            SpawnCrystalCluster("CaveCrystal_VeinSub",  new Vector3(-6.15f, 0.0f,  1.25f), 0.74f, 5.6f);
            SpawnCrystalCluster("CaveCrystal_ForeR",    new Vector3( 5.75f, 0.0f, -1.60f), 0.86f, 4.8f);

            // Physical weathered adventurer's forged-iron standing camp brazier wedged in right-rear rocks + living cel flame!
            {
                Vector3 torchPos = new Vector3(5.05f, 0.0f, 2.55f);
                var tRoot = new GameObject("CavernAdventurerTorch");
                tRoot.transform.SetParent(parent, false);
                tRoot.transform.localPosition = torchPos;

                SpawnPropContactShadow(parent, unlitShader, "CavernTorch_ShadowSoft", new Vector3(torchPos.x, 0f, torchPos.z - 0.04f), 1.65f, 0.86f, new Color(0.02f, 0.04f, 0.12f, 0.64f));
                var pGo = new GameObject("CavernTorchProp");
                pGo.transform.SetParent(tRoot.transform, false);
                pGo.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                var pb = pGo.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/CavernDepths/arena_prop_cavern_torch", 1.48f, 1.98f, 16f, false);

                // Crisp 3-tongue living cel-shaded fire nestled cleanly inside the iron fire-basket!
                SpawnLivingCelFlame(tRoot.transform, "CavernTorchLivingFlame",
                    new Vector3(0.01f, 1.32f, -0.09f), 0.56f, 0.64f,
                    new Color(2.25f, 1.95f, 1.20f, 1f),
                    new Color(1.85f, 0.84f, 0.16f, 1f),
                    new Color(1.25f, 0.30f, 0.06f, 1f),
                    5.4f, -0.14f, 1.7f);

                // Warm amber-gold firelight washing across wet cave floor & right-side heroes' shoulders!
                var torchGo = new GameObject("CavernHeroTorchLight");
                torchGo.transform.SetParent(tRoot.transform, false);
                torchGo.transform.localPosition = new Vector3(-0.35f, 1.68f, -0.95f);
                var tPt = torchGo.AddComponent<Light>();
                tPt.type = LightType.Point;
                Color tA = new Color(1.00f, 0.56f, 0.18f);
                Color tB = new Color(1.00f, 0.74f, 0.34f);
                tPt.color = tA;
                tPt.range = 10.4f;
                tPt.intensity = 12.2f;
                Color haloCol = new Color(1.00f, 0.68f, 0.22f, 0.42f);
                var haloMat = SpawnSoftLightHalo(tRoot.transform, unlitShader, "CavernTorch_Halo",
                    new Vector3(0f, 1.56f, -0.20f), 1.35f, haloCol);
                RegisterDynamicLight(tPt, tA, tB, 12.2f, 0.18f, 5.8f, 1.3f, 0.04f, haloMat, haloCol);
            }

            // 5. DEEP SUBTERRANEAN STALACTITE CAVERN BACKDROP
            BuildHorizonQuad(parent, unlitShader, skyTex, 2, ToColor(theme?.SkyTint, new Color(1.04f, 1.06f, 1.08f, 1f)), 2.05f, 36.5f, 16.5f);

            // 5b. MULTI-LAYER LIVING CAVERN MOTION (falling ceiling water drips + wet floor ripples + drifting mist + distant waterfall!)
            SpawnCavernWaterDrips(parent, unlitShader);
            SpawnDistantScrollLayer(parent, unlitShader, "CavernChasmMist_Edge", GetSoftCloudBandTexture(),
                new Vector3(0f, 0.72f, 5.9f), new Vector2(28.0f, 2.6f), new Color(0.32f, 0.78f, 0.94f, 0.18f),
                new Vector2(2.6f, 1.0f), new Vector2(0.012f, 0f), false, 0.12f, 0.52f, 1.4f);
            SpawnDistantScrollLayer(parent, unlitShader, "CavernChasmMist_Near", GetSoftCloudBandTexture(),
                new Vector3(0f, 1.35f, 8.6f), new Vector2(30.0f, 3.6f), new Color(0.36f, 0.84f, 0.96f, 0.22f),
                new Vector2(2.4f, 1.0f), new Vector2(-0.014f, 0f), false, 0.12f, 0.45f, 0.5f);
            SpawnDistantScrollLayer(parent, unlitShader, "CavernChasmMist_Deep", GetSoftCloudBandTexture(),
                new Vector3(0f, 2.85f, 11.4f), new Vector2(34.0f, 4.4f), new Color(0.28f, 0.72f, 0.94f, 0.15f),
                new Vector2(2.0f, 1.0f), new Vector2(0.011f, 0f), false, 0.10f, 0.32f, 2.1f);
            // Quiet distant cascading underground mist waterfall tucked cleanly beneath the right-center cave arch
            SpawnDistantScrollLayer(parent, unlitShader, "CavernDistantWaterfall", GetWaterfallShimmerTexture(),
                new Vector3(1.85f, 1.95f, 12.2f), new Vector2(1.55f, 4.3f), new Color(0.58f, 0.92f, 1.0f, 0.18f),
                new Vector2(1.0f, 1.8f), new Vector2(0f, 0.14f), true, 0.08f, 0.65f, 1.0f);

            // 6. DRIFTING BIOLUMINESCENT CYAN CAVERN SPORES + STEEP OVERHEAD FISSURE LIGHT SHAFTS
            SpawnAtmosphericParticles(parent, unlitShader, "CavernBiolumSpores",
                new Color(0.55f, 1.95f, 2.40f, 0.56f),
                new Vector3(0f, 2.2f, 4.0f), new Vector3(13.5f, 4.0f, 5.5f), 5.2f, 0.10f, 0.24f, -0.04f);
            SpawnArenaGodRays(parent, new Color(0.42f, 0.88f, 1.00f, 0.30f), -14f,
                new[] { new Vector3(-2.4f, 3.0f, 3.8f), new Vector3(0.4f, 3.1f, 4.2f), new Vector3(2.9f, 2.9f, 4.6f) },
                new[] { new Vector2(3.6f, 9.8f), new Vector2(3.2f, 9.4f), new Vector2(2.8f, 8.8f) });

            // 7. STEEP OVERHEAD CAVERN FISSURE KEY + WARM TORCH BOUNCE FILL
            SetupArenaLights(parent,
                new Vector3(56f, -18f, 0f), new Color(0.62f, 0.86f, 1.00f), 1.24f, 0.86f,
                new Vector3(20f, 126f, 0f), new Color(1.00f, 0.64f, 0.30f), 0.84f);
        }

        /// <summary>
        /// bgId = 6 · Original effect/6.png 1:1 HD-2D Upgrade: Classical Greek White Marble Temple Ruins, Colonnade & Azure Sky Altar.
        /// </summary>
        private void BuildAncientTempleDiorama(Transform parent, RainbowEngine.Core.Models.BattleArenaThemeDef theme)
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Resources.Load<Shader>("Shaders/NeoPixelStageLit")
                ?? Shader.Find("Standard");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");

            string floorPath = !string.IsNullOrEmpty(theme?.FloorTex) ? theme.FloorTex : "BattleArt/AncientTemple/arena_floor_temple";
            string marblePath = !string.IsNullOrEmpty(theme?.WallTex) ? theme.WallTex : "BattleArt/AncientTemple/arena_marble_temple";
            var floorTex = Resources.Load<Texture2D>(floorPath);
            var marbleTex = Resources.Load<Texture2D>(marblePath);
            var skyTex = Resources.Load<Texture2D>(!string.IsNullOrEmpty(theme?.SkyTex) ? theme.SkyTex : "BattleArt/AncientTemple/arena_sky_temple");
            Color templeShadow = new Color(0.30f, 0.44f, 0.74f, 1f);

            var floorMat = CreateNeoPixelStageMat(
                "TempleMarbleFloorMat", floorTex, floorPath, new Vector2(3.6f, 2.0f),
                ToColor(theme?.StoneTint, new Color(0.86f, 0.88f, 0.94f)),
                0.48f, 0.92f, 0.52f, templeShadow);

            var marbleMat = CreateNeoPixelStageMat(
                "TempleMarbleBlockMat", floorTex != null ? floorTex : marbleTex, floorTex != null ? floorPath : marblePath, new Vector2(0.75f, 0.85f),
                new Color(0.90f, 0.91f, 0.95f),
                0.22f, 0.82f, 0.36f, templeShadow);

            var templeStylobateMat = CreateNeoPixelStageMat(
                "TempleStylobateMat", floorTex != null ? floorTex : marbleTex, floorTex != null ? floorPath : marblePath, new Vector2(4.8f, 0.22f),
                new Color(0.92f, 0.93f, 0.96f),
                0.22f, 0.82f, 0.36f, templeShadow);

            var templePlinthMat = CreateNeoPixelStageMat(
                "TemplePlinthMat", floorTex != null ? floorTex : marbleTex, floorTex != null ? floorPath : marblePath, new Vector2(0.45f, 0.22f),
                new Color(0.94f, 0.94f, 0.98f),
                0.24f, 0.84f, 0.38f, templeShadow);

            var columnMat = CreateNeoPixelStageMat(
                "TempleFlutedColumnMat", marbleTex, marblePath, new Vector2(1.1f, 1.0f),
                new Color(0.94f, 0.94f, 0.98f),
                0.26f, 0.86f, 0.42f, templeShadow);

            // 1. SHADED MOONLIT-IVORY & SLATE SANCTUARY PLAZA DECK (keeps value 45-52% so Holy/Ice VFX & HP text pop!)
            CreateStageBox(parent, "TempleMainDeck", new Vector3(0f, -0.40f, 0.65f), new Vector3(19.5f, 0.80f, 7.60f), floorMat, false);

            // Hand-painted Cel-Shaded Star-Crescent Sanctuary Medallion inlaid cleanly on plaza floor (receives colonnade Gobo shadows!)
            var sealTex = Resources.Load<Texture2D>("BattleArt/AncientTemple/arena_seal_temple");
            var sealGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sealGo.name = "TempleSacredAltarSeal";
            sealGo.transform.SetParent(parent, false);
            sealGo.transform.localPosition = new Vector3(0f, 0.016f, 0.05f);
            sealGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sealGo.transform.localScale = new Vector3(5.6f, 5.6f, 1f);
            Destroy(sealGo.GetComponent<Collider>());
            var sealMat = CreateNeoPixelStageDecalMat(
                "TempleSacredSealMat", sealTex != null ? sealTex : CreateSacredAltarRuneTexture(),
                new Color(1.06f, 1.06f, 1.10f, 0.94f),
                0.46f, 0.48f, templeShadow, -10);
            var smr = sealGo.GetComponent<MeshRenderer>();
            smr.sharedMaterial = sealMat;
            smr.shadowCastingMode = ShadowCastingMode.Off;
            smr.receiveShadows = true;

            // 2. FOREGROUND CLASSICAL MARBLE STYLOBATE STEPS (tucked cleanly along bottom edge)
            for (int s = 0; s < 3; s++)
            {
                CreateStageBox(parent, $"TempleForeStep_{s}", new Vector3(0f, -0.14f - s * 0.22f, -3.25f - s * 0.45f), new Vector3(19.5f, 0.22f, 0.48f), templeStylobateMat, false);
            }

            // 3. CLASSICAL FANTASY SANCTUARY COLONNADE & RUINED PILLARS (1:1 echoing effect/6.png!)
            CreateStageBox(parent, "TempleRearStylobate", new Vector3(0f, 0.14f, 4.25f), new Vector3(18.5f, 0.34f, 0.92f), templeStylobateMat, true);

            void BuildMarbleDoricColumn(string name, float cx, float cz, float radius, float shaftHalfHeight, bool intactCap, bool castShadow = true)
            {
                // Base embedded cleanly into TempleMainDeck (bottom = -0.03f, zero floating gap!) with crisp 2-course stone UV
                CreateStageBox(parent, $"{name}_Base", new Vector3(cx, 0.17f, cz), new Vector3(radius * 2.5f, 0.40f, radius * 2.5f), templePlinthMat, castShadow);
                CreateStageCylinder(parent, $"{name}_Shaft", new Vector3(cx, 0.36f + shaftHalfHeight, cz), new Vector3(radius * 2f, shaftHalfHeight, radius * 2f), columnMat, castShadow);
                if (intactCap)
                {
                    float topY = 0.36f + shaftHalfHeight * 2f;
                    CreateStageBox(parent, $"{name}_Echinus", new Vector3(cx, topY + 0.10f, cz), new Vector3(radius * 2.4f, 0.20f, radius * 2.4f), templePlinthMat, false);
                    CreateStageBox(parent, $"{name}_Abacus", new Vector3(cx, topY + 0.28f, cz), new Vector3(radius * 2.85f, 0.18f, radius * 2.85f), templePlinthMat, false);
                }
            }

            // Left grand sanctuary colonnade with carved horizontal entablature lintel (casts dramatic diagonal shadow across combat plaza!)
            BuildMarbleDoricColumn("TempleCol_LeftOuter", -6.25f, 3.65f, 0.44f, 2.65f, true, false);
            BuildMarbleDoricColumn("TempleCol_LeftInner", -4.45f, 3.65f, 0.44f, 2.65f, true, true);
            CreateStageBox(parent, "TempleLeftEntablature", new Vector3(-5.45f, 6.22f, 3.65f), new Vector3(3.40f, 0.56f, 1.35f), templePlinthMat, false);

            // Center iconic tall standing sanctuary pillar + hand-drawn jagged fractured broken marble column (REPLACES razor-flat Unity Cylinder!)
            BuildMarbleDoricColumn("TempleCol_CenterTall", -2.05f, 4.05f, 0.38f, 2.55f, true, true);
            {
                Vector3 bcPos = new Vector3(2.65f, -0.05f, 3.85f);
                SpawnPropContactShadow(parent, unlitShader, "TempleBrokenCol_Shadow", new Vector3(bcPos.x, 0f, bcPos.z - 0.08f), 2.15f, 1.05f, new Color(0.06f, 0.09f, 0.22f, 0.56f));
                var bcGo = new GameObject("TempleCol_CenterBrokenArt");
                bcGo.transform.SetParent(parent, false);
                bcGo.transform.localPosition = bcPos;
                var bcpb = bcGo.AddComponent<HD2DPropBillboard>();
                bcpb.Initialize("BattleArt/AncientTemple/arena_prop_temple_broken_col", 2.05f, 3.15f, 13f, false);
            }

            // Open weathered RIGHT sky-terrace: Fallen ivy-draped fluted marble column & Ionic capital ruin + scattered marble debris!
            {
                Vector3 rPos = new Vector3(5.35f, -0.06f, 2.65f);
                SpawnPropContactShadow(parent, unlitShader, "TempleFallenRuin_ShadowSoft", new Vector3(rPos.x, 0f, rPos.z - 0.12f), 3.45f, 1.45f, new Color(0.06f, 0.09f, 0.22f, 0.52f));
                SpawnPropContactShadow(parent, unlitShader, "TempleFallenRuin_ShadowCore", new Vector3(rPos.x, 0f, rPos.z - 0.06f), 2.50f, 0.85f, new Color(0.03f, 0.05f, 0.14f, 0.62f));
                var rGo = new GameObject("TempleFallenMarbleRuin");
                rGo.transform.SetParent(parent, false);
                rGo.transform.localPosition = rPos;
                var rpb = rGo.AddComponent<HD2DPropBillboard>();
                rpb.Initialize("BattleArt/AncientTemple/arena_prop_temple_ruin", 3.15f, 3.15f, 15f, false);
            }
            // Layer 1 plaza storytelling debris (broken carved marble scrolls & sprouting olive leaves, clear of fighter lane!)
            void SpawnTempleDebris(string name, Vector3 pos, float w, float h)
            {
                SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.05f), Mathf.Abs(w) * 0.94f, 0.62f, new Color(0.06f, 0.09f, 0.22f, 0.46f));
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/AncientTemple/arena_prop_temple_debris", w, h, 16f, false);
            }
            SpawnTempleDebris("TempleMarbleDebris_RearR", new Vector3( 3.25f, -0.05f,  2.52f),  1.45f, 1.15f);
            SpawnTempleDebris("TempleMarbleDebris_ForeL", new Vector3(-4.45f, -0.05f, -2.02f), -1.38f, 1.08f);

            // LAYER 0 FOREGROUND BOKEH FRAME: Sunlit classical marble cornice corner & trailing Mediterranean olive bough!
            SpawnForegroundFrameProp(parent, "TempleFgOliveCornice_L", "BattleArt/AncientTemple/arena_prop_temple_fg_olive",
                false, 2.20f, 2.25f, -0.06f, -0.08f);

            // 4. LONE SACRED PORTICO FIRE URN + LIVING CELESTIAL FLAME (anchoring the intact left colonnade!)
            void SpawnTempleUrn(string name, Vector3 pos, float scale)
            {
                var root = new GameObject(name);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = pos;

                var pGo = new GameObject("TempleUrnProp");
                pGo.transform.SetParent(root.transform, false);
                pGo.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                var pb = pGo.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/AncientTemple/arena_prop_temple_brazier", 1.15f * scale, 1.44f * scale, 16f, false);
                SpawnPropContactShadow(parent, unlitShader, $"{name}_ShadowSoft", new Vector3(pos.x, 0f, pos.z - 0.04f), 1.32f * scale, 0.72f * scale, new Color(0.06f, 0.09f, 0.22f, 0.54f));
                SpawnPropContactShadow(parent, unlitShader, $"{name}_ShadowCore", new Vector3(pos.x, 0f, pos.z - 0.02f), 0.78f * scale, 0.38f * scale, new Color(0.03f, 0.05f, 0.14f, 0.68f));

                // Luminous 3-tongue white-gold sacred flame flickering gracefully inside the carved marble bowl!
                SpawnLivingCelFlame(root.transform, $"{name}_SacredFlame",
                    new Vector3(0f, 0.96f * scale, -0.09f), 0.56f * scale, 0.64f * scale,
                    new Color(2.35f, 2.25f, 1.75f, 1f),
                    new Color(1.95f, 1.32f, 0.36f, 1f),
                    new Color(1.35f, 0.64f, 0.16f, 1f),
                    4.6f, 0.18f, 0.9f);

                var ltGo = new GameObject("TempleUrnLight");
                ltGo.transform.SetParent(root.transform, false);
                ltGo.transform.localPosition = new Vector3(0.45f, 1.65f * scale, -1.05f);
                var pt = ltGo.AddComponent<Light>();
                pt.type = LightType.Point;
                Color urnA = new Color(1.00f, 0.72f, 0.26f);
                Color urnB = new Color(1.00f, 0.86f, 0.44f);
                pt.color = urnA;
                pt.range = 9.4f;
                pt.intensity = 7.4f;
                Color haloCol = new Color(1.00f, 0.74f, 0.24f, 0.24f);
                var haloMat = SpawnSoftLightHalo(root.transform, unlitShader, $"{name}_Halo",
                    new Vector3(0f, 1.30f * scale, -0.18f), 1.18f * scale, haloCol);
                RegisterDynamicLight(pt, urnA, urnB, 7.4f, 0.16f, 5.4f, pos.x, 0.03f, haloMat, haloCol);
            }
            SpawnTempleUrn("TempleUrn_PorticoL", new Vector3(-4.95f, 0.0f, 2.55f), 1.16f);

            // 5. STORYBOOK AZURE SKY & FLOATING SANCTUARY CLOUD-SEA HORIZON
            BuildHorizonQuad(parent, unlitShader, skyTex, 6, ToColor(theme?.SkyTint, new Color(0.94f, 0.96f, 1.0f, 1f)), 2.25f, 37.0f, 16.6f);

            // 5b. MULTI-PLANE BILLOWING CLOUD-SEA (near cloud wisps lapping right behind the marble terrace ledge + mid/far cloud sea + floating shards!)
            SpawnDistantScrollLayer(parent, unlitShader, "TempleCloudSea_TerraceEdge", GetSoftCloudBandTexture(),
                new Vector3(0f, 0.65f, 5.2f), new Vector2(30.0f, 2.5f), new Color(1.0f, 0.99f, 0.96f, 0.30f),
                new Vector2(2.6f, 1.0f), new Vector2(0.017f, 0f), false, 0.10f, 0.48f, 1.2f);
            SpawnDistantScrollLayer(parent, unlitShader, "TempleCloudSea_Near", GetSoftCloudBandTexture(),
                new Vector3(0f, 1.25f, 9.4f), new Vector2(34.0f, 3.8f), new Color(0.97f, 0.98f, 1.0f, 0.34f),
                new Vector2(2.3f, 1.0f), new Vector2(0.012f, 0f), false, 0f, 0f, 0.4f);
            SpawnDistantScrollLayer(parent, unlitShader, "TempleCloudSea_Far", GetSoftCloudBandTexture(),
                new Vector3(0f, 2.85f, 12.0f), new Vector2(36.0f, 4.2f), new Color(1.0f, 0.96f, 0.88f, 0.22f),
                new Vector2(2.0f, 1.0f), new Vector2(0.019f, 0f), false, 0f, 0f, 2.3f);
            SpawnFloatingDistantShard(parent, unlitShader, "TempleFloatingRuin_0", new Vector3( 0.65f, 3.75f, 11.4f), new Vector2(0.85f, 0.62f), new Color(0.76f, 0.82f, 0.92f, 0.44f), 0.16f, 0.56f, 0.2f);
            SpawnFloatingDistantShard(parent, unlitShader, "TempleFloatingRuin_1", new Vector3( 4.95f, 4.35f, 12.2f), new Vector2(1.10f, 0.78f), new Color(0.80f, 0.85f, 0.94f, 0.40f), 0.19f, 0.48f, 2.1f);
            SpawnFloatingDistantShard(parent, unlitShader, "TempleFloatingRuin_2", new Vector3(-0.95f, 5.10f, 12.6f), new Vector2(0.68f, 0.48f), new Color(0.82f, 0.86f, 0.95f, 0.36f), 0.14f, 0.64f, 4.0f);

            // 6. ASCENDING GOLDEN-WHITE SACRED LIGHT MOTES + MONUMENTAL CELESTIAL CATHEDRAL GOD RAYS
            SpawnAtmosphericParticles(parent, unlitShader, "TempleSacredLightMotes",
                new Color(1.90f, 1.72f, 1.16f, 0.48f),
                new Vector3(0f, 1.8f, 3.8f), new Vector3(13.5f, 4.2f, 5.2f), 4.8f, 0.10f, 0.25f, -0.06f);
            SpawnArenaGodRays(parent, new Color(1.00f, 0.95f, 0.76f, 0.30f), -34f,
                new[] { new Vector3(-4.4f, 3.1f, 3.5f), new Vector3(-1.4f, 3.2f, 4.0f), new Vector3(1.5f, 3.1f, 4.4f), new Vector3(4.1f, 2.9f, 4.8f) },
                new[] { new Vector2(3.6f, 10.4f), new Vector2(4.0f, 10.6f), new Vector2(3.4f, 9.8f), new Vector2(2.8f, 9.0f) });

            // 7. MAJESTIC HIGH-SLANT CATHEDRAL SUN + HEAVENLY CERULEAN SKY FILL
            SetupArenaLights(parent,
                new Vector3(42f, -48f, 0f), new Color(1.00f, 0.94f, 0.78f), 1.44f, 0.84f,
                new Vector3(30f, 132f, 0f), new Color(0.42f, 0.70f, 1.00f), 0.72f);
        }

        /// <summary>
        /// arenaId = 7 · 5th Dedicated Battle Stage: Dark Demon Sanctuary & Eclipse Altar
        /// Auto-activated for Chapter 4 Four Dark Altars (#27-#30), Shadow Somon (#23), and Final Boss Demon God Somon (#10),
        /// or selectable directly via bgId=7 in BattleSandbox.unity.
        /// </summary>
        private void BuildDarkDemonHallDiorama(Transform parent, RainbowEngine.Core.Models.BattleArenaThemeDef theme)
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Resources.Load<Shader>("Shaders/NeoPixelStageLit")
                ?? Shader.Find("Standard");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");

            string floorPath = !string.IsNullOrEmpty(theme?.FloorTex) ? theme.FloorTex : "BattleArt/DarkDemonHall/arena_floor_demon";
            string wallPath = !string.IsNullOrEmpty(theme?.WallTex) ? theme.WallTex : "BattleArt/DarkDemonHall/arena_wall_demon";
            string pillarPath = "BattleArt/DarkDemonHall/arena_pillar_demon";
            string skyPath = !string.IsNullOrEmpty(theme?.SkyTex) ? theme.SkyTex : "BattleArt/DarkDemonHall/arena_sky_demon";

            var floorTex = Resources.Load<Texture2D>(floorPath);
            var wallTex = Resources.Load<Texture2D>(wallPath);
            var pillarTex = Resources.Load<Texture2D>(pillarPath) ?? wallTex;
            var skyTex = Resources.Load<Texture2D>(skyPath);
            var sealTex = Resources.Load<Texture2D>("BattleArt/DarkDemonHall/arena_seal_demon");
            Color demonShadow = new Color(0.20f, 0.08f, 0.34f, 1f);

            var floorMat = CreateNeoPixelStageMat(
                "DemonObsidianFloorMat", floorTex, floorPath, new Vector2(3.6f, 2.0f),
                ToColor(theme?.StoneTint, new Color(0.96f, 0.92f, 1.0f)),
                0.54f, 0.96f, 0.68f, demonShadow);

            var wallMat = CreateNeoPixelStageMat(
                "DemonGothicWallMat", wallTex != null ? wallTex : floorTex, wallTex != null ? wallPath : floorPath, new Vector2(1.4f, 1.4f),
                new Color(0.88f, 0.82f, 0.94f),
                0.24f, 0.88f, 0.44f, demonShadow);

            var demonStylobateMat = CreateNeoPixelStageMat(
                "DemonStylobateMat", wallTex != null ? wallTex : floorTex, wallTex != null ? wallPath : floorPath, new Vector2(5.8f, 0.24f),
                new Color(0.88f, 0.82f, 0.94f),
                0.24f, 0.88f, 0.44f, demonShadow);

            var demonPlinthMat = CreateNeoPixelStageMat(
                "DemonPlinthMat", wallTex != null ? wallTex : floorTex, wallTex != null ? wallPath : floorPath, new Vector2(0.55f, 0.25f),
                new Color(0.90f, 0.84f, 0.96f),
                0.26f, 0.88f, 0.46f, demonShadow);

            var pillarMat = CreateNeoPixelStageMat(
                "DemonFlutedPillarMat", pillarTex, pillarTex != null ? pillarPath : wallPath, new Vector2(1.1f, 1.0f),
                new Color(0.92f, 0.86f, 0.98f),
                0.28f, 0.90f, 0.50f, demonShadow);

            // 1. FRACTURED VOLCANIC OBSIDIAN ALTAR PLAZA (disciplined dark obsidian value so heroes & VFX blaze!)
            CreateStageBox(parent, "DemonMainDeck", new Vector3(0f, -0.40f, 0.65f), new Vector3(19.5f, 0.80f, 7.60f), floorMat, false);

            // Hand-painted Cel-Shaded Bronze & Crimson Demon Ritual Seal inlaid in center plaza (shadow-receiving!)
            if (sealTex != null)
            {
                var sealGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sealGo.name = "DemonRitualAltarSeal";
                sealGo.transform.SetParent(parent, false);
                sealGo.transform.localPosition = new Vector3(0f, 0.016f, 0.04f);
                sealGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                sealGo.transform.localScale = new Vector3(6.2f, 6.2f, 1f);
                Destroy(sealGo.GetComponent<Collider>());
                var sealMat = CreateNeoPixelStageDecalMat(
                    "DemonRitualSealMat", sealTex,
                    new Color(1.16f, 0.96f, 1.12f, 0.96f),
                    0.54f, 0.72f, demonShadow, -10);
                var smr = sealGo.GetComponent<MeshRenderer>();
                smr.sharedMaterial = sealMat;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = true;
            }

            // 2. FOREGROUND OBSIDIAN ALTAR STEPS
            for (int s = 0; s < 3; s++)
            {
                CreateStageBox(parent, $"DemonForeStep_{s}", new Vector3(0f, -0.14f - s * 0.22f, -3.25f - s * 0.45f), new Vector3(19.5f, 0.22f, 0.48f), floorMat, false);
            }

            // 3. SHATTERED ASYMMETRIC OBSIDIAN PARAPET + LEANING CHAINED MONOLITH SHARDS (breaks symmetric 4-pillar/4-brazier box!)
            // Split rear obsidian parapet leaves a dramatic fractured central abyss gap facing the Black-Gold Eclipse!
            CreateStageBox(parent, "DemonRearStylobate_L", new Vector3(-5.75f, 0.16f, 4.30f), new Vector3(7.2f, 0.38f, 0.92f), demonStylobateMat, true);
            CreateStageBox(parent, "DemonRearStylobate_R", new Vector3( 6.10f, 0.16f, 4.30f), new Vector3(6.6f, 0.38f, 0.92f), demonStylobateMat, true);

            void BuildDemonMonolith(string name, float cx, float cz, float radius, float shaftHalfHeight, bool broken, bool castShadow = true)
            {
                // Embedded cleanly into DemonMainDeck (bottom = -0.03f, zero floating gap!)
                CreateStageBox(parent, $"{name}_Base", new Vector3(cx, 0.19f, cz), new Vector3(radius * 2.5f, 0.44f, radius * 2.5f), demonPlinthMat, castShadow);
                CreateStageCylinder(parent, $"{name}_Shaft", new Vector3(cx, 0.40f + shaftHalfHeight, cz), new Vector3(radius * 2f, shaftHalfHeight, radius * 2f), pillarMat, castShadow);
                if (!broken)
                {
                    float topY = 0.40f + shaftHalfHeight * 2f;
                    CreateStageBox(parent, $"{name}_Crown", new Vector3(cx, topY + 0.16f, cz), new Vector3(radius * 2.75f, 0.30f, radius * 2.75f), demonPlinthMat, false);
                }
            }

            // Asymmetric framing: tall gothic spire on far-left + hand-drawn shattered obsidian spire on right-center (REPLACES flat Unity Cylinder!)
            BuildDemonMonolith("DemonPillar_OuterL", -6.75f, 3.60f, 0.46f, 2.85f, false, false);
            CreateStageBox(parent, "DemonOuterPier_L", new Vector3(-7.95f, 2.40f, 2.85f), new Vector3(2.0f, 5.4f, 1.8f), wallMat, false);
            {
                Vector3 spPos = new Vector3(4.85f, -0.06f, 3.92f);
                SpawnPropContactShadow(parent, unlitShader, "DemonBrokenSpire_Shadow", new Vector3(spPos.x, 0f, spPos.z - 0.10f), 2.35f, 1.15f, new Color(0.02f, 0.01f, 0.06f, 0.76f));
                var spGo = new GameObject("DemonBrokenSpire_InnerR");
                spGo.transform.SetParent(parent, false);
                spGo.transform.localPosition = spPos;
                var spb = spGo.AddComponent<HD2DPropBillboard>();
                spb.Initialize("BattleArt/DarkDemonHall/arena_prop_demon_broken_spire", 2.35f, 3.65f, 13f, false);
            }

            void SpawnDemonObsidianShard(string name, Vector3 pos, float w, float h, float tilt = 14f)
            {
                SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.08f), Mathf.Abs(w) * 1.10f, 1.15f, new Color(0.02f, 0.01f, 0.06f, 0.74f));
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/DarkDemonHall/arena_prop_demon_shard", w, h, tilt, false);
            }
            SpawnDemonObsidianShard("DemonChainedShard_L", new Vector3(-5.30f, -0.06f, 3.55f),  2.75f, 3.80f, 13f);
            SpawnDemonObsidianShard("DemonChainedShard_R", new Vector3( 6.40f, -0.06f, 2.80f), -2.35f, 3.15f, 14f);

            // LAYER 0 FOREGROUND BOKEH FRAME: Heavy hanging forged-iron cursed chains & dark obsidian arch spikes (tucked cleanly in outer corners)!
            SpawnForegroundFrameProp(parent, "DemonFgChains_L", "BattleArt/DarkDemonHall/arena_prop_demon_fg_chains",
                false, 1.85f, 1.75f, -0.14f, -0.10f);
            SpawnForegroundFrameProp(parent, "DemonFgChains_R", "BattleArt/DarkDemonHall/arena_prop_demon_fg_chains",
                true,  1.42f, 1.38f, -0.10f, -0.10f);

            // 4. TWO ASYMMETRIC INNER CURSED SOUL-FIRE BEACONS + LIVING VIOLET-CRIMSON CEL FLAMES!
            void SpawnDemonBrazier(string name, Vector3 pos, float scale)
            {
                var root = new GameObject(name);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = pos;

                var pGo = new GameObject("DemonBrazierProp");
                pGo.transform.SetParent(root.transform, false);
                pGo.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                var pb = pGo.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/DarkDemonHall/arena_prop_demon_brazier", 1.18f * scale, 1.48f * scale, 16f, false);
                SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.03f), 1.32f * scale, 0.74f * scale, new Color(0.03f, 0.01f, 0.07f, 0.72f));

                // Living 3-tongue cursed violet-crimson soul flame writhing dynamically over the obsidian bowl!
                SpawnLivingCelFlame(root.transform, $"{name}_CursedFlame",
                    new Vector3(0f, 0.96f * scale, -0.09f), 0.64f * scale, 0.72f * scale,
                    new Color(2.40f, 1.65f, 2.20f, 1f),
                    new Color(2.15f, 0.28f, 0.88f, 1f),
                    new Color(1.05f, 0.12f, 0.48f, 1f),
                    5.8f, pos.x < 0f ? 0.16f : -0.14f, pos.x * 1.1f);

                // Crisp rising cursed magenta-crimson sparks
                var emberGo = new GameObject("DemonBrazierSparks");
                emberGo.transform.SetParent(root.transform, false);
                emberGo.transform.localPosition = new Vector3(0f, 1.04f * scale, -0.06f);
                var ps = emberGo.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = true;
                main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                main.gravityModifier = -0.35f;
                main.startColor = new Color(1.85f, 0.34f, 0.86f, 0.85f);
                var em = ps.emission;
                em.rateOverTime = 11f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.20f;
                var psr = emberGo.GetComponent<ParticleSystemRenderer>();
                var fMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard") ?? unlitShader ?? Shader.Find("Sprites/Default"));
                fMat.SetTexture("_BaseMap", JRPGUiArt.BokehOrbTexture);
                fMat.SetColor("_BaseColor", Color.white);
                fMat.SetFloat("_Surface", 1f);
                fMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                fMat.SetFloat("_DstBlend", (float)BlendMode.One);
                fMat.SetFloat("_ZWrite", 0f);
                psr.sharedMaterial = fMat;
                ps.Play();

                var ltGo = new GameObject("DemonBrazierLight");
                ltGo.transform.SetParent(root.transform, false);
                ltGo.transform.localPosition = new Vector3(0f, 1.30f * scale, -0.68f);
                var pt = ltGo.AddComponent<Light>();
                pt.type = LightType.Point;
                Color dmA = new Color(1.00f, 0.24f, 0.56f);
                Color dmB = new Color(1.00f, 0.44f, 0.20f);
                pt.color = dmA;
                pt.range = 10.6f;
                pt.intensity = 12.6f;
                Color haloCol = new Color(1.00f, 0.30f, 0.60f, 0.34f);
                var haloMat = SpawnSoftLightHalo(root.transform, unlitShader, $"{name}_Halo",
                    new Vector3(0f, 1.25f * scale, -0.20f), 1.45f * scale, haloCol);
                RegisterDynamicLight(pt, dmA, dmB, 12.6f, 0.20f, 6.2f, pos.x * 0.9f, 0.04f, haloMat, haloCol);
            }
            SpawnDemonBrazier("DemonBrazier_InnerL", new Vector3(-5.45f, 0.0f, 2.10f), 1.04f);
            SpawnDemonBrazier("DemonBrazier_Right",  new Vector3( 4.95f, 0.0f, 2.35f), 1.02f);

            // Distant apocalyptic sky-thunder rim pulse + soft atmospheric cloud-flash aligned to the painted sky lightning!
            {
                var thGo = new GameObject("DemonDistantThunderRimLight");
                thGo.transform.SetParent(parent, false);
                thGo.transform.localPosition = new Vector3(-0.4f, 4.6f, 6.2f);
                var tPt = thGo.AddComponent<Light>();
                tPt.type = LightType.Point;
                Color thA = new Color(0.68f, 0.22f, 0.96f);
                Color thB = new Color(1.00f, 0.46f, 0.78f);
                tPt.color = thA;
                tPt.range = 16.5f;
                tPt.intensity = 5.5f;
                RegisterDynamicLight(tPt, thA, thB, 5.5f, 0f, 1f, 1.8f, 0f, null, default, true);
                SpawnDemonSkySheetFlash(parent, unlitShader, new Vector3(2.35f, 4.95f, 12.8f), new Vector2(10.5f, 5.8f),
                    new Color(0.84f, 0.42f, 1.00f, 0.24f), 1.8f);
            }

            // 5. APOCALYPTIC BLACK-GOLD SOLAR ECLIPSE & FLOATING DEMON CITADEL HORIZON (pure open 4-rule sky!)
            BuildHorizonQuad(parent, unlitShader, skyTex, 7, ToColor(theme?.SkyTint, new Color(0.96f, 0.92f, 0.98f, 1f)), 1.60f, 35.5f, 15.6f);

            // 5b. SUBTLE DISTANT ABYSSAL LIVING MOTION (drifting void mist + calm eclipse/rift shimmer; pure painted citadel horizon)
            SpawnDistantScrollLayer(parent, unlitShader, "DemonVoidMist_Near", GetSoftCloudBandTexture(),
                new Vector3(0f, 1.05f, 8.8f), new Vector2(32.0f, 3.6f), new Color(0.42f, 0.14f, 0.56f, 0.28f),
                new Vector2(2.2f, 1.0f), new Vector2(-0.012f, 0f), false, 0.14f, 0.42f, 0.6f);
            SpawnDistantScrollLayer(parent, unlitShader, "DemonVoidMist_Deep", GetSoftCloudBandTexture(),
                new Vector3(0f, 2.55f, 11.4f), new Vector2(36.0f, 4.2f), new Color(0.68f, 0.16f, 0.44f, 0.18f),
                new Vector2(1.9f, 1.0f), new Vector2(0.010f, 0f), false, 0.10f, 0.30f, 2.4f);
            SpawnDistantRiftPulse(parent, unlitShader, "DemonEclipseHaloPulse", new Vector3(-3.4f, 5.15f, 13.0f), new Vector2(9.0f, 9.0f), new Color(1.0f, 0.48f, 0.76f, 1f), 0.04f, 0.16f, 7.6f, 0.0f);
            SpawnDistantRiftPulse(parent, unlitShader, "DemonSkyRiftShimmer",   new Vector3( 2.8f, 4.65f, 13.1f), new Vector2(8.0f, 5.2f), new Color(0.78f, 0.36f, 1.0f, 1f), 0.02f, 0.14f, 9.4f, 3.8f);

            // 6. DRIFTING CRIMSON-GOLD ASH EMBERS + OMINOUS ECLIPSE LIGHT SHAFTS
            SpawnAtmosphericParticles(parent, unlitShader, "DemonEclipseEmbers",
                new Color(2.15f, 0.58f, 0.38f, 0.60f),
                new Vector3(0f, 2.0f, 3.6f), new Vector3(14.5f, 4.4f, 5.6f), 6.8f, 0.06f, 0.16f, -0.05f);
            SpawnArenaGodRays(parent, new Color(0.98f, 0.34f, 0.62f, 0.28f), -28f,
                new[] { new Vector3(-3.2f, 3.0f, 3.9f), new Vector3(0.2f, 3.1f, 4.3f), new Vector3(3.1f, 2.9f, 4.7f) },
                new[] { new Vector2(3.6f, 9.8f), new Vector2(3.4f, 9.4f), new Vector2(2.8f, 8.8f) });

            // 7. OBLIQUE ECLIPSE CRIMSON RIM KEYLIGHT + DEEP ABYSSAL VIOLET BOUNCE FILL
            SetupArenaLights(parent,
                new Vector3(26f, -48f, 0f), new Color(1.00f, 0.64f, 0.56f), 1.34f, 0.86f,
                new Vector3(24f, 138f, 0f), new Color(0.62f, 0.24f, 0.98f), 0.90f);
        }

        /// <summary>
        /// arenaId = 8 · Dedicated Chapter 1 Enchanted Forest Stage: Misty Forest (SC1008-1009) & Witch Forest (SC1021-1023).
        /// Asymmetric gnarled willow-oak left flank + mossy druid spirit lantern shrine right flank + continuous fern rim
        /// + drifting cool forest mist, wandering fireflies, moonbeams & falling forest leaves (zero rubber warping!).
        /// </summary>
        private void BuildMistyForestDiorama(Transform parent, RainbowEngine.Core.Models.BattleArenaThemeDef theme)
        {
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");

            string floorPath = !string.IsNullOrEmpty(theme?.FloorTex) ? theme.FloorTex : "BattleArt/MistyForest/arena_floor_misty_forest";
            string skyPath = !string.IsNullOrEmpty(theme?.SkyTex) ? theme.SkyTex : "BattleArt/MistyForest/arena_sky_misty_forest";
            var floorTex = Resources.Load<Texture2D>(floorPath);
            var skyTex = Resources.Load<Texture2D>(skyPath);
            Color forestShadow = new Color(0.10f, 0.26f, 0.38f, 1f);

            var floorMat = CreateNeoPixelStageMat(
                "MistyForestFloorMat", floorTex, floorPath, new Vector2(5.2f, 3.3f),
                ToColor(theme?.StoneTint, new Color(0.90f, 0.96f, 0.94f)),
                0.34f, 0.86f, 0.38f, forestShadow);

            // 1. DAMP MOSSY WOODLAND CLEARING GROUND (seamless dark-teal moss & gnarled roots — crisp silhouette contrast!)
            CreateStageBox(parent, "MistyForestMainGround", new Vector3(0f, -0.40f, -0.25f), new Vector3(23.5f, 0.80f, 11.20f), floorMat, false);

            // 2. CONTINUOUS ORGANIC FOREST UNDERGROWTH RIM (alternates ferns & gnarled hollow-log undergrowth — ZERO mirror-repeat wave!)
            Color deepTealShadow = new Color(0.02f, 0.08f, 0.11f, 0.66f);
            void SpawnFernBank(string name, string resPath, Vector3 pos, float w, float h, float tilt = 13f)
            {
                SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.12f), Mathf.Abs(w) * 1.02f, 1.25f, new Color(0.02f, 0.08f, 0.11f, 0.56f));
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize(resPath, w, h, tilt, false);
            }
            const string fernA = "BattleArt/MistyForest/arena_prop_misty_ferns";
            const string fernB = "BattleArt/MistyForest/arena_prop_misty_undergrowth";
            SpawnFernBank("MistyFerns_FarL",  fernA, new Vector3(-6.20f, -0.10f, 4.85f),  4.40f, 3.65f, 12f);
            SpawnFernBank("MistyFerns_MidL",  fernB, new Vector3(-3.05f, -0.12f, 4.74f),  4.35f, 3.30f, 12f);
            SpawnFernBank("MistyFerns_Ctr",   fernA, new Vector3( 0.25f, -0.14f, 4.95f), -3.95f, 2.85f, 12f);
            SpawnFernBank("MistyFerns_MidR",  fernB, new Vector3( 3.35f, -0.12f, 4.80f), -4.25f, 3.15f, 12f);
            SpawnFernBank("MistyFerns_FarR",  fernA, new Vector3( 6.25f, -0.10f, 4.88f),  4.45f, 3.55f, 12f);

            // 2b. LAYER 1 GLOWING MOSSY ROOT & WOODLAND TOADSTOOL CLUSTERS (grounds clearing organically, clear of fighter slots!)
            void SpawnMistyMushrooms(string name, Vector3 pos, float w, float h)
            {
                SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.05f), Mathf.Abs(w) * 0.96f, 0.65f, new Color(0.02f, 0.08f, 0.11f, 0.56f));
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/MistyForest/arena_prop_misty_mushrooms", w, h, 16f, false);
            }
            SpawnMistyMushrooms("MistyMushrooms_WillowFoot", new Vector3(-4.75f, -0.06f,  3.10f),  1.50f, 1.18f);
            SpawnMistyMushrooms("MistyMushrooms_CenterRear", new Vector3( 0.85f, -0.06f,  3.95f), -1.38f, 1.08f);

            // 3. ASYMMETRIC FOREST LANDMARKS (Left gnarled weeping willow-oak | Right mossy druid spirit stone lantern!)
            void SpawnMistyTree(string name, Vector3 pos, float w, float h, float tilt = 14f, bool addShadow = true)
            {
                if (addShadow)
                    SpawnPropContactShadow(parent, unlitShader, $"{name}_Shadow", new Vector3(pos.x, 0f, pos.z - 0.12f), Mathf.Abs(w) * 1.06f, Mathf.Abs(w) * 0.50f, deepTealShadow);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/MistyForest/arena_prop_misty_tree", w, h, tilt, false);
            }
            // Sheltered ancient willow-oak framing the Boss side on the LEFT + single tucked bottom-left foreground fern
            SpawnMistyTree("MistyWillow_GrandL", new Vector3(-5.65f, -0.08f, 3.35f),  4.45f, 4.65f, 14f, true);
            SpawnMistyTree("MistyWillow_FarL",   new Vector3(-7.65f, -0.10f, 4.55f), -4.75f, 4.90f, 12f, true);
            SpawnFernBank("MistyFerns_ForeL",    fernA, new Vector3(-6.25f, -0.32f, -1.75f), 2.95f, 2.35f, 18f);

            // LAYER 0 FOREGROUND BOKEH FRAME: Dark hanging willow vines & backlit silver-cyan Spanish moss curtains!
            SpawnForegroundFrameProp(parent, "MistyFgVines_L", "BattleArt/MistyForest/arena_prop_misty_fg_vines",
                false, 2.38f, 2.18f, -0.06f, -0.08f);
            SpawnForegroundFrameProp(parent, "MistyFgVines_R", "BattleArt/MistyForest/arena_prop_misty_fg_vines",
                true,  1.52f, 1.38f, -0.04f, -0.10f);

            // Right-rear asymmetric landmark: Mossy woodland spirit stone lantern + orbiting warm firefly swarm!
            {
                Vector3 shPos = new Vector3(5.05f, -0.06f, 2.85f);
                SpawnPropContactShadow(parent, unlitShader, "MistyShrine_ShadowSoft", new Vector3(shPos.x, 0f, shPos.z - 0.06f), 2.30f, 1.10f, new Color(0.02f, 0.08f, 0.11f, 0.58f));
                SpawnPropContactShadow(parent, unlitShader, "MistyShrine_ShadowCore", new Vector3(shPos.x, 0f, shPos.z - 0.03f), 1.45f, 0.56f, new Color(0.01f, 0.04f, 0.07f, 0.68f));
                var shGo = new GameObject("MistySpiritLanternShrine");
                shGo.transform.SetParent(parent, false);
                shGo.transform.localPosition = shPos;
                var shb = shGo.AddComponent<HD2DPropBillboard>();
                shb.Initialize("BattleArt/MistyForest/arena_prop_misty_shrine", 2.05f, 2.38f, 15f, false);

                // SIGNATURE WARM-AMBER SPIRIT LANTERN CONTRAST against cool silver-cyan forest moonlight!
                // Splashes rich flickering golden firelight onto damp mossy floor & right-side heroes' cloaks!
                var ltGo = new GameObject("MistyShrineLanternLight");
                ltGo.transform.SetParent(shGo.transform, false);
                ltGo.transform.localPosition = new Vector3(-0.36f, 1.18f, -0.92f);
                var pt = ltGo.AddComponent<Light>();
                pt.type = LightType.Point;
                Color lanA = new Color(1.00f, 0.62f, 0.16f);
                Color lanB = new Color(1.00f, 0.80f, 0.34f);
                pt.color = lanA;
                pt.range = 10.8f;
                pt.intensity = 16.5f;
                Color haloCol = new Color(1.00f, 0.72f, 0.24f, 0.74f);
                var haloMat = SpawnSoftLightHalo(shGo.transform, unlitShader, "MistyShrineLantern_Halo",
                    new Vector3(0.02f, 1.44f, -0.22f), 1.65f, haloCol);
                RegisterDynamicLight(pt, lanA, lanB, 16.5f, 0.17f, 5.2f, 0.8f, 0.03f, haloMat, haloCol);

                // Orbiting warm golden-lime fireflies dancing lazily around the ancient spirit stone lantern!
                SpawnLanternFireflies(parent, unlitShader, shPos + new Vector3(-0.15f, 1.45f, -0.25f), 7);
            }

            // 4. BACKLIT MOONLIT ENCHANTED FOREST HORIZON (glowing full moon shining cleanly above the clearing!)
            BuildHorizonQuad(parent, unlitShader, skyTex, 8, ToColor(theme?.SkyTint, new Color(0.95f, 0.99f, 1.0f, 1f)), 2.25f, 36.8f, 16.4f);

            // 5. MULTI-PLANE LIVING FOREST AMBIENT MOTION (low ankle-height ground mist + mid/deep mist + orbiting fireflies + drifting leaves + moonbeams!)
            SpawnDistantScrollLayer(parent, unlitShader, "MistyForestGroundMist_Low", GetSoftCloudBandTexture(),
                new Vector3(0f, 0.42f, 3.6f), new Vector2(24.0f, 1.45f), new Color(0.46f, 0.90f, 0.88f, 0.19f),
                new Vector2(2.8f, 1.0f), new Vector2(0.016f, 0f), false, 0.14f, 0.55f, 1.1f);
            SpawnDistantScrollLayer(parent, unlitShader, "MistyForestFog_Near", GetSoftCloudBandTexture(),
                new Vector3(0f, 1.15f, 8.4f), new Vector2(32.0f, 3.6f), new Color(0.42f, 0.86f, 0.84f, 0.26f),
                new Vector2(2.3f, 1.0f), new Vector2(-0.011f, 0f), false, 0.12f, 0.42f, 0.4f);
            SpawnDistantScrollLayer(parent, unlitShader, "MistyForestFog_Deep", GetSoftCloudBandTexture(),
                new Vector3(0f, 2.75f, 11.2f), new Vector2(36.0f, 4.2f), new Color(0.32f, 0.74f, 0.82f, 0.17f),
                new Vector2(2.0f, 1.0f), new Vector2(0.014f, 0f), false, 0.10f, 0.30f, 2.2f);
            SpawnDriftingOakLeaves(parent, unlitShader, "MistyForestDriftingLeaves",
                new Vector3(-5.15f, 3.15f, 3.15f), new Vector3(3.4f, 1.6f, 1.8f), 1.6f,
                new Color(0.44f, 0.88f, 0.72f, 0.88f), new Color(0.68f, 0.96f, 0.78f, 0.86f));
            SpawnAtmosphericParticles(parent, unlitShader, "MistyForestFireflies",
                new Color(1.25f, 2.10f, 1.20f, 0.62f),
                new Vector3(0.4f, 1.8f, 3.2f), new Vector3(13.5f, 3.4f, 5.2f), 5.2f, 0.06f, 0.16f, -0.02f);
            SpawnArenaGodRays(parent, new Color(0.62f, 0.96f, 0.94f, 0.28f), -20f,
                new[] { new Vector3(-3.0f, 3.1f, 3.8f), new Vector3(-0.2f, 3.2f, 4.3f), new Vector3(2.6f, 3.0f, 4.7f) },
                new[] { new Vector2(3.6f, 10.0f), new Vector2(3.4f, 9.6f), new Vector2(2.8f, 8.8f) });

            // 6. HIGH SILVER-CYAN MOONLIGHT KEY + WARM AMBER SPIRIT LANTERN BOUNCE FILL
            SetupArenaLights(parent,
                new Vector3(44f, -26f, 0f), new Color(0.66f, 0.90f, 0.96f), 1.28f, 0.84f,
                new Vector3(18f, 112f, 0f), new Color(1.00f, 0.74f, 0.40f), 0.78f);
        }

        private static Texture2D CreateMeadowDirtPathTexture()
        {
            const int w = 256;
            const int h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f; // -1..+1 across path width
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)w * Mathf.PI * 2f;
                    float wave = Mathf.Sin(nx * 2f) * 0.08f + Mathf.Cos(nx * 5f) * 0.04f;
                    float dist = Mathf.Abs(ny + wave);
                    float alpha = Mathf.Clamp01(1f - Mathf.InverseLerp(0.54f, 0.96f, dist));
                    float grain = Mathf.PerlinNoise(x * 0.14f, y * 0.18f);
                    float pebble = Mathf.PerlinNoise(x * 0.42f + 17f, y * 0.42f + 9f);
                    // Rich shaded woodland earth loam (44-56% value — never glaring pale cream!)
                    Color baseSoil = Color.Lerp(new Color(0.42f, 0.34f, 0.23f), new Color(0.56f, 0.46f, 0.32f), grain);
                    if (pebble > 0.76f) baseSoil = Color.Lerp(baseSoil, new Color(0.64f, 0.56f, 0.42f), 0.32f);
                    if (dist > 0.48f) baseSoil = Color.Lerp(baseSoil, new Color(0.24f, 0.36f, 0.20f), Mathf.InverseLerp(0.48f, 0.88f, dist) * 0.70f);
                    tex.SetPixel(x, y, new Color(baseSoil.r, baseSoil.g, baseSoil.b, alpha * 0.86f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateSacredAltarRuneTexture()
        {
            const int sz = 256;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    // Soft translucent lapis-slate medallion backing so white/gold VFX & HP bars pop cleanly!
                    Color col = new Color(0.14f, 0.22f, 0.40f, 0f);
                    if (r < 0.94f)
                    {
                        float discA = Mathf.SmoothStep(0.94f, 0.76f, r) * 0.30f;
                        col = new Color(0.13f, 0.20f, 0.36f, discA);
                    }
                    float goldA = 0f;
                    if (Mathf.Abs(r - 0.91f) < 0.026f || Mathf.Abs(r - 0.81f) < 0.017f || Mathf.Abs(r - 0.50f) < 0.015f)
                        goldA = Mathf.Max(goldA, 0.88f);
                    if (r > 0.50f && r < 0.81f)
                    {
                        float spoke = Mathf.Abs(Mathf.Sin(ang * 6f));
                        if (spoke < 0.055f) goldA = Mathf.Max(goldA, 0.58f);
                        float ticks = Mathf.Abs(Mathf.Sin(ang * 24f));
                        if (r > 0.73f && ticks > 0.86f) goldA = Mathf.Max(goldA, 0.65f);
                    }
                    if (goldA > 0.01f)
                    {
                        Color gold = r > 0.76f ? new Color(0.92f, 0.74f, 0.32f, 1f) : new Color(0.68f, 0.80f, 0.98f, 1f);
                        col = new Color(
                            Mathf.Lerp(col.r, gold.r, goldA),
                            Mathf.Lerp(col.g, gold.g, goldA),
                            Mathf.Lerp(col.b, gold.b, goldA),
                            Mathf.Max(col.a, goldA * 0.85f));
                    }
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private void BuildCastleBalconyDiorama(Transform parent, RainbowEngine.Core.Models.BattleArenaThemeDef theme, int biomeMappicId)
        {
            var litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Resources.Load<Shader>("Shaders/NeoPixelStageLit")
                ?? Shader.Find("Standard");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");

            string floorPath = !string.IsNullOrEmpty(theme?.FloorTex) ? theme.FloorTex : "BattleArt/CastleCourtyard/arena_floor_castle";
            string wallPath = !string.IsNullOrEmpty(theme?.WallTex) ? theme.WallTex : "BattleArt/CastleCourtyard/arena_wall_castle";
            string skyPath = !string.IsNullOrEmpty(theme?.SkyTex) ? theme.SkyTex : "BattleArt/CastleCourtyard/arena_sky_twilight";

            var hiFloor = Resources.Load<Texture2D>(floorPath);
            var hiWall = Resources.Load<Texture2D>(wallPath);
            var hiSky = Resources.Load<Texture2D>(skyPath);
            if (hiFloor != null) hiFloor.wrapMode = TextureWrapMode.Repeat;
            if (hiWall != null) hiWall.wrapMode = TextureWrapMode.Repeat;

            Color stoneTint = ToColor(theme?.StoneTint, new Color(0.88f, 0.84f, 0.80f));
            Color castleShadow = new Color(0.28f, 0.24f, 0.54f, 1f);

            var floorMat = CreateNeoPixelStageMat(
                "BalconyFloorMat", hiFloor, floorPath, new Vector2(4.0f, 2.2f),
                stoneTint, 0.34f, 0.90f, 0.44f, castleShadow);

            var stoneBlockMat = CreateNeoPixelStageMat(
                "BalconyStoneBlockMat", hiWall != null ? hiWall : hiFloor, hiWall != null ? wallPath : floorPath, new Vector2(1.0f, 1.0f),
                new Color(0.92f, 0.86f, 0.80f), 0.18f, 0.82f, 0.30f, castleShadow);

            var parapetMat = CreateNeoPixelStageMat(
                "BalconyParapetMat", hiWall != null ? hiWall : hiFloor, hiWall != null ? wallPath : floorPath, new Vector2(5.8f, 0.32f),
                new Color(0.92f, 0.86f, 0.80f), 0.18f, 0.82f, 0.30f, castleShadow);

            var foreBalustradeMat = CreateNeoPixelStageMat(
                "BalconyForeBalustradeMat", hiWall != null ? hiWall : hiFloor, hiWall != null ? wallPath : floorPath, new Vector2(2.4f, 0.20f),
                new Color(0.92f, 0.86f, 0.80f), 0.18f, 0.82f, 0.30f, castleShadow);

            var plinthBlockMat = CreateNeoPixelStageMat(
                "BalconyPlinthBlockMat", hiWall != null ? hiWall : hiFloor, hiWall != null ? wallPath : floorPath, new Vector2(0.50f, 0.28f),
                new Color(0.93f, 0.87f, 0.80f), 0.18f, 0.82f, 0.30f, castleShadow);

            var columnMat = CreateNeoPixelStageMat(
                "BalconyColumnMat", hiWall != null ? hiWall : hiFloor, hiWall != null ? wallPath : floorPath, new Vector2(1.2f, 2.2f),
                new Color(0.94f, 0.88f, 0.80f), 0.22f, 0.84f, 0.34f, castleShadow);

            var carpetTex = CreateRoyalCarpetTexture();
            var carpetMat = CreateNeoPixelStageMat(
                "BalconyCarpetMat", carpetTex, null, Vector2.one,
                Color.white, 0.14f, 0.0f, 0.22f, castleShadow);

            GameObject MakeBox(string name, Vector3 pos, Vector3 scale, Material mat, bool castShadow = true)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = name;
                g.transform.SetParent(parent, false);
                g.transform.localPosition = pos;
                g.transform.localScale = scale;
                Destroy(g.GetComponent<Collider>());
                var mr = g.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
                return g;
            }

            // 1. EXPANSIVE SUNLIT SANDSTONE BALCONY DECK (z = -3.1 .. +4.3)
            MakeBox("MainStoneDeck", new Vector3(0f, -0.40f, 0.65f), new Vector3(18.5f, 0.80f, 7.50f), floorMat, false);

            // Wide Vibrant Crimson Royal Carpet Runner with delicate gold embroidered borders (projects to exact y=53..69%!)
            var mainCarpet = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mainCarpet.name = "MainRoyalCarpet";
            mainCarpet.transform.SetParent(parent, false);
            mainCarpet.transform.localPosition = new Vector3(0f, 0.015f, -0.10f);
            mainCarpet.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            mainCarpet.transform.localScale = new Vector3(17.5f, 2.50f, 1f);
            Destroy(mainCarpet.GetComponent<Collider>());
            var mcMr = mainCarpet.GetComponent<MeshRenderer>();
            mcMr.sharedMaterial = carpetMat;
            mcMr.shadowCastingMode = ShadowCastingMode.Off;
            mcMr.receiveShadows = true;

            // 2. FOREGROUND BALUSTRADE + LOW CORNER PIERS + DESCENDING RED-CARPET STAIRS (tucked cleanly along bottom edge!)
            MakeBox("ForeBalustrade_L", new Vector3(-4.85f, 0.11f, -3.15f), new Vector3(6.8f, 0.30f, 0.56f), foreBalustradeMat, false);
            MakeBox("ForeBalustrade_R", new Vector3( 4.85f, 0.11f, -3.15f), new Vector3(6.8f, 0.30f, 0.56f), foreBalustradeMat, false);
            // Two flanking square balcony piers opening onto center descending red-carpet staircase
            MakeBox("StairPier_L", new Vector3(-1.50f, 0.15f, -3.18f), new Vector3(0.68f, 0.38f, 0.68f), plinthBlockMat, false);
            MakeBox("StairPierCap_L", new Vector3(-1.50f, 0.38f, -3.18f), new Vector3(0.84f, 0.10f, 0.84f), columnMat, false);
            MakeBox("StairPier_R", new Vector3( 1.50f, 0.15f, -3.18f), new Vector3(0.68f, 0.38f, 0.68f), plinthBlockMat, false);
            MakeBox("StairPierCap_R", new Vector3( 1.50f, 0.38f, -3.18f), new Vector3(0.84f, 0.10f, 0.84f), columnMat, false);

            // 4 Descending Stone Steps + Descending Red Carpet Runner right in bottom center!
            for (int s = 0; s < 4; s++)
            {
                float sy = -0.14f - s * 0.22f;
                float sz = -3.18f - s * 0.44f;
                MakeBox($"ForeStep_{s}", new Vector3(0f, sy, sz), new Vector3(2.8f, 0.22f, 0.46f), floorMat, false);
                var stepCarpet = MakeBox($"ForeStepCarpet_{s}", new Vector3(0f, sy + 0.115f, sz), new Vector3(2.0f, 0.02f, 0.47f), carpetMat, false);
                stepCarpet.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // Lower stone landing visible beside stairs
            MakeBox("LowerLanding", new Vector3(0f, -1.15f, -5.0f), new Vector3(18.5f, 0.50f, 4.2f), floorMat, false);

            // 3. BACKGROUND TRUE 3D CRENELLATED BATTLEMENTS (world-proportioned sandstone ashlar blocks — zero horizontal UV stretch!)
            MakeBox("RearParapetBase", new Vector3(0f, 0.28f, 4.20f), new Vector3(17.5f, 0.58f, 0.58f), parapetMat, true);
            for (int m = -7; m <= 7; m++)
            {
                float mx = m * 1.06f;
                if (Mathf.Abs(mx + 2.25f) < 0.48f || Mathf.Abs(mx - 2.25f) < 0.48f) continue;
                MakeBox($"Merlon_{m}", new Vector3(mx, 0.72f, 4.20f), new Vector3(0.52f, 0.36f, 0.54f), plinthBlockMat, true);
                MakeBox($"MerlonCap_{m}", new Vector3(mx, 0.93f, 4.20f), new Vector3(0.60f, 0.07f, 0.62f), columnMat, true);
            }

            // 4. TALL 3D CARVED CYLINDRICAL STONE COLUMNS (Framing distant Castle Spires & casting crisp diagonal shadows!)
            void BuildTallStoneColumn(string name, float cx, float cz, float radius, bool castShadow = true)
            {
                MakeBox($"{name}_Base", new Vector3(cx, 0.22f, cz), new Vector3(radius * 2.4f, 0.50f, radius * 2.4f), plinthBlockMat, castShadow);
                MakeBox($"{name}_Plinth", new Vector3(cx, 0.53f, cz), new Vector3(radius * 2.1f, 0.14f, radius * 2.1f), columnMat, castShadow);
                var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cyl.name = $"{name}_Shaft";
                cyl.transform.SetParent(parent, false);
                cyl.transform.localPosition = new Vector3(cx, 3.65f, cz);
                cyl.transform.localScale = new Vector3(radius * 2f, 3.15f, radius * 2f);
                Destroy(cyl.GetComponent<Collider>());
                var mr = cyl.GetComponent<MeshRenderer>();
                mr.sharedMaterial = columnMat;
                mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
                MakeBox($"{name}_Cap1", new Vector3(cx, 5.25f, cz), new Vector3(radius * 2.3f, 0.24f, radius * 2.3f), stoneBlockMat, false);
                MakeBox($"{name}_Cap2", new Vector3(cx, 5.50f, cz), new Vector3(radius * 2.7f, 0.26f, radius * 2.7f), columnMat, false);
            }

            // ASYMMETRIC ROYAL CASTLE RAMPART: Left Bastion Archway + Open Sunset Vista to Rainbow Castle Spires on the right!
            BuildTallStoneColumn("ColCenter_L", -2.45f, 3.85f, 0.42f, true);
            BuildTallStoneColumn("ColOuter_L",  -6.10f, 3.55f, 0.48f, false);
            BuildTallStoneColumn("ColOuter_R",   6.15f, 3.55f, 0.48f, false);
            MakeBox("OuterCastlePier_L", new Vector3(-7.45f, 3.00f, 2.55f), new Vector3(2.2f, 6.4f, 2.4f), stoneBlockMat, false);
            MakeBox("OuterCastlePier_R", new Vector3( 7.50f, 3.00f, 2.55f), new Vector3(2.2f, 6.4f, 2.4f), stoneBlockMat, false);

            // 5. HANGING FLUTTERING ROYAL HERALDIC BANNERS + WEATHERED IVY PARAPET CRESTS + LAYER 0 GOTHIC ARCH + TWO REAR FIRE BRAZIERS!
            void SpawnCastleIvyCrest(string name, Vector3 pos, float w, float h)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                var pb = go.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/CastleCourtyard/arena_prop_castle_ivy_crenel", w, h, 4f, false);
            }
            // Breaks up pristine geometric parapet merlons with a single heroic carved royal lion crest & cascading twilight ivy centerpiece!
            SpawnCastleIvyCrest("CastleParapetIvy_Centerpiece", new Vector3(0.75f, -0.06f, 3.84f), 1.66f, 1.20f);

            // LAYER 0 FOREGROUND BOKEH FRAME: Monumental shadowed Gothic sandstone archway & carved corbel framing top corners!
            SpawnForegroundFrameProp(parent, "CastleFgArch_L", "BattleArt/CastleCourtyard/arena_prop_castle_arch_fg",
                false, 2.38f, 2.24f, -0.06f, -0.08f);
            SpawnForegroundFrameProp(parent, "CastleFgArch_R", "BattleArt/CastleCourtyard/arena_prop_castle_arch_fg",
                true,  1.65f, 1.58f, -0.04f, -0.10f);

            void SpawnRoyalBanner(string name, Vector3 pos, float w, float h, float phase)
            {
                var bGo = new GameObject(name);
                bGo.transform.SetParent(parent, false);
                bGo.transform.localPosition = pos;
                var pb = bGo.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/CastleCourtyard/arena_prop_castle_banner", w, h, 3f, false);
                // Top wrought-iron crossbar & brass finials (v >= 0.84) stay 100% bolted solid to the stone column;
                // ONLY the hanging crimson tapestry cloth below ripples naturally in gusting twilight wind!
                AttachLayeredMeshWave(bGo, MeshWaveMode.TopPinnedBanner, 8, 12, 0.011f, 0.002f, 0.032f, 1.85f, phase);
            }
            // Mounted cleanly on the front face of solid stone columns (clear of cylinder Z + fully below top HUD!)
            SpawnRoyalBanner("CastleRoyalBanner_L", new Vector3(-2.45f, 1.58f, 3.16f), 1.26f, 1.68f, 0.3f);
            SpawnRoyalBanner("CastleRoyalBanner_R", new Vector3( 6.12f, 1.42f, 2.78f), 1.44f, 1.92f, 2.4f);

            Color flameCol = new Color(1.0f, 0.66f, 0.26f);
            BuildStoneBrazier(parent, new Vector3(-4.25f, 0.0f, 3.00f), flameCol, 1.06f, litShader, unlitShader);
            BuildStoneBrazier(parent, new Vector3( 4.35f, 0.0f, 3.40f), flameCol, 0.98f, litShader, unlitShader);

            // 6. BACKLIT GOLDEN-PEACH TWILIGHT SKY & DISTANT RAINBOW CASTLE SPIRES
            BuildHorizonQuad(parent, unlitShader, hiSky, biomeMappicId, ToColor(theme?.SkyTint, new Color(1.0f, 0.98f, 0.96f, 1f)), 2.35f, 36.5f, 16.0f);

            // 6b. MULTI-LAYER TWILIGHT LIVING MOTION (valley dusk mist ribbon + rose-gold cloud wisps + distant soaring birds + twilight embers!)
            SpawnDistantScrollLayer(parent, unlitShader, "CastleValleyDuskMist", GetSoftCloudBandTexture(),
                new Vector3(0f, 1.20f, 7.2f), new Vector2(32.0f, 2.8f), new Color(1.0f, 0.72f, 0.56f, 0.16f),
                new Vector2(2.4f, 1.0f), new Vector2(0.014f, 0f), false, 0.10f, 0.42f, 1.5f);
            SpawnDistantScrollLayer(parent, unlitShader, "CastleTwilightClouds", GetSoftCloudBandTexture(),
                new Vector3(0f, 4.45f, 12.5f), new Vector2(36.0f, 3.8f), new Color(1.0f, 0.84f, 0.72f, 0.21f),
                new Vector2(2.3f, 1.0f), new Vector2(0.010f, 0f), false, 0f, 0f, 0.8f);
            SpawnDistantBirdFlock(parent, unlitShader, "CastleTwilightBird", new Color(0.32f, 0.24f, 0.38f, 0.34f),
                3, -4.5f, 12.5f, 4.95f, 11.6f, 0.50f, 0.42f);
            SpawnDriftingOakLeaves(parent, unlitShader, "CastleTwilightPetals",
                new Vector3(-4.2f, 3.1f, 2.2f), new Vector3(4.5f, 1.8f, 2.0f), 1.0f,
                new Color(0.96f, 0.62f, 0.36f, 0.82f), new Color(0.98f, 0.78f, 0.42f, 0.78f));

            // 7. WARM CIRCULAR GOLDEN BOKEH ORBS + TWILIGHT ARCHWAY GOD RAYS
            SpawnFloatingBokehOrbs(parent, unlitShader);
            SpawnArenaGodRays(parent, new Color(1.00f, 0.80f, 0.48f, 0.28f), -42f,
                new[] { new Vector3(-4.2f, 2.9f, 3.8f), new Vector3(-0.6f, 3.0f, 4.2f), new Vector3(2.8f, 2.8f, 4.6f) },
                new[] { new Vector2(3.6f, 10.0f), new Vector2(3.4f, 9.6f), new Vector2(3.0f, 9.0f) });

            // 8. DRAMATIC 19° LOW-ANGLE GOLDEN-HOUR SUNSET KEY + ROYAL DUSK INDIGO SKY FILL
            SetupArenaLights(parent,
                new Vector3(19f, -54f, 0f), new Color(1.00f, 0.76f, 0.44f), 1.40f, 0.84f,
                new Vector3(34f, 132f, 0f), new Color(0.44f, 0.52f, 0.96f), 0.78f);
        }

        private void BuildStoneBrazier(Transform parent, Vector3 localPos, Color flameCol, float scale, Shader litShader, Shader unlitShader)
        {
            var root = new GameObject("StoneBrazier");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            var hiBrazier = Resources.Load<Texture2D>("BattleArt/CastleCourtyard/arena_prop_brazier");
            if (hiBrazier != null)
            {
                var pGo = new GameObject("BrazierArtBillboard");
                pGo.transform.SetParent(root.transform, false);
                pGo.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                var pb = pGo.AddComponent<HD2DPropBillboard>();
                pb.Initialize("BattleArt/CastleCourtyard/arena_prop_brazier", 1.15f * scale, 1.38f * scale, 18f, false);
                SpawnPropContactShadow(parent, unlitShader, "BrazierContactShadowSoft", new Vector3(localPos.x, 0f, localPos.z - 0.03f), 1.32f * scale, 0.72f * scale, new Color(0.06f, 0.03f, 0.10f, 0.56f));
                SpawnPropContactShadow(parent, unlitShader, "BrazierContactShadowCore", new Vector3(localPos.x, 0f, localPos.z - 0.01f), 0.78f * scale, 0.36f * scale, new Color(0.03f, 0.01f, 0.06f, 0.68f));
            }

            // Crisp 3-tongue living anime cel fire flickering dynamically in the twilight castle wind!
            SpawnLivingCelFlame(root.transform, "BrazierLivingFlame",
                new Vector3(0f, 0.88f * scale, -0.09f), 0.62f * scale, 0.68f * scale,
                new Color(2.35f, 2.05f, 1.25f, 1f),
                new Color(1.90f, 0.88f, 0.16f, 1f),
                new Color(1.30f, 0.32f, 0.06f, 1f),
                5.3f, 0.22f, localPos.x * 0.85f);

            // Crisp rising amber sparks complementing the hand-painted cel flame (zero muddy giant glow blobs!)
            var fireGo = new GameObject("BrazierFlame");
            fireGo.transform.SetParent(root.transform, false);
            fireGo.transform.localPosition = new Vector3(0f, 1.02f * scale, -0.06f);
            var ps = fireGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.50f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.gravityModifier = -0.35f;
            main.startColor = new Color(1.75f, 0.96f, 0.30f, 0.86f);
            var em = ps.emission;
            em.rateOverTime = 11f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.22f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.08f));

            var psr = fireGo.GetComponent<ParticleSystemRenderer>();
            var fMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard") ?? unlitShader ?? Shader.Find("Sprites/Default"));
            fMat.SetTexture("_BaseMap", JRPGUiArt.BokehOrbTexture);
            fMat.SetColor("_BaseColor", Color.white);
            fMat.SetFloat("_Surface", 1f);
            fMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            fMat.SetFloat("_DstBlend", (float)BlendMode.One);
            fMat.SetFloat("_ZWrite", 0f);
            psr.sharedMaterial = fMat;
            ps.Play();

            // Roaring flickering fiery Point Light + crisp amber flame halo bathing terrace stone, carpet & fighters!
            var ltGo = new GameObject("BrazierLight");
            ltGo.transform.SetParent(root.transform, false);
            ltGo.transform.localPosition = new Vector3(0f, 1.60f * scale, -1.05f);
            var pt = ltGo.AddComponent<Light>();
            pt.type = LightType.Point;
            Color fireA = new Color(1.00f, 0.52f, 0.14f);
            Color fireB = new Color(1.00f, 0.74f, 0.26f);
            pt.color = fireA;
            pt.range = 10.0f;
            pt.intensity = 9.8f;
            Color haloCol = new Color(1.00f, 0.58f, 0.18f, 0.26f);
            var haloMat = SpawnSoftLightHalo(root.transform, unlitShader, "BrazierFlame_Halo",
                new Vector3(0f, 1.18f * scale, -0.18f), 1.28f * scale, haloCol);
            RegisterDynamicLight(pt, fireA, fireB, 9.8f, 0.19f, 6.0f, localPos.x * 0.85f, 0.04f, haloMat, haloCol);
        }

        private static void SpawnFloatingBokehOrbs(Transform parent, Shader unlitShader)
        {
            var go = new GameObject("GoldenBokehOrbs");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 3.2f, 6.2f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startColor = new Color(2.2f, 1.85f, 1.15f, 0.48f);
            main.maxParticles = 24;
            var em = ps.emission;
            em.rateOverTime = 3.5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 4.5f, 4.0f);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard") ?? unlitShader ?? Shader.Find("Sprites/Default"));
            mat.SetTexture("_BaseMap", JRPGUiArt.BokehOrbTexture);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            psr.sharedMaterial = mat;
            ps.Play();
        }

        private static Texture2D CreateRoyalCarpetTexture()
        {
            const int w = 256;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                int dy = Mathf.Min(y, h - 1 - y);
                for (int x = 0; x < w; x++)
                {
                    float weave = (((x + y) & 3) == 0 ? 0.90f : 1.0f);
                    // Deep royal velvet burgundy/claret so enemy bright-red HP bars and fire/holy VFX pop with high contrast!
                    if (dy <= 1)
                        tex.SetPixel(x, y, new Color(0.24f, 0.05f, 0.08f, 1f));
                    else if (dy == 3 || dy == 4)
                        tex.SetPixel(x, y, new Color(0.86f, 0.68f, 0.26f, 1f));
                    else if (dy == 7 && (x % 6 < 3))
                        tex.SetPixel(x, y, new Color(0.76f, 0.58f, 0.22f, 1f));
                    else
                        tex.SetPixel(x, y, new Color(0.42f * weave, 0.08f * weave, 0.13f * weave, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreatePaintedHorizonTexture(int biomeMappicId)
        {
            const int w = 256;
            const int h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                Color c = ny < 0.45f
                    ? Color.Lerp(new Color(0.98f, 0.76f, 0.56f), new Color(0.78f, 0.64f, 0.74f), ny / 0.45f)
                    : Color.Lerp(new Color(0.78f, 0.64f, 0.74f), new Color(0.28f, 0.34f, 0.58f), (ny - 0.45f) / 0.55f);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }
    }
}
