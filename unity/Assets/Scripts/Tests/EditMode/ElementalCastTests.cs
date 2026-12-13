using NUnit.Framework;
using RainbowEngine.Unity.Battle;
using RainbowEngine.Unity.HD2D;
using UnityEngine;

namespace RainbowEngine.Core.Tests
{
    public sealed class ElementalCastTests
    {
        [TestCase(40, CastElement.Fire)]
        [TestCase(44, CastElement.Wind)]
        [TestCase(47, CastElement.Lightning)]
        [TestCase(50, CastElement.Blast)]
        public void PlayerSpellTiersGrowFromChantToExtensionToRaisedWand(int first, CastElement expected)
        {
            bool sustained = expected == CastElement.Wind || expected == CastElement.Lightning;
            var poses = new[] { HeroBattlePose.CastChant, HeroBattlePose.AttackStrike,
                sustained ? HeroBattlePose.CastChant : HeroBattlePose.CastRelease };
            float previous = 0;
            for (int i = 0; i < poses.Length; ++i)
            {
                var cast = ElementalCast.Resolve(first + i, true);
                Assert.AreEqual(expected, cast.Element);
                Assert.AreEqual(i + 1, cast.Tier);
                Assert.Greater(cast.RadiusInHeights, previous);
                previous = cast.RadiusInHeights;
                Assert.AreEqual(sustained && i == 2, cast.Channels);
                Assert.AreEqual(poses[i], cast.ChargePose);
                Assert.AreEqual(i == 1 ? HeroBattlePose.AttackStrike : HeroBattlePose.CastRelease, cast.ReleasePose);
                Assert.IsFalse(ElementalCast.Resolve(first + i, false).Enabled);
            }
        }

        [TestCase(1f, false)]
        [TestCase(1f, true)]
        [TestCase(2f, false)]
        [TestCase(2f, true)]
        public void ChantFollowsEveryContactThenFadesBeforeRecovery(float speed, bool thunder)
        {
            float hit = thunder ? ThunderRoll.Opening : .34f;
            float release = thunder ? 2.484f : 2.03f;
            var chant = new StormChant(thunder, speed, hit, 1f);
            chant.Launch(1.055f); // actual end of the initial wait
            var hits = new StormHitSequence(310, 610, 300, thunder);
            Assert.AreEqual(0, chant.Pulse(-.01f));
            for (int i = 0; i < hits.Count; ++i)
            {
                float offset = hits.Offset(i);
                Assert.AreEqual(offset, chant.Age(1.055f + (hit + offset) / speed), .0001f);
                Assert.AreEqual(1f, chant.Visibility(offset));
                Assert.Greater(chant.Pulse(offset), chant.Pulse(offset - .05f));
                Assert.AreEqual(i == hits.Count - 1, offset >= chant.RaiseAt);
            }
            Assert.AreEqual(hits.Offset(hits.Count - 1), chant.LastContact);
            Assert.AreEqual(1f, chant.Pulse(chant.LastContact));
            Assert.AreEqual(0f, chant.Visibility(chant.LastContact + StormChant.Fade), .0001f);
            Assert.Less(hit + chant.LastContact + StormChant.Fade + .18f, release);
        }

        [Test]
        public void UnrelatedSpellsKeepTheirExistingCharge()
        {
            foreach (int id in new[] { 0, 39, 43, 53, 168, 169, 171, 174 })
                Assert.IsFalse(ElementalCast.Resolve(id, true).Enabled, $"skill {id}");
        }

        [TestCase("HD2DCastSigil")]
        [TestCase("HD2DTempest")]
        public void CastingShadersLoadAndCompile(string name)
        {
            var shader = Resources.Load<Shader>("Shaders/" + name);
            Assert.IsNotNull(shader);
            Assert.AreEqual("RainbowEngine/" + name, shader.name);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader));
        }
    }
}
