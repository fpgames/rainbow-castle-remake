using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Dedicated HD-2D hero battle action poses (Resources/HD/sprite/battle_{id}.png, 8x1 @ 96x88).
    /// Idle returns to the 16x4 breathing/cape idle sheet; Ko uses ko_{id}.png.
    /// </summary>
    public enum HeroBattlePose
    {
        Idle = -1,
        AttackWindup = 0,
        AttackStrike = 1,
        CastChant = 2,
        CastRelease = 3,
        Guard = 4,
        Hurt = 5,
        Victory = 6,
        BattleReady = 7,
    }

    /// <summary>
    /// Classic HD-2D pixel character/NPC billboard:
    /// - Crops a crisp 16x24 frame from original sprite sheets (48x96 hero / 32x96 NPC / 80x24 special)
    /// - Uses URP Lit + Alpha Clipping + Double-Sided so 2D sprites receive dynamic lights & cast real 3D shadows
    /// - Supports 4-direction idle/walk animation
    /// </summary>
    [ExecuteAlways]
    public sealed class HD2DBillboardSprite : MonoBehaviour
    {
        public int SpriteId = 1;
        public int Direction = 2; // 0=Up, 1=Right, 2=Down, 3=Left (mapped to sheet rows)
        public bool IsWalking;
        public float WalkFrameRate = 6f;
        public float Hero16WalkFrameRate = 7.8f; // ~128ms/frame calm normal RPG stroll across 8 walk frames
        public bool EnableIdleAnim = true;
        public float OverworldIdleRate = 1f / 1.2f; // 1.2s per idle frame = 2.4s full breath cycle (4x4 sheets)
        public float Hero16IdleFrameRate = 7.2f; // ~138ms/frame smooth belt-line breath + continuous 8f cape wave
        public bool BattleIdleAnim;
        public float IdleFrameRate = 1.25f;
        public float IdlePhaseOffset;
        public float WorldWidth = 0.96f;
        public float WorldHeight = 1.44f;
        public float BillboardTiltDegrees = 28f;
        public float BillboardRollDegrees;
        public const int CharacterRenderQueue = (int)RenderQueue.AlphaTest + 10;

        public bool EnableContactShadow = true;
        public bool CastAndReceiveShadows = true;
        public bool EnableOcclusionSilhouette = false;
        public bool BlocksCharacterSilhouette = true;

        private static Texture2D _sharedContactShadowTex;
        private static Material _sharedContactShadowMat;
        private Transform _contactShadowTf;
        private MeshFilter _mf;
        private MeshRenderer _mr;
        private Mesh _quadMesh;
        private Material _mat;
        private Texture2D _tex;
        private Texture2D _loadedNormalMap;
        private int _loadedSpriteId = -1;
        private string _customTexturePath;
        private int _overrideCols;
        private int _overrideRows;
        private int _cols = 2;
        private int _rows = 4;
        private int _currentFrame;
        private float _animTimer;
        private bool _wasWalking;
        private bool _isBattleKo;
        private bool _hasLoadedBattleKoTexture;
        private HeroBattlePose _battlePose = HeroBattlePose.Idle;
        private bool _hasLoadedBattlePoseTexture;
        private float _baseWorldHeight = -1f;
        private float _autoIdlePhase;
        private int _lastAppliedCol = -1;
        private int _lastAppliedRow = -1;
        private bool _activeTurnAuraEnabled;
        private GameObject _turnAuraGo;
        private Mesh _turnAuraMesh;
        private Material _turnAuraMat;
        private Vector4 _lastCellRect = new Vector4(0f, 0f, 1f, 1f);

        public int Cols => _cols;
        public int Rows => _rows;
        public int CurrentCol => _currentFrame;
        public bool IsBattleKo => _isBattleKo;
        public bool HasLoadedBattleKoTexture => _hasLoadedBattleKoTexture;
        public HeroBattlePose CurrentBattlePose => _battlePose;
        public bool HasLoadedBattlePoseTexture => _hasLoadedBattlePoseTexture;
        public Texture2D ActiveTexture => _tex;
        public Mesh ActiveQuadMesh => _quadMesh;

        public float FrameAspect
        {
            get
            {
                if (_tex != null && _tex.height > 0 && _cols > 0 && _rows > 0)
                {
                    float fw = (float)_tex.width / _cols;
                    float fh = (float)_tex.height / _rows;
                    if (fh > 0.001f) return fw / fh;
                }
                return 16f / 24f;
            }
        }

        public int IdleCol => HD2DSpriteSource.GetIdleCol(_cols, _rows);

        private float EffectiveIdlePhase => Mathf.Abs(IdlePhaseOffset) > 0.0001f ? IdlePhaseOffset : _autoIdlePhase;

        private void RefreshAutoIdlePhase()
        {
            // Deterministic per-entity phase so town NPCs breathe organically out of sync
            Vector3 p = transform.position;
            float seed = SpriteId * 0.37f + p.x * 0.29f + p.z * 0.43f;
            _autoIdlePhase = Mathf.Repeat(Mathf.Abs(seed), 2f);
        }

        public void Initialize(int spriteId, int initialDir, string label = null, string customTexturePath = null, int gridCols = 0, int gridRows = 0)
        {
            SpriteId = spriteId;
            Direction = initialDir;
            _customTexturePath = customTexturePath;
            _overrideCols = gridCols;
            _overrideRows = gridRows;
            if (!string.IsNullOrEmpty(label)) gameObject.name = label;
            RefreshAutoIdlePhase();
            EnsureVisuals(forceReloadTexture: true);
            UpdateQuadVertices();
            _currentFrame = IdleCol;
            _lastAppliedCol = -1;
            _lastAppliedRow = -1;
            ApplyFrame(_currentFrame, MapDirToRow(Direction));
        }

        public void SetOcclusionSilhouette(bool enabled)
        {
            EnableOcclusionSilhouette = enabled;
            SyncOcclusionSilhouette();
        }

        public void SetBlocksCharacterSilhouette(bool blocks)
        {
            BlocksCharacterSilhouette = blocks;
            SyncOcclusionSilhouette();
        }

        private void SyncOcclusionSilhouette()
        {
            bool silEnabled = EnableOcclusionSilhouette && !BattleIdleAnim;
            bool stencilWrite = BlocksCharacterSilhouette && !BattleIdleAnim;
            float silVal = silEnabled ? 1f : 0f;
            float stencilVal = stencilWrite ? 1f : 0f;
            int targetQueue = (silEnabled || stencilWrite) ? CharacterRenderQueue : (int)RenderQueue.AlphaTest;

            void ApplyTo(Material m)
            {
                if (m == null) return;
                if (m.HasProperty("_OcclusionSilhouette"))
                    m.SetFloat("_OcclusionSilhouette", silVal);
                if (m.HasProperty("_CharacterStencilWrite"))
                    m.SetFloat("_CharacterStencilWrite", stencilVal);
                m.renderQueue = targetQueue;
            }

            ApplyTo(_mat);
            if (_mr != null && _mr.sharedMaterial != null && _mr.sharedMaterial != _mat)
                ApplyTo(_mr.sharedMaterial);
        }

        public void SetWorldSize(float width, float height)
        {
            WorldWidth = width;
            WorldHeight = height;
            if (!_hasLoadedBattlePoseTexture) _baseWorldHeight = Mathf.Max(0.4f, height);
            UpdateQuadVertices();
            SyncTurnAuraQuad();
        }

        /// <summary>
        /// Toggles the FF / HD-2D glowing white-core + ice-cyan silhouette aura behind the active acting hero.
        /// Expanded symmetrically beyond the sprite cell so hair crown and boots wrap cleanly with zero clipping or atlas bleed.
        /// </summary>
        public void SetActiveTurnAura(bool enabled)
        {
            _activeTurnAuraEnabled = enabled;
            if (enabled) EnsureTurnAuraVisuals();
            if (_turnAuraGo != null)
            {
                _turnAuraGo.SetActive(enabled);
                if (enabled) SyncTurnAuraQuad();
            }
        }

        private void EnsureTurnAuraVisuals()
        {
            if (_turnAuraGo != null) return;
            var sh = Shader.Find("RainbowEngine/HD2DHeroTurnAura")
                ?? Resources.Load<Shader>("Shaders/HD2DHeroTurnAura");
            if (sh == null) return;

            _turnAuraGo = new GameObject("ActiveTurnAura");
            _turnAuraGo.transform.SetParent(transform, false);
            _turnAuraGo.transform.localPosition = new Vector3(0f, 0f, 0.014f);
            _turnAuraGo.transform.localRotation = Quaternion.identity;
            _turnAuraGo.transform.localScale = Vector3.one;

            var mf = _turnAuraGo.AddComponent<MeshFilter>();
            _turnAuraMesh = new Mesh { name = $"HD2D_TurnAuraQuad_{SpriteId}" };
            float hw = WorldWidth * 0.5f;
            float pad = Mathf.Max(0.12f, WorldHeight * 0.18f);
            _turnAuraMesh.vertices = new[]
            {
                new Vector3(-hw - pad, -pad, 0f),
                new Vector3( hw + pad, -pad, 0f),
                new Vector3( hw + pad, WorldHeight + pad, 0f),
                new Vector3(-hw - pad, WorldHeight + pad, 0f),
            };
            _turnAuraMesh.normals = new[]
            {
                new Vector3(0f, 0.35f, -0.936f),
                new Vector3(0f, 0.35f, -0.936f),
                new Vector3(0f, 0.35f, -0.936f),
                new Vector3(0f, 0.35f, -0.936f),
            };
            _turnAuraMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            _turnAuraMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mf.sharedMesh = _turnAuraMesh;

            var mr = _turnAuraGo.AddComponent<MeshRenderer>();
            _turnAuraMat = new Material(sh) { name = $"HD2D_TurnAuraMat_{SpriteId}" };
            // Issue #96 (Option 2A): razor-thin pure crystalline white core + clean ice-cyan halo matching BattleActiveCardHighlight 1:1
            _turnAuraMat.SetColor("_CoreColor", new Color(1.18f, 1.36f, 1.44f, 1f));
            _turnAuraMat.SetColor("_HaloColor", new Color(0.38f, 0.90f, 1.18f, 1f));
            _turnAuraMat.SetFloat("_Intensity", 0.86f);
            _turnAuraMat.SetFloat("_RadiusScale", 0.62f);
            _turnAuraMat.SetFloat("_Cutoff", 0.40f);
            mr.sharedMaterial = _turnAuraMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _turnAuraGo.SetActive(false);
        }

        private void SyncTurnAuraQuad()
        {
            if (_turnAuraMesh == null || _turnAuraMat == null || _tex == null) return;
            float hw = WorldWidth * 0.5f;
            float pad = Mathf.Max(0.12f, WorldHeight * 0.18f);
            float sx = _quadFootShiftX;
            float sy = _quadFootShiftY;
            _turnAuraMesh.vertices = new[]
            {
                new Vector3(-hw - pad + sx, -pad + sy, 0f),
                new Vector3( hw + pad + sx, -pad + sy, 0f),
                new Vector3( hw + pad + sx, WorldHeight + pad + sy, 0f),
                new Vector3(-hw - pad + sx, WorldHeight + pad + sy, 0f),
            };

            float u0 = _lastCellRect.x;
            float vBot = _lastCellRect.y;
            float u1 = _lastCellRect.z;
            float vTop = _lastCellRect.w;
            float padU = (pad / Mathf.Max(0.01f, WorldWidth)) * (u1 - u0);
            float padV = (pad / Mathf.Max(0.01f, WorldHeight)) * (vTop - vBot);
            _turnAuraMesh.uv = new[]
            {
                new Vector2(u0 - padU, vBot - padV),
                new Vector2(u1 + padU, vBot - padV),
                new Vector2(u1 + padU, vTop + padV),
                new Vector2(u0 - padU, vTop + padV),
            };
            _turnAuraMesh.RecalculateBounds();
            _turnAuraMat.SetTexture("_BaseMap", _tex);
            _turnAuraMat.SetVector("_CellRect", _lastCellRect);
        }

        private static readonly System.Collections.Generic.Dictionary<(int texId, int col, int row), Vector2> _headTopCache
            = new System.Collections.Generic.Dictionary<(int, int, int), Vector2>();

        private static readonly System.Collections.Generic.Dictionary<(int texId, int col, int row, int modeKey), float> _footOffsetCache
            = new System.Collections.Generic.Dictionary<(int, int, int, int), float>();

        /// <summary>
        /// Returns normalized horizontal foot-center offset in [-0.22..+0.22] relative to the current facing direction's idle cell center,
        /// so floor selection rings, contact shadows, and foot anchors sit dead-center beneath the sprite's actual shoes (Issue #94).
        /// </summary>
        public bool AutoAnchorFeetToOrigin = false;
        private float _quadFootShiftX;
        private float _quadFootShiftY;
        private static readonly System.Collections.Generic.Dictionary<(int, int, int, int), (float normX, float botPadNorm)> _footMetricsCache
            = new System.Collections.Generic.Dictionary<(int, int, int, int), (float, float)>();

        /// <summary>
        /// Exact world-space horizontal offset from transform.position.x to the currently displayed frame's foot centroid.
        /// When AutoAnchorFeetToOrigin is enabled, the quad vertices are shifted automatically so boots stay dead-centered at 0.0f.
        /// </summary>
        public float CurrentVisualFootWorldOffsetX => AutoAnchorFeetToOrigin
            ? 0f
            : (GetLiveFrameFootMetrics().normX * WorldWidth + _quadFootShiftX);

        public (float normX, float botPadNorm) GetLiveFrameFootMetrics(float bottomBandFraction = 0.22f)
        {
            if (_tex == null || _cols <= 0 || _rows <= 0) return (0f, 0f);
            // For multi-frame Idle/Walk sheets, lock to the facing direction's IdleCol so subtle cape/stride pixels never jiggle the anchor;
            // for dedicated BattlePose (8x1) or KO (1x1) sheets, measure the exact currently displayed pose column!
            int col = (_hasLoadedBattlePoseTexture || _hasLoadedBattleKoTexture)
                ? Mathf.Clamp(_currentFrame, 0, _cols - 1)
                : Mathf.Clamp(IdleCol, 0, _cols - 1);
            int rowFromTop = (_hasLoadedBattlePoseTexture || _hasLoadedBattleKoTexture)
                ? 0
                : Mathf.Clamp(MapDirToRow(Direction), 0, _rows - 1);
            return MeasureTextureFootMetrics(_tex, _cols, _rows, col, rowFromTop, bottomBandFraction, useFullBody: false);
        }

        public float GetFootCenterNormalizedOffsetX(float bottomBandFraction = 0.22f)
        {
            if (AutoAnchorFeetToOrigin) return 0f;
            if (_tex == null || _cols <= 0 || _rows <= 0) return 0f;
            int col = Mathf.Clamp(IdleCol, 0, _cols - 1);
            int rowFromTop = Mathf.Clamp(MapDirToRow(Direction), 0, _rows - 1);
            return MeasureTextureFootCenterOffsetX(_tex, _cols, _rows, col, rowFromTop, bottomBandFraction, useFullBody: false);
        }

        /// <summary>
        /// Measures both horizontal foot centroid offset (normX in [-0.30..+0.30] of cellW) and transparent bottom foot padding
        /// (botPadNorm = bottomLy / cellH) inside any sprite sheet cell. Cached once per (texId, col, row, modeKey).
        /// </summary>
        public static (float normX, float botPadNorm) MeasureTextureFootMetrics(
            Texture2D tex, int cols, int rows, int col, int rowFromTop,
            float bottomBandFraction = 0.22f, bool useFullBody = false)
        {
            if (tex == null || cols <= 0 || rows <= 0) return (0f, 0f);
            int modeKey = useFullBody ? -1 : Mathf.Clamp(Mathf.RoundToInt(bottomBandFraction * 100f), 5, 100);
            var key = (tex.GetInstanceID(), col, rowFromTop, modeKey);
            if (_footMetricsCache.TryGetValue(key, out var cached)) return cached;

            int cellW = tex.width / cols;
            int cellH = tex.height / rows;
            if (cellW <= 2 || cellH <= 2) return (0f, 0f);

            int x0 = Mathf.Clamp(col, 0, cols - 1) * cellW;
            int y0 = (rows - 1 - Mathf.Clamp(rowFromTop, 0, rows - 1)) * cellH;
            Color32[] pixels = null;
            Texture2D tempRead = null;
            RenderTexture prevRt = null;
            RenderTexture tmpRt = null;

            try
            {
                if (tex.isReadable)
                {
                    pixels = tex.GetPixels32();
                }
                else
                {
                    tmpRt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(tex, tmpRt);
                    prevRt = RenderTexture.active;
                    RenderTexture.active = tmpRt;
                    tempRead = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                    tempRead.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                    tempRead.Apply(false, false);
                    pixels = tempRead.GetPixels32();
                }
            }
            catch
            {
                return (0f, 0f);
            }
            finally
            {
                if (tmpRt != null)
                {
                    RenderTexture.active = prevRt;
                    RenderTexture.ReleaseTemporary(tmpRt);
                }
                if (tempRead != null)
                {
                    if (Application.isPlaying) Destroy(tempRead);
                    else DestroyImmediate(tempRead);
                }
            }

            if (pixels == null || pixels.Length < tex.width * tex.height) return (0f, 0f);

            int bottomLy = -1;
            int topLy = -1;
            for (int ly = 0; ly < cellH; ly++)
            {
                int rowOffset = (y0 + ly) * tex.width + x0;
                for (int lx = 0; lx < cellW; lx++)
                {
                    if (pixels[rowOffset + lx].a > 32)
                    {
                        if (bottomLy < 0) bottomLy = ly;
                        topLy = ly;
                        break;
                    }
                }
            }

            if (bottomLy < 0 || topLy < bottomLy)
            {
                _footMetricsCache[key] = (0f, 0f);
                _footOffsetCache[key] = 0f;
                return (0f, 0f);
            }

            int span = Mathf.Max(1, topLy - bottomLy);
            int bandMaxLy = useFullBody
                ? topLy
                : Mathf.Min(topLy, bottomLy + Mathf.Max(2, Mathf.RoundToInt(span * Mathf.Clamp01(bottomBandFraction))));

            double sumX = 0.0;
            int count = 0;
            for (int ly = bottomLy; ly <= bandMaxLy; ly++)
            {
                int rowOffset = (y0 + ly) * tex.width + x0;
                for (int lx = 0; lx < cellW; lx++)
                {
                    if (pixels[rowOffset + lx].a > 32)
                    {
                        sumX += lx;
                        count++;
                    }
                }
            }

            float normOffsetX = count > 0
                ? (float)((sumX / count - (cellW - 1) * 0.5) / cellW)
                : 0f;
            normOffsetX = Mathf.Clamp(normOffsetX, -0.30f, 0.30f);
            float botPadNorm = Mathf.Clamp((float)bottomLy / cellH, 0f, 0.25f);
            var res = (normOffsetX, botPadNorm);
            _footMetricsCache[key] = res;
            _footOffsetCache[key] = normOffsetX;
            return res;
        }

        /// <summary>
        /// Measures the horizontal centroid of opaque foot pixels (bottom band) or full body (for flying units)
        /// inside a sprite sheet cell or single-frame fighter texture, normalized in [-0.30..+0.30] of cell width.
        /// Cached per (Texture2D instanceId, col, row, modeKey) so scanning runs once per sprite.
        /// </summary>
        public static float MeasureTextureFootCenterOffsetX(
            Texture2D tex, int cols, int rows, int col, int rowFromTop,
            float bottomBandFraction = 0.22f, bool useFullBody = false)
        {
            return MeasureTextureFootMetrics(tex, cols, rows, col, rowFromTop, bottomBandFraction, useFullBody).normX;
        }

        /// <summary>
        /// Returns the exact world-space position of this sprite's highest visible hair/head pixel
        /// (horizontally centered on the character's upper head pixels), automatically normalizing across
        /// tall/short sprites so floating bubbles always sit at an identical gap above every character's hair!
        /// </summary>
        public Vector3 GetExactHeadTopWorldPos()
        {
            Vector2 norm = GetHeadTopNormalizedOffset();
            return transform.TransformPoint(new Vector3(norm.x * WorldWidth, norm.y * WorldHeight, 0f));
        }

        /// <summary>
        /// Returns (centerOffsetX in [-0.5..0.5], topYRatio in [0..1]) for the current facing direction's idle cell.
        /// Cached per (Texture2D instanceId, col, row) so pixel scanning runs only once per sprite sheet!
        /// </summary>
        public Vector2 GetHeadTopNormalizedOffset()
        {
            if (_tex == null || _cols <= 0 || _rows <= 0) return new Vector2(0f, 0.94f);
            int col = Mathf.Clamp(IdleCol, 0, _cols - 1);
            int rowFromTop = Mathf.Clamp(MapDirToRow(Direction), 0, _rows - 1);
            var key = (_tex.GetInstanceID(), col, rowFromTop);
            if (_headTopCache.TryGetValue(key, out var cached)) return cached;

            Vector2 measured = MeasureCellHeadTop(_tex, _cols, _rows, col, rowFromTop);
            _headTopCache[key] = measured;
            return measured;
        }

        private static Vector2 MeasureCellHeadTop(Texture2D tex, int cols, int rows, int col, int rowFromTop)
        {
            int cellW = tex.width / cols;
            int cellH = tex.height / rows;
            if (cellW <= 2 || cellH <= 2) return new Vector2(0f, 0.94f);

            int x0 = col * cellW;
            int y0 = (rows - 1 - rowFromTop) * cellH;
            Color32[] pixels = null;
            Texture2D tempRead = null;
            RenderTexture prevRt = null;
            RenderTexture tmpRt = null;

            try
            {
                if (tex.isReadable)
                {
                    pixels = tex.GetPixels32();
                }
                else
                {
                    tmpRt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(tex, tmpRt);
                    prevRt = RenderTexture.active;
                    RenderTexture.active = tmpRt;
                    tempRead = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                    tempRead.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                    tempRead.Apply(false, false);
                    pixels = tempRead.GetPixels32();
                }
            }
            catch
            {
                return new Vector2(0f, 0.94f);
            }
            finally
            {
                if (tmpRt != null)
                {
                    RenderTexture.active = prevRt;
                    RenderTexture.ReleaseTemporary(tmpRt);
                }
                if (tempRead != null) Destroy(tempRead);
            }

            if (pixels == null || pixels.Length < tex.width * tex.height) return new Vector2(0f, 0.94f);

            int topLy = -1;
            for (int ly = cellH - 1; ly >= 0; ly--)
            {
                int rowOffset = (y0 + ly) * tex.width + x0;
                for (int lx = 0; lx < cellW; lx++)
                {
                    if (pixels[rowOffset + lx].a > 32)
                    {
                        topLy = ly;
                        break;
                    }
                }
                if (topLy >= 0) break;
            }
            if (topLy < 0) return new Vector2(0f, 0.94f);

            // Measure horizontal center of the head band (top 30% of visible character height)
            int headBandMinY = Mathf.Max(0, topLy - Mathf.Max(4, (int)(cellH * 0.28f)));
            int minX = cellW, maxX = -1;
            for (int ly = topLy; ly >= headBandMinY; ly--)
            {
                int rowOffset = (y0 + ly) * tex.width + x0;
                for (int lx = 0; lx < cellW; lx++)
                {
                    if (pixels[rowOffset + lx].a > 32)
                    {
                        if (lx < minX) minX = lx;
                        if (lx > maxX) maxX = lx;
                    }
                }
            }

            float topRatio = Mathf.Clamp((topLy + 1f) / cellH, 0.55f, 1.0f);
            float cxOffset = (maxX >= minX)
                ? (((minX + maxX) * 0.5f) - (cellW - 1) * 0.5f) / cellW
                : 0f;
            cxOffset = Mathf.Clamp(cxOffset, -0.18f, 0.18f);
            return new Vector2(cxOffset, topRatio);
        }

        private void UpdateQuadVertices()
        {
            if (_quadMesh == null) return;
            if (AutoAnchorFeetToOrigin && _tex != null && _cols > 0 && _rows > 0)
            {
                var (normX, botPadNorm) = GetLiveFrameFootMetrics(0.22f);
                _quadFootShiftX = -normX * WorldWidth;
                _quadFootShiftY = -botPadNorm * WorldHeight;
            }
            else
            {
                _quadFootShiftX = 0f;
                _quadFootShiftY = 0f;
            }
            float hw = WorldWidth * 0.5f;
            float sx = _quadFootShiftX;
            float sy = _quadFootShiftY;
            _quadMesh.vertices = new[]
            {
                new Vector3(-hw + sx, sy, 0f),
                new Vector3( hw + sx, sy, 0f),
                new Vector3( hw + sx, WorldHeight + sy, 0f),
                new Vector3(-hw + sx, WorldHeight + sy, 0f),
            };
            _quadMesh.RecalculateBounds();
        }

        private void OnEnable()
        {
            HD2DSpriteSource.OnAssetModeChanged += HandleAssetModeChanged;
            RefreshAutoIdlePhase();
            EnsureVisuals();
            _currentFrame = IdleCol;
            ApplyFrame(_currentFrame, MapDirToRow(Direction));
        }

        private void OnDisable()
        {
            HD2DSpriteSource.OnAssetModeChanged -= HandleAssetModeChanged;
        }

        private void HandleAssetModeChanged(bool _)
        {
            EnsureVisuals(forceReloadTexture: true);
            _currentFrame = IdleCol;
            _lastAppliedCol = -1;
            _lastAppliedRow = -1;
            ApplyFrame(_currentFrame, MapDirToRow(Direction));
        }

        private void OnDestroy()
        {
            if (_quadMesh != null)
            {
                if (Application.isPlaying) Destroy(_quadMesh);
                else DestroyImmediate(_quadMesh);
            }
            if (_mat != null)
            {
                if (Application.isPlaying) Destroy(_mat);
                else DestroyImmediate(_mat);
            }
            if (_turnAuraMesh != null)
            {
                if (Application.isPlaying) Destroy(_turnAuraMesh);
                else DestroyImmediate(_turnAuraMesh);
            }
            if (_turnAuraMat != null)
            {
                if (Application.isPlaying) Destroy(_turnAuraMat);
                else DestroyImmediate(_turnAuraMat);
            }
        }

        private void Update()
        {
            // Subtle pitch tilt toward HD-2D camera + optional battle stance roll
            transform.rotation = Quaternion.Euler(BillboardTiltDegrees, 0f, BillboardRollDegrees);
            UpdateContactShadowPose();

            if (_hasLoadedBattleKoTexture || _hasLoadedBattlePoseTexture)
            {
                return;
            }

            if (Application.isPlaying && IsWalking && _cols > 1)
            {
                if (!_wasWalking)
                {
                    _animTimer = 0f;
                    _wasWalking = true;
                }
                else
                {
                    float rate = (_cols == 16 && _rows == 4) ? Mathf.Max(0.5f, Hero16WalkFrameRate) : WalkFrameRate;
                    _animTimer += Time.deltaTime * rate;
                }
                int step = Mathf.FloorToInt(_animTimer);
                int f = ResolveWalkCol(step, _cols, _rows);
                if (f != _currentFrame)
                {
                    _currentFrame = f;
                    ApplyFrame(_currentFrame, MapDirToRow(Direction));
                }
            }
            else if (Application.isPlaying && BattleIdleAnim && _cols > 1)
            {
                _wasWalking = false;
                // Battle-ready idle cadence: 16x4 HD uses 8f breath+cape wave; 4x4 HD uses IdleA/IdleB; 3x4 Retro cycles Col 1
                float rate = (_cols == 16 && _rows == 4) ? Mathf.Max(0.5f, Hero16IdleFrameRate) : Mathf.Max(0.1f, IdleFrameRate);
                float beat = Time.time * rate + EffectiveIdlePhase;
                int step = Mathf.FloorToInt(beat);
                int f = ResolveBattleIdleCol(step, _cols, _rows);
                if (f != _currentFrame)
                {
                    _currentFrame = f;
                    ApplyFrame(_currentFrame, MapDirToRow(Direction));
                }
            }
            else if (Application.isPlaying && !IsWalking && EnableIdleAnim && (_cols == 16 || _cols == 4) && _rows == 4)
            {
                _wasWalking = false;
                int f;
                if (_cols == 16)
                {
                    // High-craft 16x4 hero idle: Col 0..7 smooth calm breathing + continuous flowing cape wave
                    float beat = Time.time * Mathf.Max(0.5f, Hero16IdleFrameRate) + EffectiveIdlePhase;
                    f = ((Mathf.FloorToInt(beat) % 8) + 8) % 8;
                }
                else
                {
                    // Calm overworld HD-2D breathing idle (Col 0 IdleA <-> Col 1 IdleB, 1.2s/frame = 2.4s cycle, feet planted)
                    float beat = Time.time * Mathf.Max(0.1f, OverworldIdleRate) + EffectiveIdlePhase;
                    f = ((Mathf.FloorToInt(beat) % 2) + 2) % 2;
                }
                if (f != _currentFrame)
                {
                    _currentFrame = f;
                    ApplyFrame(_currentFrame, MapDirToRow(Direction));
                }
            }
            else if (!IsWalking)
            {
                _wasWalking = false;
                if (_currentFrame != IdleCol)
                {
                    _currentFrame = IdleCol;
                    ApplyFrame(_currentFrame, MapDirToRow(Direction));
                }
            }
        }

        /// <summary>
        /// Walk cycle column for step index:
        /// - 16x4 HD Hero: [8..15] 8-frame calm normal walk cycle
        /// - 4x4 HD: [2=StrideA, 0=IdleA, 3=StrideB, 0=IdleA] (responsive first step + grounded pass-through)
        /// - 3x4 Retro: [0=StrideA, 1=Stand, 2=StrideB, 1=Stand]
        /// - 2x4 / other: [0, 1, ...]
        /// </summary>
        public static int ResolveWalkCol(int step, int cols, int rows)
        {
            if (cols == 16 && rows == 4)
            {
                return 8 + (((step % 8) + 8) % 8);
            }
            if (cols == 4 && rows == 4)
            {
                int mod = ((step % 4) + 4) % 4;
                return mod == 0 ? 2 : (mod == 2 ? 3 : 0);
            }
            if (cols == 3 && rows == 4)
            {
                int mod = ((step % 4) + 4) % 4;
                return mod == 0 ? 0 : (mod == 2 ? 2 : 1);
            }
            return cols > 0 ? ((step % cols) + cols) % cols : 0;
        }

        /// <summary>
        /// Battle idle column for beat index:
        /// - 16x4 HD Hero: [0..7] 8-frame calm breathing + continuous cape wave
        /// - 4x4 HD: dedicated breathing frames [0=IdleA, 1=IdleB]
        /// - 3x4 Retro: [1=Stand, 0=StrideA, 1=Stand, 2=StrideB]
        /// </summary>
        public static int ResolveBattleIdleCol(int step, int cols, int rows)
        {
            if (cols == 16 && rows == 4)
            {
                return ((step % 8) + 8) % 8;
            }
            if (cols == 4 && rows == 4)
            {
                return ((step % 2) + 2) % 2;
            }
            if (cols == 3 && rows == 4)
            {
                int mod = ((step % 4) + 4) % 4;
                return mod == 1 ? 0 : (mod == 3 ? 2 : 1);
            }
            if (cols == 3)
            {
                int mod = ((step % 4) + 4) % 4;
                return mod == 1 ? 1 : (mod == 3 ? 2 : 0);
            }
            return cols > 0 ? ((step % cols) + cols) % cols : 0;
        }

        public void SetDirection(int dir)
        {
            Direction = dir;
            ApplyFrame(_currentFrame, MapDirToRow(Direction));
        }

        /// <summary>
        /// Switch a battle hero billboard between its live standing/walk sheet and its dedicated
        /// HD-2D KO / fallen sprite (Resources/HD/sprite/ko_{SpriteId}), preserving 1:1 square pixels
        /// and automatic F8 Retro fallback.
        /// </summary>
        public void SetBattleKo(bool isKo)
        {
            if (_isBattleKo == isKo && _tex != null) return;
            _isBattleKo = isKo;
            if (isKo)
            {
                _battlePose = HeroBattlePose.Idle;
                BattleIdleAnim = false;
                IsWalking = false;
            }
            EnsureVisuals(forceReloadTexture: true);
            _currentFrame = _hasLoadedBattleKoTexture ? 0 : IdleCol;
            _lastAppliedCol = -1;
            _lastAppliedRow = -1;
            ApplyFrame(_currentFrame, _hasLoadedBattleKoTexture ? 0 : MapDirToRow(Direction));
        }

        /// <summary>
        /// Switch a battle hero billboard to a dedicated HD-2D 8-pose combat frame (Resources/HD/sprite/battle_{SpriteId})
        /// while strictly preserving 1:1 world pixel density and ground foot baseline. Pass HeroBattlePose.Idle to return
        /// to the 16x4 breathing/cape idle sheet.
        /// </summary>
        public void SetBattlePose(HeroBattlePose pose)
        {
            if (_isBattleKo && pose != HeroBattlePose.Idle) return;
            bool wasPose = _hasLoadedBattlePoseTexture;
            bool wantPose = pose != HeroBattlePose.Idle;
            if (_battlePose == pose && _tex != null && wasPose == wantPose) return;

            bool needsTextureSwap = (wasPose != wantPose) || _tex == null;
            _battlePose = pose;
            if (needsTextureSwap)
            {
                EnsureVisuals(forceReloadTexture: true);
            }

            if (_hasLoadedBattlePoseTexture)
            {
                _currentFrame = Mathf.Clamp((int)_battlePose, 0, Mathf.Max(0, _cols - 1));
                _lastAppliedCol = -1;
                _lastAppliedRow = -1;
                ApplyFrame(_currentFrame, 0);
            }
            else
            {
                _currentFrame = IdleCol;
                _lastAppliedCol = -1;
                _lastAppliedRow = -1;
                ApplyFrame(_currentFrame, MapDirToRow(Direction));
            }
        }

        private void EnsureVisuals(bool forceReloadTexture = false)
        {
            if (_mf == null) _mf = GetComponent<MeshFilter>();
            if (_mf == null) _mf = gameObject.AddComponent<MeshFilter>();
            if (_mr == null) _mr = GetComponent<MeshRenderer>();
            if (_mr == null) _mr = gameObject.AddComponent<MeshRenderer>();

            if (!_hasLoadedBattlePoseTexture && WorldHeight > 0.1f)
            {
                _baseWorldHeight = WorldHeight;
            }
            if (_baseWorldHeight <= 0.01f)
            {
                _baseWorldHeight = Mathf.Max(0.4f, WorldHeight);
            }

            if (forceReloadTexture || _tex == null || _loadedSpriteId != SpriteId)
            {
                _hasLoadedBattleKoTexture = false;
                _hasLoadedBattlePoseTexture = false;
                Texture2D loaded = null;
                Texture2D loadedNrm = null;
                bool usedCustom = false;
                bool usedKo = false;
                bool usedBattlePose = false;
                HD2DSpriteSource.Sheet walk = default;

                if (_isBattleKo && string.IsNullOrEmpty(_customTexturePath))
                {
                    var koSheet = HD2DSpriteSource.LoadHeroKoSheet(SpriteId);
                    if (koSheet.Texture != null)
                    {
                        loaded = koSheet.Texture;
                        loadedNrm = koSheet.NormalMap;
                        usedKo = true;
                        _hasLoadedBattleKoTexture = true;
                    }
                }
                else if (_battlePose != HeroBattlePose.Idle && string.IsNullOrEmpty(_customTexturePath))
                {
                    var poseSheet = HD2DSpriteSource.LoadHeroBattlePoseSheet(SpriteId);
                    if (poseSheet.Texture != null)
                    {
                        loaded = poseSheet.Texture;
                        loadedNrm = poseSheet.NormalMap;
                        usedBattlePose = true;
                        _hasLoadedBattlePoseTexture = true;
                    }
                }

                if (!usedKo && !usedBattlePose)
                {
                    loaded = !string.IsNullOrEmpty(_customTexturePath)
                        ? Resources.Load<Texture2D>(_customTexturePath)
                        : null;
                    usedCustom = loaded != null;
                    // Walking sheet: HD remaster (Resources/HD/sprite/{id}) when published, else the original.
                    walk = usedCustom ? default : HD2DSpriteSource.LoadWalkSheet(SpriteId);
                    loadedNrm = usedCustom
                        ? HD2DSpriteSource.LoadNormal(_customTexturePath, false)
                        : walk.NormalMap;
                    if (loaded == null) loaded = walk.Texture;
                }

                _tex = loaded;
                _loadedNormalMap = loadedNrm;
                _loadedSpriteId = SpriteId;
                if (_tex != null)
                {
                    _tex.filterMode = FilterMode.Point;
                    if (usedKo)
                    {
                        _cols = 1;
                        _rows = 1;
                    }
                    else if (usedBattlePose)
                    {
                        _cols = 8;
                        _rows = 1;
                    }
                    else if (!usedCustom && walk.IsHd && (walk.Cols == 16 || walk.Cols == 4) && walk.Rows == 4)
                    {
                        // Unified 16x4 / 4x4 HD Idle+Walk sheets always take precedence over legacy 2/3-col animType hints
                        _cols = walk.Cols;
                        _rows = 4;
                    }
                    else if (_overrideCols > 0 && _overrideRows > 0)
                    {
                        _cols = _overrideCols;
                        _rows = _overrideRows;
                    }
                    else if (usedCustom)
                    {
                        // Custom single-frame textures default to 1x1 unless spriteGridCols/Rows is configured!
                        _cols = 1;
                        _rows = 1;
                    }
                    else
                    {
                        // Frame layout follows the loaded sheet grid (16x4 / 4x4 HD, 3x4 / 2x4 Retro, or special sprite)
                        _cols = Mathf.Max(1, walk.Cols);
                        _rows = Mathf.Max(1, walk.Rows);
                    }

                    // Keep pixel density strictly 1:1 across 64x56 Idle, 80x56 KO, and 96x88 BattlePose sheets!
                    if (usedBattlePose)
                    {
                        float cellH = Mathf.Max(1f, (float)_tex.height / Mathf.Max(1, _rows));
                        float targetH = _baseWorldHeight * (cellH / 56f);
                        float targetW = targetH * Mathf.Clamp(FrameAspect, 0.35f, 2.5f);
                        if (Mathf.Abs(WorldHeight - targetH) > 0.005f || Mathf.Abs(WorldWidth - targetW) > 0.005f)
                        {
                            WorldHeight = targetH;
                            WorldWidth = targetW;
                            UpdateQuadVertices();
                        }
                    }
                    else if (usedKo || (!usedCustom && _rows == 4 && (_cols == 16 || _cols == 4 || _cols == 3 || _cols == 2)))
                    {
                        float targetH = _baseWorldHeight;
                        float expectedW = targetH * Mathf.Clamp(FrameAspect, 0.35f, 2.2f);
                        if (Mathf.Abs(WorldHeight - targetH) > 0.005f || Mathf.Abs(WorldWidth - expectedW) > 0.01f)
                        {
                            WorldHeight = targetH;
                            WorldWidth = expectedW;
                            UpdateQuadVertices();
                        }
                    }
                }

                void ApplyNormalToMat(Material m)
                {
                    if (m == null || !m.HasProperty("_HasNormalMap")) return;
                    if (loadedNrm != null)
                    {
                        m.SetTexture("_NormalMap", loadedNrm);
                        m.SetFloat("_HasNormalMap", 1f);
                    }
                    else
                    {
                        m.SetFloat("_HasNormalMap", 0f);
                    }
                }

                if (_mat != null)
                {
                    ApplyNormalToMat(_mat);
                    if (_mr.sharedMaterial != null && _mr.sharedMaterial != _mat)
                        ApplyNormalToMat(_mr.sharedMaterial);
                }
            }

            if (_quadMesh == null)
            {
                _quadMesh = new Mesh { name = $"HD2D_SpriteQuad_{SpriteId}" };
                float hw = WorldWidth * 0.5f;
                _quadMesh.vertices = new[]
                {
                    new Vector3(-hw, 0f, 0f),
                    new Vector3( hw, 0f, 0f),
                    new Vector3( hw, WorldHeight, 0f),
                    new Vector3(-hw, WorldHeight, 0f),
                };
                _quadMesh.normals = new[]
                {
                    new Vector3(0f, 0.35f, -0.936f),
                    new Vector3(0f, 0.35f, -0.936f),
                    new Vector3(0f, 0.35f, -0.936f),
                    new Vector3(0f, 0.35f, -0.936f),
                };
                _quadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _quadMesh.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                };
                _mf.sharedMesh = _quadMesh;
            }

            if (_mat == null)
            {
                var shader = Shader.Find("RainbowEngine/NeoPixelSpriteLit")
                    ?? Resources.Load<Shader>("Shaders/NeoPixelSpriteLit")
                    ?? Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard");
                _mat = new Material(shader) { name = $"NeoPixel_SpriteMat_{SpriteId}" };
                if (_tex != null) _mat.SetTexture("_BaseMap", _tex);
                var initNrm = _loadedNormalMap ?? (!string.IsNullOrEmpty(_customTexturePath)
                    ? HD2DSpriteSource.LoadNormal(_customTexturePath, false)
                    : HD2DSpriteSource.LoadWalkSheet(SpriteId).NormalMap);
                if (_mat.HasProperty("_HasNormalMap"))
                {
                    if (initNrm != null)
                    {
                        _mat.SetTexture("_NormalMap", initNrm);
                        _mat.SetFloat("_HasNormalMap", 1f);
                        _mat.SetFloat("_NormalStrength", 0.88f);
                    }
                    else
                    {
                        _mat.SetFloat("_HasNormalMap", 0f);
                    }
                    _mat.SetFloat("_RimStrength", 0.32f);
                    _mat.SetFloat("_SpecStrength", 0.20f);
                    _mat.SetFloat("_AmbientLift", 0.03f);
                }
                _mat.SetColor("_BaseColor", Color.white);
                if (_mat.HasProperty("_Smoothness")) _mat.SetFloat("_Smoothness", 0.06f);
                if (_mat.HasProperty("_Metallic")) _mat.SetFloat("_Metallic", 0f);
                if (_mat.HasProperty("_AlphaClip")) _mat.SetFloat("_AlphaClip", 1f);
                _mat.SetFloat("_Cutoff", 0.42f);
                if (_mat.HasProperty("_Cull")) _mat.SetFloat("_Cull", 0f);
                _mat.EnableKeyword("_ALPHATEST_ON");
                _mat.renderQueue = (int)RenderQueue.AlphaTest;
                _mr.sharedMaterial = _mat;
            }
            else if (_tex != null)
            {
                _mat.SetTexture("_BaseMap", _tex);
                // Also update instanced material if MeshRenderer.material was already accessed!
                if (_mr.sharedMaterial != null && _mr.sharedMaterial != _mat)
                    _mr.sharedMaterial.SetTexture("_BaseMap", _tex);
            }

            SyncOcclusionSilhouette();
            _mr.shadowCastingMode = CastAndReceiveShadows ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
            _mr.receiveShadows = CastAndReceiveShadows;
            EnsureContactShadow();
        }

        /// <summary>
        /// Switch this cutscene billboard onto the dedicated transparent HD2DCutsceneSkySprite shader
        /// for fluffy clear-blue-sky clouds, soft-feathered luminous rainbows, and glowing fairies.
        /// </summary>
        public Material SwitchToCutsceneSkyMaterial(
            float skyRemap,
            Color tint,
            float glowIntensity = 1.0f,
            float edgeFeather = 0.0f,
            float pulseStrength = 0.0f,
            int renderQueueOffset = 0,
            float flowSpeed = 0.0f)
        {
            EnsureVisuals();
            var shader = Shader.Find("RainbowEngine/HD2DCutsceneSkySprite")
                ?? Resources.Load<Shader>("Shaders/HD2DCutsceneSkySprite");
            if (shader == null) return _mat;

            var mat = new Material(shader) { name = $"HD2D_CutsceneSkyMat_{SpriteId}" };
            if (_tex != null) mat.SetTexture("_BaseMap", _tex);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_SkyRemap", Mathf.Clamp01(skyRemap));
            mat.SetFloat("_GlowIntensity", glowIntensity);
            mat.SetFloat("_RevealProgress", 1.0f);
            mat.SetFloat("_EdgeFeather", edgeFeather);
            mat.SetFloat("_PulseStrength", pulseStrength);
            if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", flowSpeed);
            mat.renderQueue = (int)RenderQueue.Transparent + renderQueueOffset;

            _mat = mat;
            _mr.sharedMaterial = mat;
            _mr.shadowCastingMode = ShadowCastingMode.Off;
            _mr.receiveShadows = false;
            return _mat;
        }

        public void SetCutsceneVisualParams(float alpha, float revealProgress = 1.0f, float glowIntensity = -1f)
        {
            if (_mat == null) return;
            if (_mat.HasProperty("_BaseColor"))
            {
                Color c = _mat.GetColor("_BaseColor");
                c.a = Mathf.Clamp01(alpha);
                _mat.SetColor("_BaseColor", c);
            }
            if (_mat.HasProperty("_RevealProgress"))
            {
                _mat.SetFloat("_RevealProgress", Mathf.Clamp01(revealProgress));
            }
            if (glowIntensity >= 0f && _mat.HasProperty("_GlowIntensity"))
            {
                _mat.SetFloat("_GlowIntensity", glowIntensity);
            }
        }

        private void EnsureContactShadow()
        {
            bool shouldShow = EnableContactShadow && !BattleIdleAnim && string.IsNullOrEmpty(_customTexturePath);
            if (!shouldShow)
            {
                if (_contactShadowTf != null) _contactShadowTf.gameObject.SetActive(false);
                return;
            }

            if (_contactShadowTf == null)
            {
                var existing = transform.Find("NeoPixel_ContactShadow");
                if (existing != null)
                {
                    _contactShadowTf = existing;
                }
                else
                {
                    var sh = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    sh.name = "NeoPixel_ContactShadow";
                    sh.transform.SetParent(transform, false);
                    var col = sh.GetComponent<Collider>();
                    if (col != null)
                    {
                        if (Application.isPlaying) Destroy(col);
                        else DestroyImmediate(col);
                    }
                    var mr = sh.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.sharedMaterial = GetSharedContactShadowMaterial();
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                    _contactShadowTf = sh.transform;
                }
            }

            _contactShadowTf.gameObject.SetActive(true);
            float refH = _baseWorldHeight > 0.1f ? _baseWorldHeight : WorldHeight;
            float bodyW = ((_cols == 16 && _rows == 4) || _hasLoadedBattlePoseTexture) ? (refH * (16f / 24f)) : WorldWidth;
            float sx = Mathf.Clamp(bodyW * 0.88f, 0.52f, 1.15f);
            float sz = sx * 0.56f;
            _contactShadowTf.localScale = new Vector3(sx, sz, 1f);
            UpdateContactShadowPose();
        }

        private void UpdateContactShadowPose()
        {
            if (_contactShadowTf == null || !_contactShadowTf.gameObject.activeSelf) return;
            _contactShadowTf.rotation = Quaternion.Euler(90f, 0f, 0f);
            _contactShadowTf.position = new Vector3(transform.position.x, transform.position.y + 0.018f, transform.position.z + 0.04f);
        }

        internal static Material GetSharedContactShadowMaterial()
        {
            if (_sharedContactShadowMat != null) return _sharedContactShadowMat;
            if (_sharedContactShadowTex == null)
            {
                const int sz = 32;
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
                {
                    name = "NeoPixel_ShadowLowTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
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
                        a = a * a * 0.60f;
                        // Cool shadow-indigo tint (never lifeless muddy grey!)
                        tex.SetPixel(x, y, new Color(0.05f, 0.08f, 0.18f, a));
                    }
                }
                tex.Apply();
                _sharedContactShadowTex = tex;
            }

            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Unlit/Transparent");
            var mat = new Material(shader) { name = "NeoPixel_ContactShadowMat" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _sharedContactShadowTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _sharedContactShadowTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 2990;
            _sharedContactShadowMat = mat;
            return _sharedContactShadowMat;
        }

        private int MapDirToRow(int dir)
        {
            if (_rows <= 1) return 0;
            // Verified directly from original sprite sheets: row 0=Up(Back), row 1=Right, row 2=Down(Front), row 3=Left
            return Mathf.Clamp(dir, 0, _rows - 1);
        }

        private void ApplyFrame(int col, int rowFromTop)
        {
            if (_quadMesh == null || _tex == null) return;
            col = Mathf.Clamp(col, 0, _cols - 1);
            rowFromTop = Mathf.Clamp(rowFromTop, 0, _rows - 1);
            if (col == _lastAppliedCol && rowFromTop == _lastAppliedRow) return;
            _lastAppliedCol = col;
            _lastAppliedRow = rowFromTop;

            float epsU = 0.002f / _cols;
            float epsV = 0.002f / _rows;
            float u0 = (float)col / _cols + epsU;
            float u1 = (float)(col + 1) / _cols - epsU;
            float vTop = 1f - (float)rowFromTop / _rows - epsV;
            float vBot = 1f - (float)(rowFromTop + 1) / _rows + epsV;

            _quadMesh.uv = new[]
            {
                new Vector2(u0, vBot),
                new Vector2(u1, vBot),
                new Vector2(u1, vTop),
                new Vector2(u0, vTop),
            };
            _lastCellRect = new Vector4(u0, vBot, u1, vTop);
            if (AutoAnchorFeetToOrigin)
            {
                UpdateQuadVertices();
            }
            if (_activeTurnAuraEnabled) SyncTurnAuraQuad();
        }
    }
}
