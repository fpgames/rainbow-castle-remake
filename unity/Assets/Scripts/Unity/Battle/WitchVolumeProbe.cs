#if DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RainbowEngine.Unity.Battle
{
    // Isolated playtest mode. /record_start supplies the frame clock. Hold the
    // field at one instant and orbit only the camera; no particles or colour grade.
    internal sealed class WitchVolumeProbe : MonoBehaviour
    {
        private WitchFireVolume palm;
        private Camera orbit;
        private RenderTexture target;
        private int frame;
        private const int FramesPerView = 120;
        private readonly Vector3 origin = Vector3.up*410f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--witch-volume-review") < 0) return;
            var go = new GameObject("WitchVolumeProbe",typeof(RectTransform));
            DontDestroyOnLoad(go);
            go.AddComponent<WitchVolumeProbe>();
        }

        private void Start()
        {
            var cameraHost = new GameObject("Volume review camera");
            cameraHost.transform.SetParent(transform,false);
            orbit = cameraHost.AddComponent<Camera>();
            orbit.clearFlags = CameraClearFlags.SolidColor;
            orbit.backgroundColor = new Color(0.035f,0.065f,0.091f);
            orbit.fieldOfView = 34;
            orbit.farClipPlane = 35;
            orbit.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            orbit.targetTexture = target;

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32767;
            var screen = new GameObject("Review",typeof(RectTransform)).AddComponent<RawImage>();
            screen.transform.SetParent(transform,false);
            screen.rectTransform.anchorMin = Vector2.zero;
            screen.rectTransform.anchorMax = Vector2.one;
            screen.rectTransform.offsetMin = screen.rectTransform.offsetMax = Vector2.zero;
            screen.texture = target;
            palm = new WitchFireVolume(transform,orbit);
        }

        private void LateUpdate()
        {
            frame = Time.captureFramerate > 0 ? frame+1 : 0;
            int n = Mathf.Max(0,frame-1) % FramesPerView;
            float yaw = n * (180f/FramesPerView);
            var focus = origin + Vector3.up*1.86f;
            var offset = Quaternion.Euler(12,yaw,0)*Vector3.back;
            orbit.transform.position = focus + offset*8.35f;
            orbit.transform.LookAt(focus);
            palm.Sample(origin, Quaternion.identity, 1, 0.61f, 1, 1);
        }

        private void OnDestroy()
        {
            palm?.Dispose();
            if (target) { target.Release(); Destroy(target); }
        }
    }
}
#endif
