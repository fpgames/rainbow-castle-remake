using NUnit.Framework;
using RainbowEngine.Unity.Battle;
using UnityEngine;

namespace RainbowEngine.Core.Tests
{
    public sealed class BattleStormImpactTests
    {
        [TestCase(310, 6000, 5690, 62, 93, 155)]
        [TestCase(309, 6000, 5691, 61, 93, 155)]
        [TestCase(3, 5, 2, 1, 1, 1)]
        [TestCase(310, 1, 0, 62, 93, 155)]
        [TestCase(310, 100, 0, 62, 93, 155)]
        public void StormSharesPreserveResolvedDamageAndDoNotKillEarly(
            int damage, int before, int after, int a, int b, int c)
        {
            var hits = new StormHitSequence(damage, before, after);
            Assert.AreEqual(a, hits.Damage(0));
            Assert.AreEqual(b, hits.Damage(1));
            Assert.AreEqual(c, hits.Damage(2));
            Assert.AreEqual(damage, hits.Damage(0) + hits.Damage(1) + hits.Damage(2));
            Assert.That(hits.HpAfter(0), Is.InRange(after+1, before));
            Assert.That(hits.HpAfter(1), Is.InRange(after+1, hits.HpAfter(0)));
            Assert.AreEqual(after, hits.HpAfter(2));
            if (before - after == damage)
            {
                Assert.AreEqual(before-a, hits.HpAfter(0));
                Assert.AreEqual(before-a-b, hits.HpAfter(1));
            }
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void ThunderStartsOnImpactThenReboundsAndReturnsToRest(int fps)
        {
            var shake = new BattleCameraShake();
            var kick = new Vector2(.0266f, -.19f);
            float dt = 1f / fps;
            shake.Impact(kick, .42f);
            Assert.AreEqual(kick, shake.Tick(dt));
            float rebound = 0;
            for (int i=1; i<fps; i++)
            {
                Vector2 offset = shake.Tick(dt);
                Assert.LessOrEqual(offset.magnitude, .20f);
                rebound = Mathf.Max(rebound, offset.y);
                if ((float)i / fps > .43f) Assert.AreEqual(Vector2.zero, offset);
            }
            Assert.Greater(rebound, .07f);
        }

        [Test]
        public void WindImpulseAndRecoilIncreaseOnEachBeat()
        {
            var camera = new BattleCameraShake();
            float previous = 0;
            for (int beat = 0; beat < 3; beat++)
            {
                var hit = BattleCameraShake.WindKick(beat, .068f);
                camera.Impact(hit, .22f);
                float peak = camera.Tick(1f/30).magnitude;
                Assert.Greater(peak, previous * 1.65f);
                Assert.LessOrEqual(peak, .24f);
                Assert.AreEqual(Vector2.zero, BattleCameraShake.WindKick(beat, 0));
                previous = peak;
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BeatTotalsNeverLoseDamageOrCausePrematureCollapse(bool thunder)
        {
            foreach (int amount in new[] { 1, 2, 3, 4, 5, 6, 15, 349, 350, int.MaxValue })
            foreach (int hp in new[] { 1, 100, 6000, int.MaxValue })
            {
                int final = System.Math.Max(0, hp - amount);
                var seq = new StormHitSequence(amount, hp, final, thunder);
                long sum = 0;
                int remaining = hp;
                for (int i=0; i<seq.Count; i++)
                {
                    Assert.GreaterOrEqual(seq.Damage(i), amount >= seq.Count ? 1 : 0);
                    sum += seq.Damage(i);
                    Assert.LessOrEqual(seq.HpAfter(i), remaining);
                    remaining = seq.HpAfter(i);
                    if (i < seq.Count - 1) Assert.Greater(remaining, final);
                    if (hp >= amount) Assert.AreEqual(hp - sum, remaining);
                }
                Assert.AreEqual(amount, sum);
                Assert.AreEqual(final, remaining);
            }
        }

        [Test]
        public void ThunderCueFollowsEachGroundStrikeOnceEvenAtHighSpeed()
        {
            foreach (float delta in new[] { 1f/60, 1f/30, 2f/30, 3f/24 })
            {
                int last = -1;
                for (float age = -ThunderRoll.Opening; age < 2.6f; age += delta)
                {
                    int stroke = ThunderRoll.StrokeAt(age);
                    if (stroke == last) continue;
                    Assert.AreEqual(last + 1, stroke);
                    float at = new[] { 0f, 4f/30, 8f/30, 27f/30 }[stroke];
                    Assert.That(age, Is.InRange(at, at + delta + .0001f));
                    Assert.IsNotNull(Resources.Load<AudioClip>("Audio/BattleVfxSfx/sfx_vfx_" + ThunderRoll.Sound(stroke)));
                    last = stroke;
                }
                Assert.AreEqual(3, last);
            }
        }

        [Test]
        public void ThunderStrokesGroundBeforeTheNextLeader()
        {
            for (int i=0; i<ThunderRoll.Count; i++)
            {
                float at = ThunderRoll.Offset(i);
                float start = at - ThunderRoll.Lead(i);
                if (i>0) Assert.AreEqual(i-1, ThunderRoll.DrawingAt(start - .0001f));
                Assert.AreEqual(i, ThunderRoll.DrawingAt(start));
                Assert.AreEqual(i, ThunderRoll.DrawingAt(at));
                Assert.AreEqual(i, ThunderRoll.StrokeAt(at));
                if (i>0) Assert.Greater(at-ThunderRoll.Lead(i), ThunderRoll.Offset(i-1)+.065f);
            }
        }

        [Test]
        public void ThunderTripleTapHasOneLightKickBeforeTheHeavyStrike()
        {
            Assert.AreEqual(4, ThunderRoll.Count);
            Assert.IsFalse(ThunderRoll.IsReturn(0));
            Assert.That(ThunderRoll.CameraGain(0), Is.InRange(.1f, .45f));
            for (int i = 1; i <= 2; i++)
            {
                Assert.IsTrue(ThunderRoll.IsReturn(i));
                Assert.AreEqual(4f/30, ThunderRoll.Offset(i)-ThunderRoll.Offset(i-1), 1e-5f);
                Assert.Less(ThunderRoll.Lead(i), ThunderRoll.Lead(0));
                Assert.Greater(ThunderRoll.Strength(i), .8f * ThunderRoll.Strength(0));
                Assert.AreEqual(0f, ThunderRoll.CameraGain(i));
            }
            Assert.IsFalse(ThunderRoll.IsReturn(3));
            Assert.AreEqual(19f/30, ThunderRoll.Offset(3)-ThunderRoll.Offset(2), 1e-5f);
            Assert.Greater(ThunderRoll.Strength(3), 1.5f * ThunderRoll.Strength(2));
            Assert.Greater(ThunderRoll.CameraGain(3), 3f * ThunderRoll.CameraGain(0));
        }

        [Test]
        public void ThunderRumbleIsSeparateFromAllFourStrikeSounds()
        {
            var keys = new System.Collections.Generic.HashSet<string> { ThunderRoll.Rumble };
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/BattleVfxSfx/sfx_vfx_" + ThunderRoll.Rumble));
            for (int i = 0; i < ThunderRoll.Count; i++)
                Assert.IsTrue(keys.Add(ThunderRoll.Sound(i)));
            var boom = Resources.Load<AudioClip>("Audio/BattleVfxSfx/sfx_vfx_" + ThunderRoll.Sound(3));
            Assert.Greater(boom.length, 1.6f);
        }

        [Test]
        public void ThunderReservesMostOfTheResolvedDamageForTheFinisher()
        {
            var hits = new StormHitSequence(350, 6000, 5650, true);
            int[] expected = { 46, 47, 47, 210 };
            Assert.AreEqual(expected.Length, hits.Count);
            for (int i=0; i<hits.Count; i++) Assert.AreEqual(expected[i], hits.Damage(i));
            Assert.AreEqual(5860, hits.HpAfter(2));
            Assert.AreEqual(5650, hits.HpAfter(3));
        }

        [Test]
        public void ThunderRechargesWithoutAnotherGroundContact()
        {
            float start = ThunderRoll.Finish - ThunderRoll.FinalCharge;
            Assert.Greater(start - ThunderRoll.Offset(2), .08f);
            Assert.Greater(ThunderRoll.FinalCharge - ThunderRoll.Lead(3), .45f);
            Assert.AreEqual(2, ThunderRoll.DrawingAt(start));
            Assert.AreEqual(2, ThunderRoll.StrokeAt(ThunderRoll.Finish - .001f));
            Assert.AreEqual(3, ThunderRoll.StrokeAt(ThunderRoll.Finish));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void HeavyImpactHoldsThenReboundsWithoutRaisingCameraCap(int fps)
        {
            var camera = new BattleCameraShake();
            float dt = 1f/fps;
            camera.Impact(Vector2.down * .31f, .5f, ThunderRoll.FinalHold);
            float rebound = 0;
            for (int i=0; i<fps; i++)
            {
                var position = camera.Tick(dt);
                Assert.LessOrEqual(position.magnitude, .24001f);
                if (i * dt < ThunderRoll.FinalHold) Assert.AreEqual(-.24f, position.y, .00001f);
                if (i * dt > .51f) Assert.AreEqual(Vector2.zero, position);
                rebound = Mathf.Max(rebound, position.y);
            }
            Assert.Greater(rebound,.08f);
            camera.Impact(Vector2.down * .20f,.2f);
            camera.Tick(dt);
            Assert.Greater(camera.Tick(dt).y,-.19f);
        }

        [Test]
        public void CameraMixCapsOverlapAndClearsOnNextBattle()
        {
            var camera = new BattleCameraShake();
            for (int i=0; i<5; i++)
            {
                camera.Shake(.28f,.4f);
                camera.Impact(Vector2.right, .4f);
            }
            Assert.LessOrEqual(camera.Tick(.02f).magnitude, .28001f);
            camera.Reset();
            Assert.AreEqual(Vector2.zero, camera.Tick(.02f));
            camera.Shake(.11f,.24f);
            float t=1f/30;
            var ordinary = camera.Tick(t);
            Assert.AreEqual(.11f * Mathf.Pow(1 - t/.24f,2) * Mathf.Sin(56*t), ordinary.x, 1e-6f);
        }
    }
}
