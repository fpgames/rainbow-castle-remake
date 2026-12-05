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
            public GameObject Root;
            public HD2DBillboardSprite Billboard;
            public Vector2 TilePos;
            public int Dir;
            public bool IsDynamic;
            public bool IsStatic1x1;
            public float ZLayerBias;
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
            go.transform.position = HD2DMapBuilder.TileToWorld(y.TargetX, y.TargetY, _map.Height, yLayer) + new Vector3(0f, 0f, zBias);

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

            var actorRef = new CutsceneActorRef
            {
                Id = storeKey,
                Root = go,
                Billboard = bb,
                TilePos = new Vector2(y.TargetX, y.TargetY),
                Dir = y.TargetDir,
                IsDynamic = true,
                IsStatic1x1 = isStatic1x1,
                ZLayerBias = zBias,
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
                            actor.Root.transform.position = Vector3.Lerp(startPos, endPos, u);
                            t += Time.deltaTime;
                            yield return null;
                        }

                        actor.Root.transform.position = endPos;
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
