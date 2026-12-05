using System;
using System.Collections;
using System.Collections.Generic;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.Scripting;
using RainbowEngine.Core.State;
using UnityEngine;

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

        private readonly Dictionary<int, CutsceneActorRef> _dynamicSprites = new Dictionary<int, CutsceneActorRef>();
        private readonly Dictionary<int, Coroutine> _npcPathCoroutines = new Dictionary<int, Coroutine>();
        private Coroutine _blockingCoroutine;
        private Coroutine _skyZoomCoroutine;
        private bool _fastForwardRequested;

        public bool IsBlockingCutscene => _blockingCoroutine != null;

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
        }

        public void ClearAll()
        {
            StopAllCoroutines();
            _blockingCoroutine = null;
            _skyZoomCoroutine = null;
            _fastForwardRequested = false;
            _npcPathCoroutines.Clear();

            foreach (var kv in _dynamicSprites)
            {
                if (kv.Value?.Root != null) Destroy(kv.Value.Root);
            }
            _dynamicSprites.Clear();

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
            if (_dynamicSprites.Count == 0) return;
            float now = Time.time;
            foreach (var kv in _dynamicSprites)
            {
                var actor = kv.Value;
                if (actor?.Root == null) continue;
                if (actor.BobAmpY <= 0f && Mathf.Abs(actor.DriftSpeedX) <= 0.0001f) continue;

                float elapsed = now - actor.SpawnTime;
                Vector3 pos = actor.BasePos;
                if (Mathf.Abs(actor.DriftSpeedX) > 0.0001f)
                {
                    // Gentle bounded horizontal cloud drift
                    pos.x += Mathf.Sin(elapsed * 0.28f + actor.BobPhase) * actor.DriftSpeedX * 3.4f;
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
            float zBias = y.CutsceneSpriteId == 41 ? -0.55f : 0f;
            bool isClearBlueSkySC100 = _state != null && _state.CurrentSceneId == 100;
            bool isSkyStormSC102 = _state != null && _state.CurrentSceneId == 102;
            Vector3 worldPos = HD2DMapBuilder.TileToWorld(y.TargetX, y.TargetY, _map.Height, yLayer) + new Vector3(0f, 0f, zBias);

            // Refine SC100 foreground horizon cloud framing so clouds frame the castle gracefully without clipping the bottom island tip
            if (isClearBlueSkySC100 && y.CutsceneSpriteId == 39)
            {
                if (y.NpcId == 4) worldPos += new Vector3(-1.55f, 0f, -1.10f);      // 云前下 -> lower-left framing
                else if (y.NpcId == 5) worldPos += new Vector3(2.35f, 0f, -0.95f);  // 云前上 -> lower-right framing (clear of island tip)
                else if (y.NpcId == 6) worldPos += new Vector3(-1.60f, 0f, 0.95f);  // 云前上上 -> upper-left framing
            }
            go.transform.position = worldPos;

            ParseAnimGrid(y.SpriteAnimType, out int cols, out int rows);
            bool isStatic1x1 = string.Equals(y.SpriteAnimType, "1*1*1", StringComparison.Ordinal);
            float worldW = Mathf.Clamp((y.SpritePixelW > 0 ? y.SpritePixelW : 16) / 16f, 0.75f, 14f);
            float worldH = Mathf.Clamp((y.SpritePixelH > 0 ? y.SpritePixelH : 24) / 16f, 0.75f, 10f);

            bool isSkyOrEffectSprite = ShouldDisableCutsceneShadows(y.CutsceneSpriteId);
            var bb = go.AddComponent<HD2DBillboardSprite>();
            bb.EnableOcclusionSilhouette = false;
            bb.BlocksCharacterSilhouette = !isSkyOrEffectSprite;
            if (isSkyOrEffectSprite)
            {
                bb.EnableContactShadow = false;
                bb.CastAndReceiveShadows = false;
            }
            bb.BillboardTiltDegrees = y.CutsceneSpriteId >= 30 && y.CutsceneSpriteId <= 41 ? 50f : 28f;
            bb.WorldWidth = worldW;
            bb.WorldHeight = worldH;
            bb.WalkFrameRate = y.CutsceneSpriteId == 44 ? 7.5f : 5.5f;
            bb.Initialize(y.CutsceneSpriteId > 0 ? y.CutsceneSpriteId : 1, y.TargetDir, go.name, null, cols, rows);
            bb.SetWorldSize(worldW, worldH);
            // Continuous frame animation for fairies (43) and war flames (44)
            if (cols > 1) bb.IsWalking = true;

            float baseAlpha = 1f;
            bool fadeOutOnMove = false;
            float driftX = 0f;
            float bobAmpY = 0f;
            float bobFreq = 0f;

            // Configure dedicated clear-blue-sky cloud, rainbow reveal, fairy glow, and castle levitation visuals
            if (y.CutsceneSpriteId == 30)
            {
                // Floating Rainbow Castle: majestic gentle levitation bob + sunlit drifting sky motes + slow cinematic zoom-in in SC100
                bobAmpY = 0.14f;
                bobFreq = 1.45f;
                if (isClearBlueSkySC100)
                {
                    SpawnCastleSkyMotes(go.transform);
                    if (_cameraRig != null && _skyZoomCoroutine == null)
                    {
                        _skyZoomCoroutine = StartCoroutine(RunSC100SlowZoomRoutine());
                    }
                }
            }
            else if (y.CutsceneSpriteId == 39)
            {
                // Foreground framing clouds: sculpted clear-sky white-to-azure remap (below Bloom threshold, zero milky wash)
                baseAlpha = isClearBlueSkySC100 ? 0.94f : 0.90f;
                Color tint = isClearBlueSkySC100
                    ? new Color(1.00f, 1.00f, 1.00f, baseAlpha)
                    : (isSkyStormSC102 ? new Color(0.68f, 0.78f, 0.96f, baseAlpha) : new Color(1f, 1f, 1f, baseAlpha));
                bb.SwitchToCutsceneSkyMaterial(
                    skyRemap: isClearBlueSkySC100 ? 0.95f : (isSkyStormSC102 ? 0.42f : 0.85f),
                    tint: tint,
                    glowIntensity: isClearBlueSkySC100 ? 0.92f : 0.90f,
                    edgeFeather: 0.08f,
                    pulseStrength: 0f,
                    renderQueueOffset: 20 + (y.NpcId % 4));
                driftX = (y.NpcId % 2 == 0) ? 0.24f : -0.20f;
                bobAmpY = 0.06f;
                bobFreq = 1.05f + (y.NpcId % 3) * 0.22f;
            }
            else if (y.CutsceneSpriteId == 41)
            {
                // Dramatic parting cumulus clouds: sculpted sunlit volume + crisp ease-in-out fade-out
                baseAlpha = isClearBlueSkySC100 ? 0.96f : 0.94f;
                Color tint = isClearBlueSkySC100
                    ? new Color(1.00f, 1.00f, 1.00f, baseAlpha)
                    : (isSkyStormSC102 ? new Color(0.62f, 0.74f, 0.94f, baseAlpha) : new Color(1f, 1f, 1f, baseAlpha));
                bb.SwitchToCutsceneSkyMaterial(
                    skyRemap: isClearBlueSkySC100 ? 0.95f : (isSkyStormSC102 ? 0.36f : 0.85f),
                    tint: tint,
                    glowIntensity: isClearBlueSkySC100 ? 0.92f : 0.88f,
                    edgeFeather: 0f,
                    pulseStrength: 0f,
                    renderQueueOffset: 30 + (y.NpcId % 8));
                fadeOutOnMove = true;
            }
            else if (y.CutsceneSpriteId == 31)
            {
                // Celestial Prismatic Rainbow Pillar: animated cascading light-rays + HDR jewel Bloom + rising star-sparkles!
                baseAlpha = 0.95f;
                bb.SwitchToCutsceneSkyMaterial(
                    skyRemap: 0f,
                    tint: new Color(1.00f, 1.00f, 1.00f, 0f),
                    glowIntensity: 1.44f,
                    edgeFeather: 0.04f,
                    pulseStrength: 0.12f,
                    renderQueueOffset: 10,
                    flowSpeed: 0.78f);
                bb.SetCutsceneVisualParams(0f, 0.02f, 1.44f);
                StartCoroutine(AnimateRainbowRevealRoutine(bb, worldPos, baseAlpha));
            }
            else if (y.CutsceneSpriteId == 43 && (isClearBlueSkySC100 || isSkyStormSC102))
            {
                // Winged Celestial Star-Fairy: HDR aquamarine-gold glow + comet ribbon trail + 4-point star sparkles!
                baseAlpha = 0.98f;
                bb.SwitchToCutsceneSkyMaterial(
                    skyRemap: 0f,
                    tint: new Color(1.00f, 1.00f, 1.00f, baseAlpha),
                    glowIntensity: 1.48f,
                    edgeFeather: 0f,
                    pulseStrength: 0.18f,
                    renderQueueOffset: 48);
                AttachFairyTrailParticles(go.transform, isClearBlueSkySC100);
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
            if (dyn.ActivePath != null) StopCoroutine(dyn.ActivePath);
            if (dyn.Root != null) Destroy(dyn.Root);
            _dynamicSprites.Remove(npcId);
            return true;
        }

        public void MoveActor(int actorId, int tx, int ty, int dir)
        {
            if (_map == null) return;
            if (actorId == 0)
            {
                if (_player != null)
                {
                    _player.TeleportCutsceneTile(tx, ty, dir);
                    if (_state != null)
                    {
                        _state.PlayerX = tx;
                        _state.PlayerY = ty;
                        _state.PlayerDir = dir;
                    }
                    _cameraRig?.SnapToTarget();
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
                        // Original af.java waits (16 / j) frames per unit: 1*1*1 parting clouds stagger smoothly in 2 waves.
                        float waitSec = actor.IsStatic1x1
                            ? Mathf.Clamp(st.Arg * 0.14f, 0.08f, 1.8f)
                            : Mathf.Clamp(st.Arg * 0.06f, 0.05f, 1.5f);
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

                        if (actor.Billboard != null) actor.Billboard.IsWalking = true;
                        Vector3 startPos = actor.Root.transform.position;
                        Vector3 endPos = TileToWorldFloat(toTile.x, toTile.y, _map.Height, yPos) + new Vector3(0f, 0f, actor.ZLayerBias);
                        float dur = isBlocking
                            ? Mathf.Clamp(tileDist / Mathf.Max(1.8f, tilesPerSec), 0.12f, 3.2f)
                            : Mathf.Clamp(tileDist / Mathf.Max(0.8f, tilesPerSec), 0.12f, 22f);

                        float t = 0f;
                        while (t < dur && !(isBlocking && _fastForwardRequested))
                        {
                            float u = Mathf.Clamp01(t / dur);
                            float moveT = actor.FadeOutOnMove ? (u * u * (3f - 2f * u)) : u;
                            Vector3 nextPos = Vector3.Lerp(startPos, endPos, moveT);
                            actor.Root.transform.position = nextPos;
                            actor.BasePos = nextPos;
                            if (actor.FadeOutOnMove && actor.Billboard != null)
                            {
                                // Smoothly dissolve parting cumulus clouds outward so the upper azure sky clears cleanly before the rainbow descends
                                float fadeU = Mathf.Clamp01((u - 0.02f) / 0.24f);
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

        private IEnumerator RunSC100SlowZoomRoutine()
        {
            if (_cameraRig == null) yield break;
            float startDist = 25.0f;
            float endDist = 20.0f;
            float dur = 6.2f;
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

        private IEnumerator AnimateRainbowRevealRoutine(HD2DBillboardSprite bb, Vector3 rainbowWorldPos, float targetAlpha)
        {
            if (bb == null) yield break;
            SpawnRainbowSparkleBurst(rainbowWorldPos);

            float dur = 1.15f;
            float t = 0f;
            while (t < dur && bb != null)
            {
                float u = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                float alpha = targetAlpha * Mathf.Clamp01(u * 1.45f);
                float glow = Mathf.Lerp(1.75f, 1.38f, ease);
                bb.SetCutsceneVisualParams(alpha, ease, glow);
                t += Time.deltaTime;
                yield return null;
            }
            if (bb != null) bb.SetCutsceneVisualParams(targetAlpha, 1f, 1.38f);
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

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.95f, 0.98f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureSoftAdditiveParticleRenderer(go);
        }

        private void SpawnRainbowSparkleBurst(Vector3 centerPos)
        {
            if (_dynamicParent == null) return;

            // 1) Continuous prismatic 4-point star sparkles rising through the Rainbow Pillar
            var go = new GameObject("SC100_RainbowSparkles");
            go.transform.SetParent(_dynamicParent, false);
            go.transform.position = centerPos + new Vector3(0f, 1.6f, -0.35f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            main.maxParticles = 96;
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
            emission.rateOverTime = 38f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4.8f, 3.6f, 2.6f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            vel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.98f, 0.92f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1.0f, 0.22f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ConfigureSoftAdditiveParticleRenderer(go);

            // 2) One-shot golden-white Spire Crown starlight burst right when Rainbow lands!
            var burstGo = new GameObject("SC100_SpireCrownBurst");
            burstGo.transform.SetParent(_dynamicParent, false);
            burstGo.transform.position = centerPos + new Vector3(0f, 2.4f, -0.55f);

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

            ConfigureSoftAdditiveParticleRenderer(burstGo);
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
            tr.sharedMaterial = GetSharedCutsceneRibbonMaterial();

            // 2) Crisp 4-point celestial star-dust particles fluttering behind the Fairy!
            var go = new GameObject("SC100_FairyTrail");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.42f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.58f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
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

            ConfigureSoftAdditiveParticleRenderer(go);
        }

        private static Material _sharedCutsceneSparkleMat;
        private static Material _sharedCutsceneRibbonMat;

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
    }
}
