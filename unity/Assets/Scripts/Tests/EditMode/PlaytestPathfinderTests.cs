using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.Playtest;
using UnityEngine;

namespace RainbowEngine.Tests.EditMode
{
    public sealed class PlaytestPathfinderTests
    {
        private static MapDef CreateOpenMap(int w, int h, params (int x, int y)[] walls)
        {
            var col = new int[w * h];
            foreach (var (x, y) in walls)
            {
                col[y * w + x] = 7; // >= 7 is solid wall in MapDef.IsWalkable
            }
            return new MapDef
            {
                Id = 999,
                Width = w,
                Height = h,
                Ground = new int[w * h],
                Collision = col
            };
        }

        [Test]
        public void FindPath_RoutesAroundWallBarrier()
        {
            // 5x5 grid with a vertical wall at x=2, y=0..3 (opening at y=4)
            var map = CreateOpenMap(5, 5, (2, 0), (2, 1), (2, 2), (2, 3));
            var res = GridPathfinder.FindPath(map, null, new GridPoint(0, 1), new GridPoint(4, 1));

            Assert.IsTrue(res.Reachable);
            Assert.AreEqual(new GridPoint(0, 1), res.Path.First());
            Assert.AreEqual(new GridPoint(4, 1), res.Path.Last());
            Assert.GreaterOrEqual(res.Steps, 10);
            // Verify every step is 4-way cardinal and walkable
            for (int i = 1; i < res.Path.Count; i++)
            {
                var a = res.Path[i - 1];
                var b = res.Path[i];
                Assert.AreEqual(1, Mathf.Abs(a.X - b.X) + Mathf.Abs(a.Y - b.Y));
                Assert.IsTrue(map.IsWalkable(b.X, b.Y));
            }
        }

        [Test]
        public void FindPathAdjacentTo_StopsNextToBlockingNpc()
        {
            var map = CreateOpenMap(5, 5);
            var blocked = new HashSet<GridPoint> { new GridPoint(3, 2) };
            var res = GridPathfinder.FindPathAdjacentTo(map, blocked, new GridPoint(0, 2), new GridPoint(3, 2));

            Assert.IsTrue(res.Reachable);
            Assert.AreEqual(new GridPoint(2, 2), res.GoalTile);
            Assert.AreEqual(2, res.Steps);
        }

        [Test]
        public void FindPath_ReturnsUnreachableWhenEnclosed()
        {
            var map = CreateOpenMap(5, 5, (2, 0), (2, 1), (2, 2), (2, 3), (2, 4));
            var res = GridPathfinder.FindPath(map, null, new GridPoint(0, 2), new GridPoint(4, 2));
            Assert.IsFalse(res.Reachable);
        }

        [Test]
        public void FindPathToAny_PicksClosestWalkableTriggerTile()
        {
            var map = CreateOpenMap(6, 6);
            var goals = new List<GridPoint> { new GridPoint(5, 5), new GridPoint(2, 1), new GridPoint(4, 4) };
            var res = GridPathfinder.FindPathToAny(map, null, new GridPoint(0, 0), goals);

            Assert.IsTrue(res.Reachable);
            Assert.AreEqual(new GridPoint(2, 1), res.GoalTile);
            Assert.AreEqual(3, res.Steps);
        }

        [Test]
        public void RealRc1CastleScene_PathfindsToVisibleNpcsAndPortals()
        {
            string packPath = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            if (!Directory.Exists(packPath)) Assert.Ignore("ContentPack rc1 missing");

            var db = ContentDatabase.LoadFromDirectory(packPath);
            var sc = db.GetScene(1003);
            Assert.IsNotNull(sc);
            var map = db.GetMap(sc.MapId);
            Assert.IsNotNull(map);

            var blocked = GridPathfinder.BuildBlockedNpcSet(sc, null);
            var start = new GridPoint(20, 24);

            int reachableNpcs = 0;
            foreach (var npc in sc.Npcs)
            {
                if (npc.SpriteId <= 0 || npc.InteractCommands == null || npc.InteractCommands.Count == 0) continue;
                var r = GridPathfinder.FindPathAdjacentTo(map, blocked, start, new GridPoint(npc.X, npc.Y));
                if (r.Reachable) reachableNpcs++;
            }
            Assert.Greater(reachableNpcs, 0, "Expected at least one reachable NPC in SC1003");

            int reachablePortals = 0;
            foreach (var tz in sc.TriggerZones)
            {
                if (tz.Coords == null || tz.Coords.Count == 0) continue;
                var pts = tz.Coords.Select(c => new GridPoint(c.X, c.Y)).ToList();
                var r = GridPathfinder.FindPathToAny(map, blocked, start, pts);
                if (r.Reachable) reachablePortals++;
            }
            Assert.Greater(reachablePortals, 0, "Expected at least one reachable trigger/portal in SC1003");
        }
    }
}
