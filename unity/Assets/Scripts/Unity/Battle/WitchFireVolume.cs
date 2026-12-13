using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RainbowEngine.Unity.Battle
{
    // The cube bounds the integration interval only. Nothing is shaded on its faces.
    internal sealed class WitchFireVolume : IDisposable
    {
        private static readonly int Field = Shader.PropertyToID("_FlowField");
        private static readonly int BoundsSize = Shader.PropertyToID("_FieldSize");
        private static readonly int BoundsCenter = Shader.PropertyToID("_FieldCenter");
        private static readonly int State = Shader.PropertyToID("_Burn");
        private static Texture3D flow;
        private readonly GameObject root;
        private readonly Material material;
        private readonly bool onWing;
        private readonly Vector3 size;
        private readonly Vector3 center;
        private readonly UniversalAdditionalCameraData depthOverride;
        private readonly CameraOverrideOption previousDepth;

        // A shared, tileable lattice of random vectors. No frame of the fire is baked.
        private static Texture3D GetFlow()
        {
            if (flow) return flow;
            const int n = 64;
            var noise = new Texture3D(n, n, n, TextureFormat.RGBA32, false)
            {
                name = "Witch convection", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            var values = new uint[n*n*n];
            uint state = 1831703;
            for (int i=0; i<values.Length; ++i)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                values[i] = state;
            }
            noise.SetPixelData(values, 0);
            noise.Apply(false, true);
            return flow = noise;
        }

        public WitchFireVolume(Transform parent, Camera camera, bool onWing = false)
        {
            var shader = Resources.Load<Shader>("Shaders/HD2DWitchFireVolume");
            if (!shader || !shader.isSupported || !SystemInfo.supports3DTextures)
            {
                Debug.LogError("Witch fire volume requires a supported shader and 3D textures.");
                return;
            }
            if (camera && camera.TryGetComponent(out UniversalAdditionalCameraData data) && !data.requiresDepthTexture)
            {
                depthOverride = data;
                previousDepth = data.requiresDepthOption;
                data.requiresDepthTexture = true;
            }
            size = new Vector3(3.8f,5.6f,3.8f);
            center = new Vector3(0,2.36f,0);
            this.onWing = onWing;
            root = new GameObject(onWing ? "Witch fire - last wing" : "Witch fire - palm");
            root.transform.SetParent(parent, false);
            root.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            material = new Material(shader);
            if (onWing)
            {
                points = new Vector4[9];
                material.EnableKeyword("WITCH_WING_FIRE");
                material.renderQueue = (int)RenderQueue.Transparent + 111;
            }
            material.SetTexture(Field, GetFlow());
            material.SetVector(BoundsSize, size);
            material.SetVector(BoundsCenter, center);
            var mesh = root.AddComponent<MeshRenderer>();
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            mesh.receiveShadows = false;
            mesh.lightProbeUsage = LightProbeUsage.Off;
            mesh.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mesh.sharedMaterial = material;
        }

        public void Sample(Vector3 origin, Quaternion orientation, float unit, float time, float shape, float intensity)
        {
            if (!root) return;
            bool visible = unit > 0.0001f && intensity > 0.001f;
            if (root.activeSelf != visible) root.SetActive(visible);
            if (!visible) return;
            root.transform.SetPositionAndRotation(origin + orientation*(unit*center), orientation);
            root.transform.localScale = unit*size;
            material.SetVector(State, new Vector4(time,shape,intensity,onWing ? 1f : 0f));
        }

        // The points arrive in witch-local space, with the gas radius in w.
        // Refit to the curved wake each frame, so the old air stays in place
        // when a folded wing snaps back. Only the last spell uses this method.
        private static readonly int Wake = Shader.PropertyToID("_WingWake");
        private readonly Vector4[] points;

        public void SampleWing(Transform source, Vector4[] wake, float time, float energy)
        {
            if (!root) return;
            bool visible = energy > 0.002f;
            if (root.activeSelf != visible) root.SetActive(visible);
            if (!visible) return;
            const float unit = 0.021f;
            var bounds = new Bounds(wake[0],Vector3.zero);
            for (int i=0; i<points.Length; ++i)
                bounds.Encapsulate((Vector3)wake[i]);
            // Include the luminous fringe and the displaced tips.
            bounds.Expand(4.4f*unit);
            root.transform.SetPositionAndRotation(source.TransformPoint(bounds.center),source.rotation);
            root.transform.localScale = Vector3.Scale(source.localScale,bounds.size);
            for (int i=0; i<points.Length; ++i)
            {
                Vector3 p = ((Vector3)wake[i]-bounds.center)/unit;
                points[i] = new Vector4(p.x,p.y,p.z,wake[i].w/unit);
            }
            material.SetVector(BoundsSize,bounds.size/unit);
            material.SetVector(BoundsCenter,Vector4.zero);
            material.SetVectorArray(Wake,points);
            material.SetVector(State,new Vector4(time,1f,energy,1f));
        }

        public void Dispose()
        {
            if (depthOverride) depthOverride.requiresDepthOption = previousDepth;
            if (material) UnityEngine.Object.Destroy(material);
            if (root) UnityEngine.Object.Destroy(root);
        }
    }
}
