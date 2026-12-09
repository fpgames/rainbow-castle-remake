using System;
using System.Collections.Generic;

namespace RainbowEngine.Core.Combat
{
    /// <summary>
    /// 1:1 original Rainbow Castle per-hero multi-level battle cursor memory (j.java:452-476).
    /// Each hero independently remembers their last chosen main command (Attack / Skill / Item / Run),
    /// sub-menu skill/item selection, and preferred enemy/ally target across rounds within a battle.
    /// When a hero switches to a different parent command, the new child cursor starts at 0 unless
    /// returning to a previously chosen command slot (exact B[hero][level] rule in j.java:462-476).
    /// </summary>
    public sealed class BattleCursorMemory
    {
        public sealed class HeroMemory
        {
            public int MainCommandIndex; // 0=Attack, 1=Skill, 2=Item, 3=Run
            public int SkillIndex;
            public int LastSkillId;
            public int ItemIndex;
            public int LastItemId;
            public int TargetEnemyIndex;
            public int TargetAllyIndex;
        }

        private readonly Dictionary<int, HeroMemory> _byActorId = new Dictionary<int, HeroMemory>();

        public void Clear() => _byActorId.Clear();

        public HeroMemory GetOrCreate(int heroActorId)
        {
            if (!_byActorId.TryGetValue(heroActorId, out var mem))
            {
                mem = new HeroMemory();
                _byActorId[heroActorId] = mem;
            }
            return mem;
        }

        public int GetMainCommandIndex(int heroActorId, bool canRun)
        {
            var mem = GetOrCreate(heroActorId);
            int idx = Math.Max(0, Math.Min(3, mem.MainCommandIndex));
            if (idx == 3 && !canRun) idx = 0;
            return idx;
        }

        public void RecordMainCommand(int heroActorId, int mainCmdIndex)
        {
            var mem = GetOrCreate(heroActorId);
            int clamped = Math.Max(0, Math.Min(3, mainCmdIndex));
            if (mem.MainCommandIndex != clamped)
            {
                // j.java:462-466: switching parent command resets the newly entered child list to top
                if (clamped == 1)
                {
                    mem.SkillIndex = 0;
                    mem.LastSkillId = 0;
                }
                else if (clamped == 2)
                {
                    mem.ItemIndex = 0;
                    mem.LastItemId = 0;
                }
            }
            mem.MainCommandIndex = clamped;
        }

        public void RecordSkillSelection(int heroActorId, int skillIndex, int skillId)
        {
            var mem = GetOrCreate(heroActorId);
            mem.MainCommandIndex = 1;
            mem.SkillIndex = Math.Max(0, skillIndex);
            mem.LastSkillId = skillId;
        }

        public int ResolveSkillIndex(int heroActorId, IReadOnlyList<int> skillIds)
        {
            if (skillIds == null || skillIds.Count == 0) return 0;
            var mem = GetOrCreate(heroActorId);
            if (mem.LastSkillId > 0)
            {
                for (int i = 0; i < skillIds.Count; i++)
                {
                    if (skillIds[i] == mem.LastSkillId) return i;
                }
            }
            return Math.Max(0, Math.Min(skillIds.Count - 1, mem.SkillIndex));
        }

        public void RecordItemSelection(int heroActorId, int itemIndex, int itemId)
        {
            var mem = GetOrCreate(heroActorId);
            mem.MainCommandIndex = 2;
            mem.ItemIndex = Math.Max(0, itemIndex);
            mem.LastItemId = itemId;
        }

        public int ResolveItemIndex(int heroActorId, IReadOnlyList<int> itemIds)
        {
            if (itemIds == null || itemIds.Count == 0) return 0;
            var mem = GetOrCreate(heroActorId);
            if (mem.LastItemId > 0)
            {
                for (int i = 0; i < itemIds.Count; i++)
                {
                    if (itemIds[i] == mem.LastItemId) return i;
                }
            }
            return Math.Max(0, Math.Min(itemIds.Count - 1, mem.ItemIndex));
        }

        public void RecordEnemyTarget(int heroActorId, int enemyIndex)
        {
            var mem = GetOrCreate(heroActorId);
            mem.TargetEnemyIndex = Math.Max(0, enemyIndex);
        }

        public int ResolveEnemyTarget(int heroActorId, IReadOnlyList<bool> activeMask, int fallbackIndex)
        {
            if (activeMask == null || activeMask.Count == 0) return -1;
            var mem = GetOrCreate(heroActorId);
            if (mem.TargetEnemyIndex >= 0 && mem.TargetEnemyIndex < activeMask.Count && activeMask[mem.TargetEnemyIndex])
                return mem.TargetEnemyIndex;
            if (fallbackIndex >= 0 && fallbackIndex < activeMask.Count && activeMask[fallbackIndex])
                return fallbackIndex;
            for (int i = 0; i < activeMask.Count; i++)
                if (activeMask[i]) return i;
            return -1;
        }

        public void RecordAllyTarget(int heroActorId, int allyIndex)
        {
            var mem = GetOrCreate(heroActorId);
            mem.TargetAllyIndex = Math.Max(0, allyIndex);
        }

        public int ResolveAllyTarget(int heroActorId, IReadOnlyList<bool> eligibleMask, int fallbackIndex)
        {
            if (eligibleMask == null || eligibleMask.Count == 0) return -1;
            var mem = GetOrCreate(heroActorId);
            if (mem.TargetAllyIndex >= 0 && mem.TargetAllyIndex < eligibleMask.Count && eligibleMask[mem.TargetAllyIndex])
                return mem.TargetAllyIndex;
            if (fallbackIndex >= 0 && fallbackIndex < eligibleMask.Count && eligibleMask[fallbackIndex])
                return fallbackIndex;
            for (int i = 0; i < eligibleMask.Count; i++)
                if (eligibleMask[i]) return i;
            return -1;
        }
    }

    /// <summary>
    /// Deterministic 2D screen-space bounding-box de-overlap solver for multi-enemy battle HP plates.
    /// Keeps the selected target plate anchored tightly to its combatant while gently separating
    /// neighbor plates vertically/horizontally inside safe viewport boundaries.
    /// </summary>
    public static class BattlePlateLayoutSolver
    {
        public struct PlateBox
        {
            public float X;
            public float Y;
            public float Width;
            public float Height;
            public bool IsPriority;
        }

        public struct ObstacleBox
        {
            public float X;
            public float Y;
            public float Width;
            public float Height;
        }

        /// <summary>
        /// Solves enemy foot-plate placement so back-row plates step cleanly clear of closer
        /// front-row monster silhouettes first, then separates any neighboring plates inside safe bounds.
        /// </summary>
        public static void ResolveOverlapsWithObstacles(
            PlateBox[] boxes,
            ObstacleBox[][] perPlateObstacles,
            float minX,
            float maxX,
            float minY,
            float maxY,
            float padding = 8f,
            float obstaclePadding = 6f,
            float maxHorizontalDrift = 72f,
            int iterations = 14)
        {
            if (boxes == null || boxes.Length == 0) return;

            var homeX = new float[boxes.Length];
            for (int i = 0; i < boxes.Length; i++)
            {
                ClampBox(ref boxes[i], minX, maxX, minY, maxY);
                homeX[i] = boxes[i].X;
            }

            if (perPlateObstacles != null)
            {
                for (int pass = 0; pass < 3; pass++)
                {
                    bool movedAny = false;
                    for (int i = 0; i < boxes.Length; i++)
                    {
                        if (i >= perPlateObstacles.Length) continue;
                        var obstacles = perPlateObstacles[i];
                        if (obstacles == null || obstacles.Length == 0) continue;

                        for (int o = 0; o < obstacles.Length; o++)
                        {
                            var obs = obstacles[o];
                            float reqX = (boxes[i].Width + obs.Width) * 0.5f + obstaclePadding;
                            float reqY = (boxes[i].Height + obs.Height) * 0.5f + obstaclePadding;
                            float dx = boxes[i].X - obs.X;
                            float dy = boxes[i].Y - obs.Y;
                            float overlapX = reqX - Math.Abs(dx);
                            float overlapY = reqY - Math.Abs(dy);
                            if (overlapX <= 0f || overlapY <= 0f) continue;

                            float halfW = boxes[i].Width * 0.5f;
                            float leftTarget = obs.X - reqX;
                            float rightTarget = obs.X + reqX;

                            bool leftInBounds = leftTarget >= minX + halfW && leftTarget <= maxX - halfW;
                            bool rightInBounds = rightTarget >= minX + halfW && rightTarget <= maxX - halfW;
                            float leftCost = Math.Abs(leftTarget - homeX[i]) + (leftInBounds ? 0f : 500f);
                            float rightCost = Math.Abs(rightTarget - homeX[i]) + (rightInBounds ? 0f : 500f);

                            float chosenX = leftCost <= rightCost ? leftTarget : rightTarget;
                            float drift = chosenX - homeX[i];
                            if (drift > maxHorizontalDrift) chosenX = homeX[i] + maxHorizontalDrift;
                            else if (drift < -maxHorizontalDrift) chosenX = homeX[i] - maxHorizontalDrift;

                            if (Math.Abs(chosenX - boxes[i].X) > 0.25f)
                            {
                                boxes[i].X = chosenX;
                                ClampBox(ref boxes[i], minX, maxX, minY, maxY);
                                movedAny = true;
                            }
                        }
                    }
                    if (!movedAny) break;
                }
            }

            ResolveOverlaps(boxes, minX, maxX, minY, maxY, padding, iterations);
        }

        public static void ResolveOverlaps(
            PlateBox[] boxes,
            float minX,
            float maxX,
            float minY,
            float maxY,
            float padding = 6f,
            int iterations = 10)
        {
            if (boxes == null || boxes.Length == 0) return;

            for (int i = 0; i < boxes.Length; i++)
                ClampBox(ref boxes[i], minX, maxX, minY, maxY);

            if (boxes.Length == 1) return;

            for (int iter = 0; iter < iterations; iter++)
            {
                bool anyMoved = false;
                for (int i = 0; i < boxes.Length; i++)
                {
                    for (int j = i + 1; j < boxes.Length; j++)
                    {
                        float dx = boxes[j].X - boxes[i].X;
                        float dy = boxes[j].Y - boxes[i].Y;
                        float reqX = (boxes[i].Width + boxes[j].Width) * 0.5f + padding;
                        float reqY = (boxes[i].Height + boxes[j].Height) * 0.5f + padding;
                        float overlapX = reqX - Math.Abs(dx);
                        float overlapY = reqY - Math.Abs(dy);

                        if (overlapX <= 0f || overlapY <= 0f) continue;

                        anyMoved = true;
                        float wI = boxes[i].IsPriority ? 0.15f : (boxes[j].IsPriority ? 0.85f : 0.5f);
                        float wJ = 1f - wI;

                        // Prefer vertical separation so each plate stays horizontally aligned with its monster
                        if (overlapY <= overlapX * 1.35f)
                        {
                            float signY = dy >= 0f ? 1f : -1f;
                            if (Math.Abs(dy) < 0.01f) signY = (i % 2 == 0) ? -1f : 1f;
                            boxes[i].Y -= signY * overlapY * wI;
                            boxes[j].Y += signY * overlapY * wJ;
                        }
                        else
                        {
                            float signX = dx >= 0f ? 1f : -1f;
                            if (Math.Abs(dx) < 0.01f) signX = 1f;
                            boxes[i].X -= signX * overlapX * wI;
                            boxes[j].X += signX * overlapX * wJ;
                        }

                        ClampBox(ref boxes[i], minX, maxX, minY, maxY);
                        ClampBox(ref boxes[j], minX, maxX, minY, maxY);
                    }
                }
                if (!anyMoved) break;
            }
        }

        private static void ClampBox(ref PlateBox b, float minX, float maxX, float minY, float maxY)
        {
            float halfW = b.Width * 0.5f;
            float halfH = b.Height * 0.5f;
            float loX = minX + halfW;
            float hiX = maxX - halfW;
            float loY = minY + halfH;
            float hiY = maxY - halfH;
            if (loX <= hiX)
            {
                if (b.X < loX) b.X = loX;
                if (b.X > hiX) b.X = hiX;
            }
            if (loY <= hiY)
            {
                if (b.Y < loY) b.Y = loY;
                if (b.Y > hiY) b.Y = hiY;
            }
        }
    }
}
