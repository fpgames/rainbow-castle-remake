using System.Collections.Generic;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Engine-agnostic 2D ContentPack Map -> 3D HD-2D Diorama Scene Builder.
    /// Converts any map from ContentDatabase (RC1 / RC2 / RC3) into an extruded 3D URP Lit tile mesh,
    /// spawns pixel billboard NPCs + playable hero, sets up golden-hour lighting, glowing landmark lanterns,
    /// and URP Bokeh Depth-of-Field + Bloom + ACES post-processing.
    /// </summary>
    public static class HD2DMapBuilder
    {
        public const float DefaultWallHeight = 0.46f;

        public sealed class BuildResult
        {
            public GameObject Root;
            public GameObject PlayerObject;
            public Camera MainCamera;
            public SceneDef Scene;
            public MapDef Map;
            public int SpawnedNpcs;
        }

        public static Vector3 TileToWorld(int tx, int ty, int mapHeight, float y = 0f)
        {
            return new Vector3(tx + 0.5f, y, (mapHeight - 1 - ty) + 0.5f);
        }

        public static Vector2Int WorldToTile(Vector3 pos, int mapHeight)
        {
            int tx = Mathf.FloorToInt(pos.x);
            int ty = (mapHeight - 1) - Mathf.FloorToInt(pos.z);
            return new Vector2Int(tx, ty);
        }

        public static BuildResult BuildScene(
            ContentDatabase db,
            int sceneId,
            int spawnX = -1,
            int spawnY = -1,
            Transform existingParent = null)
        {
            var scene = db.GetScene(sceneId);
            if (scene == null)
            {
                Debug.LogError($"[HD2DMapBuilder] Scene {sceneId} not found in pack {db.Manifest.PackId}.");
                return null;
            }

            var map = db.GetMap(scene.MapId);
            if (map == null)
            {
                Debug.LogError($"[HD2DMapBuilder] Map {scene.MapId} not found for Scene {sceneId}.");
                return null;
            }

            var root = new GameObject($"RainbowScene_SC{scene.Id}");
            if (existingParent != null) root.transform.SetParent(existingParent, false);

            // 1. Build combined multi-tier 3D HD-2D tilemap mesh + dedicated animated HD-2D water mesh
            var waterTileCenters = BuildExtrudedTileMesh(root.transform, db, scene, map, out var indoorLightCenters);

            // 2. Spawn all visible scene NPCs as shadow-casting pixel billboards (spriteId=24 is an invisible chest/counter trigger)
            var npcsContainer = new GameObject("NPCs");
            npcsContainer.transform.SetParent(root.transform, false);
            int npcCount = 0;
            foreach (var npc in scene.Npcs)
            {
                if (npc.SpriteId <= 0 || npc.SpriteId == 24) continue;
                var go = new GameObject($"NPC_{npc.Id}_{(string.IsNullOrEmpty(npc.Name) ? "Anon" : npc.Name)}");
                go.transform.SetParent(npcsContainer.transform, false);
                go.transform.position = TileToWorld(npc.X, npc.Y, map.Height, 0.01f);
                var bb = go.AddComponent<HD2DBillboardSprite>();
                bb.EnableOcclusionSilhouette = false; // NPCs stay naturally occluded by tables/walls; reserve silhouette for Hero & chests
                bb.Initialize(npc.SpriteId, npc.Dir);
                npcCount++;
            }

            // 2b. Spawn subtle glowing floor beacons on walkable portal/exit trigger zones
            BuildPortalBeacons(root.transform, scene, map);

            // 3. Determine hero spawn position (SC1003 courtyard near Lisa by default for dramatic vista)
            if (spawnX < 0 || spawnY < 0)
            {
                if (sceneId == 1003)
                {
                    spawnX = 20;
                    spawnY = 24;
                }
                else
                {
                    FindWalkableSpawn(map, out spawnX, out spawnY);
                }
            }

            var playerGo = new GameObject("Hero_Akai");
            playerGo.transform.SetParent(root.transform, false);
            playerGo.transform.position = TileToWorld(spawnX, spawnY, map.Height, 0.01f);
            var heroBb = playerGo.AddComponent<HD2DBillboardSprite>();
            heroBb.EnableOcclusionSilhouette = true;
            heroBb.Initialize(1, 2, "Hero_Akai");

            // 4. Per-Scene NeoPixel Lighting, Localized Point-Light Pools & Atmosphere
            BuildLightingAndAtmosphere(root.transform, scene, map, playerGo.transform.position, waterTileCenters, indoorLightCenters, playerGo.transform);

            // 5. Adaptive HD-2D Camera Rig (Portrait 9:16 mobile-first + Landscape 16:9 Steam auto-widescreen)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.11f, 0.20f, 1f);
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 120f;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            // NeoPixel crisp pixel preservation: NEVER blur 2D pixel contours with post-process FXAA!
            camData.antialiasing = AntialiasingMode.None;

            var rig = camGo.AddComponent<HD2DCameraRig>();
            rig.Target = playerGo.transform;
            rig.SetMapBounds(map.Width, map.Height);
            rig.SnapToTarget();

            // 6. Attach Runtime Bootstrap & Player Controller
            var playerCtrl = playerGo.AddComponent<HD2DPlayerController>();
            playerCtrl.Billboard = heroBb;

            var boot = root.AddComponent<HD2DVerticalSliceBootstrap>();
            boot.PackId = db.Manifest.PackId;
            boot.SceneId = sceneId;
            boot.SpawnX = spawnX;
            boot.SpawnY = spawnY;
            boot.PlayerController = playerCtrl;
            boot.CameraRig = rig;

            return new BuildResult
            {
                Root = root,
                PlayerObject = playerGo,
                MainCamera = cam,
                Scene = scene,
                Map = map,
                SpawnedNpcs = npcCount,
            };
        }

        private static List<Vector3> BuildExtrudedTileMesh(
            Transform parent, ContentDatabase db, SceneDef scene, MapDef map, out List<Vector3> indoorLightCenters)
        {
            indoorLightCenters = new List<Vector3>();
            var lightingProfile = NeoPixelSceneLighting.Resolve(scene, map);
            if (lightingProfile.Mood == NeoPixelSceneMood.PrologueDawnSky || lightingProfile.Mood == NeoPixelSceneMood.PrologueShatterStorm)
            {
                // SC100 & SC102 are pure airborne sky vistas rendered by camera-aligned HD2D_SkyBackdrop;
                // skip the legacy y=0 flat blue placeholder floor plane so it never bisects the sky or clips lower clouds!
                return new List<Vector3>();
            }
            var tex = HD2DSpriteSource.LoadMappic(scene.MappicId);
            int cols = 8;
            int tilePx = tex != null ? Mathf.Max(1, tex.width / cols) : 16;
            int rows = tex != null ? Mathf.Max(1, tex.height / tilePx) : 16;

            // Track invisible prop triggers (spriteId == 24, e.g. chests & shop counters)
            var invisiblePropTiles = new HashSet<Vector2Int>();
            if (scene.Npcs != null)
            {
                foreach (var n in scene.Npcs)
                {
                    if (n.SpriteId == 24) invisiblePropTiles.Add(new Vector2Int(n.X, n.Y));
                }
            }

            // Detect 2-tile tall upright cabinets, standalone low dressers, multi-tile composite HD-2D props (beds, castle pillars, statues), AND single-tile 28-deg billboard props across ALL tilesets
            var uprightCabinets = new List<(int tx, int ty, int topTile, int botTile)>();
            var lowCabinets = new List<(int tx, int ty, int tileId)>();
            var compositeProps = new List<(Vector3 pos, string resPath, float w, float h, string name)>();
            var billboardSpawns = new List<(int tx, int ty, BillboardPropRule rule)>();
            var floorOverride = new Dictionary<Vector2Int, int>();
            for (int ty = 0; ty < map.Height; ty++)
            {
                for (int tx = 0; tx < map.Width; tx++)
                {
                    var key = new Vector2Int(tx, ty);
                    if (floorOverride.ContainsKey(key)) continue;

                    int topTid = map.GetGround(tx, ty);
                    if (scene.MappicId == 2)
                    {
                        if (ty < map.Height - 1)
                        {
                            int botTid = map.GetGround(tx, ty + 1);
                            // 2-tile tall wardrobes & bookshelves -> true 3D standing wooden furniture
                            if ((topTid == 88 || topTid == 89 || topTid == 90) && (botTid == 96 || botTid == 97 || botTid == 98))
                            {
                                uprightCabinets.Add((tx, ty, topTid, botTid));
                                int fillFloor = GuessNearbyFloorTile(map, db, scene.MappicId, tx, ty + 1, 53);
                                floorOverride[key] = fillFloor;
                                floorOverride[new Vector2Int(tx, ty + 1)] = fillFloor;
                                continue;
                            }
                            // 2-tile tall castle crystal pillars (t86 over t87) -> majestic tall 28-deg HD-2D billboard
                            if (topTid == 86 && botTid == 87)
                            {
                                var botWorld = TileToWorld(tx, ty + 1, map.Height, 0.01f);
                                compositeProps.Add((new Vector3(botWorld.x, 0.01f, botWorld.z + 0.25f), "Retro/props/m2_tall_86_87", 1.06f, 1.95f, $"CastlePillar_{tx}_{ty}"));
                                floorOverride[key] = 37;
                                floorOverride[new Vector2Int(tx, ty + 1)] = 37;
                                continue;
                            }
                            // 2-tile tall royal gargoyle statues (t118 over t119) -> standing 28-deg HD-2D billboard on marble
                            if (topTid == 118 && botTid == 119)
                            {
                                var botWorld = TileToWorld(tx, ty + 1, map.Height, 0.01f);
                                compositeProps.Add((new Vector3(botWorld.x, 0.01f, botWorld.z + 0.22f), "Retro/props/m2_tall_118_119", 1.06f, 1.88f, $"GargoyleStatue_{tx}_{ty}"));
                                floorOverride[key] = 37;
                                floorOverride[new Vector2Int(tx, ty + 1)] = 37;
                                continue;
                            }
                        }

                        // Standalone low wooden drawer cabinets (unpaired t96/t97/t98 without upper wardrobe above)
                        if (topTid == 96 || topTid == 97 || topTid == 98)
                        {
                            lowCabinets.Add((tx, ty, topTid));
                            floorOverride[key] = GuessNearbyFloorTile(map, db, scene.MappicId, tx, ty, 53);
                            continue;
                        }

                        // 2-tile wide unified horizontal beds (t80+t81 or t82+t83) -> unbroken 28-deg HD-2D billboard on continuous red carpet
                        if (tx < map.Width - 1)
                        {
                            int rightTid = map.GetGround(tx + 1, ty);
                            if ((topTid == 80 && rightTid == 81) || (topTid == 82 && rightTid == 83))
                            {
                                string resPath = topTid == 80 ? "Retro/props/m2_wide_80_81" : "Retro/props/m2_wide_82_83";
                                var leftWorld = TileToWorld(tx, ty, map.Height, 0.01f);
                                compositeProps.Add((new Vector3(leftWorld.x + 0.5f, 0.01f, leftWorld.z + 0.12f), resPath, 1.96f, 1.06f, $"Bed_{tx}_{ty}"));
                                floorOverride[key] = 53;
                                floorOverride[new Vector2Int(tx + 1, ty)] = 53;
                                continue;
                            }
                        }
                    }

                    var propRule = db != null ? db.GetBillboardPropRule(scene.MappicId, topTid) : null;
                    if (propRule != null)
                    {
                        billboardSpawns.Add((tx, ty, propRule));
                        int fallbackBg = scene.MappicId == 3 ? 56 : (scene.MappicId == 2 ? 2 : 1);
                        int bgTid = propRule.BgTile > 0
                            ? propRule.BgTile
                            : GuessNearbyFloorTile(map, db, scene.MappicId, tx, ty, fallbackBg);
                        floorOverride[key] = bgTid;
                    }
                }
            }

            // Compute true BFS-reachable walkable mask from playable triggers/NPCs/spawn so unreachable
            // collision=0 wall interiors (e.g. cave/forest/tower inner corners & outer rings) never sink into 0.0 pits!
            bool[,] reachableWalkable = ComputeReachableWalkableGrid(scene, map, invisiblePropTiles);

            // Precompute exact 3D elevation grid for all tiles in this map
            bool isSmallIndoorRoom = scene.MappicId == 2 && map.Width <= 16 && map.Height <= 16;
            bool isDungeonOrCave = scene.MappicId == 3;
            float[,] heightGrid = new float[map.Width, map.Height];
            int minWallX = map.Width, maxWallX = -1, minWallY = map.Height, maxWallY = -1;
            for (int ty = 0; ty < map.Height; ty++)
            {
                for (int tx = 0; tx < map.Width; tx++)
                {
                    var key = new Vector2Int(tx, ty);
                    if (floorOverride.ContainsKey(key))
                    {
                        heightGrid[tx, ty] = 0f;
                        continue;
                    }
                    int tid = map.GetGround(tx, ty);
                    bool blocked = map.GetCollision(tx, ty) >= 7;
                    bool hasInvProp = invisiblePropTiles.Contains(key);
                    bool isReachable = reachableWalkable[tx, ty];
                    float th = db != null
                        ? db.ResolveTileVisualHeight(scene.MappicId, tid, blocked, hasInvProp, isReachable)
                        : (blocked ? DefaultWallHeight : 0f);
                    heightGrid[tx, ty] = th;
                    if (th >= 0.85f)
                    {
                        if (tx < minWallX) minWallX = tx;
                        if (tx > maxWallX) maxWallX = tx;
                        if (ty < minWallY) minWallY = ty;
                        if (ty > maxWallY) maxWallY = ty;
                    }
                }
            }

            if (isSmallIndoorRoom && maxWallX >= minWallX && maxWallY >= minWallY)
            {
                // Small enclosed interiors (homes, library, inns, portals, Sage's Temple SC1044):
                // Use actual wall bounding box so rooms wrapped in trees/moat (SC1044) and double-walled sanctums
                // (SC1005/1026/1039/1058 with tallWalls 102) rise cleanly to 1.24m with a neat 0.62m south cutaway rim!
                for (int ty = 0; ty < map.Height; ty++)
                {
                    for (int tx = 0; tx < map.Width; tx++)
                    {
                        float th = heightGrid[tx, ty];
                        if (th < 0.85f) continue;
                        bool isSouthCutaway = (ty == maxWallY);
                        bool isOuterRoomWall = (tx == minWallX || tx == maxWallX || ty == minWallY);
                        bool isTallSanctumWall = th >= 1.10f;
                        if (isSouthCutaway) heightGrid[tx, ty] = 0.62f;
                        else if (isOuterRoomWall || isTallSanctumWall) heightGrid[tx, ty] = 1.24f;
                        else heightGrid[tx, ty] = 0.88f;
                    }
                }
            }
            else if (isDungeonOrCave)
            {
                // Caves, forests, towers & ruins (mappic 3):
                // Detect full solid outer perimeter wall thickness on North/West/East (e.g. 2-tile-thick north walls
                // in SC1008/1014/1024/1048/1065 and 3-tile north cliff in SC1049) so the entire outer cavern/fortress
                // enclosure rises cleanly as ONE sheer 1.42m wall (no split-step ledge and no bottom corner notch!),
                // while interior maze walls & interior south rim stay 0.90m for 100% hero & chest readability!
                int northSolidRows = 1;
                for (int y = 0; y < Mathf.Min(3, map.Height - 2); y++)
                {
                    bool allWall = true;
                    for (int x = 0; x < map.Width; x++)
                    {
                        if (heightGrid[x, y] < 0.80f) { allWall = false; break; }
                    }
                    if (allWall) northSolidRows = y + 1;
                    else break;
                }
                int westSolidCols = 1;
                for (int x = 0; x < Mathf.Min(2, map.Width - 2); x++)
                {
                    bool allWall = true;
                    for (int y = 0; y < map.Height; y++)
                    {
                        if (heightGrid[x, y] < 0.80f) { allWall = false; break; }
                    }
                    if (allWall) westSolidCols = x + 1;
                    else break;
                }
                int eastSolidCols = 1;
                for (int k = 0; k < Mathf.Min(2, map.Width - 2); k++)
                {
                    int x = map.Width - 1 - k;
                    bool allWall = true;
                    for (int y = 0; y < map.Height; y++)
                    {
                        if (heightGrid[x, y] < 0.80f) { allWall = false; break; }
                    }
                    if (allWall) eastSolidCols = k + 1;
                    else break;
                }

                for (int ty = 0; ty < map.Height; ty++)
                {
                    for (int tx = 0; tx < map.Width; tx++)
                    {
                        if (heightGrid[tx, ty] < 0.80f) continue;
                        if (ty < northSolidRows || tx < westSolidCols || tx >= map.Width - eastSolidCols)
                        {
                            heightGrid[tx, ty] = 1.42f;
                        }
                    }
                }
            }

            var verts = new List<Vector3>(map.Width * map.Height * 6);
            var norms = new List<Vector3>(map.Width * map.Height * 6);
            var uvs = new List<Vector2>(map.Width * map.Height * 6);
            var colors = new List<Color>(map.Width * map.Height * 6);
            var tris = new List<int>(map.Width * map.Height * 9);

            // Dedicated animated HD-2D water surface buffers (with per-tile shore foam mask & local UV)
            var wVerts = new List<Vector3>(256);
            var wNorms = new List<Vector3>(256);
            var wUvs = new List<Vector2>(256);
            var wLocalUvs = new List<Vector2>(256);
            var wShoreColors = new List<Color>(256);
            var wTris = new List<int>(384);
            var waterTileCenters = new List<Vector3>(64);

            float epsU = 0.0018f / cols;
            float epsV = 0.0018f / rows;

            void GetTileUv(int tid, out float u0, out float u1, out float vBot, out float vTop)
            {
                if (tid < 0) tid = 0;
                int c = tid % cols;
                int r = Mathf.Clamp(tid / cols, 0, rows - 1);
                u0 = (float)c / cols + epsU;
                u1 = (float)(c + 1) / cols - epsU;
                vTop = 1f - (float)r / rows - epsV;
                vBot = 1f - (float)(r + 1) / rows + epsV;
            }

            void AddQuadCorners(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float u0, float u1, float v0, float v1, Color cA, Color cB, Color cC, Color cD)
            {
                int start = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                norms.Add(normal); norms.Add(normal); norms.Add(normal); norms.Add(normal);
                uvs.Add(new Vector2(u0, v0));
                uvs.Add(new Vector2(u1, v0));
                uvs.Add(new Vector2(u1, v1));
                uvs.Add(new Vector2(u0, v1));
                colors.Add(cA); colors.Add(cB); colors.Add(cC); colors.Add(cD);
                tris.Add(start + 0); tris.Add(start + 2); tris.Add(start + 1);
                tris.Add(start + 0); tris.Add(start + 3); tris.Add(start + 2);
            }

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float u0, float u1, float v0, float v1, Color tint)
            {
                AddQuadCorners(a, b, c, d, normal, u0, u1, v0, v1, tint, tint, tint, tint);
            }

            void AddWaterQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u0, float u1, float v0, float v1, Color shoreMask)
            {
                int start = wVerts.Count;
                wVerts.Add(a); wVerts.Add(b); wVerts.Add(c); wVerts.Add(d);
                wNorms.Add(Vector3.up); wNorms.Add(Vector3.up); wNorms.Add(Vector3.up); wNorms.Add(Vector3.up);
                wUvs.Add(new Vector2(u0, v0));
                wUvs.Add(new Vector2(u1, v0));
                wUvs.Add(new Vector2(u1, v1));
                wUvs.Add(new Vector2(u0, v1));
                wLocalUvs.Add(new Vector2(0f, 0f));
                wLocalUvs.Add(new Vector2(1f, 0f));
                wLocalUvs.Add(new Vector2(1f, 1f));
                wLocalUvs.Add(new Vector2(0f, 1f));
                wShoreColors.Add(shoreMask); wShoreColors.Add(shoreMask); wShoreColors.Add(shoreMask); wShoreColors.Add(shoreMask);
                wTris.Add(start + 0); wTris.Add(start + 2); wTris.Add(start + 1);
                wTris.Add(start + 0); wTris.Add(start + 3); wTris.Add(start + 2);
            }

            float GetHeight(int tx, int ty)
            {
                if (tx < 0 || ty < 0 || tx >= map.Width || ty >= map.Height)
                {
                    int cx = Mathf.Clamp(tx, 0, map.Width - 1);
                    int cy = Mathf.Clamp(ty, 0, map.Height - 1);
                    return heightGrid[cx, cy];
                }
                return heightGrid[tx, ty];
            }

            static int ResolveWallTopTile(int mappicId, int tid)
            {
                if (mappicId == 2 && tid == 57) return 56;
                if (mappicId == 3)
                {
                    // Cave cliff front (48/49/50) -> carved basalt rock cap (33)
                    if (tid == 48 || tid == 49 || tid == 50) return 33;
                    // Forest bark wall front (18/19/20) -> lush emerald canopy top (10/11/12)
                    if (tid == 18) return 10;
                    if (tid == 19) return 11;
                    if (tid == 20) return 12;
                }
                return tid;
            }

            for (int ty = 0; ty < map.Height; ty++)
            {
                for (int tx = 0; tx < map.Width; tx++)
                {
                    var key = new Vector2Int(tx, ty);
                    int tileId = floorOverride.TryGetValue(key, out var ovTid) ? ovTid : map.GetGround(tx, ty);
                    GetTileUv(tileId, out float u0, out float u1, out float vBot, out float vTop);

                    int topDrawTile = ResolveWallTopTile(scene.MappicId, tileId);
                    GetTileUv(topDrawTile, out float tu0, out float tu1, out float tvBot, out float tvTop);

                    float h = GetHeight(tx, ty);
                    float x0 = tx;
                    float x1 = tx + 1f;
                    float z0 = map.Height - 1 - ty;
                    float z1 = z0 + 1f;

                    float nhSouth = GetHeight(tx, ty + 1);
                    float nhNorth = GetHeight(tx, ty - 1);
                    float nhWest = GetHeight(tx - 1, ty);
                    float nhEast = GetHeight(tx + 1, ty);
                    float nhSW = GetHeight(tx - 1, ty + 1);
                    float nhSE = GetHeight(tx + 1, ty + 1);
                    float nhNW = GetHeight(tx - 1, ty - 1);
                    float nhNE = GetHeight(tx + 1, ty - 1);

                    // Recessed water tiles -> emit to dedicated animated HD2DWater mesh with shoreline foam masks
                    if (h < -0.02f)
                    {
                        float shoreN = nhNorth > h + 0.02f ? 1f : 0f;
                        float shoreS = nhSouth > h + 0.02f ? 1f : 0f;
                        float shoreE = nhEast > h + 0.02f ? 1f : 0f;
                        float shoreW = nhWest > h + 0.02f ? 1f : 0f;
                        AddWaterQuad(
                            new Vector3(x0, h, z0),
                            new Vector3(x1, h, z0),
                            new Vector3(x1, h, z1),
                            new Vector3(x0, h, z1),
                            tu0, tu1, tvBot, tvTop,
                            new Color(shoreN, shoreS, shoreE, shoreW));
                        waterTileCenters.Add(new Vector3(tx + 0.5f, h, z0 + 0.5f));
                        continue;
                    }

                    // 8-Neighbor Baked-Style Contact AO (wall-floor & inner-corner shading!)
                    float aoSW = 1f, aoSE = 1f, aoNE = 1f, aoNW = 1f;
                    const float cardinalDark = 0.58f;
                    const float diagDark = 0.74f;
                    if (nhSouth > h + 0.14f) { aoSW *= cardinalDark; aoSE *= cardinalDark; }
                    if (nhNorth > h + 0.14f) { aoNW *= cardinalDark; aoNE *= cardinalDark; }
                    if (nhWest > h + 0.14f)  { aoSW *= cardinalDark; aoNW *= cardinalDark; }
                    if (nhEast > h + 0.14f)  { aoSE *= cardinalDark; aoNE *= cardinalDark; }
                    if (nhSW > h + 0.14f) aoSW *= diagDark;
                    if (nhSE > h + 0.14f) aoSE *= diagDark;
                    if (nhNW > h + 0.14f) aoNW *= diagDark;
                    if (nhNE > h + 0.14f) aoNE *= diagDark;

                    // Classify architectural archetypes up-front so cutaway wall caps & vertical facades get distinct 4-tier tonal values!
                    bool isCaveRockPlateau = scene.MappicId == 3
                        && (tileId == 8 || tileId == 9
                            || (tileId >= 24 && tileId <= 26)
                            || (tileId >= 32 && tileId <= 34)
                            || (tileId >= 40 && tileId <= 42)
                            || (tileId >= 48 && tileId <= 50));
                    bool isForestWall = scene.MappicId == 3
                        && ((tileId >= 2 && tileId <= 4)
                            || (tileId >= 10 && tileId <= 12)
                            || (tileId >= 18 && tileId <= 20)
                            || tileId == 51 || tileId == 52);
                    bool isTowerWall = scene.MappicId == 3
                        && (tileId == 38 || tileId == 39 || tileId == 46 || tileId == 55 || (tileId == 47 && h > 0.5f));
                    bool isRuinWall = scene.MappicId == 3
                        && ((tileId >= 27 && tileId <= 29)
                            || tileId == 35 || tileId == 37
                            || (tileId >= 43 && tileId <= 45));
                    bool isTownHouseWall = scene.MappicId == 2 && (tileId == 56 || tileId == 57);
                    bool isCastleRampart = scene.MappicId == 2
                        && ((tileId >= 24 && tileId <= 29) || tileId == 32 || tileId == 33
                            || tileId == 102 || tileId == 103 || tileId == 118 || tileId == 119);
                    bool isWoodFence = scene.MappicId == 2 && tileId >= 104 && tileId <= 111;
                    bool isSnowMountain = scene.MappicId == 1 && tileId == 23;

                    bool isIndoorRoomTile = lightingProfile.DarkenIndoorFloorTiles
                        && scene.MappicId == 2
                        && (tileId == 53 || tileId == 37);
                    bool isBrightCaveFloor = scene.MappicId == 3 && tileId == 56;

                    // Cutaway wall-top cap framing: darken architectural wall cut-sections so floors, furniture & heroes take focus!
                    Color topSurfaceTint;
                    if (h >= 0.58f && (isTownHouseWall || isCastleRampart))
                        topSurfaceTint = new Color(0.32f, 0.31f, 0.38f, 1f);
                    else if (h >= 0.58f && (isTowerWall || isRuinWall))
                        topSurfaceTint = new Color(0.24f, 0.25f, 0.36f, 1f);
                    else if (h >= 0.58f && isCaveRockPlateau)
                        topSurfaceTint = new Color(0.30f, 0.32f, 0.42f, 1f);
                    else if (h >= 0.58f && isForestWall)
                        topSurfaceTint = new Color(0.74f, 0.84f, 0.70f, 1f);
                    else if (isIndoorRoomTile)
                        topSurfaceTint = new Color(0.76f, 0.67f, 0.59f, 1f); // Cozy warm candlelit interior base (zero purple cast!)
                    else if (isBrightCaveFloor)
                        topSurfaceTint = new Color(0.95f, 0.95f, 0.97f, 1f); // Harmonized pale cavern slate road for natural cliff blending & clear legibility!
                    else
                        topSurfaceTint = Color.white;

                    if (isIndoorRoomTile && h < 0.1f)
                    {
                        var roomCenter = new Vector3(tx + 0.5f, 2.20f, z0 + 0.5f);
                        bool tooClose = false;
                        for (int ci = 0; ci < indoorLightCenters.Count; ci++)
                        {
                            if ((indoorLightCenters[ci] - roomCenter).sqrMagnitude < 20f) { tooClose = true; break; }
                        }
                        if (!tooClose && indoorLightCenters.Count < 16)
                            indoorLightCenters.Add(roomCenter);
                    }

                    // Painterly Contact AO: open sunlit ground stays 100% pure warm/neutral (zero blue wash); only shaded crevices cool toward indigo!
                    Color EvalCornerColor(float ao)
                    {
                        float shade = 1f - ao;
                        float r = ao * topSurfaceTint.r;
                        float g = (ao + shade * 0.03f) * topSurfaceTint.g;
                        float b = (ao + shade * 0.12f) * topSurfaceTint.b;
                        return new Color(r, g, b, 1f);
                    }

                    // Top face with grounded 8-neighbor Contact AO + wall-cap framing / warm indoor tint
                    AddQuadCorners(
                        new Vector3(x0, h, z0),
                        new Vector3(x1, h, z0),
                        new Vector3(x1, h, z1),
                        new Vector3(x0, h, z1),
                        Vector3.up,
                        tu0, tu1, tvBot, tvTop,
                        EvalCornerColor(aoSW),
                        EvalCornerColor(aoSE),
                        EvalCornerColor(aoNE),
                        EvalCornerColor(aoNW));

                    // Generalized multi-tier side faces with warm sunlit limestone tops grading down into deep grounded contact bases.
                    float su0 = u0, su1 = u1, svBot = vBot, svTop = vTop;
                    if (isCaveRockPlateau)
                        GetTileUv(49, out su0, out su1, out svBot, out svTop);
                    else if (isForestWall)
                        GetTileUv(19, out su0, out su1, out svBot, out svTop);
                    else if (isTowerWall)
                        GetTileUv(38, out su0, out su1, out svBot, out svTop);
                    else if (isRuinWall)
                        GetTileUv(44, out su0, out su1, out svBot, out svTop);
                    else if (isTownHouseWall)
                        GetTileUv(57, out su0, out su1, out svBot, out svTop);
                    else if (isCastleRampart)
                        GetTileUv(28, out su0, out su1, out svBot, out svTop);

                    Color sideBot = isCaveRockPlateau
                        ? new Color(0.36f, 0.39f, 0.52f, 1f)
                        : new Color(0.46f, 0.45f, 0.54f, 1f);
                    Color sideTop = isCaveRockPlateau
                        ? new Color(0.84f, 0.86f, 0.96f, 1f)
                        : new Color(1.00f, 0.96f, 0.89f, 1f);
                    bool useFullSideUv = isCaveRockPlateau || isForestWall || isTowerWall || isRuinWall
                        || isTownHouseWall || isCastleRampart || isWoodFence;
                    float vSideTop = useFullSideUv
                        ? svTop
                        : (isSnowMountain ? Mathf.Lerp(svBot, svTop, 0.42f) : Mathf.Lerp(svBot, svTop, 0.72f));

                    void AddWallSideFace(float ax, float az, float bx, float bz, float yLow, float yHigh, Vector3 normal)
                    {
                        float span = yHigh - yLow;
                        if (span > 1.22f && useFullSideUv && !isWoodFence)
                        {
                            // Stack 2 crisp tile courses on sheer >=1.24m outer cavern/fortress/room walls (zero vertical stretch!)
                            float yMid = (yLow + yHigh) * 0.5f;
                            Color sideMid = Color.Lerp(sideBot, sideTop, 0.55f);
                            AddQuadCorners(
                                new Vector3(ax, yLow, az),
                                new Vector3(bx, yLow, bz),
                                new Vector3(bx, yMid, bz),
                                new Vector3(ax, yMid, az),
                                normal, su0, su1, svBot, vSideTop,
                                sideBot, sideBot, sideMid, sideMid);
                            AddQuadCorners(
                                new Vector3(ax, yMid, az),
                                new Vector3(bx, yMid, bz),
                                new Vector3(bx, yHigh, bz),
                                new Vector3(ax, yHigh, az),
                                normal, su0, su1, svBot, vSideTop,
                                sideMid, sideMid, sideTop, sideTop);
                        }
                        else
                        {
                            AddQuadCorners(
                                new Vector3(ax, yLow, az),
                                new Vector3(bx, yLow, bz),
                                new Vector3(bx, yHigh, bz),
                                new Vector3(ax, yHigh, az),
                                normal, su0, su1, svBot, vSideTop,
                                sideBot, sideBot, sideTop, sideTop);
                        }
                    }

                    if (nhSouth < h - 0.005f) AddWallSideFace(x0, z0, x1, z0, nhSouth, h, Vector3.back);
                    if (nhNorth < h - 0.005f) AddWallSideFace(x1, z1, x0, z1, nhNorth, h, Vector3.forward);
                    if (nhWest < h - 0.005f)  AddWallSideFace(x0, z1, x0, z0, nhWest, h, Vector3.left);
                    if (nhEast < h - 0.005f)  AddWallSideFace(x1, z0, x1, z1, nhEast, h, Vector3.right);
                }
            }

            // Seamless outer border skirt for outdoor/town/dungeon maps (prevents dark void at tilted 16:9 corners)
            if (map.Width >= 15 && map.Height >= 15)
            {
                const int borderPad = 10;
                for (int ty = -borderPad; ty < map.Height + borderPad; ty++)
                {
                    for (int tx = -borderPad; tx < map.Width + borderPad; tx++)
                    {
                        if (tx >= 0 && tx < map.Width && ty >= 0 && ty < map.Height) continue;

                        int cx = Mathf.Clamp(tx, 0, map.Width - 1);
                        int cy = Mathf.Clamp(ty, 0, map.Height - 1);
                        int edgeDist = Mathf.Max(
                            tx < 0 ? -tx : (tx >= map.Width ? tx - map.Width + 1 : 0),
                            ty < 0 ? -ty : (ty >= map.Height ? ty - map.Height + 1 : 0));

                        int rawTileId = map.GetGround(cx, cy);
                        var borderRule = db != null ? db.GetBillboardPropRule(scene.MappicId, rawTileId) : null;
                        int tileId = floorOverride.TryGetValue(new Vector2Int(cx, cy), out var ovBorder) ? ovBorder : rawTileId;
                        int topDrawTile = ResolveWallTopTile(scene.MappicId, tileId);
                        GetTileUv(topDrawTile, out float tu0, out float tu1, out float tvBot, out float tvTop);

                        if (borderRule != null && edgeDist <= 6)
                        {
                            bool isNaturalBorderProp =
                                (scene.MappicId == 1 && (rawTileId == 23 || rawTileId == 30 || rawTileId == 31 || rawTileId == 38 || rawTileId == 54 || rawTileId == 55))
                                || (scene.MappicId == 2 && (rawTileId == 30 || rawTileId == 31 || rawTileId == 54 || rawTileId == 55));
                            if (isNaturalBorderProp)
                                billboardSpawns.Add((tx, ty, borderRule));
                        }

                        float sh = heightGrid[cx, cy];
                        float x0 = tx;
                        float x1 = tx + 1f;
                        float z0 = map.Height - 1 - ty;
                        float z1 = z0 + 1f;

                        if (sh < -0.02f)
                        {
                            AddWaterQuad(
                                new Vector3(x0, sh, z0),
                                new Vector3(x1, sh, z0),
                                new Vector3(x1, sh, z1),
                                new Vector3(x0, sh, z1),
                                tu0, tu1, tvBot, tvTop,
                                Color.clear);
                        }
                        else
                        {
                            float fade = Mathf.Lerp(0.88f, 0.44f, Mathf.Clamp01((edgeDist - 1f) / borderPad));
                            bool isBorderForest = scene.MappicId == 3
                                && ((tileId >= 2 && tileId <= 4) || (tileId >= 10 && tileId <= 12)
                                    || (tileId >= 18 && tileId <= 20) || tileId == 51 || tileId == 52);
                            Color borderTint = (sh >= 0.58f && !isBorderForest)
                                ? new Color(0.42f * fade, 0.40f * fade, 0.48f * fade, 1f)
                                : new Color(fade, fade, fade, 1f);
                            AddQuad(
                                new Vector3(x0, sh, z0),
                                new Vector3(x1, sh, z0),
                                new Vector3(x1, sh, z1),
                                new Vector3(x0, sh, z1),
                                Vector3.up,
                                tu0, tu1, tvBot, tvTop,
                                borderTint);

                            // Seal vertical south-facing step between raised border skirt walls and lower adjacent tiles
                            // (eliminates blue void slits visible underneath outer castle walls on maps like mapId=29!)
                            if (sh > 0.02f)
                            {
                                int southCy = Mathf.Clamp(ty + 1, 0, map.Height - 1);
                                float shSouth = heightGrid[cx, southCy];
                                if (sh > shSouth + 0.02f)
                                {
                                    float dropBottom = Mathf.Min(shSouth, 0f);
                                    Color sideTint = new Color(borderTint.r * 0.72f, borderTint.g * 0.72f, borderTint.b * 0.76f, 1f);
                                    AddQuad(
                                        new Vector3(x0, dropBottom, z0),
                                        new Vector3(x1, dropBottom, z0),
                                        new Vector3(x1, sh, z0),
                                        new Vector3(x0, sh, z0),
                                        Vector3.back,
                                        tu0, tu1, tvBot, tvTop,
                                        sideTint);
                                }
                            }
                        }
                    }
                }
            }

            // Build TRUE 3D UPRIGHT FURNITURE (Bookshelves & Wardrobes standing vertically on top of floor!)
            foreach (var cab in uprightCabinets)
            {
                float x0 = cab.tx + 0.02f;
                float x1 = cab.tx + 0.98f;
                float zBack = (map.Height - 1 - cab.ty) + 0.98f;
                float zFront = zBack - 0.72f;
                float yBot = 0.005f;
                float yMid = 0.56f;
                float yTop = 1.32f;

                GetTileUv(cab.topTile, out float u0, out float u1, out float vBotT, out float vTopT);
                GetTileUv(cab.botTile, out float bu0, out float bu1, out float vBotB, out float vTopB);

                // Top wooden cap: sample only the top 3px wood rim strip (never books on the ceiling!)
                float vCapBot = Mathf.Lerp(vBotT, vTopT, 0.80f);
                AddQuad(
                    new Vector3(x0, yTop, zFront),
                    new Vector3(x1, yTop, zFront),
                    new Vector3(x1, yTop, zBack),
                    new Vector3(x0, yTop, zBack),
                    Vector3.up,
                    u0, u1, vCapBot, vTopT,
                    Color.white);

                // Front upright face (-Z): Upper cabinet/books (yMid..yTop) + Lower drawers (yBot..yMid)!
                AddQuad(
                    new Vector3(x0, yMid, zFront),
                    new Vector3(x1, yMid, zFront),
                    new Vector3(x1, yTop, zFront),
                    new Vector3(x0, yTop, zFront),
                    Vector3.back,
                    u0, u1, vBotT, vCapBot,
                    Color.white);
                AddQuad(
                    new Vector3(x0, yBot, zFront),
                    new Vector3(x1, yBot, zFront),
                    new Vector3(x1, yMid, zFront),
                    new Vector3(x0, yMid, zFront),
                    Vector3.back,
                    bu0, bu1, vBotB, vTopB,
                    Color.white);

                // Clean shaded wooden side panels (left & right)
                float uSide0 = Mathf.Lerp(u0, u1, 0.02f);
                float uSide1 = Mathf.Lerp(u0, u1, 0.14f);
                Color woodSide = new Color(0.74f, 0.70f, 0.66f, 1f);
                AddQuad(
                    new Vector3(x0, yBot, zBack),
                    new Vector3(x0, yBot, zFront),
                    new Vector3(x0, yTop, zFront),
                    new Vector3(x0, yTop, zBack),
                    Vector3.left,
                    uSide0, uSide1, vBotT, vTopT,
                    woodSide);
                AddQuad(
                    new Vector3(x1, yBot, zFront),
                    new Vector3(x1, yBot, zBack),
                    new Vector3(x1, yTop, zBack),
                    new Vector3(x1, yTop, zFront),
                    Vector3.right,
                    uSide0, uSide1, vBotT, vTopT,
                    woodSide);
            }

            // Build TRUE 3D LOW DRESSERS (standalone unpaired t96/t97/t98 with wooden tabletop instead of drawers on the roof!)
            foreach (var cab in lowCabinets)
            {
                float x0 = cab.tx + 0.02f;
                float x1 = cab.tx + 0.98f;
                float zBack = (map.Height - 1 - cab.ty) + 0.98f;
                float zFront = zBack - 0.72f;
                float yBot = 0.005f;
                float yTop = 0.62f;

                GetTileUv(88, out float wu0, out float wu1, out float wvBot, out float wvTop);
                GetTileUv(cab.tileId, out float bu0, out float bu1, out float vBotB, out float vTopB);

                float vCapBot = Mathf.Lerp(wvBot, wvTop, 0.80f);
                AddQuad(
                    new Vector3(x0, yTop, zFront),
                    new Vector3(x1, yTop, zFront),
                    new Vector3(x1, yTop, zBack),
                    new Vector3(x0, yTop, zBack),
                    Vector3.up,
                    wu0, wu1, vCapBot, wvTop,
                    Color.white);

                AddQuad(
                    new Vector3(x0, yBot, zFront),
                    new Vector3(x1, yBot, zFront),
                    new Vector3(x1, yTop, zFront),
                    new Vector3(x0, yTop, zFront),
                    Vector3.back,
                    bu0, bu1, vBotB, vTopB,
                    Color.white);

                float uSide0 = Mathf.Lerp(wu0, wu1, 0.02f);
                float uSide1 = Mathf.Lerp(wu0, wu1, 0.14f);
                Color woodSide = new Color(0.74f, 0.70f, 0.66f, 1f);
                AddQuad(
                    new Vector3(x0, yBot, zBack),
                    new Vector3(x0, yBot, zFront),
                    new Vector3(x0, yTop, zFront),
                    new Vector3(x0, yTop, zBack),
                    Vector3.left,
                    uSide0, uSide1, wvBot, wvTop,
                    woodSide);
                AddQuad(
                    new Vector3(x1, yBot, zFront),
                    new Vector3(x1, yBot, zBack),
                    new Vector3(x1, yTop, zBack),
                    new Vector3(x1, yTop, zFront),
                    Vector3.right,
                    uSide0, uSide1, wvBot, wvTop,
                    woodSide);
            }

            var mesh = new Mesh
            {
                name = $"HD2D_MapMesh_M{map.Id}",
                indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var mapGo = new GameObject($"Tilemap_M{map.Id}_Tileset{scene.MappicId}");
            mapGo.transform.SetParent(parent, false);
            var mf = mapGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = mapGo.AddComponent<MeshRenderer>();
            var shader = Shader.Find("RainbowEngine/HD2DTilemapLit")
                ?? Resources.Load<Shader>("Shaders/HD2DTilemapLit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = $"HD2D_TilesetMat_{scene.MappicId}" };
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                mat.SetTexture("_BaseMap", tex);
            }
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.16f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_AOStrength")) mat.SetFloat("_AOStrength", 0.90f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            var switcher = mapGo.AddComponent<HD2DMapTilesetSwitcher>();
            switcher.Initialize(scene.MappicId, mat);

            var mc = mapGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            // Dedicated animated HD-2D Water Surface Mesh (ripples, caustics, shore foam, sunlit sparkles!)
            if (wVerts.Count > 0)
            {
                var waterMesh = new Mesh
                {
                    name = $"HD2D_WaterMesh_M{map.Id}",
                    indexFormat = wVerts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                };
                waterMesh.SetVertices(wVerts);
                waterMesh.SetNormals(wNorms);
                waterMesh.SetUVs(0, wUvs);
                waterMesh.SetUVs(1, wLocalUvs);
                waterMesh.SetColors(wShoreColors);
                waterMesh.SetTriangles(wTris, 0);
                waterMesh.RecalculateBounds();

                var waterGo = new GameObject($"WaterSurface_M{map.Id}_Tileset{scene.MappicId}");
                waterGo.transform.SetParent(parent, false);
                var wmf = waterGo.AddComponent<MeshFilter>();
                wmf.sharedMesh = waterMesh;

                var wmr = waterGo.AddComponent<MeshRenderer>();
                var wShader = Shader.Find("RainbowEngine/HD2DWater")
                    ?? Resources.Load<Shader>("Shaders/HD2DWater")
                    ?? Shader.Find("Universal Render Pipeline/Lit");
                var wMat = new Material(wShader) { name = $"HD2D_WaterMat_{scene.MappicId}" };
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Point;
                    wMat.SetTexture("_BaseMap", tex);
                }
                wmr.sharedMaterial = wMat;
                wmr.shadowCastingMode = ShadowCastingMode.Off;
                wmr.receiveShadows = true;

                var wSwitcher = waterGo.AddComponent<HD2DMapTilesetSwitcher>();
                wSwitcher.Initialize(scene.MappicId, wMat);
            }

            // Spawn angled 28-deg HD-2D Prop Billboards (matching character tilt & casting crisp 3D shadows!)
            // Deterministic checkerboard Z-stagger (±0.015m) guarantees zero Z-fighting between adjacent overlapping props.
            if (billboardSpawns.Count > 0 || compositeProps.Count > 0)
            {
                var propsRoot = new GameObject("HD2D_Props");
                propsRoot.transform.SetParent(parent, false);
                foreach (var sp in billboardSpawns)
                {
                    string resPath = $"Retro/props/m{scene.MappicId}_t{sp.rule.TileId}";
                    var pGo = new GameObject($"{sp.rule.Name}_{sp.tx}_{sp.ty}");
                    pGo.transform.SetParent(propsRoot.transform, false);
                    float zStagger = ((sp.tx + sp.ty) & 1) == 0 ? 0.015f : -0.015f;
                    var worldPos = TileToWorld(sp.tx, sp.ty, map.Height, 0.01f);
                    pGo.transform.position = new Vector3(worldPos.x, worldPos.y, worldPos.z + zStagger);
                    bool isWalkableFoliage = sp.rule.WalkableFoliage
                        || (scene.MappicId == 2 && (sp.rule.TileId == 39 || sp.rule.TileId == 47))
                        || (scene.MappicId == 1 && (sp.rule.TileId == 39 || sp.rule.TileId == 46 || sp.rule.TileId == 47));
                    var pb = pGo.AddComponent<HD2DPropBillboard>();
                    pb.Initialize(resPath, sp.rule.ScaleW, sp.rule.ScaleH, 28f, isWalkableFoliage);
                }
                foreach (var cp in compositeProps)
                {
                    var pGo = new GameObject(cp.name);
                    pGo.transform.SetParent(propsRoot.transform, false);
                    pGo.transform.position = cp.pos;
                    var pb = pGo.AddComponent<HD2DPropBillboard>();
                    pb.Initialize(cp.resPath, cp.w, cp.h, 28f, false);
                }
            }

            return waterTileCenters;
        }

        private static void BuildLightingAndAtmosphere(
            Transform parent,
            SceneDef scene,
            MapDef map,
            Vector3 heroWorldPos,
            List<Vector3> waterTileCenters,
            List<Vector3> indoorLightCenters = null,
            Transform heroTransform = null)
        {
            var lp = NeoPixelSceneLighting.Resolve(scene, map);

            // Per-Scene Trilight Ambient & Fog
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = lp.AmbientSky;
            RenderSettings.ambientEquatorColor = lp.AmbientEquator;
            RenderSettings.ambientGroundColor = lp.AmbientGround;
            RenderSettings.fog = lp.EnableFog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = lp.FogColor;
            RenderSettings.fogStartDistance = lp.FogStart;
            RenderSettings.fogEndDistance = lp.FogEnd;

            var lightsRoot = new GameObject($"HD2D_Lighting_{lp.Mood}");
            lightsRoot.transform.SetParent(parent, false);

            // Bind scene-level sprite lighting decoupling globals (works in EditMode & PlayMode!)
            var lightScope = lightsRoot.AddComponent<NeoPixelSpriteLightScope>();
            lightScope.DirectLightTint = lp.SpriteDirectTint;
            lightScope.IndirectLightTint = lp.SpriteIndirectTint;
            lightScope.RealTimeShadowIntensity = lp.RealTimeShadowIntensity;
            lightScope.ApplyGlobals();

            var cloudScope = lightsRoot.AddComponent<NeoPixelCloudShadowScope>();
            cloudScope.CloudShadowStrength = NeoPixelSceneLighting.ResolveCloudShadowStrength(lp.Mood);
            cloudScope.ApplyGlobal();

            // SINGLE real-time directional light only (single main key-light architecture —
            // eliminates the double-directional white-wash so shadow weight & local light pools dominate!)
            var sunGo = new GameObject("Sun_DirectionalLight");
            sunGo.transform.SetParent(lightsRoot.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(lp.SunEuler);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = lp.SunColor;
            sun.intensity = lp.SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = lp.ShadowStrength;

            // Localized Point-Light Pool Builder (carves dramatic warm/cool pockets out of shadow, with optional visible glow orb core!)
            var spawnedLightPositions = new List<Vector3>(16);
            void AddPointPool(string name, Vector3 pos, Color col, float range, float intensity, float flickerAmp = 0.06f,
                bool showGlowOrb = false, float orbY = 0.72f, float orbScale = 0.42f, Vector3 orbOffset = default)
            {
                var lgo = new GameObject(name);
                lgo.transform.SetParent(lightsRoot.transform, false);
                lgo.transform.position = pos;
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = col;
                l.range = range;
                l.intensity = intensity;
                l.shadows = LightShadows.None;
                var flicker = lgo.AddComponent<HD2DLanternFlicker>();
                flicker.BaseIntensity = intensity;
                flicker.Amplitude = flickerAmp;
                flicker.Speed = 2.2f + Mathf.Abs(Mathf.Sin(pos.x * 0.37f)) * 0.9f;
                flicker.PhaseOffset = pos.x * 0.7f + pos.z * 0.5f;
                if (showGlowOrb)
                {
                    Vector3 orbWorldPos = new Vector3(pos.x, orbY, pos.z) + orbOffset;
                    var orb = HD2DSceneAtmosphere.CreateLightGlowOrb(lgo.transform, orbWorldPos, col, orbScale);
                    if (orb != null)
                    {
                        flicker.GlowOrb = orb;
                        flicker.GlowOrbBaseScale = orb.localScale;
                    }
                }
                spawnedLightPositions.Add(pos);
            }

            bool IsFarEnough(Vector3 pos, float minDistSq)
            {
                for (int i = 0; i < spawnedLightPositions.Count; i++)
                {
                    if ((spawnedLightPositions[i] - pos).sqrMagnitude < minDistSq) return false;
                }
                return true;
            }

            // Configure Hero-carried warm torch / lantern for caves, interiors, forests & towers
            Transform resolvedHero = heroTransform;
            if (resolvedHero == null && parent != null)
            {
                var pc = parent.GetComponentInChildren<HD2DPlayerController>(true);
                resolvedHero = pc != null ? pc.transform : parent.Find("Hero_Akai");
            }
            if (resolvedHero != null)
            {
                var existingLantern = resolvedHero.Find("NeoPixel_HeroLantern");
                GameObject lanternGo = existingLantern != null ? existingLantern.gameObject : new GameObject("NeoPixel_HeroLantern");
                if (existingLantern == null) lanternGo.transform.SetParent(resolvedHero, false);
                lanternGo.transform.localPosition = new Vector3(0f, 2.10f, -1.10f);
                var hl = lanternGo.GetComponent<Light>();
                if (hl == null) hl = lanternGo.AddComponent<Light>();
                hl.type = LightType.Point;
                hl.shadows = LightShadows.None;
                hl.enabled = lp.EnableHeroLantern;
                var hf = lanternGo.GetComponent<HD2DLanternFlicker>();
                if (hf == null) hf = lanternGo.AddComponent<HD2DLanternFlicker>();
                hf.enabled = lp.EnableHeroLantern;
                if (lp.EnableHeroLantern)
                {
                    hl.color = lp.HeroLanternColor;
                    hl.range = lp.HeroLanternRange;
                    hl.intensity = lp.HeroLanternIntensity;
                    hf.BaseIntensity = lp.HeroLanternIntensity;
                    hf.Amplitude = 0.07f;
                    hf.Speed = 2.8f;
                }
            }

            // Place biome-authentic & landmark-specific localized Point Light pools across Prologue & Chapters 1-4!
            if (lp.Mood == NeoPixelSceneMood.SunlitTown
                || lp.Mood == NeoPixelSceneMood.ProloguePeacefulMorning
                || lp.Mood == NeoPixelSceneMood.ImperialGoldenDusk
                || lp.Mood == NeoPixelSceneMood.DisasterCrimsonDusk
                || lp.Mood == NeoPixelSceneMood.EnchantedElfVillage)
            {
                // 1) Warm flickering hearth/candlelight inside every indoor wooden/carpet room!
                if (indoorLightCenters != null)
                {
                    for (int i = 0; i < indoorLightCenters.Count; i++)
                    {
                        AddPointPool($"IndoorCandle_{i}", indoorLightCenters[i], lp.LocalPoolColor, lp.LocalPoolRange, lp.LocalPoolIntensity, 0.08f);
                    }
                }

                // 2) Royal red carpet ceremonial braziers (tile 37) for palace approaches (SC101, SC104, SC1001, SC1003, SC1012)
                if (scene.MappicId == 2 && (scene.Id == 101 || scene.Id == 104 || scene.Id == 1001 || scene.Id == 1003 || scene.Id == 1012))
                {
                    int carpetAdded = 0;
                    for (int ty = 2; ty < map.Height - 2 && carpetAdded < 4; ty += 5)
                    {
                        for (int tx = 2; tx < map.Width - 2 && carpetAdded < 4; tx += 3)
                        {
                            if (map.GetGround(tx, ty) == 37)
                            {
                                var cpos = TileToWorld(tx, ty, map.Height, 2.2f);
                                if (IsFarEnough(cpos, 24f))
                                {
                                    AddPointPool($"PalaceBrazier_{carpetAdded}", cpos, new Color(1.00f, 0.62f, 0.22f), 6.2f, 3.8f, 0.09f);
                                    carpetAdded++;
                                }
                            }
                        }
                    }
                }

                // 3) Scene-specific signature landmarks (Prologue & Chapter 1!)
                if (scene.Id == 1003)
                {
                    AddPointPool("Altar_RainbowGlow", TileToWorld(7, 13, map.Height, 2.2f), lp.SecondaryCoolPoolColor, 10.5f, lp.SecondaryCoolPoolIntensity, 0.05f);
                    AddPointPool("Palace_RoyalTorch", TileToWorld(29, 7, map.Height, 2.3f), lp.LocalPoolColor, 9.5f, 3.8f, 0.08f);
                }
                else if (scene.Id == 103) // 大陆陷入混乱: natural warm amber campfire/torch pockets against stormy slate-blue twilight!
                {
                    AddPointPool("SiegeFire_West", heroWorldPos + new Vector3(-4.5f, 2.1f, 2.0f), new Color(1.00f, 0.56f, 0.20f), 7.6f, 5.0f, 0.14f, showGlowOrb: true, orbY: 0.78f, orbScale: 0.46f);
                    AddPointPool("SiegeFire_East", heroWorldPos + new Vector3(4.8f, 2.1f, 3.2f), new Color(1.00f, 0.62f, 0.24f), 7.6f, 4.6f, 0.12f, showGlowOrb: true, orbY: 0.78f, orbScale: 0.44f);
                }
                else if (scene.Id == 1020) // 精灵村: Sacred Elder Tree warm gold + glowing bioluminescent lake
                {
                    AddPointPool("ElfElder_SacredTree", TileToWorld(4, 3, map.Height, 2.2f), new Color(1.00f, 0.86f, 0.44f), 7.2f, 4.6f, 0.05f);
                    AddPointPool("ElfLake_Biolum", TileToWorld(14, 13, map.Height, 1.8f), new Color(0.24f, 0.96f, 0.86f), 7.2f, 4.4f, 0.06f);
                }
                else if (waterTileCenters != null && waterTileCenters.Count > 6)
                {
                    // Gentle cool azure water bounce near town fountains / streams (SC1007, SC1019)
                    var midWater = waterTileCenters[waterTileCenters.Count / 2] + new Vector3(0f, 1.5f, 0f);
                    if (IsFarEnough(midWater, 18f))
                        AddPointPool("Water_CoolReflect", midWater, lp.SecondaryCoolPoolColor, 5.8f, 2.2f, 0.04f);
                }
            }
            else if (lp.Mood == NeoPixelSceneMood.CozyInterior)
            {
                // Cozy Interior: warm candle pools around center & NPCs + cool window/crystal contrast!
                Vector3 roomCenter = new Vector3(map.Width * 0.5f, 1.85f, map.Height * 0.5f);
                AddPointPool("Interior_HearthCenter", roomCenter, lp.LocalPoolColor, lp.LocalPoolRange, lp.LocalPoolIntensity, 0.09f);
                if (scene.Npcs != null)
                {
                    for (int i = 0; i < scene.Npcs.Count && spawnedLightPositions.Count < 6; i++)
                    {
                        var npc = scene.Npcs[i];
                        if (npc.SpriteId <= 0 || npc.SpriteId == 24) continue;
                        var npos = TileToWorld(npc.X, npc.Y, map.Height, 1.8f);
                        if (IsFarEnough(npos, 9f))
                        {
                            // SC1004 Scholar's Library: cool arcane crystal lamp by the eastern Scholar desk!
                            bool isArcaneDesk = (scene.Id == 1004 && npc.X >= 7);
                            Color col = isArcaneDesk ? new Color(0.32f, 0.78f, 1.00f) : lp.LocalPoolColor;
                            float inten = isArcaneDesk ? 3.8f : lp.LocalPoolIntensity * 0.82f;
                            AddPointPool($"Interior_NpcLamp_{npc.Id}", npos, col, lp.LocalPoolRange * 0.9f, inten, 0.07f,
                                showGlowOrb: isArcaneDesk, orbY: 0.82f, orbScale: 0.34f, orbOffset: new Vector3(0.45f, 0f, 0.35f));
                        }
                    }
                }
                // Cool window moonlight pool for warm-vs-cool tavern depth (upper-right in SC1002 by beds, upper-left elsewhere)
                Vector3 windowPos = scene.Id == 1002
                    ? new Vector3(map.Width - 2.2f, 2.0f, map.Height * 0.42f)
                    : new Vector3(Mathf.Max(2f, map.Width * 0.25f), 2.1f, Mathf.Max(2f, map.Height * 0.72f));
                AddPointPool("Interior_CoolWindow", windowPos, lp.SecondaryCoolPoolColor, 5.4f, lp.SecondaryCoolPoolIntensity, 0.02f);
            }
            else if (lp.Mood == NeoPixelSceneMood.WorldOverworld)
            {
                // Subtle localized landmark beacons on Overworld portal entries (towns, Ancient Temple SC1017, dungeons!)
                if (scene.TriggerZones != null)
                {
                    for (int i = 0; i < scene.TriggerZones.Count && spawnedLightPositions.Count < 8; i++)
                    {
                        var tz = scene.TriggerZones[i];
                        if (tz.Coords == null || tz.Coords.Count == 0) continue;
                        var c0 = tz.Coords[0];
                        var ppos = TileToWorld(c0.X, c0.Y, map.Height, 1.7f);
                        if (!IsFarEnough(ppos, 22f)) continue;
                        int targetSid = 0;
                        if (tz.Commands != null)
                        {
                            for (int ci = 0; ci < tz.Commands.Count; ci++)
                            {
                                var cmd = tz.Commands[ci];
                                if (cmd != null && cmd.Count >= 2 && cmd[0] == "scene")
                                {
                                    int.TryParse(cmd[1], out targetSid);
                                    break;
                                }
                            }
                        }
                        Color col = (targetSid == 1021 || targetSid == 1010 || targetSid == 1024)
                            ? new Color(0.56f, 0.48f, 1.00f)
                            : lp.LocalPoolColor;
                        AddPointPool($"Overworld_Landmark_{i}", ppos, col, lp.LocalPoolRange, lp.LocalPoolIntensity, 0.04f);
                    }
                }
            }
            else if (lp.Mood == NeoPixelSceneMood.PrologueDawnSky || lp.Mood == NeoPixelSceneMood.PrologueShatterStorm)
            {
                BuildSkyBackdrop(lightsRoot.transform, scene, map, lp.Mood == NeoPixelSceneMood.PrologueDawnSky);
                if (lp.LocalPoolIntensity > 0.01f)
                    AddPointPool("SkyCastle_CoreA", heroWorldPos + new Vector3(-4.0f, 3.2f, 3.0f), lp.LocalPoolColor, lp.LocalPoolRange, lp.LocalPoolIntensity, 0.06f);
                if (lp.SecondaryCoolPoolIntensity > 0.01f)
                    AddPointPool("SkyCastle_CoreB", heroWorldPos + new Vector3(4.2f, 3.2f, -2.5f), lp.SecondaryCoolPoolColor, lp.LocalPoolRange, lp.SecondaryCoolPoolIntensity, 0.06f);
            }
            else
            {
                // Caves, Treasure Vaults, Misty/Witch Forests, Dark Towers, Sealed Towns & Mystic Warp Altars:
                // 1) Signature Scene Boss / Vault / Warp Core Spotlights!
                if (lp.Mood == NeoPixelSceneMood.TreasureVault)
                {
                    // Radiant golden hoard glow directly above every treasure chest + vault center!
                    Vector3 vaultCenter = new Vector3(map.Width * 0.5f, 2.2f, map.Height * 0.5f);
                    AddPointPool("Vault_GoldCenter", vaultCenter, lp.LocalPoolColor, 8.2f, 4.4f, 0.06f);
                    if (scene.Npcs != null)
                    {
                        for (int i = 0; i < scene.Npcs.Count && spawnedLightPositions.Count < 8; i++)
                        {
                            var n = scene.Npcs[i];
                            AddPointPool($"Vault_ChestGold_{i}", TileToWorld(n.X, n.Y, map.Height, 1.9f), lp.LocalPoolColor, 6.8f, 5.4f, 0.07f);
                        }
                    }
                }
                else if (scene.Id == 1005 || scene.Id == 1026 || scene.Id == 1039 || scene.Id == 1058)
                {
                    // Pulsing arcane cyan-gold warp core illuminating the portal arches from below!
                    AddPointPool("WarpPortal_ArcaneCore", TileToWorld(3, 6, map.Height, 1.6f), new Color(0.24f, 0.88f, 1.00f), 7.5f, 5.4f, 0.10f,
                        showGlowOrb: true, orbY: 0.34f, orbScale: 0.56f);
                    AddPointPool("WarpPortal_SanctumTop", TileToWorld(3, 2, map.Height, 2.1f), new Color(1.00f, 0.78f, 0.36f), 6.2f, 3.4f, 0.06f);
                }
                else if (scene.Id == 1009) // 森林守护者 Boss clearing
                {
                    AddPointPool("ForestGuardian_SpiritTree", TileToWorld(2, 18, map.Height, 2.2f), new Color(0.76f, 1.00f, 0.44f), 8.2f, 4.8f, 0.06f);
                }
                else if (scene.Id == 1016) // 强盗高塔顶层 扎鲁 Boss 双侧暖橙火盆
                {
                    AddPointPool("ZaruThrone_BrazierL", TileToWorld(8, 3, map.Height, 2.1f), new Color(1.00f, 0.52f, 0.18f), 7.4f, 5.0f, 0.12f, showGlowOrb: true, orbY: 0.80f, orbScale: 0.44f);
                    AddPointPool("ZaruThrone_BrazierR", TileToWorld(12, 3, map.Height, 2.1f), new Color(1.00f, 0.56f, 0.20f), 7.4f, 5.0f, 0.12f, showGlowOrb: true, orbY: 0.80f, orbScale: 0.44f);
                }
                else if (scene.Id == 1023) // 女巫森林深处 女巫 Boss 祭坛克制紫金聚光（不遮挡宝箱盖、不染脏全屏）
                {
                    AddPointPool("WitchSanctum_Cauldron", TileToWorld(7, 6, map.Height, 2.0f), new Color(0.80f, 0.58f, 0.96f), 6.8f, 3.6f, 0.09f);
                    AddPointPool("WitchSanctum_EerieGlow", TileToWorld(11, 8, map.Height, 2.0f), new Color(0.34f, 0.86f, 0.72f), 6.2f, 2.8f, 0.07f);
                }

                // 2) Anchor warm/cool pools around chests (spriteId==24), NPCs & portals!
                bool altToggle = false;
                if (scene.Npcs != null)
                {
                    for (int i = 0; i < scene.Npcs.Count && spawnedLightPositions.Count < 8; i++)
                    {
                        var npc = scene.Npcs[i];
                        if (npc.SpriteId <= 0) continue;
                        var npos = TileToWorld(npc.X, npc.Y, map.Height, 1.85f);
                        if (IsFarEnough(npos, 18f))
                        {
                            // Chests (spriteId==24) get an inviting warm golden treasure shimmer!
                            bool isChest = (npc.SpriteId == 24);
                            Color col = isChest
                                ? new Color(1.00f, 0.78f, 0.28f)
                                : (altToggle ? lp.SecondaryCoolPoolColor : lp.LocalPoolColor);
                            float inten = isChest ? 3.2f : (altToggle ? lp.SecondaryCoolPoolIntensity : lp.LocalPoolIntensity);
                            float rng = isChest ? 4.6f : lp.LocalPoolRange;
                            AddPointPool(isChest ? $"ChestShimmer_{i}" : $"Biome_NpcPool_{i}", npos, col, rng, inten, 0.08f);
                            altToggle = !altToggle;
                        }
                    }
                }
                if (scene.TriggerZones != null)
                {
                    for (int i = 0; i < scene.TriggerZones.Count && spawnedLightPositions.Count < 9; i++)
                    {
                        var tz = scene.TriggerZones[i];
                        if (tz.Coords == null || tz.Coords.Count == 0) continue;
                        var c0 = tz.Coords[0];
                        var ppos = TileToWorld(c0.X, c0.Y, map.Height, 1.85f);
                        if (IsFarEnough(ppos, 22f))
                        {
                            Color col = altToggle ? lp.SecondaryCoolPoolColor : lp.LocalPoolColor;
                            float inten = altToggle ? lp.SecondaryCoolPoolIntensity : lp.LocalPoolIntensity;
                            AddPointPool($"Biome_PortalPool_{i}", ppos, col, lp.LocalPoolRange, inten, 0.06f);
                            altToggle = !altToggle;
                        }
                    }
                }

                // 3) Automatic Corridor Guiding Torches / Glowing Crystals along walkable dungeon/tower/forest passages!
                // Ensures long corridors (SC1010, SC1015, SC1016, SC1021-1024) ALWAYS have warm/cool painterly depth!
                if (map != null && spawnedLightPositions.Count < 10)
                {
                    for (int ty = 3; ty < map.Height - 3 && spawnedLightPositions.Count < 10; ty += 4)
                    {
                        for (int tx = 3; tx < map.Width - 3 && spawnedLightPositions.Count < 10; tx += 4)
                        {
                            if (!map.IsWalkable(tx, ty)) continue;
                            var wpos = TileToWorld(tx, ty, map.Height, 1.9f);
                            if (!IsFarEnough(wpos, 52f)) continue; // ~7.2-tile spacing -> clean dark pockets between pools!
                            Color col = altToggle ? lp.SecondaryCoolPoolColor : lp.LocalPoolColor;
                            float inten = (altToggle ? lp.SecondaryCoolPoolIntensity : lp.LocalPoolIntensity) * 0.82f;
                            // Place tiny wall-mounted torch/crystal glow only when hugging a wall so walkways stay unobstructed!
                            bool hugNorthWall = (ty > 0 && !map.IsWalkable(tx, ty - 1));
                            bool showWallOrb = hugNorthWall && (lp.Mood == NeoPixelSceneMood.UndergroundCave || lp.Mood == NeoPixelSceneMood.DarkTower);
                            AddPointPool($"Corridor_Pool_{spawnedLightPositions.Count}", wpos, col, lp.LocalPoolRange * 0.92f, inten, 0.08f,
                                showGlowOrb: showWallOrb, orbY: 0.96f, orbScale: 0.34f, orbOffset: new Vector3(0f, 0f, 0.42f));
                            altToggle = !altToggle;
                        }
                    }
                }
            }

            // Spawn biome-matched dust motes, petals, HDR fireflies, siege embers, water sparkles & whisper-soft God Rays
            HD2DSceneAtmosphere.BuildAtmosphere(
                parent, scene.Id, scene.MappicId, map.Width, map.Height, heroWorldPos, waterTileCenters, lp);

            // Global URP Post-Processing Volume: Per-Scene LDR Storybook Grading (ZERO ACES!)
            var volGo = new GameObject("HD2D_PostProcessVolume");
            volGo.transform.SetParent(lightsRoot.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = $"NeoPixel_Profile_{lp.Mood}";

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(lp.BloomThreshold);
            bloom.intensity.Override(lp.BloomIntensity);
            bloom.scatter.Override(lp.BloomScatter);
            bloom.clamp.Override(6.0f);
            bloom.highQualityFiltering.Override(true);

            // DepthOfField disabled during exploration so pixel edges remain razor-crisp!
            // Activated gently in SC101 (ProloguePeacefulMorning) for handcrafted Octopath-style Tilt-Shift diorama feel,
            // and kept on VolumeProfile so HD2DBattleStage can activate subtle distant-backdrop bokeh during combat.
            bool enableCutsceneMiniatureDof = lp.Mood == NeoPixelSceneMood.ProloguePeacefulMorning;
            var dof = profile.Add<DepthOfField>(enableCutsceneMiniatureDof);
            dof.active = enableCutsceneMiniatureDof;
            dof.mode.Override(enableCutsceneMiniatureDof ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Off);
            dof.focusDistance.Override(enableCutsceneMiniatureDof ? 18.2f : 23.5f);
            dof.focalLength.Override(enableCutsceneMiniatureDof ? 38f : 34f);
            dof.aperture.Override(enableCutsceneMiniatureDof ? 11.0f : 6.8f);

            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(lp.SplitShadows);
            split.highlights.Override(lp.SplitHighlights);
            split.balance.Override(lp.SplitBalance);

            // Vignette: disabled in bright daytime towns; soft slate-blue framing in dim/night/cave scenes!
            var vig = profile.Add<Vignette>(true);
            vig.active = lp.VignetteIntensity > 0.005f;
            vig.intensity.Override(lp.VignetteIntensity);
            vig.color.Override(lp.VignetteColor);
            vig.smoothness.Override(lp.VignetteSmoothness);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(lp.PostExposure);
            colorAdj.contrast.Override(lp.Contrast);
            colorAdj.saturation.Override(lp.Saturation);

            vol.sharedProfile = profile;
        }

        public static void BuildSceneContentsInto(Transform root, ContentDatabase db, SceneDef scene, MapDef map, Vector3 heroWorldPos, Transform heroTransform = null)
        {
            var waterTileCenters = BuildExtrudedTileMesh(root, db, scene, map, out var indoorLightCenters);

            var npcsContainer = new GameObject("NPCs");
            npcsContainer.transform.SetParent(root, false);
            foreach (var npc in scene.Npcs)
            {
                if (npc.SpriteId <= 0 || npc.SpriteId == 24) continue;
                var go = new GameObject($"NPC_{npc.Id}_{(string.IsNullOrEmpty(npc.Name) ? "Anon" : npc.Name)}");
                go.transform.SetParent(npcsContainer.transform, false);
                go.transform.position = TileToWorld(npc.X, npc.Y, map.Height, 0.01f);
                var bb = go.AddComponent<HD2DBillboardSprite>();
                bb.EnableOcclusionSilhouette = false; // NPCs stay naturally occluded by tables/walls; reserve silhouette for Hero & chests
                bb.Initialize(npc.SpriteId, npc.Dir);
            }

            BuildPortalBeacons(root, scene, map);
            BuildLightingAndAtmosphere(root, scene, map, heroWorldPos, waterTileCenters, indoorLightCenters, heroTransform);
        }

        private static void BuildPortalBeacons(Transform root, SceneDef scene, MapDef map)
        {
            if (scene?.TriggerZones == null) return;
            var container = new GameObject("PortalBeacons");
            container.transform.SetParent(root, false);

            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Resources.Load<Shader>("Shaders/HD2DVfxBillboard")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");
            if (shader == null) return;
            var mat = new Material(shader) { name = "HD2D_PortalBeaconMat" };
            var beaconColor = new Color(0.28f, 0.88f, 1.0f, 0.72f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", beaconColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", beaconColor);

            var seen = new HashSet<Vector2Int>();
            foreach (var tz in scene.TriggerZones)
            {
                if (tz.Commands == null || tz.Coords == null) continue;
                bool isPortal = tz.Commands.Exists(c => c != null && c.Count > 0 && c[0] == "scene");
                bool isStoryCutscene = tz.Commands.Exists(c => c != null && c.Count > 0
                    && (c[0] == "fight" || c[0] == "say" || c[0] == "film"));
                if (!isPortal || isStoryCutscene) continue;

                foreach (var c in tz.Coords)
                {
                    var key = new Vector2Int(c.X, c.Y);
                    if (!seen.Add(key) || !map.IsWalkable(c.X, c.Y)) continue;

                    var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    marker.name = $"Portal_{c.X}_{c.Y}";
                    marker.transform.SetParent(container.transform, false);
                    marker.transform.position = TileToWorld(c.X, c.Y, map.Height, 0.03f);
                    marker.transform.localScale = new Vector3(0.68f, 0.02f, 0.68f);
                    var col = marker.GetComponent<Collider>();
                    if (col != null)
                    {
                        if (Application.isPlaying) Object.Destroy(col);
                        else Object.DestroyImmediate(col);
                    }
                    var mr = marker.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.sharedMaterial = mat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }
        }

        /// <summary>
        /// Flood-fills true player-reachable walkable tiles from valid trigger zones, NPCs, or spawn fallback.
        /// Prevents unreachable collision=0 interior wall/cliff/hedge tiles (common in original J2ME maps) from
        /// collapsing to height 0.0 and forming sunken pits inside solid walls.
        /// </summary>
        private static bool[,] ComputeReachableWalkableGrid(SceneDef scene, MapDef map, HashSet<Vector2Int> invisiblePropTiles)
        {
            int w = map.Width;
            int h = map.Height;
            var reachable = new bool[w, h];
            var queue = new Queue<Vector2Int>(128);

            bool CanWalk(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return false;
                if (map.GetCollision(x, y) >= 7) return false;
                if (invisiblePropTiles != null && invisiblePropTiles.Contains(new Vector2Int(x, y))) return false;
                return true;
            }

            void TrySeed(int x, int y)
            {
                if (!CanWalk(x, y) || reachable[x, y]) return;
                reachable[x, y] = true;
                queue.Enqueue(new Vector2Int(x, y));
            }

            if (scene?.TriggerZones != null)
            {
                for (int i = 0; i < scene.TriggerZones.Count; i++)
                {
                    var tz = scene.TriggerZones[i];
                    if (tz?.Coords == null) continue;
                    for (int j = 0; j < tz.Coords.Count; j++)
                        TrySeed(tz.Coords[j].X, tz.Coords[j].Y);
                }
            }
            if (scene?.Npcs != null)
            {
                for (int i = 0; i < scene.Npcs.Count; i++)
                {
                    var npc = scene.Npcs[i];
                    if (npc != null) TrySeed(npc.X, npc.Y);
                }
            }

            // Fallback seed if a cutscene map has no walkable trigger zones or NPCs
            if (queue.Count == 0)
            {
                FindWalkableSpawn(map, out int sx, out int sy);
                TrySeed(sx, sy);
            }

            int[] dxs = { 1, -1, 0, 0 };
            int[] dys = { 0, 0, 1, -1 };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    int nx = cur.x + dxs[d];
                    int ny = cur.y + dys[d];
                    if (CanWalk(nx, ny) && !reachable[nx, ny])
                    {
                        reachable[nx, ny] = true;
                        queue.Enqueue(new Vector2Int(nx, ny));
                    }
                }
            }

            return reachable;
        }

        private static int GuessNearbyFloorTile(MapDef map, ContentDatabase db, int mappicId, int tx, int ty, int fallbackTile)
        {
            int[] dx = { 0, -1, 1, 0, -1, 1, -1, 1 };
            int[] dy = { 1, 0, 0, -1, 1, 1, -1, -1 };
            for (int i = 0; i < dx.Length; i++)
            {
                int nx = tx + dx[i];
                int ny = ty + dy[i];
                if (nx < 0 || ny < 0 || nx >= map.Width || ny >= map.Height) continue;
                if (map.GetCollision(nx, ny) >= 7) continue;

                int tid = map.GetGround(nx, ny);
                if (db != null && db.GetBillboardPropRule(mappicId, tid) != null) continue;

                if (mappicId == 1)
                {
                    if (tid == 1 || tid == 2 || tid == 33) return tid;
                    if (tid == 3 || tid == 4 || tid == 8 || tid == 9 || tid == 16 || tid == 17) return 2;
                }
                else if (mappicId == 2)
                {
                    if (tid == 53 || tid == 37 || tid == 35 || tid == 40 || tid == 1 || tid == 2)
                        return tid;
                    if (tid == 3 || tid == 4 || (tid >= 8 && tid <= 11) || (tid >= 16 && tid <= 19))
                        return 2;
                    if ((tid >= 112 && tid <= 117) || (tid >= 120 && tid <= 123))
                        return 113;
                }
                else if (mappicId == 3)
                {
                    if (tid == 56 || tid == 36 || tid == 1 || tid == 14 || tid == 47)
                        return tid;
                    if (tid == 5 || tid == 6 || tid == 7 || tid == 13 || tid == 15 || tid == 21 || tid == 22 || tid == 23)
                        return 14;
                }
            }
            return fallbackTile;
        }

        private static void BuildSkyBackdrop(Transform parent, SceneDef scene, MapDef map, bool isClearBlueSky)
        {
            if (parent == null || map == null) return;
            var shader = Shader.Find("RainbowEngine/HD2DSkyBackdrop")
                ?? Resources.Load<Shader>("Shaders/HD2DSkyBackdrop");
            if (shader == null) return;

            var go = new GameObject("HD2D_SkyBackdrop");
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();

            // Camera-aligned grand sky canvas (tilted 26 deg to face the heroic sky camera squarely)
            // anchored 18 units behind the floating castle so UV.y maps 1:1 to screen sky height with zero edge clipping!
            const float skyPitchDeg = 26f;
            Quaternion skyRot = Quaternion.Euler(skyPitchDeg, 0f, 0f);
            Vector3 camForward = skyRot * Vector3.forward;
            Vector3 camUp = skyRot * Vector3.up;
            Vector3 castleBase = TileToWorld(24, 19, map.Height, 0.08f);
            // Match HD2DCutsceneDirector's optical skyLook (8.4f * 0.465f = 3.91f) so horizon gradient & sunlit halo align dead-center behind the castle
            Vector3 skyFocus = castleBase + camUp * 3.91f;
            go.transform.position = skyFocus + camForward * 18.0f;
            go.transform.rotation = skyRot;

            const float halfW = 58f;
            const float halfH = 34f;

            var mesh = new Mesh { name = "HD2D_SkyBackdropMesh" };
            mesh.vertices = new[]
            {
                new Vector3(-halfW, -halfH, 0f),
                new Vector3( halfW, -halfH, 0f),
                new Vector3( halfW,  halfH, 0f),
                new Vector3(-halfW,  halfH, 0f),
            };
            mesh.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mf.sharedMesh = mesh;

            var mat = new Material(shader) { name = $"HD2D_SkyBackdropMat_SC{scene?.Id ?? 0}" };
            // Halo sits directly behind the floating Rainbow Castle visual center
            mat.SetVector("_HaloCenter", new Vector4(0.50f, 0.485f, 0f, 0f));

            if (isClearBlueSky)
            {
                // SC100: Crisp Makoto-Shinkai / Sword-of-Convallaria sunlit cel anime clear sky
                mat.SetColor("_ZenithColor", new Color(0.06f, 0.28f, 0.76f, 1f));
                mat.SetColor("_MidColor", new Color(0.22f, 0.60f, 0.96f, 1f));
                mat.SetColor("_HorizonColor", new Color(0.76f, 0.92f, 1.00f, 1f));
                mat.SetColor("_HaloColor", new Color(1.00f, 0.97f, 0.86f, 1f));
                mat.SetFloat("_HaloStrength", 0.24f);
                mat.SetFloat("_CirrusStrength", 0.14f);
                mat.SetColor("_CirrusColor", new Color(0.98f, 0.99f, 1.00f, 1f));
                mat.SetFloat("_StormCloudStrength", 0f);
                mat.SetFloat("_LightningFlash", 0f);
            }
            else
            {
                // SC102: Dramatic deep indigo-sapphire thunderhead storm sky mirroring SC100's heroic framing
                mat.SetColor("_ZenithColor", new Color(0.02f, 0.04f, 0.16f, 1f));
                mat.SetColor("_MidColor", new Color(0.07f, 0.13f, 0.34f, 1f));
                mat.SetColor("_HorizonColor", new Color(0.16f, 0.22f, 0.44f, 1f));
                mat.SetColor("_HaloColor", new Color(0.52f, 0.72f, 1.00f, 1f));
                mat.SetFloat("_HaloStrength", 0.32f);
                mat.SetFloat("_CirrusStrength", 0.15f);
                mat.SetColor("_CirrusColor", new Color(0.30f, 0.44f, 0.74f, 1f));
                mat.SetFloat("_StormCloudStrength", 0.66f);
                mat.SetColor("_StormCloudColor", new Color(0.04f, 0.05f, 0.16f, 1f));
                mat.SetFloat("_LightningFlash", 0f);
            }

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        public static void FindWalkableSpawnPublic(MapDef map, out int sx, out int sy) => FindWalkableSpawn(map, out sx, out sy);

        private static void FindWalkableSpawn(MapDef map, out int sx, out int sy)
        {
            int cx = map.Width / 2;
            int cy = map.Height / 2;
            for (int r = 0; r < Mathf.Max(map.Width, map.Height); r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (map.IsWalkable(cx + dx, cy + dy))
                        {
                            sx = cx + dx;
                            sy = cy + dy;
                            return;
                        }
                    }
                }
            }
            sx = 1;
            sy = 1;
        }
    }
}
