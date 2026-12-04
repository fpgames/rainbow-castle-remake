using System;
using System.Collections.Generic;
using RainbowEngine.Core.Models;

namespace RainbowEngine.Core.Playtest
{
    public readonly struct GridPoint : IEquatable<GridPoint>
    {
        public readonly int X;
        public readonly int Y;

        public GridPoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(GridPoint other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridPoint other && Equals(other);
        public override int GetHashCode() => (X * 73856093) ^ (Y * 19349663);
        public override string ToString() => $"({X},{Y})";
    }

    public sealed class GridPathResult
    {
        public bool Reachable;
        public List<GridPoint> Path = new List<GridPoint>();
        public GridPoint GoalTile;
        public int Steps => Path.Count > 0 ? Path.Count - 1 : -1;
    }

    /// <summary>
    /// Pure C# 4-way cardinal A* pathfinder operating on authentic MapDef collision data
    /// plus visible blocking NPC coordinates. Zero UnityEngine dependency so it can be
    /// thoroughly unit tested in EditMode and shared by HD2DPlaytestAgent in PlayMode.
    /// </summary>
    public static class GridPathfinder
    {
        private static readonly int[] Dx = { 0, 1, 0, -1 };
        private static readonly int[] Dy = { -1, 0, 1, 0 };

        public static HashSet<GridPoint> BuildBlockedNpcSet(SceneDef scene, HashSet<int> hiddenNpcIds)
        {
            var blocked = new HashSet<GridPoint>();
            if (scene?.Npcs == null) return blocked;
            for (int i = 0; i < scene.Npcs.Count; i++)
            {
                var npc = scene.Npcs[i];
                if (npc.SpriteId <= 0) continue;
                if (hiddenNpcIds != null && hiddenNpcIds.Contains(npc.Id)) continue;
                blocked.Add(new GridPoint(npc.X, npc.Y));
            }
            return blocked;
        }

        /// <summary>
        /// Finds shortest 4-way path from start to exact goal tile (unless goal is blocked).
        /// </summary>
        public static GridPathResult FindPath(
            MapDef map,
            HashSet<GridPoint> blockedTiles,
            GridPoint start,
            GridPoint goal,
            int maxExpanded = 8000)
        {
            if (map == null || !IsWalkable(map, blockedTiles, goal, allowTile: start))
                return new GridPathResult { Reachable = false, GoalTile = goal };

            if (start.Equals(goal))
            {
                return new GridPathResult
                {
                    Reachable = true,
                    GoalTile = goal,
                    Path = new List<GridPoint> { start }
                };
            }

            return RunAStar(map, blockedTiles, start, new[] { goal }, maxExpanded);
        }

        /// <summary>
        /// Finds shortest 4-way path from start to any cardinal neighbor adjacent to targetTile
        /// (used for walking up to an NPC whose tile itself is solid).
        /// </summary>
        public static GridPathResult FindPathAdjacentTo(
            MapDef map,
            HashSet<GridPoint> blockedTiles,
            GridPoint start,
            GridPoint targetTile,
            int maxExpanded = 8000)
        {
            if (map == null) return new GridPathResult { Reachable = false, GoalTile = targetTile };

            var candidates = new List<GridPoint>(4);
            for (int d = 0; d < 4; d++)
            {
                var p = new GridPoint(targetTile.X + Dx[d], targetTile.Y + Dy[d]);
                if (IsWalkable(map, blockedTiles, p, allowTile: start))
                {
                    if (p.Equals(start))
                    {
                        return new GridPathResult
                        {
                            Reachable = true,
                            GoalTile = start,
                            Path = new List<GridPoint> { start }
                        };
                    }
                    candidates.Add(p);
                }
            }

            if (candidates.Count == 0)
                return new GridPathResult { Reachable = false, GoalTile = targetTile };

            return RunAStar(map, blockedTiles, start, candidates, maxExpanded);
        }

        /// <summary>
        /// Finds shortest 4-way path from start to any tile in a multi-tile trigger zone or portal.
        /// </summary>
        public static GridPathResult FindPathToAny(
            MapDef map,
            HashSet<GridPoint> blockedTiles,
            GridPoint start,
            IReadOnlyList<GridPoint> goals,
            int maxExpanded = 8000)
        {
            if (map == null || goals == null || goals.Count == 0)
                return new GridPathResult { Reachable = false };

            var valid = new List<GridPoint>(goals.Count);
            for (int i = 0; i < goals.Count; i++)
            {
                var g = goals[i];
                if (g.Equals(start))
                {
                    return new GridPathResult
                    {
                        Reachable = true,
                        GoalTile = start,
                        Path = new List<GridPoint> { start }
                    };
                }
                if (IsWalkable(map, blockedTiles, g, allowTile: start))
                    valid.Add(g);
            }

            if (valid.Count == 0)
                return new GridPathResult { Reachable = false };

            return RunAStar(map, blockedTiles, start, valid, maxExpanded);
        }

        private static GridPathResult RunAStar(
            MapDef map,
            HashSet<GridPoint> blockedTiles,
            GridPoint start,
            IReadOnlyList<GridPoint> goals,
            int maxExpanded)
        {
            var goalSet = new HashSet<GridPoint>(goals);
            var gScore = new Dictionary<GridPoint, int> { [start] = 0 };
            var cameFrom = new Dictionary<GridPoint, GridPoint>();
            var closed = new HashSet<GridPoint>();
            var open = new MinHeap();
            open.Push(start, Heuristic(start, goals));

            int expanded = 0;
            while (open.Count > 0 && expanded < maxExpanded)
            {
                var current = open.Pop();
                if (!closed.Add(current)) continue;
                expanded++;

                if (goalSet.Contains(current))
                {
                    var path = Reconstruct(cameFrom, current);
                    return new GridPathResult
                    {
                        Reachable = true,
                        GoalTile = current,
                        Path = path
                    };
                }

                int curG = gScore[current];
                for (int d = 0; d < 4; d++)
                {
                    var next = new GridPoint(current.X + Dx[d], current.Y + Dy[d]);
                    if (closed.Contains(next)) continue;
                    if (!IsWalkable(map, blockedTiles, next, allowTile: start)) continue;

                    int tentativeG = curG + 1;
                    if (!gScore.TryGetValue(next, out int oldG) || tentativeG < oldG)
                    {
                        gScore[next] = tentativeG;
                        cameFrom[next] = current;
                        open.Push(next, tentativeG + Heuristic(next, goals));
                    }
                }
            }

            return new GridPathResult { Reachable = false, GoalTile = goals[0] };
        }

        private static bool IsWalkable(MapDef map, HashSet<GridPoint> blockedTiles, GridPoint p, GridPoint allowTile)
        {
            if (p.Equals(allowTile)) return true;
            if (!map.IsWalkable(p.X, p.Y)) return false;
            if (blockedTiles != null && blockedTiles.Contains(p)) return false;
            return true;
        }

        private static int Heuristic(GridPoint p, IReadOnlyList<GridPoint> goals)
        {
            int best = int.MaxValue;
            for (int i = 0; i < goals.Count; i++)
            {
                int d = Math.Abs(p.X - goals[i].X) + Math.Abs(p.Y - goals[i].Y);
                if (d < best) best = d;
            }
            return best;
        }

        private static List<GridPoint> Reconstruct(Dictionary<GridPoint, GridPoint> cameFrom, GridPoint end)
        {
            var path = new List<GridPoint> { end };
            var cur = end;
            while (cameFrom.TryGetValue(cur, out var prev))
            {
                path.Add(prev);
                cur = prev;
            }
            path.Reverse();
            return path;
        }

        private sealed class MinHeap
        {
            private readonly List<(GridPoint point, int f)> _items = new List<(GridPoint, int)>();
            public int Count => _items.Count;

            public void Push(GridPoint point, int f)
            {
                _items.Add((point, f));
                int i = _items.Count - 1;
                while (i > 0)
                {
                    int parent = (i - 1) >> 1;
                    if (_items[parent].f <= _items[i].f) break;
                    (_items[parent], _items[i]) = (_items[i], _items[parent]);
                    i = parent;
                }
            }

            public GridPoint Pop()
            {
                var top = _items[0].point;
                int last = _items.Count - 1;
                _items[0] = _items[last];
                _items.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = (i << 1) + 1;
                    int r = l + 1;
                    int smallest = i;
                    if (l < _items.Count && _items[l].f < _items[smallest].f) smallest = l;
                    if (r < _items.Count && _items[r].f < _items[smallest].f) smallest = r;
                    if (smallest == i) break;
                    (_items[i], _items[smallest]) = (_items[smallest], _items[i]);
                    i = smallest;
                }
                return top;
            }
        }
    }
}
