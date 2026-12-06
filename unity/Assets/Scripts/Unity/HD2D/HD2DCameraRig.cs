using Harken.Unity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Classic 16:9 Landscape HD-2D Overhead-Tilted Camera (DQ3 HD-2D / Octopath framing).
    /// Wider playable visibility (~24x14 tiles) + Mouse Wheel Zoom + [V] Tactical Overview toggle.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public sealed class HD2DCameraRig : MonoBehaviour
    {
        public Transform Target;
        public float PitchDegrees = 52f;
        public float BaseDistance = 23.5f;
        public float MinDistance = 14f;
        public float MaxDistance = 38f;
        public float BaseFov = 34f;
        public float FollowSmoothTime = 0.14f;
        public Vector3 LookOffset = new Vector3(0f, 0.5f, 0.2f);

        private Camera _cam;
        private Vector3 _velocity;
        private bool _overviewMode;
        private float _prevPinchDist = -1f;
        private int _mapWidth;
        private int _mapHeight;
        private Transform _cutsceneTarget;
        private Vector3? _cutsceneLookOverride;
        private float? _cutsceneDistanceOverride;
        private float? _cutscenePitchOverride;
        private bool _cutsceneUnclamped;
        private float _cutsceneExtraEdgeMargin;
        private float _shakeAmplitude;
        private float _shakeDuration;
        private float _shakeElapsed;

        public bool IsOverviewMode => _overviewMode;

        public void SetCutsceneTarget(Transform target)
        {
            _cutsceneTarget = target;
            _cutsceneLookOverride = null;
        }

        public void SetCutsceneLookOverride(Vector3? worldLookPoint, bool snap = false)
        {
            _cutsceneLookOverride = worldLookPoint;
            if (worldLookPoint.HasValue) _cutsceneTarget = null;
            if (snap) SnapToTarget();
        }

        public void SetCutsceneDistanceOverride(float? distance, bool snap = false)
        {
            _cutsceneDistanceOverride = distance.HasValue
                ? Mathf.Clamp(distance.Value, MinDistance, MaxDistance)
                : (float?)null;
            if (snap) SnapToTarget();
        }

        public void SetCutscenePitchOverride(float? pitchDegrees, bool snap = false)
        {
            _cutscenePitchOverride = pitchDegrees.HasValue
                ? Mathf.Clamp(pitchDegrees.Value, 18f, 75f)
                : (float?)null;
            if (snap) SnapToTarget();
        }

        public void SetCutsceneUnclamped(bool unclamped, bool snap = false)
        {
            _cutsceneUnclamped = unclamped;
            if (snap) SnapToTarget();
        }

        public void SetCutsceneExtraEdgeMargin(float extraMargin, bool snap = false)
        {
            _cutsceneExtraEdgeMargin = Mathf.Max(0f, extraMargin);
            if (snap) SnapToTarget();
        }

        public void TriggerCutsceneShake(float amplitude, float duration)
        {
            _shakeAmplitude = Mathf.Clamp(amplitude, 0f, 1.2f);
            _shakeDuration = Mathf.Clamp(duration, 0.05f, 2.0f);
            _shakeElapsed = 0f;
        }

        public void ClearCutsceneCamera()
        {
            _cutsceneTarget = null;
            _cutsceneLookOverride = null;
            _cutsceneDistanceOverride = null;
            _cutscenePitchOverride = null;
            _cutsceneUnclamped = false;
            _cutsceneExtraEdgeMargin = 0f;
            _shakeAmplitude = 0f;
            _shakeDuration = 0f;
            _shakeElapsed = 0f;
        }

        public void SetMapBounds(int mapWidth, int mapHeight)
        {
            _mapWidth = Mathf.Max(0, mapWidth);
            _mapHeight = Mathf.Max(0, mapHeight);
        }

        public static Vector3 ComputeClampedLookPoint(
            Vector3 rawLook,
            int mapWidth,
            int mapHeight,
            float distance,
            float pitchDeg,
            float fovDeg,
            float aspect)
        {
            if (mapWidth <= 0 || mapHeight <= 0) return rawLook;

            float safeAspect = Mathf.Clamp(aspect > 0.01f ? aspect : (16f / 9f), 0.5f, 3.5f);
            float halfVFovRad = Mathf.Clamp(fovDeg, 10f, 120f) * 0.5f * Mathf.Deg2Rad;
            float pitchRad = Mathf.Clamp(pitchDeg, 15f, 85f) * Mathf.Deg2Rad;
            float tanV = Mathf.Tan(halfVFovRad);
            float tanH = tanV * safeAspect;

            // Keep player clearly inside the screen when standing on border tiles (tx=0 / ty=0),
            // while preventing the camera from drifting out into empty void beyond the map edges.
            float halfW = Mathf.Max(0f, distance * tanH - 1.25f);
            float minX = halfW;
            float maxX = mapWidth - halfW;
            float clampedX = minX <= maxX ? Mathf.Clamp(rawLook.x, minX, maxX) : mapWidth * 0.5f;

            float camY = Mathf.Max(0.5f, rawLook.y) + distance * Mathf.Sin(pitchRad);
            float dirTopY = -Mathf.Sin(pitchRad) + tanV * Mathf.Cos(pitchRad);
            float dirTopZ = Mathf.Cos(pitchRad) + tanV * Mathf.Sin(pitchRad);
            float zNorth = dirTopY < -0.05f
                ? Mathf.Max(0f, (-camY / dirTopY) * dirTopZ - distance * Mathf.Cos(pitchRad) - 1.5f)
                : distance * tanV;

            float dirBotY = -Mathf.Sin(pitchRad) - tanV * Mathf.Cos(pitchRad);
            float dirBotZ = Mathf.Cos(pitchRad) - tanV * Mathf.Sin(pitchRad);
            float zSouth = dirBotY < -0.05f
                ? Mathf.Max(0f, distance * Mathf.Cos(pitchRad) - (-camY / dirBotY) * dirBotZ - 1.0f)
                : distance * tanV;

            float minZ = zSouth;
            float maxZ = mapHeight - zNorth;
            float clampedZ = minZ <= maxZ ? Mathf.Clamp(rawLook.z, minZ, maxZ) : mapHeight * 0.5f;

            return new Vector3(clampedX, rawLook.y, clampedZ);
        }

        public void ToggleOverview()
        {
            _overviewMode = !_overviewMode;
        }

        private void OnEnable()
        {
            _cam = GetComponent<Camera>();
            if (Application.isPlaying)
            {
                if (GetComponent<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
                if (GetComponent<HarkenListener>() == null) gameObject.AddComponent<HarkenListener>();
            }
            SnapToTarget();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            var mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    BaseDistance = Mathf.Clamp(BaseDistance - Mathf.Sign(scroll) * 2.2f, MinDistance, MaxDistance);
                }
            }

            // Two-finger mobile pinch zoom
            var touch = Touchscreen.current;
            if (touch != null && touch.touches.Count >= 2 && touch.touches[0].press.isPressed && touch.touches[1].press.isPressed)
            {
                Vector2 p0 = touch.touches[0].position.ReadValue();
                Vector2 p1 = touch.touches[1].position.ReadValue();
                float dist = Vector2.Distance(p0, p1);
                if (_prevPinchDist > 0f)
                {
                    float delta = (dist - _prevPinchDist) * 0.035f;
                    BaseDistance = Mathf.Clamp(BaseDistance - delta, MinDistance, MaxDistance);
                }
                _prevPinchDist = dist;
            }
            else
            {
                _prevPinchDist = -1f;
            }

            // Gamepad right-stick Y / triggers zoom & R3 overview toggle
            var pad = Gamepad.current;
            if (pad != null)
            {
                float rsY = pad.rightStick.y.ReadValue();
                float trig = pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
                float zoomAxis = Mathf.Abs(rsY) > 0.20f ? rsY : (Mathf.Abs(trig) > 0.15f ? trig : 0f);
                if (Mathf.Abs(zoomAxis) > 0.01f)
                {
                    BaseDistance = Mathf.Clamp(BaseDistance - zoomAxis * 16f * Time.unscaledDeltaTime, MinDistance, MaxDistance);
                }
                if (pad.rightStickButton.wasPressedThisFrame)
                {
                    ToggleOverview();
                }
            }

            var kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame)
            {
                ToggleOverview();
            }
        }

        private void LateUpdate()
        {
            Transform activeTarget = _cutsceneTarget != null ? _cutsceneTarget : Target;
            if (activeTarget == null && !_cutsceneLookOverride.HasValue) return;
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam != null) _cam.fieldOfView = BaseFov;

            float pitch = _overviewMode ? 65f : (_cutscenePitchOverride ?? PitchDegrees);
            float activeBaseDist = _cutsceneDistanceOverride ?? BaseDistance;
            float dist = _overviewMode ? Mathf.Max(activeBaseDist, 33f) : activeBaseDist;
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 lookPoint = _cutsceneLookOverride.HasValue
                ? _cutsceneLookOverride.Value + LookOffset
                : activeTarget.position + LookOffset;
            if (!_overviewMode && !_cutsceneUnclamped && _mapWidth > 0 && _mapHeight > 0)
            {
                float aspect = _cam != null && _cam.aspect > 0.01f ? _cam.aspect : (16f / 9f);
                lookPoint = ComputeClampedLookPoint(lookPoint, _mapWidth, _mapHeight, dist, pitch, BaseFov, aspect);
                if (_cutsceneExtraEdgeMargin > 0.01f)
                {
                    float minX = Mathf.Min(_mapWidth * 0.5f, _cutsceneExtraEdgeMargin + dist * Mathf.Tan(BaseFov * 0.5f * Mathf.Deg2Rad) * aspect);
                    float maxX = Mathf.Max(_mapWidth * 0.5f, _mapWidth - minX);
                    lookPoint.x = minX <= maxX ? Mathf.Clamp(lookPoint.x, minX, maxX) : _mapWidth * 0.5f;
                }
            }
            Vector3 desiredPos = lookPoint - (rot * Vector3.forward * dist);

            if (Application.isPlaying)
            {
                Vector3 smoothed = Vector3.SmoothDamp(transform.position, desiredPos, ref _velocity, FollowSmoothTime);
                if (_shakeAmplitude > 0.001f && _shakeDuration > 0.001f)
                {
                    _shakeElapsed += Time.deltaTime;
                    if (_shakeElapsed >= _shakeDuration)
                    {
                        _shakeAmplitude = 0f;
                        _shakeDuration = 0f;
                    }
                    else
                    {
                        float decay = 1f - (_shakeElapsed / _shakeDuration);
                        decay *= decay;
                        float sx = Mathf.Sin(_shakeElapsed * 52f) * _shakeAmplitude * decay;
                        float sy = Mathf.Cos(_shakeElapsed * 67f) * _shakeAmplitude * 0.65f * decay;
                        smoothed += (rot * Vector3.right) * sx + (rot * Vector3.up) * sy;
                    }
                }
                transform.position = smoothed;
            }
            else
            {
                transform.position = desiredPos;
            }
            transform.rotation = rot;
        }

        public void SnapToTarget()
        {
            Transform activeTarget = _cutsceneTarget != null ? _cutsceneTarget : Target;
            if (activeTarget == null && !_cutsceneLookOverride.HasValue) return;
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam != null) _cam.fieldOfView = BaseFov;

            float pitch = _overviewMode ? 65f : (_cutscenePitchOverride ?? PitchDegrees);
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            float activeBaseDist = _cutsceneDistanceOverride ?? BaseDistance;
            Vector3 lookPoint = _cutsceneLookOverride.HasValue
                ? _cutsceneLookOverride.Value + LookOffset
                : activeTarget.position + LookOffset;
            if (!_overviewMode && !_cutsceneUnclamped && _mapWidth > 0 && _mapHeight > 0)
            {
                float aspect = _cam != null && _cam.aspect > 0.01f ? _cam.aspect : (16f / 9f);
                lookPoint = ComputeClampedLookPoint(lookPoint, _mapWidth, _mapHeight, activeBaseDist, pitch, BaseFov, aspect);
                if (_cutsceneExtraEdgeMargin > 0.01f)
                {
                    float minX = Mathf.Min(_mapWidth * 0.5f, _cutsceneExtraEdgeMargin + activeBaseDist * Mathf.Tan(BaseFov * 0.5f * Mathf.Deg2Rad) * aspect);
                    float maxX = Mathf.Max(_mapWidth * 0.5f, _mapWidth - minX);
                    lookPoint.x = minX <= maxX ? Mathf.Clamp(lookPoint.x, minX, maxX) : _mapWidth * 0.5f;
                }
            }
            transform.position = lookPoint - (rot * Vector3.forward * activeBaseDist);
            transform.rotation = rot;
            _velocity = Vector3.zero;
        }
    }
}
