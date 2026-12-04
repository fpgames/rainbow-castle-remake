using System;
using System.Collections.Generic;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.Playtest;
using RainbowEngine.Core.Scripting;
using UnityEngine;

namespace RainbowEngine.Unity.HD2D
{
    public sealed class PlaytestActionStatus
    {
        public bool Ok = true;
        public string Code = "ready";
        public string Message = "Ready";
        public string InterruptedBy = "";
        public int StepsWalked;
        public float ElapsedSec;
    }

    public sealed class PlaytestDialogueRecord
    {
        public int SceneId;
        public string Speaker;
        public string Text;
    }

    /// <summary>
    /// Authentic PlayMode AI Playtester Agent attached to HD2DVerticalSliceBootstrap.
    /// Drives HD2DPlayerController through REAL collision movement (ExternalMoveInput + ExternalSprintHeld)
    /// along GridPathfinder A* waypoints, detects real doorway/collision softlocks, and tracks
    /// dialogue history + Unity Console errors/warnings for Jev System One playtest runs.
    /// </summary>
    public sealed class HD2DPlaytestAgent : MonoBehaviour
    {
        private HD2DVerticalSliceBootstrap _bootstrap;
        private List<GridPoint> _activePath;
        private int _waypointIndex;
        private int _interactNpcIdOnArrival = -1;
        private int _originSceneId;
        private Vector3 _lastProgressPos;
        private float _stuckTimer;
        private float _moveElapsed;
        private int _stepsWalked;
        private bool _sprintWhileWalking = true;

        private const float WaypointReachDist = 0.20f;
        private const float StuckTimeoutSec = 2.0f;
        private const float MaxWalkTimeoutSec = 28.0f;

        private readonly List<PlaytestDialogueRecord> _recentDialogues = new List<PlaytestDialogueRecord>(16);
        private string _lastRecordedDialogueKey = "";

        private int _consoleErrorCount;
        private int _consoleWarningCount;
        private readonly List<string> _recentConsoleErrors = new List<string>(16);

        public bool IsDrivingMovement => _activePath != null;
        public Vector2 CurrentMoveInput { get; private set; }
        public bool CurrentSprintHeld => IsDrivingMovement && _sprintWhileWalking;
        public PlaytestActionStatus LastAction { get; private set; } = new PlaytestActionStatus();
        public IReadOnlyList<PlaytestDialogueRecord> RecentDialogues => _recentDialogues;
        public int ConsoleErrorCount => _consoleErrorCount;
        public int ConsoleWarningCount => _consoleWarningCount;
        public IReadOnlyList<string> RecentConsoleErrors => _recentConsoleErrors;

        public void Bind(HD2DVerticalSliceBootstrap bootstrap)
        {
            _bootstrap = bootstrap;
        }

        private void OnEnable()
        {
            Application.logMessageReceived += HandleUnityLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= HandleUnityLog;
        }

        private void HandleUnityLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _consoleErrorCount++;
                if (_recentConsoleErrors.Count >= 12) _recentConsoleErrors.RemoveAt(0);
                _recentConsoleErrors.Add($"[{type}] {condition}");
            }
            else if (type == LogType.Warning)
            {
                _consoleWarningCount++;
            }
        }

        public void ResetTelemetry()
        {
            CancelMovement("reset", "Playtest reset");
            _recentDialogues.Clear();
            _lastRecordedDialogueKey = "";
            _consoleErrorCount = 0;
            _consoleWarningCount = 0;
            _recentConsoleErrors.Clear();
            LastAction = new PlaytestActionStatus { Ok = true, Code = "reset", Message = "Telemetry reset" };
        }

        public void ClearConsoleCounters()
        {
            _consoleErrorCount = 0;
            _consoleWarningCount = 0;
            _recentConsoleErrors.Clear();
        }

        public void RecordDialogue(int sceneId, string speaker, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            string clean = text.Trim();
            string key = $"{sceneId}|{speaker}|{clean}";
            if (key == _lastRecordedDialogueKey) return;
            _lastRecordedDialogueKey = key;

            if (_recentDialogues.Count >= 12) _recentDialogues.RemoveAt(0);
            _recentDialogues.Add(new PlaytestDialogueRecord
            {
                SceneId = sceneId,
                Speaker = speaker ?? "",
                Text = clean
            });
        }

        public void SetActionStatus(bool ok, string code, string message, string interruptedBy = "", int steps = 0)
        {
            LastAction = new PlaytestActionStatus
            {
                Ok = ok,
                Code = code,
                Message = message,
                InterruptedBy = interruptedBy,
                StepsWalked = steps,
                ElapsedSec = _moveElapsed
            };
        }

        public void CancelMovement(string code = "cancelled", string message = "Movement cancelled", string interruptedBy = "")
        {
            _activePath = null;
            _waypointIndex = 0;
            _interactNpcIdOnArrival = -1;
            CurrentMoveInput = Vector2.zero;
            if (!string.IsNullOrEmpty(code))
                SetActionStatus(string.IsNullOrEmpty(interruptedBy) || interruptedBy == "battle" || interruptedBy == "scene_change" || interruptedBy == "dialogue", code, message, interruptedBy, _stepsWalked);
        }

        public bool StartWalkToTile(int targetX, int targetY, int interactNpcId = -1, bool sprint = true)
        {
            if (_bootstrap == null || _bootstrap.PlayerController == null || _bootstrap.CurrentMap == null)
            {
                SetActionStatus(false, "not_ready", "PlayMode bootstrap or map not ready");
                return false;
            }
            if (_bootstrap.CurrentUi != null && _bootstrap.CurrentUi.IsAnyBlockingModalOpen)
            {
                SetActionStatus(false, "modal_open", "Cannot walk while a blocking UI modal is open");
                return false;
            }
            if (_bootstrap.BattlePresenter != null && _bootstrap.BattlePresenter.IsBattleActive)
            {
                SetActionStatus(false, "in_battle", "Cannot walk while in battle");
                return false;
            }

            var pc = _bootstrap.PlayerController;
            var map = _bootstrap.CurrentMap;
            var scene = _bootstrap.CurrentScene;
            var hidden = GetCurrentHiddenNpcIds();
            var blocked = GridPathfinder.BuildBlockedNpcSet(scene, hidden);

            var start = new GridPoint(pc.CurrentTile.x, pc.CurrentTile.y);
            GridPathResult res;
            if (interactNpcId > 0)
            {
                res = GridPathfinder.FindPathAdjacentTo(map, blocked, start, new GridPoint(targetX, targetY));
            }
            else
            {
                res = GridPathfinder.FindPath(map, blocked, start, new GridPoint(targetX, targetY));
            }

            if (!res.Reachable || res.Path == null || res.Path.Count == 0)
            {
                SetActionStatus(false, "unreachable", $"No collision-free A* path from ({start.X},{start.Y}) to ({targetX},{targetY})");
                return false;
            }

            _originSceneId = _bootstrap.SceneId;
            _activePath = res.Path;
            _waypointIndex = res.Path.Count > 1 ? 1 : 0;
            _interactNpcIdOnArrival = interactNpcId;
            _sprintWhileWalking = sprint;
            _lastProgressPos = pc.transform.position;
            _stuckTimer = 0f;
            _moveElapsed = 0f;
            _stepsWalked = 0;

            SetActionStatus(true, "walking", $"Walking A* path ({res.Steps} steps) toward ({targetX},{targetY})");

            // Already adjacent / at target tile!
            if (res.Path.Count <= 1)
            {
                FinishArrival();
            }
            return true;
        }

        public bool StartWalkToTriggerZone(int triggerIndex, bool sprint = true)
        {
            if (_bootstrap?.CurrentScene?.TriggerZones == null ||
                triggerIndex < 0 || triggerIndex >= _bootstrap.CurrentScene.TriggerZones.Count)
            {
                SetActionStatus(false, "invalid_trigger", $"Invalid trigger zone index {triggerIndex}");
                return false;
            }

            var tz = _bootstrap.CurrentScene.TriggerZones[triggerIndex];
            if (tz.Coords == null || tz.Coords.Count == 0)
            {
                SetActionStatus(false, "empty_trigger", $"Trigger zone {triggerIndex} has no coords");
                return false;
            }

            var pc = _bootstrap.PlayerController;
            var map = _bootstrap.CurrentMap;
            var blocked = GridPathfinder.BuildBlockedNpcSet(_bootstrap.CurrentScene, GetCurrentHiddenNpcIds());
            var start = new GridPoint(pc.CurrentTile.x, pc.CurrentTile.y);
            var goals = new List<GridPoint>(tz.Coords.Count);
            foreach (var c in tz.Coords) goals.Add(new GridPoint(c.X, c.Y));

            var res = GridPathfinder.FindPathToAny(map, blocked, start, goals);
            if (!res.Reachable || res.Path == null || res.Path.Count == 0)
            {
                SetActionStatus(false, "unreachable", $"Trigger zone #{triggerIndex} is unreachable from ({start.X},{start.Y})");
                return false;
            }

            var pathList = res.Path;
            // If player is already standing ON the portal/trigger tile (e.g. just spawned or loaded save on stairs),
            // step 1 tile off and step back onto it so OnTileEntered fires authentically!
            if (pathList.Count <= 1)
            {
                int[] dx = { 1, -1, 0, 0 };
                int[] dy = { 0, 0, 1, -1 };
                for (int k = 0; k < 4; k++)
                {
                    var adj = new GridPoint(start.X + dx[k], start.Y + dy[k]);
                    if (map.IsWalkable(adj.X, adj.Y) && !blocked.Contains(adj))
                    {
                        pathList = new List<GridPoint> { start, adj, start };
                        break;
                    }
                }
            }

            _originSceneId = _bootstrap.SceneId;
            _activePath = pathList;
            _waypointIndex = pathList.Count > 1 ? 1 : 0;
            _interactNpcIdOnArrival = -1;
            _sprintWhileWalking = sprint;
            _lastProgressPos = pc.transform.position;
            _stuckTimer = 0f;
            _moveElapsed = 0f;
            _stepsWalked = 0;

            SetActionStatus(true, "walking", $"Walking A* path ({pathList.Count - 1} steps) to trigger #{triggerIndex} at ({res.GoalTile.X},{res.GoalTile.Y})");
            if (pathList.Count <= 1)
            {
                FinishArrival();
            }
            return true;
        }

        private HashSet<int> GetCurrentHiddenNpcIds()
        {
            var set = new HashSet<int>();
            var st = _bootstrap?.CurrentState;
            if (st?.HiddenNpcsByScene != null && st.HiddenNpcsByScene.TryGetValue(_bootstrap.SceneId, out var ids) && ids != null)
            {
                foreach (int id in ids) set.Add(id);
            }
            return set;
        }

        private void Update()
        {
            if (!Application.isPlaying || _bootstrap == null) return;

            // Continuously record active dialogue / black narration text for player memory
            var ui = _bootstrap.CurrentUi;
            if (ui != null && ui.IsDialogueVisible)
            {
                if (ui.BlackNarrationOverlay != null && ui.BlackNarrationOverlay.IsVisible && _bootstrap.CurrentYield != null)
                {
                    RecordDialogue(_bootstrap.SceneId, "旁白", ui.BlackNarrationOverlay.CleanedText);
                }
                else
                {
                    RecordDialogue(_bootstrap.SceneId, ui.CurrentDialogueSpeaker, ui.CurrentDialogueText);
                }
            }

            if (_activePath == null)
            {
                CurrentMoveInput = Vector2.zero;
                return;
            }

            // Interrupt checks: battle started, scene transitioned, or blocking modal/dialogue popped up
            if (_bootstrap.BattlePresenter != null && _bootstrap.BattlePresenter.IsBattleActive)
            {
                CancelMovement("interrupted", "Walk interrupted by battle encounter", "battle");
                return;
            }
            if (_bootstrap.SceneId != _originSceneId)
            {
                CancelMovement("arrived_scene_change", $"Transitioned to scene SC{_bootstrap.SceneId}", "scene_change");
                return;
            }
            if (ui != null && ui.IsAnyBlockingModalOpen)
            {
                CancelMovement("interrupted", "Walk interrupted by dialogue/modal trigger", "dialogue");
                return;
            }

            var pc = _bootstrap.PlayerController;
            var map = _bootstrap.CurrentMap;
            if (pc == null || map == null)
            {
                CancelMovement("error", "Missing player controller or map", "error");
                return;
            }

            _moveElapsed += Time.deltaTime;
            if (_moveElapsed > MaxWalkTimeoutSec)
            {
                CancelMovement("timeout", $"Walk exceeded {MaxWalkTimeoutSec:F0}s at tile ({pc.CurrentTile.x},{pc.CurrentTile.y})", "walk_timeout");
                return;
            }

            // Advance waypoint(s) already reached
            while (_waypointIndex < _activePath.Count)
            {
                var wp = _activePath[_waypointIndex];
                Vector3 wpWorld = HD2DMapBuilder.TileToWorld(wp.X, wp.Y, map.Height, 0.01f);
                Vector3 delta = wpWorld - pc.transform.position;
                delta.y = 0f;
                if (delta.magnitude <= WaypointReachDist || (pc.CurrentTile.x == wp.X && pc.CurrentTile.y == wp.Y && delta.magnitude <= 0.36f))
                {
                    _waypointIndex++;
                    _stepsWalked++;
                    _stuckTimer = 0f;
                    _lastProgressPos = pc.transform.position;
                }
                else
                {
                    break;
                }
            }

            if (_waypointIndex >= _activePath.Count)
            {
                FinishArrival();
                return;
            }

            // Feed real cardinal input toward next waypoint
            var nextWp = _activePath[_waypointIndex];
            Vector3 targetPos = HD2DMapBuilder.TileToWorld(nextWp.X, nextWp.Y, map.Height, 0.01f);
            Vector3 diff = targetPos - pc.transform.position;
            diff.y = 0f;

            // Choose dominant cardinal axis (matching HD2DPlayerController's 4-way movement)
            if (Mathf.Abs(diff.x) >= Mathf.Abs(diff.z))
                CurrentMoveInput = new Vector2(Mathf.Sign(diff.x), 0f);
            else
                CurrentMoveInput = new Vector2(0f, Mathf.Sign(diff.z));

            // Real softlock / stuck detection
            if ((pc.transform.position - _lastProgressPos).sqrMagnitude > 0.015f)
            {
                _lastProgressPos = pc.transform.position;
                _stuckTimer = 0f;
            }
            else
            {
                _stuckTimer += Time.deltaTime;
                if (_stuckTimer >= StuckTimeoutSec)
                {
                    CancelMovement(
                        "stuck",
                        $"Player stuck on collision at tile ({pc.CurrentTile.x},{pc.CurrentTile.y}) heading toward ({nextWp.X},{nextWp.Y})",
                        "stuck_timeout");
                }
            }
        }

        private void FinishArrival()
        {
            int npcId = _interactNpcIdOnArrival;
            _activePath = null;
            _waypointIndex = 0;
            _interactNpcIdOnArrival = -1;
            CurrentMoveInput = Vector2.zero;

            if (npcId > 0 && _bootstrap?.CurrentScene?.Npcs != null && _bootstrap.PlayerController != null)
            {
                var npc = _bootstrap.CurrentScene.Npcs.Find(n => n.Id == npcId);
                if (npc != null)
                {
                    // Face toward NPC and trigger authentic interact!
                    Vector3 npcWorld = HD2DMapBuilder.TileToWorld(npc.X, npc.Y, _bootstrap.CurrentMap.Height, 0.01f);
                    Vector3 diff = npcWorld - _bootstrap.PlayerController.transform.position;
                    diff.y = 0f;
                    if (diff.magnitude <= _bootstrap.PlayerController.InteractRadius + 0.35f)
                    {
                        _bootstrap.TriggerNpcInteractFromPlaytest(npc);
                        SetActionStatus(true, "arrived_and_interacted", $"Walked to and interacted with NPC #{npc.Id} ({npc.Name})", "", _stepsWalked);
                        return;
                    }
                    SetActionStatus(false, "interact_too_far", $"Arrived at ({_bootstrap.PlayerController.CurrentTile.x},{_bootstrap.PlayerController.CurrentTile.y}) but NPC #{npc.Id} is out of interact radius ({diff.magnitude:F2})", "out_of_range", _stepsWalked);
                    return;
                }
            }

            SetActionStatus(true, "arrived", $"Arrived at tile ({_bootstrap.PlayerController.CurrentTile.x},{_bootstrap.PlayerController.CurrentTile.y})", "", _stepsWalked);
        }
    }
}
