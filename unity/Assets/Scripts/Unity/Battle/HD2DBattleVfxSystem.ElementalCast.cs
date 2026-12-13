using System.Collections;
using RainbowEngine.Unity.HD2D;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace RainbowEngine.Unity.Battle
{
    public sealed partial class HD2DBattleVfxSystem
    {
        private static readonly int CastParamsId = Shader.PropertyToID("_Cast");
        private Shader _castSigil;

        internal bool TryPlayElementalCast(ElementalCast cast, HD2DBattleActorView caster,
            HD2DBattleStage stage, float hold, float duration, StormChant chant)
        {
            if (!cast.Enabled || !caster) return false;
            Camera cam = Camera.main;
            if (!cam) return false;
            if (!_castSigil) _castSigil = FindOrLoadShader("RainbowEngine/HD2DCastSigil", "HD2DCastSigil", null);
            var particles = FindOrLoadShader("RainbowEngine/HD2DTempest", "HD2DTempest", null);
            if (!_castSigil || !particles) return false;

            SetActiveCasterCenter(caster.CenterWorldPos);
            EnsureSharedResources();
            if (!_lfDetail) _lfDetail = Resources.Load<Texture2D>("VFX/LivingFire/lf_detail");
            StartCoroutine(ElementalCharge(cast, caster, stage, cam, particles, hold, duration, chant));
            return true;
        }

        private IEnumerator ElementalCharge(ElementalCast cast, HD2DBattleActorView caster,
            HD2DBattleStage stage, Camera cam, Shader particles, float hold, float duration, StormChant chant)
        {
            // The step is over. The current boot anchor, not the idle formation slot,
            // is the origin of both the projected particles and the ground engraving.
            var origin = caster.FootWorldPos;
            origin.y = caster.HomePosition.y + .022f;
            float height = caster.BillboardHeight;
            float radius = height * cast.RadiusInHeights;
            float pitch = cam.orthographic ? -cam.transform.forward.y : (cam.transform.position-origin).normalized.y;
            float stretch = Clamp(.30f / Max(pitch,.12f), .9f, 1.52f);
            var floor = new GameObject("CastSigil_" + cast.Element);
            floor.transform.SetParent(transform, false);
            floor.transform.SetPositionAndRotation(origin, Quaternion.Euler(90,0,0));
            floor.transform.localScale = new Vector3(1,stretch,1) * (2.64f*radius);
            floor.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            var renderer = floor.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var material = new Material(_castSigil);
            if (_lfDetail) material.SetTexture(LfDetailId, _lfDetail);
            renderer.sharedMaterial = material;
            bool violet = cast.Element == CastElement.Lightning && cast.Tier == 3;
            Color light = cast.Element == CastElement.Fire ? new Color(1,.23f,.028f) :
                cast.Element == CastElement.Blast ? new Color(1,.175f,.023f) :
                cast.Element == CastElement.Wind ? new Color(.105f,1,.59f) :
                violet ? new Color(.59f,.12f,1) : new Color(.16f,.55f,1);
            try
            {
                // Reuse the weather mesh's arc, depth and leaf renderer. A charging
                // field needs neither a target array, a cloud layer nor hit callbacks.
                using (var field = new Tempest(transform, particles, cam, violet ? 5 : 3, caster,
                    null, origin, origin, height, height, charging: true))
                {
                    field.SetCastTexture(_lfDetail);
                    for (float t=0; caster && cam; t+=Time.deltaTime)
                    {
                        float u = Clamp01(t/hold);
                        float phase = u;
                        float power = SmoothStep(0,1,u*3.6f);
                        float pulse = 0;
                        float lift = 1;
                        if (chant == null)
                        {
                            if (t >= duration) break;
                            float tail = Clamp01((t-hold)/(duration-hold));
                            power *= 1-SmoothStep(0,1,tail);
                            phase += tail*.34f;
                        }
                        else
                        {
                            float age = chant.Age(Time.time);
                            float visibility = chant.Visibility(age);
                            if (visibility <= 0 || !caster.IsPerformingAction) break;
                            float elapsed = Max(0,chant.Elapsed(Time.time));
                            float gather = chant.Gather(age);
                            pulse = chant.Pulse(age);
                            // Carry the stream between the two wand positions over the pose change.
                            lift = SmoothStep(0,1,.5f + (age-chant.RaiseAt)/.20f);
                            // Dim the caster during the attack so the target stays the focal
                            // point. Don't restart the spiral or the floor at each contact.
                            float steady = Lerp(.84f,.49f,SmoothStep(0,1,elapsed/.20f));
                            power *= (steady + .31f*gather + .34f*pulse) * visibility;
                            phase += elapsed * (violet ? 1.1f : 1.74f);
                            float lean = .86f*Sin(phase*3.1f) - 1.45f*gather;
                            if (!violet || age >= chant.LastContact) lean += 2.25f*pulse;
                            caster.ShowStormChant(age >= chant.RaiseAt,light,power,lean*visibility);
                        }
                        float angle = cast.Element == CastElement.Wind ? -phase*1.94f :
                            cast.Element == CastElement.Fire ? phase*.94f : (phase-.84f)*.36f;
                        material.SetVector(CastParamsId, new Vector4((int)cast.Element,cast.Tier,angle,
                            power*(.72f+.15f*cast.Tier+.21f*u)));
                        var tip = field.DrawCharge(cast, radius, stretch, angle, phase, power, pulse, lift);
                        // Hand the two slots back before the impact effect starts.
                        if (stage && t<hold)
                        {
                            float strength = power * (1.55f + cast.Tier*1.44f) * (.63f+.37f*u);
                            if (cast.Element == CastElement.Blast) strength *= 1.39f;
                            stage.SetDynamicVfxLight(0,origin+Vector3.up*.24f,light,strength,3.3f,.08f);
                            if (cast.Tier>1)
                                stage.SetDynamicVfxLight(1,tip,light,strength*.67f*u,3.3f,.08f);
                        }
                        yield return null;
                    }
                }
            }
            finally
            {
                Destroy(floor);
                Destroy(material);
            }
        }

        private sealed partial class Tempest
        {
            private const int Ember = 8, Flame = 9;
            private static readonly Color Orange = new Color(1,.45f,.103f);

            public void SetCastTexture(Texture2D texture)
            {
                if (texture) mat.SetTexture(LfDetailId,texture);
            }

            private Vector3 WandTip(int tier, bool chanting)
            {
                if (sprite && sprite.SpriteId == 2 && sprite.HasLoadedBattlePoseTexture && sprite.ActiveQuadMesh)
                {
                    // The 96x88 cells are already shifted to keep the boots planted.
                    // Use local gem centres in the displayed cell, then apply the tilt.
                    var b = sprite.ActiveQuadMesh.bounds;
                    var cell = chanting ? V(39.5f,39.5f) : tier == 2 ? V(13.5f,32.5f) : V(54.5f,66.5f);
                    return sprite.transform.TransformPoint(b.min +
                        Vector3.Scale(b.size,new Vector3(cell.x/96,cell.y/88,0)));
                }
                return caster.CenterWorldPos + (tier == 2 ? -right*.34f : Vector3.up*.54f)*caster.BillboardHeight;
            }

            public Vector3 DrawCharge(ElementalCast cast, float size, float stretch, float angle, float phase,
                float power, float pulse, float lift)
            {
                BeginMesh(phase*.62f);
                bool full=cast.Tier==3;
                bool chanting = cast.Channels && sprite && sprite.CurrentBattlePose == HeroBattlePose.CastChant;
                float r = size/unit;
                var tip = cast.Tier > 1 ? WandTip(cast.Tier,chanting) : Center;
                Vector2 gem = Project(tip);
                var stream = gem;
                if (cast.Channels && lift > 0 && lift < 1)
                {
                    stream = Vector2.Lerp(Project(WandTip(3,true)),Project(WandTip(3,false)),lift);
                    stream.x -= 38*Sin(PI*lift);
                }
                float hand = power*Ease(.12f,.74f,phase)*(cast.Channels ? 1+.55f*pulse : Ease(1.22f,1,phase));
                float spiral = full ? power*Ease(.04f,.48f,phase) : 0;
                float gather = Ease(.12f,1.02f,phase);
                switch (cast.Element)
                {
                    case CastElement.Fire:
                        Kindle(cast.Tier,r,stretch,angle,phase,power,gem,hand,spiral);
                        break;
                    case CastElement.Blast:
                        Compress(cast.Tier,r,stretch,angle,phase,power,gem,hand,spiral);
                        break;
                    case CastElement.Wind:
                        Updraft(cast.Tier,r,stretch,angle,phase,power,gem,hand,spiral,stream,chanting);
                        break;
                    case CastElement.Lightning:
                        Induction(cast.Tier,r,stretch,angle,phase,power,gem,hand,spiral,stream,chanting,lift);
                        break;
                }
                if (cast.Tier>1)
                {
                    Color c = cast.Element == CastElement.Wind ? Mint :
                        cast.Element == CastElement.Lightning ? Electric : Orange;
                    float w = (chanting ? 16+7*pulse : full ? 39+8*pulse : 27)*(.78f+.22f*gather);
                    Glow(gem,w,w,near,c,hand*.88f);
                    Glow(gem,w*.31f,w*.31f,near,c,hand*.93f);
                    if (full || cast.Element==CastElement.Blast)
                        Spark(gem,w*(.49f+.33f*gather),near,hand,.075f);
                }
                UploadMesh();
                return tip;
            }

            // Positive sin is the near edge of the ground mesh; use actual world
            // positions so the airborne sparks join the etched tips on a moving camera.
            private Vector2 Ground(float a,float r,float stretch)
                => Project(Center + new Vector3(Cos(a),0,-Sin(a)*stretch)*(r*unit));

            private void Cinder(Vector2 p, Vector2 dir, float length, float w, float z, float power)
            {
                Quad(p, Normal(dir)*w,dir*length,z,Ember,Color.white,power);
            }

            private void Kindle(int tier, float r, float stretch, float angle, float u, float power,
                Vector2 gem, float hand, float spiral)
            {
                int n=1+tier*2;
                for(int j=0;j<n;j++)
                {
                    float a=Tau*j/n+angle+.07f;
                    var pos=Ground(a,r*.72f,stretch);
                    float z=Sin(a)>0?near:far;
                    float length=(tier==3?28:12+tier*5)*(.93f+.15f*Sin(21*u+j));
                    Glow(pos,26,13,z,Orange,.39f*power);
                    // Low tiers lick along the floor. The outer wreath rises only for III.
                    for(int k=0;k<(tier==3?5:tier+1);k++)
                    {
                        float seed=Rand(16*j+k);
                        float theta=a+k*.15f;
                        var foot=Ground(theta,r*(.73f+.09f*seed),stretch);
                        float h=length*(tier==3?.32f+.84f*seed:k==0?1:.58f);
                        float tilt=tier==3?.44f*Sin(theta):.84f*Sin(theta)-.56f*Cos(theta);
                        var rise=V(h*tilt,h*(tier==3?1:.64f));
                        Quad(foot-rise*.62f,V(h*.89f,0),rise,Sin(theta)>0?near:far,
                            Flame,Color.white,power,u*1.55f+seed);
                    }
                    for(int k=0;k<(tier==3?10:3);k++)
                    {
                        float seed=Rand(67*j+k);
                        float f=Repeat(seed+u*(.7f+seed*.58f),1);
                        var v=V(Cos(a+seed*7)*.38f,-1);
                        var p=pos+v*(length*f*2.5f);
                        Cinder(p,v,2+3*seed,1.5f,z,power*Sin(PI*f));
                    }
                }
                if(tier==1) return;
                for(int k=0;k<21;k++)
                {
                    float f=k/20f,a=u*6.5f-f*4.9f;
                    var d=Dir(a);
                    var p=gem+d*(14+f*7)+V(0,-f*f*13);
                    Quad(p,d*(3+4*f),Normal(d)*(6+6*f),near,Flame,Color.white,hand*(1-.56f*f),u+f);
                }
                if(tier==3)
                    for(int k=0;k<44;k++)
                    {
                        float f=Repeat(Rand(k+6)+u,1), a=6.9f*f+u*2;
                        var p=V(r*.65f*Cos(a),-168*f+Sin(a)*17);
                        Cinder(p,V(-Sin(a),-.67f).normalized,3,1.6f,Sin(a)>0?near:far,spiral*Sin(PI*f));
                    }
            }

            private static Vector2 Winding(float f,float a,float r,Vector2 gem)
            {
                float taper=1-Ease(.65f,1,f);
                return gem*f + V(r*Cos(a),14*Sin(a))*taper;
            }

            private void Compress(int tier, float r, float stretch, float angle, float u, float power,
                Vector2 gem, float hand, float spiral)
            {
                int count=tier==3?16:8;
                for(int k=0;k<count;k++)
                {
                    float a=Tau*k/count+angle;
                    float radius=r*(k%2==0?.87f:.76f);
                    float z=Sin(a)>0?near:far;
                    var p=Ground(a,radius,stretch);
                    var d=p.normalized;
                    Glow(p,32,16,z,new Color(1,.21f,.035f),power*(.27f+.08f*tier));
                    // Hot pins travel with the points of the star, leaving the gaps dark.
                    if(k%2==0)
                    {
                        float spike=.99f+.022f*(tier-1);
                        var point=Ground(a,spike*r,stretch);
                        Cinder(point,d,8+2*tier,2.7f,z,power*(.79f+.19f*Sin(16*u+k)));
                    }
                    for(int j=0;j<tier*2;j++)
                    {
                        float s=Rand(k*23+j);
                        float f=Repeat(u*(1.25f+s)+s,1);
                        var dir=(d+V(s-.45f,-s*.67f)).normalized;
                        Cinder(p+dir*f*(6+8*tier),dir,(2+6*s)*(1-f)+1,1.48f,z,power*Sin(f*PI));
                    }
                }
                if(tier==1) return;
                for(int j=0;j<16;j++)
                {
                    float s=Rand(j+2), f=Repeat(s+u*1.9f,1);
                    Vector2 dir=Dir(Tau*(j+s*.46f)/16);
                    Cinder(gem+dir*(9+f*(tier==3?32:21)),dir,2+8*s,1.9f,near,hand*Sin(PI*f));
                }
                if(tier<3) return;
                for(int k=0;k<65;k++)
                {
                    float f=Repeat(Rand(k)+u*.96f,1);
                    float start=3.56f+u*1.08f+Rand(72+k)*.12f;
                    float a=start-f*6.95f;
                    float rad=r*(.73f+.12f*Rand(k*3.6f));
                    var p=Winding(f,a,rad,gem);
                    var dir=(Winding(f+.006f,a-.042f,rad,gem)-p).normalized;
                    float z=Sin(a)>0 || f>.81f ? near : far;
                    float energy=spiral*(.60f+.4f*Sin(f*PI))*Ease(.99f,.88f,f);
                    Cinder(p,dir,2+3*Rand(10+k),1.66f,z,energy);
                    if(k%6==0) Glow(p,13,13,z,Orange,.52f*energy);
                }
            }

            private void Updraft(int tier, float r, float stretch, float angle, float u, float power,
                Vector2 gem, float hand, float spiral, Vector2 stream, bool chanting)
            {
                // A slight angular lag carries the leaves along, edge-on during each roll.
                for(int j=0;j<4*tier;j++)
                {
                    float seed=Rand(j+51), a=Tau*(j+seed*.49f)/(4*tier)+angle*.91f;
                    var p=Ground(a,r*(.84f+.15f*seed),stretch);
                    float lift=(tier-1)*6+2;
                    p.y-=lift*(.7f+.35f*Sin(a*3));
                    var d=V(Sin(a),-.29f*Cos(a)-.14f).normalized;
                    float roll=.35f+.65f*Abs(Cos(j+u*6));
                    Quad(p,d*(8+4*seed),Normal(d)*4*roll,Sin(a)>0?near:far,Leaf,
                        new Color(.57f,.99f,.47f),power,Sin(a));
                }
                if(tier==1) return;
                for(int k=0;k<3;k++)
                {
                    for(int j=0;j<=18;j++)
                    {
                        float t=j/18f,a=Tau*k/3-7*u+t*2.87f;
                        path[j]=gem+Dir(a)*(11+14*t)*(chanting?.76f:1);
                        depth[j]=chanting && Cos(a)>.1f ? far : near;
                        width[j]=Sin(t*PI);
                    }
                    Strip(18,Silk,6.6f,hand*(chanting?.68f:1),u*7+k);
                }
                if(tier<3) return;
                for(int k=0;k<2;k++)
                {
                    for(int j=0;j<=72;j++)
                    {
                        float f=j/72f, a=6.38f-7.8f*f-u*2.23f+k*.48f;
                        var p=Winding(f,a,r*(.84f-k*.14f),stream);
                        // Let the high turn pass behind her cheek during the inward breath.
                        float back = Ease(-87,-105,p.y)*Ease(64,32,Abs(p.x));
                        path[j]=p;
                        depth[j]=Lerp(-.36f*Sin(a),far,back);
                        width[j]=Sin(PI*f)*(.72f+.24f*Cos(a*1.7f));
                        if(k==0 && j%9==3 && f<.74f)
                        {
                            var d=V(Sin(a),-.33f-.24f*Cos(a)).normalized;
                            Quad(p+Normal(d)*12,d*10,Normal(d)*(2+2*Abs(Cos(j+u*7))),depth[j],
                                Leaf,new Color(.68f,.98f,.37f),spiral,Sin(a));
                        }
                    }
                    Strip(72,Silk,k==0?12:5,spiral*(k==0?.88f:.56f),u*7+k);
                }
            }

            private void Induction(int tier, float r, float stretch, float angle, float u, float power,
                Vector2 gem, float hand, float spiral, Vector2 stream, bool chanting, float lift)
            {
                int n=tier==1?3:tier==2?4:6;
                float start=angle+(tier==2?PI*.25f:-PI*.5f);
                for(int k=0;k<n;k++)
                {
                    float a=start+Tau*k/n;
                    var p=Ground(a,r*.77f,stretch);
                    var end=Ground(a+Tau/n,r*.77f,stretch);
                    float z=Sin(a)>0?near:far;
                    Glow(p,18,11,z,Electric,power*.52f);
                    var mid=Ground(a+PI/n,r*.83f,stretch);
                    Arc(p,mid,7*k+8,1.35f,power*.84f,z,8);
                    Arc(mid,end,7*k+10,1.3f,power*.82f,Sin(a+Tau/n)>0?near:far,8);
                    if(tier==1) continue;
                    Quad(p-V(0,12),V(3,0),V(0,7),z,Star,Electric,.82f*power);
                    if(tier==3)
                        Arc(p,p+V(32*Sin(12*k+u*4),-32-30*Rand(k+22)),k+18,2.6f,power,z);
                }
                if(tier==1) return;
                for(int k=0;k<7;k++)
                {
                    var dir=Dir(k*Tau/7+u*.73f);
                    float l=(chanting ? 18 : tier==3 ? 39 : 26)*(.71f+.42f*Rand(k+4));
                    Arc(gem+dir*6,gem+dir*l,k+8,2,hand,chanting && dir.x>0 ? far : near,8);
                }
                if(tier==2)
                {
                    var wrist=Project(caster.CenterWorldPos);
                    Arc(gem,Vector2.Lerp(gem,wrist,.75f),45,2.6f,hand,near);
                    Arc(gem+V(12,0),gem+V(26,16+4*Sin(12*u)),24,1.72f,hand,near,8);
                    return;
                }
                // Route the main arc in front of the skirt, behind the braid and
                // back over the shoulder. Never draw a chord across the eyes.
                nodes[0]=Ground(start+Tau*3/n,r*.77f,stretch);
                nodes[1]=V(-81+10*Sin(u*5),-21);
                nodes[2]=V(-52,-44-11*Cos(4*u));
                nodes[3]=V(58+9*Sin(5*u),-78-17*lift);
                nodes[4]=V(76+11*Sin(u*9),-119-19*lift);
                nodes[5]=Vector2.Lerp(V(9*Cos(u*5),-151-10*Sin(u*6)),stream+V(53,-3),lift);
                nodes[6]=Vector2.Lerp(V(-61,-138+10*Cos(u*9)),stream+V(23,-8),lift);
                nodes[7]=stream;
                int steps=Trace(7,71,.21f);
                for(int j=0;j<=steps;j++)
                {
                    path[j]=channel[j];
                    width[j]=.79f+.21f*Sin(j+u*9);
                    depth[j]=j>24 && j<48 ? far : near;
                }
                Strip(steps,Violet,10,spiral,3);
                for(int j=6;j<steps;j+=8)
                    Arc(channel[j],channel[j]+Dir(j*7+u)*23,j,1.55f,spiral*.84f,j>24&&j<48?far:near,8);
            }
        }
    }
}
