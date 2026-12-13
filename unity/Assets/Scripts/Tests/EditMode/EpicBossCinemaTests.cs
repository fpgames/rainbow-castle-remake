using System.Linq;
using System.IO;
using NUnit.Framework;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Battle;
using RainbowEngine.Unity.HD2D;
using RainbowEngine.Unity.UI;
using UnityEngine;

namespace RainbowEngine.Core.Tests
{
    public sealed class EpicBossCinemaTests
    {
        private static ContentDatabase LoadRc1Database()
        {
            string packDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            return ContentDatabase.LoadFromDirectory(packDir);
        }

        private static GameState CreateTestPartyState(ContentDatabase db)
        {
            HD2DSpriteSource.SetUseHDAssets(true, notify: false);
            var state = new GameState("rc1", db.Manifest.FlagCount);
            for (int id = 1; id <= 4; id++)
            {
                var def = db.GetActor(id);
                state.Party.Add(new PartyMemberState
                {
                    ActorId = id,
                    Name = def.Name,
                    Level = 20,
                    BaseMaxHp = 220,
                    CurrentHp = 220,
                    BaseMaxMp = 100,
                    CurrentMp = 100,
                    BaseAtk = 60,
                    BaseDef = 45,
                    BaseSpd = 60 - id * 4,
                });
            }
            return state;
        }

        [Test]
        public void All17BossActors_HaveCuratedTitlesQuotesAndLosslessPortraits()
        {
            HD2DSpriteSource.SetUseHDAssets(true, notify: false);
            var db = LoadRc1Database();
            int bossCount = 0;
            var exits = new System.Collections.Generic.HashSet<BossExit>();

            foreach (var actor in db.Actors.Values)
            {
                if (!actor.IsBoss) continue;
                bossCount++;

                HD2DBossCinemaCatalog.SplitBossTitle(actor.BossTitle, actor.Name, out string epithet, out string displayName);
                Assert.IsFalse(string.IsNullOrWhiteSpace(displayName), $"Boss #{actor.Id} missing displayName");
                Assert.IsFalse(string.IsNullOrWhiteSpace(epithet), $"Boss #{actor.Id} ({actor.Name}) missing curated epithet in BossTitle='{actor.BossTitle}'");

                var theme = HD2DBossCinemaCatalog.ResolveTheme(actor.Id, actor.IsEpicBoss);
                Assert.AreNotEqual(BossExit.None, theme.Defeat.Motion, $"Boss #{actor.Id} has no authored defeat");
                Assert.IsTrue(exits.Add(theme.Defeat.Motion), $"Boss #{actor.Id} reuses another boss exit");
                Assert.Greater(theme.Defeat.Duration, 1f);
                Assert.AreEqual(1f, theme.Defeat.Front.w);
                Assert.IsFalse(string.IsNullOrWhiteSpace(theme.Phase2Quote), $"Boss #{actor.Id} missing 50% Phase2Quote");
                Assert.IsFalse(string.IsNullOrWhiteSpace(theme.Phase3Quote), $"Boss #{actor.Id} missing 25% Phase3Quote");

                var portrait = HD2DSpriteSource.LoadBossPortrait(actor.FighterImgId);
                Assert.IsNotNull(portrait, $"Boss #{actor.Id} ({actor.Name}) missing HD/portrait/boss_{actor.FighterImgId}.png");
            }

            Assert.GreaterOrEqual(bossCount, 17, "Expected all 17 StoryBoss & EpicBoss actors in rc1/actors.json");
        }

        [Test]
        public void FirstWitch_OpensMantleBeforeThePalm_AndClearsMeshOnSkip()
        {
            HD2DSpriteSource.SetUseHDAssets(true, notify: false);
            var go = new GameObject("WitchPalm");
            try
            {
                var view = go.AddComponent<HD2DBattleActorView>();
                view.SetEnemyDef(LoadRc1Database().GetActor(16));
                view.InitEnemy(0, null, Vector3.zero, isBossOrElite: true);
                Assert.IsTrue(view.HasBossPoseSheet);
                var mat = go.GetComponent<MeshRenderer>().sharedMaterial;
                int Cell() => Mathf.RoundToInt(12 * mat.GetVector("_BaseMap_ST").z);

                var filter = go.GetComponent<MeshFilter>();
                var original = filter.sharedMesh;
                var tick = typeof(HD2DBattleActorView).GetMethod("TickBossPoseAnimation",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                void Advance(float dt) => tick.Invoke(view,new object[] {dt});
                view.SetBossPose(BossBattlePose.IntroShroud, immediate: true);
                var rig = filter.sharedMesh;
                Assert.AreNotSame(original,rig);
                var start = rig.vertices;
                view.SetBossPose(BossBattlePose.IntroReveal);
                Assert.AreEqual(3, Cell(), "Face and body must use the same cel throughout.");
                Advance(0.18f);
                var early = rig.vertices;
                Advance(0.12f);
                var late = rig.vertices;
                Assert.AreEqual(start[0],late[0],"The feet must remain anchored.");
                // The free end of the top seam is 11 full rows from the end.
                Vector3 Corner(Vector3[] vertices) => vertices[vertices.Length-1-11*17];
                Assert.Less(Corner(early).y,Corner(start).y-0.01f);
                Assert.Less(Corner(late).x,Corner(early).x-0.01f);
                view.SetBossPose(BossBattlePose.Idle, immediate: true);
                Assert.AreSame(original,filter.sharedMesh);
                Assert.AreEqual(0, Cell());
                view.SetBossPose(BossBattlePose.IntroShroud, true);
                view.SetBossPose(BossBattlePose.IntroReveal);
                Advance(0.60f);
                Assert.AreEqual(3,Cell());
                view.SetBossPose(BossBattlePose.Idle);
                Advance(0.36f);
                Assert.AreEqual(0,Cell());
                Assert.AreSame(original,filter.sharedMesh);
                view.SetBossPose(BossBattlePose.IntroReveal, immediate: true);
                Assert.AreEqual(3, Cell(), "An explicit pose preview must still open the palm.");
            }
            finally
            {
                foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
                    Object.DestroyImmediate(renderer.sharedMaterial);
                foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
                    Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(go);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FirstWitch_ReservesTheExitStripForDefeat(bool critical)
        {
            HD2DSpriteSource.SetUseHDAssets(true, notify: false);
            var go = new GameObject("WitchHit");
            try
            {
                var view = go.AddComponent<HD2DBattleActorView>();
                view.SetEnemyDef(LoadRc1Database().GetActor(16));
                view.InitEnemy(0,null,Vector3.zero,isBossOrElite:true);
                var mat = go.GetComponent<MeshRenderer>().sharedMaterial;
                var before = mat.GetVector("_BaseMap_ST");
                var hit = view.PlayHitFlashAndKnockback(critical,1);
                Assert.IsTrue(hit.MoveNext());
                Assert.AreEqual(BossBattlePose.Idle,view.CurrentBossPose);
                Assert.AreEqual(before,mat.GetVector("_BaseMap_ST"));
                Assert.That(mat.GetFloat("_ImpactFlashAmt"), Is.InRange(0.085f,0.11f));
                Assert.AreEqual(0f,view.transform.position.y,0.0001f);
                Assert.Less(view.transform.position.x,0);
                var theme = HD2DBossCinemaCatalog.ResolveTheme(16,true);
                view.BeginBossDefeat(theme);
                view.SetBossDefeatProgress(theme,0.16f);
                Assert.AreEqual(BossBattlePose.Idle,view.CurrentBossPose);
                Assert.AreEqual("boss_battle_16_exit",mat.GetTexture("_BaseMap").name);
                Assert.AreEqual("boss_battle_16_exit_nrm",mat.GetTexture("_NormalMap").name);
                view.BeginBossDefeat(HD2DBossCinemaCatalog.ResolveTheme(25,false));
                Assert.AreEqual(BossBattlePose.Hurt,view.CurrentBossPose,"Other defeat styles retain their pose.");
            }
            finally
            {
                foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
                    Object.DestroyImmediate(renderer.sharedMaterial);
                foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
                    Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FirstWitch_FinalHitSettlesBeforeTheMantleOpens()
        {
            HD2DSpriteSource.SetUseHDAssets(true, notify: false);
            var go = new GameObject("FinalImpact");
            try
            {
                var view = go.AddComponent<HD2DBattleActorView>();
                view.SetEnemyDef(LoadRc1Database().GetActor(16));
                view.InitEnemy(0,null,Vector3.zero,isBossOrElite:true);
                var theme = HD2DBossCinemaCatalog.ResolveTheme(16,true);
                var mat = go.GetComponent<MeshRenderer>().sharedMaterial;
                var anchor = go.transform.position;
                view.BeginBossDefeat(theme);
                view.SetBossDefeatProgress(theme, 0.22f / theme.Defeat.Duration);
                Assert.AreEqual(BossBattlePose.Idle,view.CurrentBossPose);
                Assert.AreEqual(2f/12,mat.GetVector("_BaseMap_ST").z,0.0001f);
                Assert.AreEqual(0f,mat.GetFloat("_DissolveAmt"));
                // Sample the same cel before the clasp lights up, regardless of flight length.
                view.SetBossDefeatProgress(theme, 2.07f / theme.Defeat.Duration);
                Assert.AreEqual(0f,go.transform.up.x,0.001f);
                Assert.AreEqual(0f,mat.GetFloat("_ImpactFlashAmt"),0.001f);
                Assert.AreEqual(anchor,go.transform.position);
                // The kneel reads on its own before the first edge of cloth lifts.
                foreach (var beat in new[] { (1.49f,8), (1.92f,9), (2.12f,10), (2.47f,11) })
                {
                    view.SetBossDefeatProgress(theme, beat.Item1 / theme.Defeat.Duration);
                    Assert.AreEqual(beat.Item2/12f,mat.GetVector("_BaseMap_ST").z,0.0001f);
                    Assert.Zero(mat.GetFloat("_DissolveAmt"));
                }
                // Light must gather on intact cloth before the first wings open.
                view.SetBossDefeatProgress(theme, 3.50f / theme.Defeat.Duration);
                Assert.Zero(mat.GetFloat("_DissolveAmt"));
                Assert.Greater(mat.GetFloat("_ImpactFlashAmt"), 0.015f);
                view.SetBossDefeatProgress(theme, 5.39f / theme.Defeat.Duration);
                Assert.That(mat.GetFloat("_DissolveAmt"),Is.InRange(0.46f,0.54f));
                view.SetBossDefeatProgress(theme, 1f);
                Assert.AreEqual(1f,mat.GetFloat("_DissolveAmt"));
            }
            finally
            {
                foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
                    Object.DestroyImmediate(renderer.sharedMaterial);
                foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
                    Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FirstWitch_ClaspOpensBeforeTheOuterWingsOnBothSides()
        {
            var effect = typeof(HD2DBattleVfxSystem).Assembly.GetType("RainbowEngine.Unity.Battle.WitchFarewell", true);
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var flight = effect.GetMethod("MakeFlight", flags);
            int lead = (int)effect.GetField("Lead", flags).GetValue(null);
            float center = float.MaxValue, inner = float.MaxValue, left = float.MaxValue, right = float.MaxValue;
            float duration = HD2DBossCinemaCatalog.ResolveTheme(16,true).Defeat.Duration;
            var births = new float[lead];
            for (int i=0; i<=lead; ++i)
            {
                var wing = flight.Invoke(null,new object[]{i,false});
                var type = wing.GetType();
                float x = ((Vector3)type.GetField("Start").GetValue(wing)).x;
                float birth = (float)type.GetField("Birth").GetValue(wing);
                float end = birth + (float)type.GetField("Span").GetValue(wing);
                if (i!=lead) births[i] = birth;
                Assert.Greater(end-birth, 2.0f);
                Assert.LessOrEqual(end,duration+0.001f);
                if (i == lead)
                {
                    Assert.Less(Mathf.Abs(x),0.025f);
                    center = birth;
                }
                else if (x < -0.26f) left = Mathf.Min(left,birth);
                else if (x > 0.26f) right = Mathf.Min(right,birth);
                else inner = Mathf.Min(inner,birth);
            }
            System.Array.Sort(births);
            for (int i = 9; i < births.Length; ++i)
                Assert.Greater(births[i] - births[i-9], 0.18f, "Avoid ten wings starting on the same beat");
            Assert.Greater(center,3.2f, "Allow the streams to converge first");
            Assert.Greater(inner-center,0.55f, "One pair of wings must read before the flock");
            Assert.Greater(Mathf.Min(left,right)-inner,0.65f);
            Assert.Less(Mathf.Max(left,right),duration-2f);
        }

        [Test]
        public void FirstWitch_CloseupReleasesTheForestEvenWhenInterrupted()
        {
            var root = new GameObject("WitchForest");
            try
            {
                var stage = root.AddComponent<HD2DBattleStage>();
                var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                typeof(HD2DBattleStage).GetField("_stageRoot",flags).SetValue(stage,root);
                ParticleSystemRenderer Layer(string name)
                {
                    var go = new GameObject(name,typeof(ParticleSystem));
                    go.transform.SetParent(root.transform,false);
                    return go.GetComponent<ParticleSystemRenderer>();
                }
                var motes = Layer("MistyForestFireflies");
                var leaves = Layer("MistyForestDriftingLeaves");
                var ambient = Layer("Other");
                motes.maxParticleSize = 0.26f;
                leaves.maxParticleSize = 0.11f;
                float otherCap = ambient.maxParticleSize;
                stage.FollowWitchDeparture(Vector3.zero,0.64f);
                stage.FollowWitchDeparture(Vector3.zero,0.8f);
                var look = typeof(HD2DBattleStage).GetField("_camDesiredLook",flags);
                float duration = HD2DBossCinemaCatalog.ResolveTheme(16,true).Defeat.Duration;
                float LookHeight(float seconds)
                {
                    stage.FollowWitchDeparture(Vector3.zero,seconds/duration);
                    return ((Vector3)look.GetValue(stage)).y;
                }
                var fov = typeof(HD2DBattleStage).GetField("_camDesiredFov",flags);
                LookHeight(3.48f);
                float close = (float)fov.GetValue(stage);
                float start = LookHeight(5.66f);
                var startLook = (Vector3)look.GetValue(stage);
                float branch = LookHeight(7.48f);
                float crest = LookHeight(10.94f);
                Assert.That(branch, Is.InRange(start+0.3f,crest-0.7f));
                Assert.That(crest-start,Is.InRange(1.6f,2.4f));
                float pan = ((Vector3)look.GetValue(stage)).x-startLook.x;
                Assert.That(pan,Is.InRange(0.18f,0.40f),"Pan with the crossing, not its individual wingbeats");
                float wide = (float)fov.GetValue(stage);
                Assert.Greater(wide,close,"Open the shot as the flock flies out");
                Assert.AreEqual(crest,LookHeight(11.37f),0.001f,"Keep the fall visible");
                Assert.AreEqual(crest,LookHeight(11.54f),0.001f,"Hold through the catch");
                Assert.AreEqual(crest,LookHeight(11.84f),0.001f,"Keep the burning climb visible");
                Assert.AreEqual(crest,LookHeight(12.44f),0.001f,"Stay wide through the last attempt");
                Assert.Less(LookHeight(13.24f),crest-0.20f,"Follow the final embers");
                Assert.AreEqual(wide,(float)fov.GetValue(stage),0.001f,"Hold the lens through the burn");
                Assert.Less(motes.maxParticleSize,0.003f);
                Assert.Less(leaves.maxParticleSize,0.003f);
                Assert.AreEqual(otherCap,ambient.maxParticleSize);
                typeof(HD2DBattleStage).GetMethod("EndWitchDeparture",flags).Invoke(stage,null);
                Assert.AreEqual(0.26f,motes.maxParticleSize,0.0001f);
                Assert.AreEqual(0.11f,leaves.maxParticleSize,0.0001f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void FirstWitch_LastMothLosesHeightAndExhaustsTheSpell()
        {
            var type = typeof(HD2DBattleVfxSystem).Assembly.GetType("RainbowEngine.Unity.Battle.WitchFarewell",true);
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var path = type.GetMethod("EscapePath", flags);
            var heat = type.GetMethod("SpellHeat", flags);
            var opacity = type.GetMethod("LeadOpacity", flags);
            Vector3 At(float t) => (Vector3)path.Invoke(null,new object[]{t});
            float Heat(float t) => (float)heat.Invoke(null,new object[]{t});
            float Alpha(float t) => (float)opacity.Invoke(null,new object[]{t});
            var first = At(9.16f);
            var miss = At(9.74f);
            var last = At(10.22f);
            // Keep the escape above the cloak. Test the position throughout
            // the banks, not just the endpoints of the flight.
            Assert.Greater(first.y - At(5.66f).y,1.30f);
            Assert.Greater(first.y - At(6.56f).y,1.10f);
            Assert.Greater(At(7.48f).x - At(6.56f).x,0.22f);
            Assert.Less(At(8.41f).x - At(7.48f).x,-0.08f);
            Assert.That(first.x,Is.InRange(0.30f,0.40f),"Cross to the open sky beside the willow");
            Assert.Greater(first.y - miss.y,0.40f);
            Assert.That(last.y,Is.InRange(miss.y + 0.09f, first.y - 0.10f));
            Assert.That(Heat(9.16f),Is.InRange(0.35f,0.55f));
            Assert.Less(Heat(9.61f),0.08f);
            Assert.Greater(Heat(10.38f),0.91f);
            Assert.AreEqual(1f,Alpha(9.74f));
            Assert.Greater(Alpha(11.99f),0.68f,"The last push must still be readable");
            Assert.Zero(Heat(13.40f));
            Assert.Zero(Alpha(13.40f));
            Assert.Greater(At(9.91f).y - miss.y,0.065f);
            Assert.Less(At(10.03f).y,At(9.91f).y - 0.012f);
            Assert.Greater(last.y - At(10.03f).y,0.060f);

            // She is already on fire when the two strokes regain almost all
            // the height lost at the canopy. Both pushes must read in the wide shot.
            float top = At(10.94f).y;
            Assert.Greater(Heat(10.66f),0.90f);
            Assert.Greater(At(10.66f).y - At(10.44f).y,0.14f);
            Assert.Greater(top - At(10.76f).y,0.045f);
            Assert.Greater(top - miss.y,0.39f,"Two recoveries lift the burning wing clear again");
            Assert.That(top,Is.InRange(last.y + 0.12f,first.y));
            Assert.Greater(At(10.94f).x-last.x,0.07f);

            // On fire, she slips, catches, loses purchase and climbs past
            // the original high point. The lens is held for both pushes.
            var dip = At(11.22f);
            var push = At(11.43f);
            var hitch = At(11.54f);
            var peak = At(11.84f);
            Assert.Greater(top-dip.y,0.16f);
            Assert.Greater(push.y-dip.y,0.14f);
            Assert.Greater(push.y-hitch.y,0.03f);
            Assert.Greater(peak.y-hitch.y,0.12f);
            Assert.Greater(peak.y-first.y,0.04f);
            Assert.Greater(peak.x-dip.x,0.12f,"The burned moth is still making headway");
            // Carry lateral momentum through the crest, then bank back to
            // catch the fall. Otherwise this reads like an elevator in profile.
            Assert.Greater(At(12.04f).x-At(11.77f).x,0.025f);
            Assert.Greater(At(12.04f).x-At(12.32f).x,0.073f);

            // A double recoil at the summit, then two slips with a short,
            // desperate catch between them. Sample the torso at actual frame times.
            float Height(int frame) => At(frame/30f).y;
            Assert.Greater(Height(355)-Height(357),0.016f);
            Assert.Greater(Height(360)-Height(357),0.010f);
            Assert.Greater(Height(360)-Height(362),0.009f);
            Assert.Greater(Height(362)-Height(368),0.14f);
            Assert.That(Height(372)-Height(368),Is.InRange(0.020f,0.045f));
            Assert.Greater(Height(374)-Height(382),0.14f);
            Assert.Less(Height(382)-Height(384),0.020f);
            Assert.Less(At(13.38f).y, last.y - 0.50f);
            for(int frame=170; frame<=402; ++frame)
            {
                var delta = At(frame/30f) - At((frame-1)/30f);
                Assert.Less(delta.magnitude,0.04f,$"Discontinuity at {frame}");
                Assert.That(At(frame/30f).x,Is.InRange(-0.18f,0.50f),"Leave the party lane clear");
                if (frame>=275) Assert.That(At(frame/30f).x,Is.InRange(0.14f,0.50f),"Stay over the clearing");
                if(frame>=172 && frame<=274) Assert.Greater(delta.y,0f,"Carry the climb through the banks");
                if(frame>=385) Assert.LessOrEqual(delta.y,0.00001f);
            }
        }

        [Test]
        public void FirstWitch_BurnAdvancesFromTheThinEdgeWithoutRegrowing()
        {
            var type = typeof(HD2DBattleVfxSystem).Assembly.GetType("RainbowEngine.Unity.Battle.WitchFarewell",true);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var burn = type.GetMethod("BurnReach",flags);
            var front = type.GetMethod("SeamSpan",flags);
            var fuel = type.GetMethod("Fuel",flags);
            float Heat(float t, int sign, bool hind=false) => (float)fuel.Invoke(null,new object[]{t,sign,hind});
            foreach (int sign in new[]{1,-1})
            {
                float last = 1f;
                for (int i=256; i<416; ++i)
                {
                    float t = i/30f;
                    float reach = (float)burn.Invoke(null,new object[]{t,sign});
                    float At(float v,bool hind=false) => (float)front.Invoke(null,new object[]{reach,v,hind});
                    float mid = At(0.5f);
                    Assert.That(mid,Is.InRange(0f,last));
                    Assert.LessOrEqual(At(0.94f),mid);
                    Assert.LessOrEqual(mid,At(0.10f));
                    Assert.LessOrEqual(At(0.5f,true),mid);
                    if (i<=298) Assert.AreEqual(1f,mid);
                    if (t>13.12f) Assert.Zero(At(0f));
                    last = mid;
                }
                Assert.Zero(Heat(9.16f,sign));
                Assert.Zero(Heat(13.38f,sign));
                Assert.Zero(Heat(13.38f,sign,true));
            }
            Assert.Greater(Heat(9.16f,0),0.4f);
            Assert.Less(Heat(9.74f,0),0.08f);
            Assert.Greater(Heat(10.47f,1,true),Heat(10.47f,-1,true)+0.45f);
            Assert.Greater(Heat(12.46f,-1),Heat(12.46f,1)+0.33f);
            Assert.Zero(Heat(13.38f,0));
            for (int frame=336; frame<=355; ++frame)
            {
                float t = frame/30f;
                Assert.Greater(Heat(t,1),0.8f,"Both pushes must happen with a burning edge");
                Assert.Greater(Heat(t,-1),0.40f);
                float strong = (float)burn.Invoke(null,new object[]{t,-1});
                float weak = (float)burn.Invoke(null,new object[]{t,1});
                Assert.Less(strong,weak-0.11f);
                Assert.Greater((float)front.Invoke(null,new object[]{strong,0.5f,false}),0.67f);
                Assert.Greater((float)front.Invoke(null,new object[]{weak,0.5f,false}),0.33f);
            }
        }

        [Test]
        public void FirstWitch_FlashReleasesTheClaspThenClearsTheFlock()
        {
            var type = typeof(HD2DBattleVfxSystem).Assembly.GetType("RainbowEngine.Unity.Battle.WitchFarewell",true);
            var flash = type.GetMethod("BurstLight",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            float LightAt(float t) => (float)flash.Invoke(null,new object[] { t });
            Assert.Zero(LightAt(3.53f));
            Assert.Greater(LightAt(3.77f),0.98f);
            Assert.Less(LightAt(3.99f),0.24f);
            Assert.Zero(LightAt(4.15f));
        }

        [Test]
        public void FirstWitch_EmberGustsVaryAcrossBattlesButStayStableWhenSeeking()
        {
            var type = typeof(HD2DBattleVfxSystem).Assembly.GetType("RainbowEngine.Unity.Battle.WitchFarewell+EmberDraft",true);
            var movement = type.GetMethod("Displacement");
            var previous = Vector3.zero;
            var carry = type.GetMethod("Carry");
            var phase = type.GetMethod("FallTime");
            bool left = false, right = false;
            for (int i = 0; i < 32; i++)
            {
                var air = System.Activator.CreateInstance(type,i);
                Vector3 Offset(float t) => (Vector3)movement.Invoke(air,new object[] { t });
                var lift = Offset(12.82f);
                Assert.Greater(lift.y,0f);
                Assert.AreNotEqual(previous,lift);
                Assert.Zero(Offset(10.63f).magnitude);
                Assert.Zero(Offset(13.38f).magnitude);
                Assert.AreEqual(lift,Offset(12.82f));
                previous = lift;
                float Drift(float t) => (float)carry.Invoke(air,new object[] { t });
                float TimeAt(float t) => (float)phase.Invoke(air,new object[] { t });
                Assert.Zero(Drift(10.64f));
                left |= Drift(12.80f) < -0.045f;
                right |= Drift(12.80f) > 0.045f;
                Assert.AreEqual(Drift(13.38f),Drift(13.70f),0.0001f);
                for (int j = 320; j <= 402; ++j)
                {
                    float step = TimeAt(j/30f) - TimeAt((j-1)/30f);
                    Assert.That(step,Is.InRange(0.025f,0.042f));
                    Assert.Less(Mathf.Abs(Drift(j/30f)-Drift((j-1)/30f)),0.026f);
                }
            }
            Assert.IsTrue(left && right,"The current can carry the moth either way");
        }

        // Fixed seeds cover both weak-wing reflexes without rerolling CI.
        private static readonly int[] LastWingSeeds = new[] {0,75,-1530,62485}
            .Concat(Enumerable.Range(1,48).Select(i => i*43173)).ToArray();

        [TestCaseSource(nameof(LastWingSeeds))]
        public void FirstWitch_LastMothKeepsBothWingTipsWhileTurningTransparent(int seed)
        {
            var type = typeof(HD2DBattleVfxSystem).Assembly.GetType("RainbowEngine.Unity.Battle.WitchFarewell",true);
            var parent = new GameObject("WitchGlide");
            var fx = (System.IDisposable)System.Activator.CreateInstance(type,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null,new object[] {parent.transform,null,Vector3.zero,1f,seed},null);
            try
            {
                var render = type.GetMethod("Render");
                var mesh = parent.GetComponentInChildren<MeshFilter>().sharedMesh;
                float duration = HD2DBossCinemaCatalog.ResolveTheme(16,true).Defeat.Duration;
                float previous = 1f;
                var data = new System.Collections.Generic.List<Vector4>();
                var spans = new float[406];
                for (int frame=201; frame<spans.Length; ++frame)
                {
                    render.Invoke(fx,new object[] {frame/30f/duration});
                    mesh.GetUVs(0,data);
                    // Measure along each spar. The span between tips must
                    // close and open during the burn without scaling the moth.
                    var ribs = Enumerable.Range(0,data.Count).Where(k =>
                        data[k].z == 19f && data[k].y == 0f).ToArray();
                    var tips = ribs.Where(k => data[k].x == 1f).ToArray();
                    Assert.AreEqual(2,tips.Length);
                    var vertices = mesh.vertices;
                    var colors = mesh.colors;
                    float length = 0;
                    for (int j=1; j<ribs.Length; j++)
                    {
                        int k = ribs[j];
                        if (data[k].x == 0f) { length=0; continue; }
                        length += Vector3.Distance(vertices[k],vertices[ribs[j-1]]);
                        if (data[k].x == 1f)
                            Assert.That(length,Is.InRange(0.16f,0.205f),$"Spar at {frame}: {length}");
                    }
                    float width = Vector3.Distance(vertices[tips[0]],vertices[tips[1]]);
                    spans[frame] = width;
                    if (frame>201) Assert.Less(Mathf.Abs(width-spans[frame-1]),0.101f,$"Jump at {frame}");
                    float alpha = colors[tips[0]].a;
                    Assert.AreEqual(alpha,colors[tips[1]].a);
                    Assert.That(alpha,Is.InRange(previous-0.06f,previous+0.0001f));
                    if (frame == 292) Assert.Greater(alpha,0.99f);
                    if (frame == 369) Assert.That(alpha,Is.InRange(0.46f,0.55f));
                    previous = alpha;
                }
                Assert.Zero(previous);
                // At 30 fps a closed silhouette must last long enough to see
                // and visibly open before the body reaches each local peak.
                void Stroke(int start, int end, float maxFold)
                {
                    float closed = spans.Skip(start).Take(4).OrderBy(w => w).ElementAt(1);
                    float open = spans.Skip(end-2).Take(3).Max();
                    Assert.Less(closed,maxFold,$"Fold at {start}");
                    Assert.Greater(open,0.29f,$"Downstroke at {end}");
                }
                Stroke(203,210,0.168f);
                Stroke(212,218,0.215f);
                // Four more beats under the high branches, then one missed
                // stroke. The second bank needs a visibly open glide.
                Stroke(221,229,0.28f);
                Stroke(235,241,0.17f);
                Stroke(244,250,0.24f);
                Stroke(253,260,0.20f);
                float miss = spans.Skip(274).Take(5).Min();
                Assert.Greater(spans[269]-miss,0.095f);
                Assert.Greater(spans[285]-miss,0.095f);
                Stroke(290,297,0.136f);
                Stroke(299,306,0.136f);
                Stroke(311,319,0.125f);
                Stroke(322,328,0.215f);
                Stroke(335,341,0.215f);
                Stroke(345,353,0.245f);
                float finalTwitch = spans.Skip(366).Take(4).Min();
                Assert.Greater(spans[363]-finalTwitch,0.080f);
                Assert.Greater(spans[374]-finalTwitch,0.035f);
                var reach = type.GetMethod("BurnReach",System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                float Scorch(float t, int side) => (float)reach.Invoke(null,new object[] {t,side});
                // The stronger wing still has pigment when the last half-beat
                // starts. Both membranes are consumed before the trail fades.
                Assert.Less(Scorch(12.3f,-1),0.55f);
                Assert.Greater(Scorch(12.3f,1),0.80f);
                Assert.AreEqual(1f,Scorch(13.10f,-1));
                Assert.AreEqual(1f,Scorch(13.10f,1));
            }
            finally
            {
                foreach (var renderer in parent.GetComponentsInChildren<MeshRenderer>())
                    Object.DestroyImmediate(renderer.sharedMaterial);
                foreach (var filter in parent.GetComponentsInChildren<MeshFilter>())
                    Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(parent);
                fx.Dispose();
            }
        }

        [TestCase(30)]
        [TestCase(60)]
        public void FirstWitch_FollowsTwelveCelsAndRestoresSheetOnInterrupt(int fps)
        {
            HD2DSpriteSource.SetUseHDAssets(true, notify: false);
            var go = new GameObject("WitchExit");
            try
            {
                var view = go.AddComponent<HD2DBattleActorView>();
                view.SetEnemyDef(LoadRc1Database().GetActor(16));
                view.InitEnemy(0,null,Vector3.zero,isBossOrElite:true);
                var theme = HD2DBossCinemaCatalog.ResolveTheme(16,true);
                var mat = go.GetComponent<MeshRenderer>().sharedMaterial;
                var original = mat.GetTexture("_BaseMap");
                var normals = mat.GetTexture("_NormalMap");
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var idleTick = view.GetType().GetMethod("TickBossPoseAnimation",flags);
                view.BeginBossDefeat(theme);
                var strip = (Texture2D)mat.GetTexture("_BaseMap");
                Assert.AreEqual(12*336,strip.width);
                Assert.AreEqual(294,strip.height);
                Assert.AreEqual(strip.width,mat.GetTexture("_NormalMap").width);
                int prev = -1;
                float[] starts = new float[12];
                float release = -1, finish = -1;
                for (int i=0; i<=Mathf.CeilToInt(theme.Defeat.Duration * fps); ++i)
                {
                    float seconds = i/(float)fps;
                    view.SetBossDefeatProgress(theme,seconds/theme.Defeat.Duration);
                    float erosion = mat.GetFloat("_DissolveAmt");
                    if (release < 0 && erosion > 0) release = seconds;
                    if (finish < 0 && erosion >= 1) finish = seconds;
                    idleTick.Invoke(view,new object[]{0.51f});
                    var uv = mat.GetVector("_BaseMap_ST");
                    Assert.AreEqual(1f/12,uv.x);
                    int frame = Mathf.RoundToInt(uv.z*12);
                    Assert.That(frame,Is.InRange(prev,prev+1));
                    if (frame!=prev)
                    {
                        starts[frame] = seconds;
                        int floor = 0;
                        while (floor<294 && !strip.GetPixels(frame*336,floor,336,1).Any(c=>c.a>0.5f)) ++floor;
                        Assert.That(floor,Is.InRange(6,9));
                    }
                    prev=frame;
                }
                Assert.AreEqual(11,prev);
                Assert.That(starts[8]-starts[5], Is.InRange(0.45f,0.65f), "Bending to landing");
                Assert.That(starts[10]-starts[8], Is.InRange(0.56f,0.70f), "Settle before mantle lift");
                Assert.GreaterOrEqual(release-starts[11], 1.30f, "Converge on the clasp before the mantle separates");
                Assert.Greater(finish-release, 3.0f, "Allow the center-to-tip wave to travel");
                Assert.Greater(theme.Defeat.Duration-finish, 2.4f, "Allow the flock to disperse");
                view.GetType().GetMethod("EndWitchFarewell",flags).Invoke(view,null);
                Assert.AreSame(original,mat.GetTexture("_BaseMap"));
                Assert.AreSame(normals,mat.GetTexture("_NormalMap"));
                Assert.AreEqual(1f/12,mat.GetVector("_BaseMap_ST").x);
                Assert.Zero(mat.GetFloat("_DissolveAmt"));
            }
            finally
            {
                foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
                    Object.DestroyImmediate(renderer.sharedMaterial);
                foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
                    Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FirstWitch_KeepsNormalIdleAndTelegraphAtAnyHealth()
        {
            HD2DSpriteSource.SetUseHDAssets(true, notify: false);
            var go = new GameObject("WitchIdle");
            try
            {
                var view = go.AddComponent<HD2DBattleActorView>();
                view.SetEnemyDef(LoadRc1Database().GetActor(16));
                view.InitEnemy(0, null, Vector3.zero, isBossOrElite: true);
                var mat = go.GetComponent<MeshRenderer>().sharedMaterial;
                int Cell() => Mathf.RoundToInt(12 * mat.GetVector("_BaseMap_ST").z);
                Assert.AreEqual(0, Cell());
                var tick = typeof(HD2DBattleActorView).GetMethod("TickBossPoseAnimation",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.NotNull(tick);
                foreach (int phase in new[] { 2, 3 })
                {
                    view.SetBossPhaseRim(phase, Color.magenta);
                    const int rest = 0;
                    Assert.AreEqual(rest, Cell());
                    view.SetBossTelegraphAura(true, Color.green);
                    Assert.AreEqual(BossBattlePose.Idle, view.CurrentBossPose);
                    Assert.AreEqual(rest, Cell());
                    view.SetBossPose(BossBattlePose.Hurt, true);
                    Assert.AreEqual(11, Cell());
                    view.RestoreIdleOrGuardPose();
                    Assert.AreEqual(rest, Cell());
                    view.SetBossPose(BossBattlePose.Charge, true);
                    Assert.AreEqual(5, Cell());
                    view.SetBossPose(BossBattlePose.Release, true);
                    Assert.AreEqual(10, Cell());
                    view.RestoreIdleOrGuardPose();
                    Assert.AreEqual(6, Cell());
                    tick.Invoke(view, new object[] { 0.12f });
                    Assert.AreEqual(rest, Cell());
                    tick.Invoke(view, new object[] { 0.55f });
                    Assert.AreEqual(1, Cell(), "Normal second breathing frame");
                    view.SetBossPose(BossBattlePose.Idle, true);
                }
                Assert.IsFalse(HD2DBossCinemaCatalog.ShowsHealthPhases(16));
            }
            finally
            {
                foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
                    Object.DestroyImmediate(renderer.sharedMaterial);
                foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
                    Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FirstWitch_BriarStartsOnTheDisplayedFingerAfterTheWristTurns()
        {
            HD2DSpriteSource.SetUseHDAssets(true, notify: false);
            var go = new GameObject("BriarOrigin");
            try
            {
                var view = go.AddComponent<HD2DBattleActorView>();
                view.SetEnemyDef(LoadRc1Database().GetActor(16));
                view.InitEnemy(0,null,new Vector3(-3,0,1),isBossOrElite:true);
                var type = typeof(HD2DBattleActorView);
                var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var origin = type.GetProperty("WitchBriarOrigin",flags);
                var pointing = type.GetProperty("IsPointingBriar",flags);
                Vector3 InCell() => go.transform.InverseTransformPoint((Vector3)origin.GetValue(view)) * (294f/view.BillboardHeight);
                view.SetBossPose(BossBattlePose.Charge,true);
                view.SetBossPose(BossBattlePose.Release);
                Assert.IsFalse((bool)pointing.GetValue(view));
                Assert.Less(Vector3.Distance(InCell(),new Vector3(75,175,-5)),0.25f);
                type.GetMethod("TickBossPoseAnimation",flags).Invoke(view,new object[]{0.12f});
                go.transform.rotation = Quaternion.Euler(14,0,4);
                Assert.IsTrue((bool)pointing.GetValue(view));
                Assert.Less(Vector3.Distance(InCell(),new Vector3(82,138,-5)),0.25f);
            }
            finally
            {
                foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
                    Object.DestroyImmediate(renderer.sharedMaterial);
                foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
                    Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FirstWitch_MendStemKeepsItsDepthThroughGrowthAndSway()
        {
            var point = typeof(HD2DBattleVfxSystem).GetMethod("HerbPoint",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(point);
            var inverseTilt = Quaternion.Inverse(Quaternion.Euler(14f,0,0));
            foreach (float t in new[] { 0.1f,0.33f,0.56f,0.77f,0.92f })
            for (int k=0;k<=26;k++)
            {
                float Depth(int i) => (inverseTilt*(Vector3)point.Invoke(null,
                    new object[] { i,k/26f,t })).z;
                // Includes a margin for the blade and flower tips either side.
                Assert.Less(Depth(0),-0.09f);
                for (int rear=1;rear<8;rear++) Assert.Greater(Depth(rear),0.07f);
            }
        }

        [Test]
        public void FirstWitch_BriarTravelsForwardFromHandToTarget()
        {
            var path = typeof(HD2DBattleVfxSystem).GetMethod("BriarPath",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var target = new Vector3(6.25f,-1.7f,1.23f);
            Vector3 At(float t) => (Vector3)path.Invoke(null,new object[]{target,t});
            Assert.Less(At(0).magnitude,0.0001f);
            Assert.Less((At(1)-target).magnitude,0.0001f);
            for(int i=0;i<30;i++)
                Assert.Greater(At((i+1)/30f).x,At(i/30f).x);
            Assert.Greater(At(0.5f).y,target.y*0.5f);
            Assert.Less(At(0.5f).z,target.z*0.5f);
        }

        [Test]
        public void FirstWitch_EruptedFlameHasDepthAndAClosedOutwardSurface()
        {
            var build = typeof(HD2DBattleVfxSystem).GetMethod("BuildWitchFlameMesh",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(build);
            var mesh = (Mesh)build.Invoke(null, null);
            try
            {
                Assert.Greater(mesh.bounds.size.z, 0.5f*mesh.bounds.size.x);
                var p = mesh.vertices;
                var tri = mesh.triangles;
                var edges = new System.Collections.Generic.HashSet<(int, int)>();
                float volume = 0;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    volume += Vector3.Dot(p[tri[i]], Vector3.Cross(p[tri[i+1]],p[tri[i+2]])) / 6f;
                    for (int k = 0; k < 3; k++)
                        Assert.True(edges.Add((tri[i+k], tri[i+(k+1)%3])), "Duplicate or inverted edge");
                }
                Assert.Greater(volume, 0.05f);
                foreach (var edge in edges)
                    Assert.True(edges.Contains((edge.Item2, edge.Item1)), "Open seam");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void FirstWitch_HellfireParticleMaterialIsInPlayerResources()
        {
            var shader = Resources.Load<Shader>("Shaders/HD2DWitchCinder");
            Assert.IsNotNull(shader);
            Assert.AreEqual("RainbowEngine/HD2DWitchCinder", shader.name);
            Assert.IsNotNull(Resources.Load<Texture2D>("VFX/FloorDecals/floor_cracks_magma"));
            var floor = Resources.Load<Shader>("Shaders/HD2DWitchMoth");
            Assert.IsNotNull(floor);
            Assert.GreaterOrEqual(floor.FindPropertyIndex("_Rock"), 0);
        }

        [Test]
        public void WitchPalmFire_UsesVolumeNoiseWithoutAFlameSprite()
        {
            var shader = Resources.Load<Shader>("Shaders/HD2DWitchFireVolume");
            Assert.IsNotNull(shader);
            int flow = shader.FindPropertyIndex("_FlowField");
            Assert.GreaterOrEqual(flow, 0);
            Assert.AreEqual(UnityEngine.Rendering.TextureDimension.Tex3D, shader.GetPropertyTextureDimension(flow));
            for (int i = 0; i < shader.GetPropertyCount(); ++i)
                if (shader.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Texture)
                    Assert.AreNotEqual(UnityEngine.Rendering.TextureDimension.Tex2D, shader.GetPropertyTextureDimension(i));
        }

        [Test]
        public void WitchVariants_DisperseAndReturnOnDifferentFronts()
        {
            var first = HD2DBossCinemaCatalog.ResolveTheme(16, true).Defeat;
            var second = HD2DBossCinemaCatalog.ResolveTheme(25, false).Defeat;
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/HD2DWitchMoth"));
            Assert.AreEqual(BossExit.NightMoths, first.Motion);
            Assert.AreEqual(BossExit.CovenReturn, second.Motion);
            Assert.AreNotEqual(first.Front, second.Front);
            var sprite = Resources.Load<Shader>("Shaders/NeoPixelSpriteLit");
            Assert.IsNotNull(sprite);
            Assert.GreaterOrEqual(sprite.FindPropertyIndex("_BossErosion"), 0);
            foreach (var brush in new[] { "p_star4", "ult_void_spatial_rift_1024" })
                Assert.IsNotNull(Resources.Load<Texture2D>("VFX/Particles/" + brush));
        }

        [Test]
        public void BossPhaseThresholds_StrictlyFollow50And25PercentBoundaries()
        {
            Assert.AreEqual(1, HD2DBossCinemaCatalog.ComputePhaseFromHp(2500, 2500));
            Assert.AreEqual(1, HD2DBossCinemaCatalog.ComputePhaseFromHp(1251, 2500));
            Assert.AreEqual(2, HD2DBossCinemaCatalog.ComputePhaseFromHp(1250, 2500));
            Assert.AreEqual(2, HD2DBossCinemaCatalog.ComputePhaseFromHp(626, 2500));
            Assert.AreEqual(3, HD2DBossCinemaCatalog.ComputePhaseFromHp(625, 2500));
            Assert.AreEqual(3, HD2DBossCinemaCatalog.ComputePhaseFromHp(1, 2500));
            Assert.AreEqual(0, HD2DBossCinemaCatalog.ComputePhaseFromHp(0, 2500));
        }

        [Test]
        public void PeekEnemyNextSkillId_IsStrictlyReadOnly_AndClassifiesWitchTelegraphs()
        {
            var db = LoadRc1Database();
            var state = CreateTestPartyState(db);
            var session = new BattleSession(db, state, new[] { 16 }, canRun: false, loseIsGameOver: true, new SeededRandomSource(42));

            // Witch #16 SkillsOrAi = [161, 0, 165, 164, 0, 161]
            int firstPeek = session.PeekEnemyNextSkillId(0);
            int secondPeek = session.PeekEnemyNextSkillId(0);
            int thirdPeek = session.PeekEnemyNextSkillId(0);

            Assert.AreEqual(161, firstPeek, "Witch Turn-1 skill should be #161 (Dark Storm)");
            Assert.AreEqual(firstPeek, secondPeek, "PeekEnemyNextSkillId must NOT mutate AiCycleIndex");
            Assert.AreEqual(firstPeek, thirdPeek, "PeekEnemyNextSkillId must remain idempotent");

            var witch = session.Enemies[0];
            int[] cycle = { 161, 0, 165, 164, 0, 161 };
            foreach (int hp in new[] { witch.MaxHp, witch.MaxHp / 2, witch.MaxHp / 4, 1 })
            {
                witch.Hp = hp;
                for (int turn = 0; turn < cycle.Length; turn++)
                {
                    witch.AiCycleIndex = turn;
                    Assert.AreEqual(cycle[turn], session.PeekEnemyNextSkillId(0), $"HP {hp} turn {turn}");
                }
            }

            var darkInfo = HD2DBossCinemaCatalog.ClassifyTelegraph(161, db.GetItem(161));
            Assert.IsTrue(darkInfo.IsActive);
            Assert.AreEqual("暗", darkInfo.SealGlyph);

            var healInfo = HD2DBossCinemaCatalog.ClassifyTelegraph(165, db.GetItem(165));
            Assert.IsTrue(healInfo.IsActive);
            Assert.IsTrue(healInfo.IsHealOrSupport);
            Assert.AreEqual("愈", healInfo.SealGlyph);

            var normalInfo = HD2DBossCinemaCatalog.ClassifyTelegraph(0, null);
            Assert.IsFalse(normalInfo.IsActive);
        }

        [Test]
        public void OnlyFirstWitch_OptsInEvenWhenAnotherBossSharesHerArtwork()
        {
            var db = LoadRc1Database();
            var state = CreateTestPartyState(db);
            var session = new BattleSession(db, state, new[] { 25, 16 }, canRun: false, loseIsGameOver: true, new SeededRandomSource(7));
            Assert.AreEqual(1, HD2DBossCinemaCatalog.ResolvePrimaryBossIndex(session));
            Assert.AreEqual(1, HD2DBossCinemaCatalog.CountAliveCinemaBosses(session));
            Assert.IsFalse(HD2DBossCinemaCatalog.IsCinemaBoss(session.Enemies[0]));
            session.Enemies[1].Hp = 0;
            Assert.AreEqual(-1, HD2DBossCinemaCatalog.ResolvePrimaryBossIndex(session));
            Assert.IsTrue(HD2DBossCinemaCatalog.HasAnyCinemaBoss(session));

            foreach (var def in db.Actors.Values)
                if (def.IsBoss) Assert.AreEqual(def.Id == 16, HD2DBossCinemaCatalog.IsEnabledFor(def.Id));
        }

        [Test]
        public void PrimaryBossResolution_PromotesOnlyEnabledBossesOnDefeat()
        {
            var db = LoadRc1Database();
            var state = CreateTestPartyState(db);
            // Two copies of the approved encounter exercise the header handover.
            var session = new BattleSession(db, state, new[] { 16, 16 }, canRun: false, loseIsGameOver: true, new SeededRandomSource(7));

            Assert.AreEqual(0, HD2DBossCinemaCatalog.ResolvePrimaryBossIndex(session));
            Assert.AreEqual(2, HD2DBossCinemaCatalog.CountAliveCinemaBosses(session));
            Assert.AreEqual(1, HD2DBossCinemaCatalog.CountAliveCinemaBosses(session, excludeEnemyIndex: 0));

            // Simulate first Boss defeated -> Top Boss Header automatically promotes Boss #1!
            session.Enemies[0].Hp = 0;
            Assert.AreEqual(1, HD2DBossCinemaCatalog.ResolvePrimaryBossIndex(session));
            Assert.AreEqual(0, HD2DBossCinemaCatalog.CountAliveCinemaBosses(session, excludeEnemyIndex: 1));
        }

        [Test]
        public void BattleHud_TopBossVitalHeader_ActivatesOnlyForBossBattles_AndTogglesIntroCleanly()
        {
            var db = LoadRc1Database();
            var state = CreateTestPartyState(db);
            var go = new GameObject("TestBossHudHost");
            try
            {
                var hud = go.AddComponent<HD2DBattleHud>();
                hud.Initialize(null);

                // 1. Standard wild battle -> Top Boss Header stays inactive
                var wildSess = new BattleSession(db, state, new[] { 31, 32 }, canRun: true, loseIsGameOver: false, new SeededRandomSource(1));
                hud.BindBattle(db, state, wildSess, null, false);
                Assert.IsFalse(hud.HasActiveTopBossHeader, "Wild battle should not activate Top Boss Vital Header");

                var otherBoss = new BattleSession(db, state, new[] { 27, 28 }, canRun: false, loseIsGameOver: true, new SeededRandomSource(3));
                hud.BindBattle(db, state, otherBoss, null, false);
                Assert.IsFalse(hud.HasActiveTopBossHeader);
                Assert.IsFalse(HD2DBossCinemaCatalog.HasAnyCinemaBoss(otherBoss));

                // 2. Witch Boss battle -> Top Boss Vital Header activates on Enemy 0
                var bossSess = new BattleSession(db, state, new[] { 16 }, canRun: false, loseIsGameOver: true, new SeededRandomSource(2));
                hud.BindBattle(db, state, bossSess, null, false);
                Assert.IsTrue(hud.HasActiveTopBossHeader, "Boss battle should activate Top Boss Vital Header");
                Assert.AreEqual(0, hud.PrimaryBossHeaderEnemyIndex);

                foreach (string id in new[] { "Notch_50", "NotchGem_50", "Notch_25", "NotchGem_25", "BossPhasePips" })
                {
                    var mark = System.Array.Find(go.GetComponentsInChildren<Transform>(true), tr => tr.name == id);
                    Assert.NotNull(mark, id);
                    Assert.IsFalse(mark.gameObject.activeSelf, id);
                }

                // 3. Boss Intro overlay toggles & restores cleanly
                var boss = bossSess.Enemies[0];
                var theme = HD2DBossCinemaCatalog.ResolveTheme(boss.ActorId, true);
                hud.ShowBossIntroOverlay(boss.BossTitle, boss.Name, theme.PrimaryColor, true);
                Assert.IsTrue(hud.IsBossIntroOverlayVisible);
                hud.HideBossIntroOverlay(restoreBattleChrome: true);
                Assert.IsFalse(hud.IsBossIntroOverlayVisible);

                boss.Hp = 0;
                hud.SetFinisherLetterbox(true);
                hud.BindOrRefreshPrimaryBossHeader();
                hud.SetFinisherLetterbox(false);
                Assert.IsFalse(hud.HasActiveTopBossHeader);
                Assert.AreEqual(-1, hud.PrimaryBossHeaderEnemyIndex);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GiantWitchBoss_Has12FrameWitchActionSheetAndRealTime3DVfxAssets()
        {
            HD2DSpriteSource.SetUseHDAssets(true, notify: false);
            var sheet = HD2DSpriteSource.LoadBossBattlePoseSheet(16);
            Assert.IsNotNull(sheet.Texture, "Witch (#16) giant 12-frame sheet HD/fighter/boss_battle_16.png must load");
            Assert.AreEqual(12, sheet.Cols, "Smooth Giant Witch sheet must have 12 columns (IdleA/B, IntroShroud, IntroReveal, Curl, Lift, Recover, ToStrike, Strike, ToRelease, Release, Hurt)");
            Assert.AreEqual(4032, sheet.Texture.width, "Witch giant pose sheet width should be 12x336 = 4032px");
            Assert.AreEqual(294, sheet.Texture.height, "Witch giant pose sheet height should be 294px (cinema detail)");
            Assert.IsNotNull(sheet.NormalMap, "Witch giant pose sheet must include baked NeoPixel normal map");
            Assert.AreEqual(sheet.Texture.width, sheet.NormalMap.width);
            Assert.AreEqual(sheet.Texture.height, sheet.NormalMap.height);

            var particleShader = Resources.Load<Shader>("Shaders/HD2DParticleUnlit");
            Assert.IsNotNull(particleShader, "Standalone-safe Shaders/HD2DParticleUnlit must exist in Resources to prevent square particle regressions");

            var ribbonShader = Resources.Load<Shader>("Shaders/HD2DBossRibbonVfx");
            Assert.IsNotNull(ribbonShader, "Standalone-safe Shaders/HD2DBossRibbonVfx must exist in Resources for real-time 3D Boss Cinema VFX");

            string[] atomicAssets =
            {
                "ring_witch_intro", "ring_storm_tempest",
                "brush_tornado_vortex", "brush_energy_ribbon", "brush_fissure_lance",
                "atlas_witch_fire_4x1", "atlas_violet_wisp_4x1", "atlas_cursed_leaf_4x1", "atlas_crystal_shard_4x1",
            };
            for (int i = 0; i < atomicAssets.Length; i++)
            {
                var tex = Resources.Load<Texture2D>("VFX/BossWitch3D/" + atomicAssets[i]);
                Assert.IsNotNull(tex, $"Missing BossWitch3D real-time atomic VFX asset: {atomicAssets[i]}");
            }
        }
    }
}
