using System;
using System.Collections.Generic;
using RainbowEngine.Core.Models;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Modern 2026 HD-2D 4-Way Cardinal Movement Controller (authentic RC1 4-direction feel + modern instant-turn responsiveness):
    /// - Pure 4-direction cardinal walking (Up / Down / Left / Right — no diagonal walking, matching original RC1 & 4-dir sprites)
    /// - Last-Key-Pressed priority stack: holding W then pressing D turns Right instantaneously; releasing D snaps straight back to W
    /// - Continuous smooth movement with doorway corner-assist (no grid-step lock, zero wall snagging)
    /// - Hold Shift / Touch Sprint for 1.55x run speed + faster sprite stride
    /// - Modern proximity NPC interaction detection (nearest talkable NPC within InteractRadius)
    /// </summary>
    public sealed class HD2DPlayerController : MonoBehaviour
    {
        public HD2DBillboardSprite Billboard;
        public float WalkSpeed = 5.0f;
        public float SprintMultiplier = 1.55f;
        public float ColliderHalfSize = 0.28f;
        public float InteractRadius = 1.75f;

        public bool InputLocked;
        public bool CutsceneControlled;
        public Vector2 ExternalMoveInput;
        public bool ExternalSprintHeld;

        public Vector2Int CurrentTile { get; private set; }
        public int FacingDir { get; private set; } = 2; // 0=Up, 1=Right, 2=Down, 3=Left
        public bool IsSprinting { get; private set; }
        public NpcDef NearestInteractableNpc { get; private set; }
        public Vector3 NearestInteractableWorldPos { get; private set; }

        public event Action<NpcDef> OnNpcInteractRequested;
        public event Action OnAdvanceDialogueRequested;
        public event Action<Vector2Int> OnTileEntered;

        private MapDef _map;
        private SceneDef _scene;
        private readonly HashSet<int> _hiddenNpcIds = new HashSet<int>();
        private readonly Dictionary<int, Vector2Int> _runtimeNpcTileOverrides = new Dictionary<int, Vector2Int>();
        private readonly List<int> _heldDirStack = new List<int>(4);
        private Vector2 _facingVec = Vector2.down;

        public void BindScene(SceneDef scene, MapDef map, int startX, int startY, int dir = 2)
        {
            _scene = scene;
            _map = map;
            _hiddenNpcIds.Clear();
            _runtimeNpcTileOverrides.Clear();
            _heldDirStack.Clear();
            FacingDir = dir;
            _facingVec = DirToVec2(dir);
            CurrentTile = new Vector2Int(startX, startY);
            transform.position = HD2DMapBuilder.TileToWorld(startX, startY, map.Height, 0.01f);
            NearestInteractableNpc = null;
            if (Billboard != null)
            {
                Billboard.IsWalking = false;
                Billboard.SetDirection(dir);
            }
        }

        public void MarkNpcHidden(int npcId) => _hiddenNpcIds.Add(npcId);

        public void SetNpcRuntimeTile(int npcId, int tx, int ty)
        {
            _runtimeNpcTileOverrides[npcId] = new Vector2Int(tx, ty);
        }

        private Vector2Int GetNpcTile(NpcDef npc)
        {
            return _runtimeNpcTileOverrides.TryGetValue(npc.Id, out var pos) ? pos : new Vector2Int(npc.X, npc.Y);
        }

        public void SetHiddenNpcs(IEnumerable<int> npcIds)
        {
            _hiddenNpcIds.Clear();
            if (npcIds == null) return;
            foreach (int id in npcIds) _hiddenNpcIds.Add(id);
        }

        public void SnapToTile(int tx, int ty)
        {
            if (_map == null || !_map.IsWalkable(tx, ty)) return;
            CurrentTile = new Vector2Int(tx, ty);
            transform.position = HD2DMapBuilder.TileToWorld(tx, ty, _map.Height, 0.01f);
            if (Billboard != null) Billboard.IsWalking = false;
        }

        public void TeleportCutsceneTile(int tx, int ty, int dir = -1)
        {
            if (_map == null) return;
            CurrentTile = new Vector2Int(tx, ty);
            transform.position = HD2DMapBuilder.TileToWorld(tx, ty, _map.Height, 0.01f);
            if (dir >= 0)
            {
                FacingDir = dir;
                _facingVec = DirToVec2(dir);
            }
            if (Billboard != null)
            {
                Billboard.IsWalking = false;
                if (dir >= 0) Billboard.SetDirection(dir);
            }
        }

        public void SetCutsceneDirection(int dir)
        {
            FacingDir = dir;
            _facingVec = DirToVec2(dir);
            if (Billboard != null) Billboard.SetDirection(dir);
        }

        public void SetVisualSprite(int spriteId)
        {
            if (Billboard == null || spriteId <= 0) return;
            if (Billboard.SpriteId == spriteId) return;
            Billboard.Initialize(spriteId, FacingDir);
        }

        public void SetVisible(bool visible)
        {
            if (Billboard == null) return;
            var mr = Billboard.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = visible;
        }

        public void StepBackwardOneTile()
        {
            if (_map == null) return;
            int backDir = (FacingDir + 2) % 4;
            int dx = backDir == 1 ? 1 : (backDir == 3 ? -1 : 0);
            int dy = backDir == 2 ? 1 : (backDir == 0 ? -1 : 0);
            int nx = CurrentTile.x + dx;
            int ny = CurrentTile.y + dy;
            if (_map.IsWalkable(nx, ny))
            {
                CurrentTile = new Vector2Int(nx, ny);
                transform.position = HD2DMapBuilder.TileToWorld(nx, ny, _map.Height, 0.01f);
            }
            if (Billboard != null)
            {
                Billboard.IsWalking = false;
                Billboard.SetDirection(backDir);
            }
        }

        public void TriggerInteractButton()
        {
            if (InputLocked)
            {
                OnAdvanceDialogueRequested?.Invoke();
                return;
            }
            if (NearestInteractableNpc != null)
            {
                OnNpcInteractRequested?.Invoke(NearestInteractableNpc);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || _map == null) return;
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            bool interactPressed =
                (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) ||
                (pad != null && pad.buttonSouth.wasPressedThisFrame);

            if (interactPressed)
            {
                TriggerInteractButton();
                return;
            }

            if (InputLocked)
            {
                _heldDirStack.Clear();
                IsSprinting = false;
                if (Billboard != null && !CutsceneControlled) Billboard.IsWalking = false;
                return;
            }

            // Pure 4-direction cardinal input with Last-Key-Pressed priority (instant turn, zero diagonal walking)
            int activeDir = -1;
            float throttle = 1f;

            if (kb != null)
            {
                SyncHeldKey(0, kb.wKey.isPressed || kb.upArrowKey.isPressed);
                SyncHeldKey(1, kb.dKey.isPressed || kb.rightArrowKey.isPressed);
                SyncHeldKey(2, kb.sKey.isPressed || kb.downArrowKey.isPressed);
                SyncHeldKey(3, kb.aKey.isPressed || kb.leftArrowKey.isPressed);
                if (_heldDirStack.Count > 0)
                {
                    activeDir = _heldDirStack[_heldDirStack.Count - 1];
                    throttle = 1f;
                }
            }

            // Gamepad left stick / D-pad or On-Screen Virtual Joystick -> quantized to dominant cardinal 4-way axis
            if (activeDir < 0)
            {
                Vector2 analog = ExternalMoveInput;
                if (pad != null)
                {
                    Vector2 dpad = pad.dpad.ReadValue();
                    Vector2 stick = pad.leftStick.ReadValue();
                    if (dpad.sqrMagnitude > 0.04f) analog = dpad;
                    else if (stick.sqrMagnitude > 0.04f) analog = stick;
                }
                float mag = analog.magnitude;
                if (mag > 0.14f)
                {
                    activeDir = Vec2ToCardinalDir(analog);
                    throttle = Mathf.Clamp01(mag);
                }
            }

            bool sprintKey = (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
                || (pad != null && pad.buttonEast.isPressed)
                || ExternalSprintHeld;

            if (activeDir >= 0)
            {
                IsSprinting = sprintKey;
                FacingDir = activeDir;
                _facingVec = DirToVec2(activeDir);
                if (Billboard != null)
                {
                    Billboard.SetDirection(FacingDir);
                    Billboard.WalkFrameRate = IsSprinting ? 9.5f : 6.2f;
                }

                float speed = WalkSpeed * throttle * (IsSprinting ? SprintMultiplier : 1f);
                bool movingX = (activeDir == 1 || activeDir == 3);
                float axisStep = (movingX ? _facingVec.x : _facingVec.y) * (speed * Time.deltaTime);

                Vector3 pos = transform.position;
                Vector3 nextPos = movingX
                    ? new Vector3(pos.x + axisStep, pos.y, pos.z)
                    : new Vector3(pos.x, pos.y, pos.z + axisStep);

                if (IsBoxWalkable(nextPos))
                {
                    pos = nextPos;
                }
                else
                {
                    // Gentle doorway corner-assist so 1-tile corridors never snag when slightly off-center
                    pos = TryAxisNudge(pos, movingX, axisStep);
                }

                bool moved = (pos - transform.position).sqrMagnitude > 0.000001f;
                transform.position = pos;
                if (Billboard != null) Billboard.IsWalking = moved;

                Vector2Int newTile = HD2DMapBuilder.WorldToTile(pos, _map.Height);
                if (newTile != CurrentTile)
                {
                    CurrentTile = newTile;
                    OnTileEntered?.Invoke(CurrentTile);
                }
            }
            else
            {
                IsSprinting = false;
                if (Billboard != null) Billboard.IsWalking = false;
            }

            UpdateNearestInteractableNpc();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            HD2DPropBillboard.ResolveOverlapWith(transform.position);
        }

        private void SyncHeldKey(int dir, bool isHeld)
        {
            if (isHeld)
            {
                if (!_heldDirStack.Contains(dir)) _heldDirStack.Add(dir);
            }
            else
            {
                _heldDirStack.Remove(dir);
            }
        }

        private Vector3 TryAxisNudge(Vector3 pos, bool movingX, float deltaAxis)
        {
            if (Mathf.Abs(deltaAxis) < 0.0001f) return pos;
            // Subtle corner-assist when approaching a 1-tile doorway slightly off-center
            float nudge = Mathf.Abs(deltaAxis) * 0.85f;
            float probeForward = Mathf.Sign(deltaAxis) * (ColliderHalfSize + 0.14f);
            float margin = 0.42f;

            Vector3 fwd = movingX ? new Vector3(probeForward, 0f, 0f) : new Vector3(0f, 0f, probeForward);
            Vector3 perp = movingX ? Vector3.forward : Vector3.right;

            bool openPos = IsBoxWalkable(pos + perp * margin + fwd);
            bool openNeg = IsBoxWalkable(pos - perp * margin + fwd);

            if (openPos && !openNeg)
            {
                var p = pos + perp * nudge;
                if (IsBoxWalkable(p)) return p;
            }
            else if (openNeg && !openPos)
            {
                var p = pos - perp * nudge;
                if (IsBoxWalkable(p)) return p;
            }
            return pos;
        }

        private void UpdateNearestInteractableNpc()
        {
            NearestInteractableNpc = null;
            if (_scene?.Npcs == null) return;

            Vector3 heroPos = transform.position;
            float bestScore = float.MaxValue;

            for (int i = 0; i < _scene.Npcs.Count; i++)
            {
                var npc = _scene.Npcs[i];
                if (npc.SpriteId <= 0 || _hiddenNpcIds.Contains(npc.Id)) continue;
                if (npc.InteractCommands == null || npc.InteractCommands.Count == 0) continue;

                var npcTile = GetNpcTile(npc);
                Vector3 npcWorld = HD2DMapBuilder.TileToWorld(npcTile.x, npcTile.y, _map.Height, 0.01f);
                Vector3 diff = npcWorld - heroPos;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist > InteractRadius) continue;

                // Prefer NPCs in front of where the hero is facing
                Vector2 dirToNpc = dist > 0.01f ? new Vector2(diff.x, diff.z) / dist : _facingVec;
                float dot = Vector2.Dot(dirToNpc, _facingVec);
                float score = dist - dot * 0.45f;

                if (score < bestScore)
                {
                    bestScore = score;
                    NearestInteractableNpc = npc;
                    NearestInteractableWorldPos = npcWorld;
                }
            }
        }

        private bool IsBoxWalkable(Vector3 worldPos)
        {
            float r = ColliderHalfSize;
            return IsPointTileWalkable(worldPos.x - r, worldPos.z - r)
                && IsPointTileWalkable(worldPos.x + r, worldPos.z - r)
                && IsPointTileWalkable(worldPos.x - r, worldPos.z + r)
                && IsPointTileWalkable(worldPos.x + r, worldPos.z + r);
        }

        private bool IsPointTileWalkable(float wx, float wz)
        {
            int tx = Mathf.FloorToInt(wx);
            int ty = (_map.Height - 1) - Mathf.FloorToInt(wz);
            if (!_map.IsWalkable(tx, ty)) return false;

            if (_scene != null && _scene.Npcs != null)
            {
                for (int i = 0; i < _scene.Npcs.Count; i++)
                {
                    var n = _scene.Npcs[i];
                    if (n.SpriteId <= 0 || _hiddenNpcIds.Contains(n.Id)) continue;
                    var nt = GetNpcTile(n);
                    if (nt.x == tx && nt.y == ty)
                        return false;
                }
            }
            return true;
        }

        private static int Vec2ToCardinalDir(Vector2 v)
        {
            if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) return v.x >= 0f ? 1 : 3;
            return v.y >= 0f ? 0 : 2;
        }

        private static Vector2 DirToVec2(int dir)
        {
            switch (dir)
            {
                case 0: return Vector2.up;
                case 1: return Vector2.right;
                case 2: return Vector2.down;
                case 3: return Vector2.left;
                default: return Vector2.down;
            }
        }
    }
}
