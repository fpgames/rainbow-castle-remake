using System.IO;
using System.Linq;
using NUnit.Framework;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Battle;
using RainbowEngine.Unity.HD2D;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RainbowEngine.Core.Tests
{
    public sealed class BattleUiPolishTests
    {
        private static ContentDatabase LoadRc1Database()
        {
            string packDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            return ContentDatabase.LoadFromDirectory(packDir);
        }

        [Test]
        public void BattleCursorMemory_RemembersPerHeroMultiLevelSelections_AndResetsChildOnParentSwitch()
        {
            var mem = new BattleCursorMemory();

            // Hero 1 (Akai) chooses Magic -> Skill #44 (index 2)
            mem.RecordMainCommand(1, 1);
            mem.RecordSkillSelection(1, 2, 44);
            mem.RecordEnemyTarget(1, 1);

            // Hero 2 (Lisa) chooses Item -> Item #30 (index 1), Ally 0
            mem.RecordMainCommand(2, 2);
            mem.RecordItemSelection(2, 1, 30);
            mem.RecordAllyTarget(2, 0);

            // Hero 3 (Leiman) chooses Attack (index 0)
            mem.RecordMainCommand(3, 0);

            Assert.AreEqual(1, mem.GetMainCommandIndex(1, canRun: true));
            Assert.AreEqual(2, mem.ResolveSkillIndex(1, new[] { 40, 53, 44, 47 }));
            Assert.AreEqual(1, mem.ResolveEnemyTarget(1, new[] { true, true, true }, 0));

            Assert.AreEqual(2, mem.GetMainCommandIndex(2, canRun: true));
            Assert.AreEqual(1, mem.ResolveItemIndex(2, new[] { 29, 30, 31 }));
            Assert.AreEqual(0, mem.ResolveAllyTarget(2, new[] { true, true, true }, 1));

            Assert.AreEqual(0, mem.GetMainCommandIndex(3, canRun: true));

            // If Hero 1's remembered enemy dies, falls back gracefully to active enemy
            Assert.AreEqual(2, mem.ResolveEnemyTarget(1, new[] { false, false, true }, 0));

            // Exact j.java:462-466: switching parent command from Magic(1) to Item(2) resets newly entered child cursor to 0
            mem.RecordMainCommand(1, 2);
            Assert.AreEqual(2, mem.GetMainCommandIndex(1, canRun: true));
            Assert.AreEqual(0, mem.ResolveItemIndex(1, new[] { 29, 30, 31 }));

            // If Run(3) was remembered but next battle forbids running (Boss), clamps cleanly back to Attack(0)
            mem.RecordMainCommand(3, 3);
            Assert.AreEqual(3, mem.GetMainCommandIndex(3, canRun: true));
            Assert.AreEqual(0, mem.GetMainCommandIndex(3, canRun: false));
        }

        [Test]
        public void BattlePlateLayoutSolver_FiveEnemySwarm_SeparatesAllOverlappingPlatesWithinBounds()
        {
            // Simulate 5 enemies tightly clustered in front/back rows (like form_4v5_swarm)
            var boxes = new[]
            {
                new BattlePlateLayoutSolver.PlateBox { X = -420f, Y = -110f, Width = 212f, Height = 46f, IsPriority = true },
                new BattlePlateLayoutSolver.PlateBox { X = -405f, Y = -102f, Width = 126f, Height = 32f, IsPriority = false },
                new BattlePlateLayoutSolver.PlateBox { X = -390f, Y = -115f, Width = 126f, Height = 32f, IsPriority = false },
                new BattlePlateLayoutSolver.PlateBox { X = -290f, Y = -108f, Width = 126f, Height = 32f, IsPriority = false },
                new BattlePlateLayoutSolver.PlateBox { X = -280f, Y = -98f,  Width = 126f, Height = 32f, IsPriority = false },
            };

            const float minX = -920f, maxX = 920f, minY = -320f, maxY = 420f;
            BattlePlateLayoutSolver.ResolveOverlaps(boxes, minX, maxX, minY, maxY, padding: 6f, iterations: 16);

            for (int i = 0; i < boxes.Length; i++)
            {
                Assert.GreaterOrEqual(boxes[i].X - boxes[i].Width * 0.5f, minX - 0.5f, $"Box {i} left out of bounds");
                Assert.LessOrEqual(boxes[i].X + boxes[i].Width * 0.5f, maxX + 0.5f, $"Box {i} right out of bounds");
                Assert.GreaterOrEqual(boxes[i].Y - boxes[i].Height * 0.5f, minY - 0.5f, $"Box {i} bottom out of bounds");
                Assert.LessOrEqual(boxes[i].Y + boxes[i].Height * 0.5f, maxY + 0.5f, $"Box {i} top out of bounds");

                for (int j = i + 1; j < boxes.Length; j++)
                {
                    float dx = Mathf.Abs(boxes[i].X - boxes[j].X);
                    float dy = Mathf.Abs(boxes[i].Y - boxes[j].Y);
                    bool overlapX = dx < (boxes[i].Width + boxes[j].Width) * 0.5f - 0.5f;
                    bool overlapY = dy < (boxes[i].Height + boxes[j].Height) * 0.5f - 0.5f;
                    Assert.IsFalse(overlapX && overlapY, $"Enemy plates {i} and {j} still overlap after resolution!");
                }
            }
        }

        [Test]
        public void BattleHudCinemaArt_AndAllHdPortraits_LoadCleanlyWithoutDebugVfxButton()
        {
            var db = LoadRc1Database();
            Assert.IsNotNull(db);

            // Verify all new Cinema HD-2D procedural sprites & Buff icons generate cleanly
            Assert.IsNotNull(JRPGUiArt.BattleGlassPanel);
            Assert.IsNotNull(JRPGUiArt.BattleDetailPanel);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardIdle);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardActive);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardDanger);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardDown);
            Assert.IsNotNull(JRPGUiArt.BattleHeroCardTarget);
            Assert.IsNotNull(JRPGUiArt.BattleCommandGlow);
            Assert.IsNotNull(JRPGUiArt.BattleRoundRibbon);
            Assert.IsNotNull(JRPGUiArt.BattleSpeedPill);
            Assert.IsNotNull(JRPGUiArt.BattleSpeedPillActive);
            Assert.IsNotNull(JRPGUiArt.BattleDiamondGold);
            Assert.IsNotNull(JRPGUiArt.BattleDiamondTarget);
            Assert.IsNotNull(JRPGUiArt.BattleDiamondNextRound);
            Assert.IsNotNull(JRPGUiArt.IconBuffAtk);
            Assert.IsNotNull(JRPGUiArt.IconBuffDef);
            Assert.IsNotNull(JRPGUiArt.IconBuffSpd);
            Assert.IsNotNull(JRPGUiArt.IconBossCrown);
            Assert.IsNotNull(JRPGUiArt.IconSparkleStar);

            // Verify Borderless Editorial Battle UI v2 kit (LXGWNeoZhiSong font, feathered bust shader, ink veils & 4-point star)
            Assert.IsNotNull(JRPGUiArt.EditorialFont);
            Assert.AreEqual("LXGWNeoZhiSong", JRPGUiArt.EditorialFont.name,
                "Battle HUD EditorialFont must load bundled LXGWNeoZhiSong.ttf!");
            Assert.IsNotNull(JRPGUiArt.FeatheredBustMaterial);
            Assert.IsNotNull(JRPGUiArt.FeatheredBustDownMaterial);
            Assert.IsNotNull(JRPGUiArt.BattleVeilCornerTL);
            Assert.IsNotNull(JRPGUiArt.BattleVeilCornerTR);
            Assert.IsNotNull(JRPGUiArt.BattleVeilCornerBL);
            Assert.IsNotNull(JRPGUiArt.BattleVeilBottomStrip);
            Assert.IsNotNull(JRPGUiArt.BattleVeilLocalMist);
            Assert.IsNotNull(JRPGUiArt.BattleVeilVictoryBand);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineFadeRight);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineFadeLeft);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineCenter);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineVertical);
            Assert.IsNotNull(JRPGUiArt.BattleCursorStar4);
            Assert.IsNotNull(JRPGUiArt.BattleHairlineDiamond);
            Assert.IsNotNull(JRPGUiArt.BattleAstrolabeNeedle);
            Assert.IsNotNull(JRPGUiArt.BattleSpeedDiamondClock);
            Assert.IsNotNull(JRPGUiArt.BattleBuffDiamondAtk);
            Assert.IsNotNull(JRPGUiArt.BattleBuffDiamondDef);
            Assert.IsNotNull(JRPGUiArt.BattleBuffDiamondSpd);
            Assert.IsNotNull(JRPGUiArt.BattleVictoryOrnament);
            Assert.IsNotNull(JRPGUiArt.BattleHeroAuraGold);
            Assert.IsNotNull(JRPGUiArt.BattleHeroAuraDanger);
            Assert.IsNotNull(JRPGUiArt.BattleHeroAuraTarget);
            Assert.IsNotNull(JRPGUiArt.BattleKeyMicroOutline);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondGold);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondTarget);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondAlly);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondEnemy);
            Assert.IsNotNull(JRPGUiArt.BattleWireDiamondNext);

            // Verify 100% HD 512x512 cel portraits for all 5 playable heroes & all combat enemies
            bool prevHd = HD2DSpriteSource.UseHDAssets;
            try
            {
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                for (int heroId = 1; heroId <= 5; heroId++)
                {
                    var p = HD2DSpriteSource.LoadPortrait(heroId);
                    Assert.IsNotNull(p, $"Missing HD hero portrait HD/portrait/{heroId}");
                }

                var enemies = db.Actors.Values.Where(a => a.FighterImgId >= 11 && a.FighterImgId < 60).ToList();
                Assert.Greater(enemies.Count, 30);
                foreach (var e in enemies)
                {
                    var bp = HD2DSpriteSource.LoadBossPortrait(e.FighterImgId);
                    Assert.IsNotNull(bp, $"Missing HD enemy portrait HD/portrait/boss_{e.FighterImgId} for {e.Name}");
                }
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
            }

            // Instantiate HD2DBattleHud shell in EditMode and assert zero debug VFX button exists
            var go = new GameObject("TestBattleHudHost");
            try
            {
                var hud = go.AddComponent<HD2DBattleHud>();
                hud.Initialize(JRPGUiArt.GameFont);
                Assert.IsFalse(hud.HasDebugVfxPackButton);
                Assert.IsNull(go.transform.Find("RainbowBattleHUD_Canvas/BattleHudRoot/BtnVfxPack"),
                    "Formal battle HUD must NOT contain the debug BtnVfxPack button!");
                Assert.IsNotNull(go.transform.Find("RainbowBattleHUD_Canvas/BattleHudRoot/BtnSpeed"),
                    "Formal battle HUD must keep the clean 1x/2x speed pill!");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PortraitAspectRatio_HelperAndDefaults_EnforceZeroDistortion()
        {
            Assert.AreEqual(1f, JRPGUiArt.DefaultBustPortraitUv.width / JRPGUiArt.DefaultBustPortraitUv.height, 0.001f,
                "DefaultBustPortraitUv must be strictly 1:1!");
            Assert.AreEqual(1f, JRPGUiArt.DefaultBustPortraitUv.yMax, 0.001f,
                "DefaultBustPortraitUv must reach v=1.00 so top hair/helmet plumes are never clipped!");
            Assert.AreEqual(1f, JRPGUiArt.DefaultHeadCropUv.width / JRPGUiArt.DefaultHeadCropUv.height, 0.001f,
                "DefaultHeadCropUv must be strictly 1:1!");
            Assert.AreEqual(JRPGUiArt.DefaultBustPortraitUv.yMin, JRPGUiArt.FeatheredBustMaterial.GetFloat("_UvMinY"), 0.001f,
                "FeatheredBustMaterial _UvMinY must align with DefaultBustPortraitUv.yMin!");

            var tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            try
            {
                // Square rect keeps exact base UV
                var sqUv = JRPGUiArt.ComputeAspectPreservingUvRect(tex, JRPGUiArt.DefaultBustPortraitUv, 144f, 144f);
                Assert.AreEqual(JRPGUiArt.DefaultBustPortraitUv, sqUv);

                // Tall rect cover-crops horizontally instead of stretching vertically
                var tallUv = JRPGUiArt.ComputeAspectPreservingUvRect(tex, JRPGUiArt.DefaultBustPortraitUv, 104f, 134f);
                float tallPixelAspect = (tallUv.width * tex.width) / (tallUv.height * tex.height);
                Assert.AreEqual(104f / 134f, tallPixelAspect, 0.002f, "Tall portrait rect must preserve exact pixel aspect ratio!");

                // Wide rect cover-crops vertically with top bias so face/head stays intact
                var wideUv = JRPGUiArt.ComputeAspectPreservingUvRect(tex, JRPGUiArt.DefaultBustPortraitUv, 160f, 120f);
                float widePixelAspect = (wideUv.width * tex.width) / (wideUv.height * tex.height);
                Assert.AreEqual(160f / 120f, widePixelAspect, 0.002f, "Wide portrait rect must preserve exact pixel aspect ratio!");
                Assert.Greater(wideUv.yMax, 0.90f, "Wide crop must stay top-biased to keep hero head visible!");
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void BattleHud_FourHeroLayout_HasReadableScaleZeroPortraitDistortionAndNoDrawerOverlap()
        {
            var db = LoadRc1Database();
            bool prevHd = HD2DSpriteSource.UseHDAssets;
            var go = new GameObject("TestBattleHudScaleHost");
            try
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
                        Level = 18,
                        BaseMaxHp = 192,
                        CurrentHp = 192,
                        BaseMaxMp = 87,
                        CurrentMp = 87,
                        BaseAtk = 55,
                        BaseDef = 42,
                        BaseSpd = 60 - id * 5,
                    });
                }

                var session = new BattleSession(db, state, new[] { 14 }, canRun: true, loseIsGameOver: false, rng: new SeededRandomSource(7));
                var hud = go.AddComponent<HD2DBattleHud>();
                hud.Initialize(JRPGUiArt.EditorialFont);
                hud.BindBattle(db, state, session, stage: null, doubleSpeed: false);
                hud.ShowCommandDeckForHero(0, 0, canRun: true);

                var root = go.transform.Find("RainbowBattleHUD_Canvas/BattleHudRoot");
                Assert.IsNotNull(root);

                // 1. Unified 5-tier typography scale + Bold/Dynamic-Focus weight hierarchy on 1920x1080 canvas
                var turnBadge = root.Find("TurnHeader/TurnBadge")?.GetComponent<Text>();
                Assert.IsNotNull(turnBadge);
                Assert.AreEqual(JRPGUiArt.FontTitle, turnBadge.fontSize, "Turn badge font must match T2 FontTitle (28px)!");
                Assert.AreEqual(FontStyle.Bold, turnBadge.fontStyle, "TurnBadge structural anchor must be Bold!");

                var atkLbl = root.Find("CommandPanel/MainDeck/MainCmdList/BtnAttack/Label")?.GetComponent<Text>();
                var sklLbl = root.Find("CommandPanel/MainDeck/MainCmdList/BtnSkill/Label")?.GetComponent<Text>();
                Assert.IsNotNull(atkLbl);
                Assert.IsNotNull(sklLbl);
                Assert.AreEqual(JRPGUiArt.FontTitle, atkLbl.fontSize, "Main command font must match T2 FontTitle (28px)!");
                Assert.AreEqual(FontStyle.Bold, atkLbl.fontStyle, "Focused main command (Attack) must switch to Bold!");
                Assert.AreEqual(FontStyle.Normal, sklLbl.fontStyle, "Unfocused main command (Skill) must stay Regular!");

                var hintBar = root.Find("InputHintFooter");
                Assert.IsTrue(hintBar == null || !hintBar.gameObject.activeSelf,
                    "Redundant bottom keyboard shortcut footer must remain hidden during battle!");

                // 2. Party dock portraits: large, square, airy spacing, zero aspect-ratio distortion,
                //    strict internal portrait-vs-stats alignment, AND FF HD-2D active-turn card lift + golden outline!
                var partyDock = root.Find("PartyStatusDock") as RectTransform;
                Assert.IsNotNull(partyDock);
                Assert.GreaterOrEqual(partyDock.sizeDelta.y, 160f, "PartyStatusDock height must be >= 160px for legibility!");
                var partyRowLayout = partyDock.Find("PartyRow")?.GetComponent<HorizontalLayoutGroup>();
                Assert.IsNotNull(partyRowLayout);
                Assert.GreaterOrEqual(partyRowLayout.spacing, 14f, "Party cards must keep generous horizontal breathing room!");

                Assert.IsNotNull(JRPGUiArt.BattleActiveCardHighlight, "Missing FF HD-2D active card highlight sprite!");
                Assert.IsNotNull(JRPGUiArt.BattleHeroLiftShadow, "Missing lifted active card drop shadow sprite!");
                Assert.IsNotNull(JRPGUiArt.FeatheredBustActiveMaterial, "Missing active hero outline portrait material!");
                Assert.GreaterOrEqual(JRPGUiArt.FeatheredBustActiveMaterial.GetFloat("_OutlineStrength"), 0.8f);
                Assert.IsNotNull(Resources.Load<Shader>("Shaders/HD2DHeroTurnAura") ?? Shader.Find("RainbowEngine/HD2DHeroTurnAura"),
                    "Missing HD2DHeroTurnAura shader for glowing active battlefield hero outline!");

                // Floor ring must be high-res, anisotropic, and hollow in the center (never blurry or solid filled!)
                var ringTex = JRPGUiArt.MagicRingTexture;
                Assert.IsNotNull(ringTex);
                Assert.GreaterOrEqual(ringTex.width, 512, "MagicRingTexture must be >= 512px for crisp floor geometry!");
                Assert.GreaterOrEqual(ringTex.anisoLevel, 8, "MagicRingTexture must use high anisotropic filtering for grazing floor angles!");
                Assert.Less(ringTex.GetPixel(ringTex.width / 2, ringTex.height / 2).a, 0.01f,
                    "MagicRingTexture center must remain completely transparent (hollow ring, not a solid disc)!");

                // 9-sliced Crystalline Ice-Cyan Active Card Frame must have transparent outer margin, luminous straight border, and airy translucent interior (never opaque!)
                var hlTex = JRPGUiArt.BattleActiveCardHighlight.texture;
                Assert.GreaterOrEqual(hlTex.width, 128, "Crystalline active card 9-slice sprite must be high-res (>= 128px)!");
                Assert.Less(hlTex.GetPixel(0, 0).a, 0.02f, "Outer glow padding corner must fade cleanly to transparent!");
                Color borderA = hlTex.GetPixel(hlTex.width / 2, hlTex.height - 15);
                Color borderB = hlTex.GetPixel(hlTex.width / 2 - 20, hlTex.height - 15);
                Color centerPx = hlTex.GetPixel(hlTex.width / 2, hlTex.height / 2);
                Assert.AreEqual(borderA.a, borderB.a, 0.01f, "Crystalline active card top rail must stay laser-straight and horizontally uniform!");
                Assert.GreaterOrEqual(borderA.a, 0.85f, "Crystalline active card hairline border must be crisp and luminous!");
                Assert.LessOrEqual(centerPx.a, 0.35f, "Crystalline active card interior must stay airy & translucent (never an opaque solid box)!");

                float cardH = partyDock.sizeDelta.y - 2f;
                const float outlinePadPx = 5f;
                for (int i = 0; i < 4; i++)
                {
                    var slot = root.Find($"PartyStatusDock/PartyRow/HeroSlot_{i}/CardBody") as RectTransform;
                    Assert.IsNotNull(slot, $"Missing HeroSlot_{i}");

                    var cardHighlightImg = slot.Find("ActiveCardHighlight")?.GetComponent<Image>();
                    var cardHighlight = cardHighlightImg?.gameObject;
                    var topFinial = slot.Find("TopGoldFinial")?.gameObject;
                    Assert.IsNotNull(cardHighlight);
                    Assert.IsNotNull(topFinial);

                    var portrait = slot.Find("Portrait")?.GetComponent<RawImage>();
                    Assert.IsNotNull(portrait, $"Missing Portrait on HeroSlot_{i}");
                    Assert.IsNotNull(portrait.texture, $"Missing texture on HeroSlot_{i}");
                    Vector2 size = portrait.rectTransform.sizeDelta;
                    Assert.GreaterOrEqual(size.x, 130f, $"HeroSlot_{i} portrait width too small");
                    Assert.GreaterOrEqual(size.y, 130f, $"HeroSlot_{i} portrait height too small");

                    if (i == 0)
                    {
                        Assert.GreaterOrEqual(slot.anchoredPosition.y, 14f,
                            "Active hero card must lift noticeably (>= 14px) in FF HD-2D style!");
                        Assert.IsTrue(cardHighlight.activeSelf && cardHighlightImg.type == Image.Type.Sliced,
                            "Active hero card must show 9-sliced Crystalline Ice-Cyan glowing frame!");
                        Assert.IsFalse(topFinial.activeSelf,
                            "Active hero top edge must stay dead-straight without protruding center finial bump!");
                        Assert.AreSame(JRPGUiArt.FeatheredBustActiveMaterial, portrait.material,
                            "Active hero portrait must use FeatheredBustActiveMaterial with luminous silhouette outline!");

                        // Generous symmetrical breathing room (>= 16px) between active frame crisp border (14px inside glow pad) and text/bars on all sides!
                        var hlRt = cardHighlightImg.rectTransform;
                        var lvRt = slot.Find("Lv") as RectTransform;
                        var hpValRt = slot.Find("HpVal") as RectTransform;
                        var mpTrackRt = slot.Find("MpTrack") as RectTransform;
                        var nameRt = slot.Find("Name") as RectTransform;
                        const float glowPad = 14f;
                        float frameRight = hlRt.offsetMax.x - glowPad;
                        float frameTop = cardH + hlRt.offsetMax.y - glowPad;
                        float frameBottom = hlRt.offsetMin.y + glowPad;
                        Assert.GreaterOrEqual(frameRight - lvRt.anchoredPosition.x, 16f,
                            "Lv label must keep >= 16px inner padding from the active frame's right border!");
                        Assert.GreaterOrEqual(frameRight - hpValRt.offsetMax.x, 16f,
                            "HP value must keep >= 16px inner padding from the active frame's right border!");
                        Assert.GreaterOrEqual(frameTop - (cardH + nameRt.offsetMax.y), 16f,
                            "Hero Name must keep >= 16px inner padding from the active frame's top border!");
                        Assert.GreaterOrEqual((cardH + mpTrackRt.offsetMin.y) - frameBottom, 16f,
                            "MP bar must keep >= 16px inner padding from the active frame's bottom border!");
                    }
                    else
                    {
                        Assert.AreEqual(0f, slot.anchoredPosition.y, 0.5f,
                            $"Idle HeroSlot_{i} must remain flush on the shared horizontal baseline!");
                        Assert.IsFalse(cardHighlight.activeSelf, $"Idle HeroSlot_{i} should not show active pedestal highlight!");
                        Assert.AreSame(JRPGUiArt.FeatheredBustMaterial, portrait.material,
                            $"Idle alive HeroSlot_{i} must use standard FeatheredBustMaterial without active outline!");
                    }

                    float rectAspect = size.x / size.y;
                    float uvAspect = (portrait.uvRect.width * portrait.texture.width) / (portrait.uvRect.height * portrait.texture.height);
                    Assert.AreEqual(rectAspect, uvAspect, 0.01f, $"HeroSlot_{i} portrait is distorted (rect={rectAspect:F3} vs uv={uvAspect:F3})!");

                    var nameTxt = slot.Find("Name")?.GetComponent<Text>();
                    var hpKey = slot.Find("HpKey")?.GetComponent<Text>();
                    var hpVal = slot.Find("HpVal")?.GetComponent<Text>();
                    var mpTrack = slot.Find("MpTrack") as RectTransform;
                    Assert.GreaterOrEqual(nameTxt.fontSize, 22);
                    Assert.GreaterOrEqual(hpKey.fontSize, 14);
                    Assert.GreaterOrEqual(hpVal.fontSize, 19);
                    Assert.IsNotNull(mpTrack, $"Missing MpTrack on HeroSlot_{i}");

                    // Visual portrait bounds (inside 5px symmetric outline pad) vs Name top & MP bar bottom must stay flush!
                    float visualPortraitBottom = portrait.rectTransform.anchoredPosition.y + outlinePadPx;
                    float visualPortraitTop = portrait.rectTransform.anchoredPosition.y + size.y - outlinePadPx;
                    float nameTop = cardH + nameTxt.rectTransform.offsetMax.y;
                    float mpTrackBottom = cardH + mpTrack.offsetMin.y;
                    Assert.LessOrEqual(Mathf.Abs(visualPortraitTop - nameTop), 4f,
                        $"HeroSlot_{i} portrait top ({visualPortraitTop}) and Name top ({nameTop}) must align tightly!");
                    Assert.LessOrEqual(Mathf.Abs((visualPortraitBottom + 8f) - mpTrackBottom), 6f,
                        $"HeroSlot_{i} portrait shoulder base ({visualPortraitBottom + 8f}) and MP bar bottom ({mpTrackBottom}) must align tightly!");
                }

                // Bottom ink veil must stay rich (>= 0.88 alpha) across the lower party-dock text band for terrain readability
                var botVeilTex = JRPGUiArt.BattleVeilBottomStrip.texture;
                Assert.IsNotNull(botVeilTex);
                float veilAlphaAtPartyTop = botVeilTex.GetPixel(botVeilTex.width / 2, Mathf.RoundToInt(botVeilTex.height * 0.42f)).a;
                Assert.GreaterOrEqual(veilAlphaAtPartyTop, 0.88f,
                    $"BattleVeilBottomStrip alpha at party-dock top ({veilAlphaAtPartyTop:F2}) is too faint over bright ground!");

                // 3. Turn-order diamond icons: larger & zero aspect-ratio distortion
                var firstDiamond = root.Find("DiamondTurnStripHost/DiamondTurnStrip/DiamondTurn_0") as RectTransform;
                Assert.IsNotNull(firstDiamond);
                Assert.GreaterOrEqual(firstDiamond.sizeDelta.x, 68f, "Active turn-order diamond must be >= 68px!");
                var firstIcon = firstDiamond.Find("DiamondMask/Icon")?.GetComponent<RawImage>();
                Assert.IsNotNull(firstIcon);
                Assert.IsNotNull(firstIcon.texture);
                float iconUvAspect = (firstIcon.uvRect.width * firstIcon.texture.width) / (firstIcon.uvRect.height * firstIcon.texture.height);
                Assert.AreEqual(1f, iconUvAspect, 0.01f, "Turn-order diamond hero icon UV must be strictly 1:1!");

                // 4. Open DualColumnDrawer must never collide horizontally with 4-hero PartyStatusDock,
                //    and PartyStatusDock must sit cleanly below CommandPanel (Issue #92 C-1: y=30px vs 38px) with zero glow clipping
                var cmdPanel = root.Find("CommandPanel") as RectTransform;
                var drawer = root.Find("CommandPanel/DualColumnDrawer") as RectTransform;
                Assert.IsNotNull(cmdPanel);
                Assert.IsNotNull(drawer);
                Assert.AreEqual(30f, partyDock.anchoredPosition.y, 0.5f,
                    "PartyStatusDock must anchor at PartyDockBottomY = 30px (Issue #92 C-1, matching exploration PartyStrip)!");
                Assert.Less(partyDock.anchoredPosition.y, cmdPanel.anchoredPosition.y,
                    "PartyStatusDock must sit lower than CommandPanel to offset internal card padding + active lift!");
                var activeSlot = root.Find("PartyStatusDock/PartyRow/HeroSlot_0/CardBody") as RectTransform;
                var activeHl = activeSlot.Find("ActiveCardHighlight") as RectTransform;
                float activeGlowBottom = partyDock.anchoredPosition.y + 2f + activeSlot.anchoredPosition.y + activeHl.offsetMin.y;
                Assert.GreaterOrEqual(activeGlowBottom, 24f,
                    $"Active hero outer glow bottom ({activeGlowBottom}px) must keep ample margin above screen bottom!");
                hud.OpenSkillDrawer();
                float canvasW = root is RectTransform rootRt && rootRt.rect.width >= 960f ? rootRt.rect.width : 1920f;
                float drawerRightEdge = cmdPanel.anchoredPosition.x + drawer.sizeDelta.x;
                float partyLeftEdge = canvasW + partyDock.anchoredPosition.x - partyDock.sizeDelta.x;
                Assert.LessOrEqual(drawerRightEdge + 12f, partyLeftEdge,
                    $"Open DualColumnDrawer right edge ({drawerRightEdge}) overlaps 4-hero PartyStatusDock left edge ({partyLeftEdge}) on canvasW={canvasW}!");
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void RecoveryUnits_ClearLastDigitThroughoutBounce()
        {
            var go = new GameObject("RecoveryUnitTest");
            try
            {
                var hud = go.AddComponent<HD2DBattleHud>();
                hud.Initialize(JRPGUiArt.GameFont);
                var cam = new GameObject("RecoveryCamera",typeof(Camera)).GetComponent<Camera>();
                cam.transform.SetParent(go.transform);
                foreach (var style in new[]{ HD2DBattleHud.BattlePopupStyle.HealHp,
                    HD2DBattleHud.BattlePopupStyle.HealMp, HD2DBattleHud.BattlePopupStyle.Revive })
                for (int digit=0; digit<10; ++digit)
                {
                    string text = digit==0 ? "+350" : digit==1 ? "+1" : "+120"+digit;
                    hud.SpawnCombatNumberPopup(Vector3.forward,text,style,
                        rightSuffix:style==HD2DBattleHud.BattlePopupStyle.HealMp ? "MP" : "HP");
                }
                var units = go.GetComponentsInChildren<Image>(true).Where(i=>i.name=="Suffix").ToArray();
                Assert.AreEqual(30,units.Length);
                var update = typeof(HD2DBattleHud).GetMethod("UpdateFloatingPopups",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                // The atlas is padded. Compare the actual outermost ink columns,
                // including the outline and shadow, rather than the cell bounds.
                float RightInk(Image image)
                {
                    Rect r = image.sprite.rect;
                    for (int x=(int)r.xMax-1; x>=r.x; --x)
                        for (int y=(int)r.y; y<r.yMax; ++y)
                            if (image.sprite.texture.GetPixel(x,y).a>0.15f)
                                return (x+1-r.center.x)/r.width * image.rectTransform.rect.width;
                    throw new System.Exception("Empty digit");
                }
                var pairs = units.Select(unit=>{
                    var tail = unit.transform.parent.GetComponentsInChildren<Image>(true)
                        .Last(i=>i.name.StartsWith("D_"));
                    return (unit:unit.rectTransform,digit:tail.rectTransform,ink:RightInk(tail));
                }).ToArray();
                for (int i=0; i<36; ++i)
                {
                    update.Invoke(hud,new object[]{cam,1f/60});
                    foreach (var pair in pairs)
                    {
                        float edge = pair.digit.anchoredPosition.x + pair.digit.localScale.x*pair.ink;
                        Assert.Greater(pair.unit.anchoredPosition.x+pair.unit.rect.xMin-edge,4f);
                    }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void BattleHud_HpMpLabelsAndValues_UseCinzelFont()
        {
            var db = LoadRc1Database();
            Assert.IsNotNull(db);
            Assert.IsNotNull(JRPGUiArt.CinzelFont, "JRPGUiArt.CinzelFont must load bundled Fonts/Cinzel.ttf");
            Assert.AreEqual("Cinzel", JRPGUiArt.CinzelFont.name);

            var state = new GameState("rc1", db.Manifest.FlagCount);
            state.Party.Add(PartyMemberState.FromActorDef(db.GetActor(1)));
            state.Party.Add(PartyMemberState.FromActorDef(db.GetActor(2)));
            var session = new BattleSession(db, state, new[] { 11 }, canRun: true, loseIsGameOver: false, rng: new SeededRandomSource(7));

            var go = new GameObject("TestBattleHudCinzelHost");
            try
            {
                var hud = go.AddComponent<HD2DBattleHud>();
                hud.Initialize(JRPGUiArt.GameFont);
                hud.BindBattle(db, state, session, stage: null, doubleSpeed: false);
                hud.SpawnCombatNumberPopup(Vector3.zero, "+85", HD2DBattleHud.BattlePopupStyle.HealHp, rightSuffix: "HP");
                hud.SpawnCombatNumberPopup(Vector3.zero, "+30", HD2DBattleHud.BattlePopupStyle.HealMp, rightSuffix: "MP");

                var allTexts = go.GetComponentsInChildren<Text>(includeInactive: true);
                var hpKeys = allTexts.Where(t => t.name == "HpKey").ToList();
                var hpVals = allTexts.Where(t => t.name == "HpVal").ToList();
                var mpKeys = allTexts.Where(t => t.name == "MpKey").ToList();
                var mpVals = allTexts.Where(t => t.name == "MpVal").ToList();
                var enemyHps = allTexts.Where(t => t.name == "HpLbl").ToList();
                var suffixes = go.GetComponentsInChildren<Image>(true).Where(t => t.name == "Suffix").ToList();
                var zhNames = allTexts.Where(t => t.name == "Name" || t.name == "NameLbl").ToList();

                Assert.Greater(hpKeys.Count, 0, "Expected hero HpKey texts");
                Assert.Greater(hpVals.Count, 0, "Expected hero HpVal texts");
                Assert.Greater(mpKeys.Count, 0, "Expected hero MpKey texts");
                Assert.Greater(mpVals.Count, 0, "Expected hero MpVal texts");
                Assert.Greater(enemyHps.Count, 0, "Expected enemy HpLbl texts");
                Assert.AreEqual(2, suffixes.Count, "Expected HP and MP Cinzel atlas units");
                foreach (var suffix in suffixes)
                {
                    Assert.AreEqual("battle_recovery_units",suffix.sprite.texture.name);
                    Assert.AreEqual(suffix.transform.parent.parent.name == "DmgPopup_HealHp" ? 192 : 96,
                        suffix.sprite.rect.y);
                }
                Assert.Greater(zhNames.Count, 0, "Expected Chinese hero/enemy name texts");

                foreach (var t in hpKeys.Concat(hpVals).Concat(mpKeys).Concat(mpVals).Concat(enemyHps))
                {
                    Assert.IsNotNull(t.font, $"{t.name} font must not be null");
                    Assert.AreEqual("Cinzel", t.font.name, $"Battle HP/MP text '{t.name}' ('{t.text}') must use Cinzel font!");
                }

                foreach (var t in zhNames)
                {
                    Assert.IsNotNull(t.font, $"{t.name} font must not be null");
                    Assert.AreEqual("LXGWNeoZhiSong", t.font.name, $"Chinese battle name '{t.name}' ('{t.text}') must use LXGWNeoZhiSong!");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HdPortraits_DisableMipmapsForCrispOriginalSampling_WithoutAffectingPixelSprites()
        {
            bool prevHd = HD2DSpriteSource.UseHDAssets;
            try
            {
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                HD2DSpriteSource.ClearCache();

                for (int heroId = 1; heroId <= 5; heroId++)
                {
                    var tex = HD2DSpriteSource.LoadPortrait(heroId);
                    Assert.IsNotNull(tex, $"Missing hero portrait HD/portrait/{heroId}");
                    Assert.AreEqual(FilterMode.Bilinear, tex.filterMode, $"Hero portrait {heroId} must use Bilinear filtering");
                    Assert.AreEqual(1, tex.mipmapCount, $"Hero portrait {heroId} must disable mipmaps to sample the crisp 512x512 original directly");

                    var imp = UnityEditor.AssetImporter.GetAtPath($"Assets/Resources/HD/portrait/{heroId}.png") as UnityEditor.TextureImporter;
                    Assert.IsNotNull(imp, $"Missing TextureImporter for HD/portrait/{heroId}.png");
                    Assert.IsFalse(imp.mipmapEnabled, $"HD/portrait/{heroId}.png must have mipmapEnabled=false");
                    Assert.AreEqual(UnityEditor.TextureImporterCompression.Uncompressed, imp.textureCompression);
                }

                var bossTex = HD2DSpriteSource.LoadBossPortrait(14);
                Assert.IsNotNull(bossTex);
                Assert.AreEqual(1, bossTex.mipmapCount, "Boss portrait must disable mipmaps to sample the original texture directly");

                // Ensure pixel-art hero sprites were NOT touched (strict isolation!)
                var spriteImp = UnityEditor.AssetImporter.GetAtPath("Assets/Resources/HD/sprite/1.png") as UnityEditor.TextureImporter;
                Assert.IsNotNull(spriteImp);
                Assert.IsFalse(spriteImp.mipmapEnabled, "Pixel sprites must keep mipmaps disabled");
                Assert.AreEqual(FilterMode.Point, spriteImp.filterMode, "Pixel sprites must keep Point filtering");
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
            }
        }

        [Test]
        public void BattlePlateLayoutSolver_BackRowPlateStepsClearOfCloserFrontRowSilhouette()
        {
            // Back-row Bat plate at cx=-633, y=-95 vs closer Front-row Wolf silhouette at cx=-547, y=-75, w=92, h=155
            var boxes = new[]
            {
                new BattlePlateLayoutSolver.PlateBox { X = -633f, Y = -95f, Width = 142f, Height = 35f, IsPriority = true },
                new BattlePlateLayoutSolver.PlateBox { X = -547f, Y = -170f, Width = 96f, Height = 32f, IsPriority = false },
            };
            var obstacles = new[]
            {
                new[] { new BattlePlateLayoutSolver.ObstacleBox { X = -547f, Y = -75f, Width = 92f, Height = 155f } },
                null,
            };

            BattlePlateLayoutSolver.ResolveOverlapsWithObstacles(
                boxes, obstacles, minX: -920f, maxX: 920f, minY: -286f, maxY: 420f,
                padding: 8f, obstaclePadding: 6f, maxHorizontalDrift: 72f, iterations: 14);

            // Back-row plate must step cleanly left of front-row Wolf silhouette (right edge <= wolf left edge - 5px)
            float batRight = boxes[0].X + boxes[0].Width * 0.5f;
            float wolfLeft = -547f - 92f * 0.5f;
            Assert.LessOrEqual(batRight, wolfLeft - 4f, $"Back-row plate right ({batRight:F1}) must stay clear of front-row silhouette left ({wolfLeft:F1})");
            Assert.GreaterOrEqual(boxes[0].X, -633f - 72.5f, "Back-row plate must stay anchored near its owner without excessive drift");
        }

        [Test]
        public void EnemyFootPlates_UseClassicSculptedCompactBarsAndLayeredOverlayStack()
        {
            Assert.IsNotNull(JRPGUiArt.BattleHpTrackFrameIdle, "Expected sculpted idle HP track sprite");
            Assert.IsNotNull(JRPGUiArt.BattleHpTrackFrameSelected, "Expected sculpted selected HP track sprite");
            Assert.IsNotNull(JRPGUiArt.BattleHpFillGradient, "Expected sculpted HP fill gradient sprite");

            var db = LoadRc1Database();
            Assert.IsNotNull(db);
            var state = new GameState("rc1", db.Manifest.FlagCount);
            state.Party.Add(PartyMemberState.FromActorDef(db.GetActor(1)));
            state.Party.Add(PartyMemberState.FromActorDef(db.GetActor(2)));
            var session = new BattleSession(db, state, new[] { 34, 38, 48, 42 }, canRun: true, loseIsGameOver: false, rng: new SeededRandomSource(7));

            var go = new GameObject("TestEnemyPlateLayering");
            try
            {
                var hud = go.AddComponent<HD2DBattleHud>();
                hud.Initialize(JRPGUiArt.GameFont);
                hud.BindBattle(db, state, session, stage: null, doubleSpeed: false);

                var ov = go.transform.Find("RainbowBattleHUD_Canvas/WorldOverlayLayer");
                Assert.IsNotNull(ov, "Expected WorldOverlayLayer");
                var hitLayer = ov.Find("EnemyBodyHitLayer");
                var plateLayer = ov.Find("EnemyPlateLayer");
                var cursorLayer = ov.Find("EnemyCursorLayer");
                var popupLayer = ov.Find("BattlePopupLayer");
                Assert.IsNotNull(hitLayer);
                Assert.IsNotNull(plateLayer);
                Assert.IsNotNull(cursorLayer);
                Assert.IsNotNull(popupLayer);
                Assert.Less(hitLayer.GetSiblingIndex(), plateLayer.GetSiblingIndex(), "Body hitboxes must sit below plates");
                Assert.Less(plateLayer.GetSiblingIndex(), cursorLayer.GetSiblingIndex(), "Enemy plates must sit below target cursor");
                Assert.Less(cursorLayer.GetSiblingIndex(), popupLayer.GetSiblingIndex(), "Target cursor must sit below damage popups");

                // Compact classic widths: selected <= 148px, unselected <= 104px (no bloated 248px horizontal bar!)
                var plate0 = plateLayer.Find("EnemyFootPlate_0")?.GetComponent<RectTransform>();
                var plate1 = plateLayer.Find("EnemyFootPlate_1")?.GetComponent<RectTransform>();
                Assert.IsNotNull(plate0);
                Assert.IsNotNull(plate1);
                Assert.LessOrEqual(plate0.sizeDelta.x, 148f, "Selected enemy plate must stay compact");
                Assert.LessOrEqual(plate1.sizeDelta.x, 104f, "Unselected enemy plate must stay compact");

                // Authentic HD-2D standard: 4-enemy formation must keep generous perspective-projected horizontal
                // spacing (>= 165px on 1920x1080) so foot-centered HP plates never crowd or require crooked sideways offsets.
                var fourSlots = db.BattleConfig.EnemyFormations["4"];
                Assert.AreEqual(4, fourSlots.Count);
                float camZ = db.BattleConfig.CameraDefaultPos != null && db.BattleConfig.CameraDefaultPos.Length >= 3
                    ? db.BattleConfig.CameraDefaultPos[2]
                    : -13.20f;
                float fovRad = (db.BattleConfig.CameraDefaultFov > 5f ? db.BattleConfig.CameraDefaultFov : 28.0f) * Mathf.Deg2Rad;
                float tanHalfX = Mathf.Tan(fovRad * 0.5f) * (1920f / 1080f);
                var projXs = new float[4];
                for (int i = 0; i < 4; i++)
                {
                    float dz = Mathf.Max(1f, fourSlots[i][2] - camZ);
                    projXs[i] = (fourSlots[i][0] / (dz * tanHalfX) * 0.5f + 0.5f) * 1920f;
                }
                for (int i = 0; i < 3; i++)
                {
                    float gapPx = projXs[i + 1] - projXs[i];
                    Assert.GreaterOrEqual(gapPx, 165f,
                        $"4-enemy formation projected X gap between slot {i} and {i + 1} ({gapPx:F1}px) is too cramped for centered foot HP bars!");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BattleFootRingCentering_CompensatesSpriteFootOffsetForHeroesAndEnemies()
        {
            // 1. Verify pixel centroid math on synthetic left-shifted, centered, and right-shifted textures
            var leftTex = new Texture2D(64, 56, TextureFormat.RGBA32, false);
            var centerTex = new Texture2D(64, 56, TextureFormat.RGBA32, false);
            var rightTex = new Texture2D(64, 56, TextureFormat.RGBA32, false);
            var clear = new Color32[64 * 56];
            leftTex.SetPixels32(clear);
            centerTex.SetPixels32(clear);
            rightTex.SetPixels32(clear);
            for (int y = 4; y < 48; y++)
            {
                for (int x = 12; x < 36; x++) leftTex.SetPixel(x, y, Color.white);    // center = 23.5 -> -12.5%
                for (int x = 20; x < 44; x++) centerTex.SetPixel(x, y, Color.white);  // center = 31.5 -> 0%
                for (int x = 28; x < 52; x++) rightTex.SetPixel(x, y, Color.white);   // center = 39.5 -> +12.5%
            }
            leftTex.Apply();
            centerTex.Apply();
            rightTex.Apply();

            var heroGo = new GameObject("TestLisaActorView");
            var enemyGo = new GameObject("TestZaluActorView");
            bool prevHd = HD2DSpriteSource.UseHDAssets;
            try
            {
                Assert.AreEqual(-0.125f, HD2DBillboardSprite.MeasureTextureFootCenterOffsetX(leftTex, 1, 1, 0, 0), 0.005f);
                Assert.AreEqual(0f, HD2DBillboardSprite.MeasureTextureFootCenterOffsetX(centerTex, 1, 1, 0, 0), 0.005f);
                Assert.AreEqual(0.125f, HD2DBillboardSprite.MeasureTextureFootCenterOffsetX(rightTex, 1, 1, 0, 0), 0.005f);

                // 2. Verify real HD Lisa (sprite 2, row 3 facing left) & Zalu (fighter 14) produce leftward foot offset
                //    and propagate it cleanly into VisualFootOffsetX, FootWorldPos, and ContactShadow (Issue #94)
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                HD2DSpriteSource.ClearCache();

                var lisaView = heroGo.AddComponent<HD2DBattleActorView>();
                Vector3 lisaHome = new Vector3(2.2f, 0f, 0f);
                lisaView.InitHero(index: 1, spriteId: 2, homePos: lisaHome, customWorldHeight: 0.96f);
                var lisaSprite = heroGo.GetComponent<HD2DBillboardSprite>();
                Assert.IsNotNull(lisaSprite);
                Assert.IsTrue(lisaSprite.AutoAnchorFeetToOrigin, "Battle heroes must enable universal AutoAnchorFeetToOrigin!");
                var rawLisaFoot = lisaSprite.GetLiveFrameFootMetrics(0.22f);
                Assert.Less(rawLisaFoot.normX, -0.05f,
                    $"Raw Lisa (HD/sprite/2 row 3) feet sit left of cell center; expected normX < -0.05, got {rawLisaFoot.normX:F4}");
                Assert.AreEqual(0f, lisaView.VisualFootOffsetX, 0.001f,
                    "Universal AutoAnchorFeetToOrigin shifts quad vertices so boots stay dead-centered at local X=0!");
                Assert.AreEqual(lisaHome.x, lisaView.FootWorldPos.x, 0.001f,
                    "Lisa FootWorldPos.x must stay dead-centered on lisaHome.x across Idle/CastChant/CastRelease!");
                lisaView.SetBattlePose(HeroBattlePose.CastChant);
                Assert.AreEqual(lisaHome.x, lisaView.FootWorldPos.x, 0.001f);
                lisaView.SetBattlePose(HeroBattlePose.CastRelease);
                Assert.AreEqual(lisaHome.x, lisaView.FootWorldPos.x, 0.001f);
                var lisaShadow = heroGo.transform.Find("ContactShadow");
                Assert.IsNotNull(lisaShadow);
                Assert.AreEqual(lisaView.VisualFootOffsetX, lisaShadow.localPosition.x, 0.001f,
                    "Lisa ContactShadow must center directly under VisualFootOffsetX!");

                var db = LoadRc1Database();
                var zaluDef = db.GetActor(14);
                var zaluSheet = HD2DSpriteSource.LoadFighter(zaluDef);
                Assert.IsNotNull(zaluSheet.Texture);
                var zaluView = enemyGo.AddComponent<HD2DBattleActorView>();
                zaluView.SetEnemyDef(zaluDef);
                Vector3 zaluHome = new Vector3(-2.5f, 0f, 0f);
                zaluView.InitEnemy(index: 0, fighterTex: zaluSheet.Texture, homePos: zaluHome, isBossOrElite: true);
                Assert.Less(zaluView.VisualFootOffsetX, -0.02f,
                    $"Zalu (HD/fighter/14) boots sit slightly left of texture center; got VisualFootOffsetX={zaluView.VisualFootOffsetX:F4}");
                Assert.AreEqual(zaluHome.x + zaluView.VisualFootOffsetX, zaluView.FootWorldPos.x, 0.001f,
                    "Enemy FootWorldPos.x must include VisualFootOffsetX!");
                var zaluShadow = enemyGo.transform.Find("ContactShadow");
                Assert.IsNotNull(zaluShadow);
                Assert.AreEqual(zaluView.VisualFootOffsetX, zaluShadow.localPosition.x, 0.001f,
                    "Enemy ContactShadow must center directly under VisualFootOffsetX!");
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
                Object.DestroyImmediate(leftTex);
                Object.DestroyImmediate(centerTex);
                Object.DestroyImmediate(rightTex);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(enemyGo);
            }
        }

        [Test]
        public void BattleActiveTurnAura_UsesRefinedOption2ACrystallineIceCyanCohesion()
        {
            var go = new GameObject("TestActiveAuraHero");
            bool prevHd = HD2DSpriteSource.UseHDAssets;
            try
            {
                HD2DSpriteSource.SetUseHDAssets(true, notify: false);
                var sp = go.AddComponent<HD2DBillboardSprite>();
                sp.EnableContactShadow = false;
                sp.Initialize(2, 3, "TestLisaAura");
                sp.SetActiveTurnAura(true);

                var auraTf = go.transform.Find("ActiveTurnAura");
                Assert.IsNotNull(auraTf, "ActiveTurnAura child must be created when SetActiveTurnAura(true) is called!");
                var mr = auraTf.GetComponent<MeshRenderer>();
                Assert.IsNotNull(mr);
                var mat = mr.sharedMaterial;
                Assert.IsNotNull(mat);
                Assert.IsTrue(mat.HasProperty("_RadiusScale"), "HD2DHeroTurnAura shader must expose _RadiusScale!");

                float radiusScale = mat.GetFloat("_RadiusScale");
                float intensity = mat.GetFloat("_Intensity");
                Color core = mat.GetColor("_CoreColor");
                Color halo = mat.GetColor("_HaloColor");

                Assert.AreEqual(0.62f, radiusScale, 0.01f, "Option 2A refined aura must keep slim _RadiusScale = 0.62!");
                Assert.LessOrEqual(intensity, 0.90f, "Option 2A aura intensity must stay crisp without sticker bloom!");
                Assert.LessOrEqual(core.b, 1.55f, "Option 2A core color must avoid overblown HDR bloom!");
                Assert.GreaterOrEqual(halo.g / Mathf.Max(0.01f, halo.b), 0.72f,
                    $"Option 2A halo color ({halo}) must stay pure ice-cyan (G/B >= 0.72) with zero purple cast!");
            }
            finally
            {
                HD2DSpriteSource.SetUseHDAssets(prevHd, notify: false);
                Object.DestroyImmediate(go);
            }
        }
    }
}
