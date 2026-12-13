using System.Collections.Generic;
using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    // A fitted mantle and hinged arm for the first witch. The face, torso,
    // other hand and boots use the same cel throughout the reveal. Every part
    // shares the actor material, normal map, depth and shadow passes.
    internal sealed class WitchReveal : System.IDisposable
    {
        private readonly MeshFilter filter;
        private readonly Mesh original;
        private readonly Mesh mesh;
        private readonly float pixel;
        private readonly List<Vector3> points = new List<Vector3>(320);
        private readonly List<Vector3> normals = new List<Vector3>(320);
        private readonly List<Vector2> uv = new List<Vector2>(320);
        private readonly List<int> indices = new List<int>(1600);
        private static readonly Vector3 Front = new Vector3(0,0.32f,-0.95f);
        private static readonly Vector3 Elbow = new Vector3(190,143,0);
        private static readonly Vector3 Wrist = new Vector3(199.5f,117,0);
        public Vector3 PalmLocal { get; private set; }
        public const float TurnDuration = 0.53f;
        public const float LowerDuration = 0.30f;

        // Sections from the folded mantle in cel 2, in art pixels (xLeft, xRight, y).
        private static readonly Vector3[] Fold =
        {
            new Vector3(151,185,108), new Vector3(148,187,111),
            new Vector3(142,186,117), new Vector3(139,181,124),
            new Vector3(135,171,132), new Vector3(130,161,141),
            new Vector3(124,154,150), new Vector3(118,149,159),
            new Vector3(110,143,168), new Vector3(102,137,176),
            new Vector3(96,132,183), new Vector3(91,129,189)
        };

        public WitchReveal(MeshFilter target, float height)
        {
            filter = target;
            original = target.sharedMesh;
            pixel = height / (294f*0.99f); // BuildQuadMesh has a 0.5% UV inset.
            mesh = new Mesh { name = "First Witch • mantle and wrist" };
            mesh.MarkDynamic();
            Pose(0);
            filter.sharedMesh = mesh;
        }

        private Vector3 ToLocal(Vector3 at)
            => new Vector3(at.x-168f,294f-1.47f-at.y,at.z)*pixel;

        private void Add(Vector3 at, float x, float y, int cel, Vector3 normal)
        {
            points.Add(ToLocal(at));
            normals.Add(normal);
            // The actor's material transform selects cel 3.
            uv.Add(new Vector2(cel-3+x/336f,1-y/294f));
        }

        private void Quad(int i, int stride)
        {
            indices.Add(i); indices.Add(i+1); indices.Add(i+stride);
            indices.Add(i+1); indices.Add(i+stride+1); indices.Add(i+stride);
        }

        private void Patch(float left, float top, float right, float bottom, int cel,
                           Vector3 pivot, Vector3 anchor, Quaternion rotate)
        {
            Quad(points.Count,2);
            for (int j=0; j<4; j++)
            {
                float x = (j&1)==0 ? left : right;
                float y = j<2 ? top : bottom;
                Vector3 p = anchor + rotate*(new Vector3(x,y,0)-pivot);
                Add(p,x,y,cel,Front);
            }
        }

        private void Body(float l,float t,float r,float b)
            => Patch(l,t,r,b,3,Vector3.zero,Vector3.zero,Quaternion.identity);

        public void Pose(float time, float lower = 0)
        {
            points.Clear(); normals.Clear(); indices.Clear(); uv.Clear();
            // The seam runs through transparent pixels and the elbow joint.
            Body(1.68f,1.47f,187.5f,292.53f);
            Body(187.5f,1.47f,334.32f,104);
            Body(187.5f,138,191,148);
            Body(187.5f,148,334.32f,292.53f);

            float release = Mathf.SmoothStep(0,1,(time-0.105f)/0.33f);
            float palm = Mathf.SmoothStep(0,1,(time-0.127f)/0.379f);
            float down = Mathf.SmoothStep(0,1,lower);
            var elbow = Elbow + new Vector3(-2,5,-0.7f)*down;
            var forearm = Quaternion.AngleAxis(-12*(1-release)+131*down,Vector3.forward);
            var cuff = elbow + forearm*(Wrist-Elbow);
            Patch(187.5f,117,207,138,3,Elbow,elbow,forearm);
            Patch(191,138,205,148,3,Elbow,elbow,forearm);

            if (time < 0.128f)
            {
                // Relax the grip as the first fold slips off the fingertips.
                var grip = Quaternion.AngleAxis(15*Mathf.SmoothStep(0,1,time/0.128f),Vector3.forward);
                Patch(185,103,198,117.5f,2,new Vector3(194.5f,117,0),
                    cuff+Vector3.back*3,grip);
                PalmLocal = ToLocal(cuff);
            }
            else
            {
                // Rotate out of the palm first. The distal joint follows,
                // so the fingers come out of foreshortening after the wrist.
                var knuckle = new Vector3(210,114,0);
                var hand = Quaternion.AngleAxis(-81*(1-palm)+78*down,Vector3.forward)
                    * Quaternion.AngleAxis(42*(1-palm),Vector3.up);
                var fingers = hand*Quaternion.AngleAxis(-42*(1-palm)+25*down,Vector3.forward);
                var pad = cuff + hand*(knuckle-Wrist);
                Patch(195,104,210,117.5f,3,Wrist,cuff,hand);
                Patch(210,104,225,117.5f,3,knuckle,pad,fingers);
                PalmLocal = ToLocal(pad+new Vector3(0,-2,-4));
            }

            if (time<TurnDuration) Drape(time);
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
        }

        private void Drape(float time)
        {
            // The released corner falls first. The fold propagates down to
            // the gathered hem and rolls behind the shoulder, out of view.
            const int spans = 16;
            for (int row=0;row<Fold.Length;row++)
            {
                Vector3 section = Fold[row];
                float v = row/(Fold.Length-1f);
                float swing = Mathf.SmoothStep(0,1,(time-0.057f-0.096f*v)/0.35f);
                float open = Mathf.SmoothStep(0,1,(time-0.086f-0.08f*v)/0.33f);
                float wind = Mathf.Sin(Mathf.PI*swing);
                float edge = Mathf.Lerp(151,104,v) + 5*Mathf.Sin(v*Mathf.PI);
                for (int k=0;k<=spans;k++)
                {
                    float u = k/(float)spans;
                    float sx = Mathf.Lerp(section.x,section.y,u);
                    float sy = section.z - 1.7f*u*Mathf.Clamp01(1-5*v);
                    float x = Mathf.Lerp(sx,edge-21*u-7*Mathf.Sin(v*Mathf.PI),open);
                    float y = Mathf.Lerp(sy-(1-v)*(1-v)*4.8f,112+v*78+22*u,swing);
                    float fold = u*9.6f+v*3.1f-2.3f*swing;
                    x -= wind*(5+7*u)*Mathf.Sin(v*3.1f);
                    y += wind*(19*u+5)*Mathf.Pow(1-v,1.35f);
                    float z = -1.9f + 3.4f*Mathf.SmoothStep(0,1,(v-0.81f)/0.19f) - 13*wind*Mathf.Sin(3.14f*u)
                            + 3.2f*wind*Mathf.Cos(fold) + 17*open*open*open;
                    var normal = (Front+new Vector3(0.26f*wind*Mathf.Sin(fold),0,0)).normalized;
                    if (row>0 && k>0) Quad(points.Count-spans-2,spans+1);
                    Add(new Vector3(x,y,z),sx,sy,2,normal);
                }
            }
        }

        public void Dispose()
        {
            if (filter && filter.sharedMesh==mesh) filter.sharedMesh=original;
            if (Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }
    }
}
