using System;
using System.Collections.Generic;
using UnityEngine.Pool;
using UnityEngine;
using ShadowCastingMode = UnityEngine.Rendering.ShadowCastingMode;

namespace RainbowEngine.Unity.Battle
{
    // One dynamic draw for independent strips, shaped fragments and soft light.
    internal class WitchGeometry : IDisposable
    {
        protected readonly GameObject root;
        private readonly Mesh mesh;
        protected readonly Material material;
        private readonly List<Vector3> vertices = ListPool<Vector3>.Get();
        private readonly List<Vector4> uv = ListPool<Vector4>.Get();
        private readonly List<Color> colors = ListPool<Color>.Get();
        private readonly List<int> indices = ListPool<int>.Get();

        public WitchGeometry(Transform parent, string name, Vector3 origin, float height)
        {
            var shader = Resources.Load<Shader>("Shaders/HD2DWitchMoth");
            if (!shader || !shader.isSupported) return;
            root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = origin;
            root.transform.localScale = Vector3.one * height;
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            material = new Material(shader);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Vertex(Vector3 p, float u, float v, float kind, Color c, float sheen = 0)
        {
            vertices.Add(p);
            uv.Add(new Vector4(u,v,kind,sheen));
            colors.Add(c);
        }

        public void Pair(Vector3 a, Vector3 b, float u, float kind, Color c, float sheen = 0)
        {
            int n = vertices.Count;
            Vertex(a, u, 0, kind, c, sheen);
            Vertex(b, u, 1, kind, c, sheen);
            if (u == 0f) return;
            indices.Add(n-2); indices.Add(n-1); indices.Add(n);
            indices.Add(n); indices.Add(n-1); indices.Add(n+1);
        }

        // Consecutive spanwise ribs share the same number of vertices.
        // This gives the close-up moth separate curvature across the chord.
        protected void WingPoint(Vector3 p,float u,float v,float kind,Color tint,float sheen,int stride)
        {
            int n = vertices.Count;
            Vertex(p,u,v,kind,tint,sheen);
            if (u == 0f || v == 0f) return;
            int prev = n-stride;
            indices.Add(prev-1); indices.Add(prev); indices.Add(n-1);
            indices.Add(n-1); indices.Add(prev); indices.Add(n);
        }

        public void Fleck(Vector3 p, Vector3 right, Vector3 up, Color tint, float alpha, float kind)
        {
            if (alpha < 0.004f) return;
            tint.a = Mathf.Clamp01(alpha);
            Pair(p-right-up, p-right+up, 0, kind, tint);
            Pair(p+right-up, p+right+up, 1, kind, tint);
        }

        public void Glow(Vector3 p, float radius, Color color, float alpha)
        {
            Fleck(p, Vector3.right * radius, Vector3.up * radius, color, alpha, 3);
        }

        protected static float WingAngle(float phase, bool hind, float span, float glide)
        {
            float flap = Mathf.Sin(phase - (hind ? 0.52f : 0f));
            float angle = 0.32f + 0.86f*flap - (0.05f + 0.24f*Mathf.Cos(phase))*span;
            return Mathf.Lerp(angle, 0.16f + 0.12f*flap - 0.055f*span, glide);
        }

        // Same silhouette for the flock and the articulated last spell.
        protected static void WingProfile(bool hind, float u, out float top, out float bottom)
        {
            if (hind)
            {
                float span = Mathf.Sqrt(Mathf.Max(0, 1f-(u*2f-1f)*(u*2f-1f)));
                top = -0.08f + 0.13f * span;
                bottom = top - 0.57f * span - 0.039f * Mathf.Cos(u * 23f) * span;
                bottom -= 0.48f * Mathf.Exp(-140f * (u-0.74f)*(u-0.74f));
            }
            else
            {
                top = 0.105f + 0.81f * u - 0.36f * u * u;
                bottom = top - (0.23f + 0.60f * Mathf.Sin(2.7f * u)) * Mathf.Clamp01((1-u) * 3.2f)
                    + 0.027f * Mathf.Sin(21f * u);
            }
        }

        internal void Wing(Vector3 rootPos, Vector3 up, Vector3 side, Vector3 front, float phase, bool hind, Color edge, int segments, float erosion, float glide = 0)
        {
            float extent = hind ? 0.68f : 1f;
            float sheen = Mathf.Clamp01(0.46f + 0.49f * Mathf.Sin(phase+0.92f));
            sheen = Mathf.Lerp(sheen, 0.68f, glide*0.85f);
            // HD2DWitchMoth: 0/1 intact, 6/7 fragmenting, 19/20 translucent.
            float kind = (hind ? 1 : 0) + (glide > 0 ? 19 : erosion >= 0 ? 6 : 0);
            if (erosion >= 0) edge.a = 1f - erosion;
            for (int k = 0; k <= segments; ++k)
            {
                float u = k / (float)segments;
                // The leading edge turns first. The trailing edge flexes and the hindwing lags.
                float theta = WingAngle(phase,hind,u,glide);
                Vector3 chord = rootPos + (side * Mathf.Cos(theta) + front * Mathf.Sin(theta)) * (extent * u);
                Vector3 tip = front * (0.105f * Mathf.Sin(3.14f*u) * Mathf.Cos(phase));
                WingProfile(hind,u,out float top,out float bottom);
                if (hind) chord -= front * 0.045f;
                Pair(chord + up * top, chord + up * bottom + tip, u, kind, edge, sheen);
            }
        }

        public void BindFracture()
        {
            if (material) material.SetTexture("_Rock", Resources.Load<Texture2D>("VFX/FloorDecals/floor_cracks_magma"));
        }

        public void Begin()
        {
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
        }

        public void Flush()
        {
            if (!mesh) return;
            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
        }

        public virtual void Dispose()
        {
            ListPool<Vector3>.Release(vertices);
            ListPool<Vector4>.Release(uv);
            ListPool<Color>.Release(colors);
            ListPool<int>.Release(indices);
            if (material) UnityEngine.Object.Destroy(material);
            if (mesh) UnityEngine.Object.Destroy(mesh);
            if (root) UnityEngine.Object.Destroy(root);
        }
    }
}
