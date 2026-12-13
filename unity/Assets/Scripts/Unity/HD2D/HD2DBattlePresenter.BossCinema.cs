using System.Collections;
using System.Collections.Generic;
using RainbowEngine.Core.Combat;
using RainbowEngine.Unity.Audio;
using RainbowEngine.Unity.Battle;
using UnityEngine;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Issue #51 Epic Boss Cinema Director Extension (partial HD2DBattlePresenter):
    /// 1. Boss Intro Showcase (low-angle camera push-in, velvet letterbox, borderless editorial title plate,
    ///    boss_entrance_aura + rim pulse, skippable anytime via Space/Enter/Click/Gamepad South)
    /// 2. 50% / 25% HP Phase Evolution beats (camera punch-in, aura surge, decoupled rim/haze/vignette escalation,
    ///    1-line lore-faithful battle cry — zero mutation of original mechanics/math!)
    /// 3. Read-Only AI Telegraph sync (reads BattleEngine.PeekEnemyNextSkillId without mutating AiCycleIndex)
    /// 4. Actor-specific slow-motion defeat and arena recovery (with strict Time.timeScale restoration guards)
    /// </summary>
    public sealed partial class HD2DBattlePresenter
    {
        private readonly Dictionary<int, int> _bossTriggeredPhase = new Dictionary<int, int>();
        private bool _bossIntroPlaying;
        private bool _bossIntroSkipRequested;
        private bool _bossFinisherPlayed;
        private bool _bossSlowMoActive;

        public bool IsBossIntroPlaying => _bossIntroPlaying;
        public bool IsBossSlowMoActive => _bossSlowMoActive;

        private void ResetBossCinemaState()
        {
            _bossTriggeredPhase.Clear();
            _bossIntroPlaying = false;
            _bossIntroSkipRequested = false;
            _bossFinisherPlayed = false;
            RestoreTimeScaleIfNeeded();
        }

        private void RestoreTimeScaleIfNeeded()
        {
            if (_bossSlowMoActive)
            {
                Time.timeScale = 1f;
                _bossSlowMoActive = false;
            }
        }

        private void OnDisable()
        {
            RestoreTimeScaleIfNeeded();
        }

        private void OnDestroy()
        {
            RestoreTimeScaleIfNeeded();
        }

        public void RequestSkipBossIntro()
        {
            if (_bossIntroPlaying) _bossIntroSkipRequested = true;
        }

        private IEnumerator StartBattleWithOptionalBossIntroRoutine()
        {
            int primaryBossIdx = HD2DBossCinemaCatalog.ResolvePrimaryBossIndex(_session);
            if (primaryBossIdx >= 0)
            {
                yield return StartCoroutine(PlayBossIntroCinemaRoutine(primaryBossIdx));
            }
            else
            {
                RefreshBossTelegraphAndVitalHeader();
            }

            yield return StartCoroutine(CtbAdvanceLoopRoutine());
        }

        /// <summary>
        /// 1.85s Cinematic Boss Intro Showcase (skippable cleanly after 0.20s grace window).
        /// </summary>
        private IEnumerator PlayBossIntroCinemaRoutine(int bossIndex)
        {
            if (_session == null || bossIndex < 0 || bossIndex >= _session.Enemies.Count) yield break;

            var boss = _session.Enemies[bossIndex];
            var bossView = GetActorView(false, bossIndex);
            bool isEpic = HD2DBossCinemaCatalog.IsEpicTier(boss);
            var theme = HD2DBossCinemaCatalog.ResolveTheme(boss.ActorId, isEpic);

            _isPlayingAction = true;
            _bossIntroPlaying = true;
            _bossIntroSkipRequested = false;

            _stage.SetTargetHighlight(-1);
            _stage.SetActiveHeroHighlight(-1);
            _hud.HideCommandDeckForPlayback();
            _hud.ShowBossIntroOverlay(boss.BossTitle, boss.Name, theme.PrimaryColor, isEpic);

            if (bossView != null)
            {
                // Beat 1: Eerie Gothic Witch Shroud entrance (boots poised close, midnight cloak drawn across face, cold crimson gaze!)
                if (bossView.HasBossPoseSheet) bossView.SetBossPose(BossBattlePose.IntroShroud, immediate: true);
                _stage.FocusCameraOnBossIntro(bossView.CenterWorldPos, bossView.BillboardHeight, revealCloseup: bossView.HasBossPoseSheet);
            }

            // Hold eerie shrouded materialization beat as camera glides in and purple arcane seal ignites beneath her
            yield return WaitUnscaledOrSkip(0.22f, allowSkip: false);

            if (!_bossIntroSkipRequested && bossView != null && bossView.HasBossPoseSheet && _vfx != null)
            {
                if (boss.ActorId == 16)
                    _vfx.PlayFirstWitchEntrance(bossView.FootWorldPos,bossView.CenterWorldPos,bossView.VisualBodyHeight);
                else
                    _vfx.PlayEffectByKey("boss_entrance_aura", bossView.FootWorldPos, bossView.CenterWorldPos, true, 1.00f, 1.0f, bossView.VisualBodyHeight);
            }

            // Hold shrouded cloak-over-face gaze clearly so player reads the sinister Witch reveal!
            yield return WaitUnscaledOrSkip(0.46f, allowSkip: true);

            // Let the fabric clear her mouth before the first spark. The
            // returning hand and the camera share the final 0.30 seconds.
            bool witchReveal = boss.ActorId == 16 && bossView != null && bossView.HasBossPoseSheet;
            if (bossView != null && !_bossIntroSkipRequested)
            {
                if (bossView.HasBossPoseSheet) bossView.SetBossPose(BossBattlePose.IntroReveal);
                if (witchReveal)
                    yield return WaitUnscaledOrSkip(0.31f, allowSkip: true);
                else
                {
                    bossView.PlayBossIntroPulse(theme.PrimaryColor, 0.34f);
                    _stage.TriggerCameraShake(0.022f, 0.14f);
                }
            }

            float holdTime = witchReveal ? 1.26f : (isEpic ? 1.48f : 1.18f);
            if (witchReveal && !_bossIntroSkipRequested)
                _vfx?.IgniteWitchFire(bossView, holdTime, _stage);
            yield return WaitUnscaledOrSkip(holdTime, allowSkip: true);

            // Smoothly return camera to wide HD-2D framing & reveal full Battle HUD + Top Boss Vital Header
            _bossIntroPlaying = false;
            if (_bossIntroSkipRequested) _vfx?.EndWitchEntrance();
            if (bossView != null && bossView.HasBossPoseSheet)
                bossView.SetBossPose(BossBattlePose.Idle, immediate: witchReveal && _bossIntroSkipRequested);
            _stage.ResetCameraToWide();
            _hud.HideBossIntroOverlay(restoreBattleChrome: true);
            _hud.BindOrRefreshPrimaryBossHeader(snapTrail: true);
            RefreshBossTelegraphAndVitalHeader();

            yield return new WaitForSecondsRealtime(_bossIntroSkipRequested ? 0.14f : 0.30f);
        }

        private IEnumerator WaitUnscaledOrSkip(float seconds, bool allowSkip)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                if (allowSkip && _bossIntroSkipRequested) yield break;
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        /// <summary>
        /// Refreshes the Top-Center Boss Vital Header and strictly read-only AI Telegraph
        /// (both 3D rising arcane wisps on the Boss view and icon-first seal diamond on the HUD).
        /// </summary>
        private void RefreshBossTelegraphAndVitalHeader()
        {
            if (_session == null || _hud == null || _stage == null) return;

            _hud.BindOrRefreshPrimaryBossHeader(snapTrail: false);

            int primaryIdx = _hud.PrimaryBossHeaderEnemyIndex;
            BossTelegraphInfo primaryTelegraph = default;

            for (int i = 0; i < _session.Enemies.Count; i++)
            {
                var enemy = _session.Enemies[i];
                var view = GetActorView(false, i);
                if (view == null) continue;

                if (!enemy.IsActive || !HD2DBossCinemaCatalog.IsCinemaBoss(enemy))
                {
                    view.SetBossTelegraphAura(false, Color.clear);
                    continue;
                }

                // Strictly read-only peek: never mutates AiCycleIndex!
                int nextSkillId = _session.PeekEnemyNextSkillId(i);
                var skillDef = nextSkillId > 0 ? _db?.GetItem(nextSkillId) : null;
                var info = HD2DBossCinemaCatalog.ClassifyTelegraph(nextSkillId, skillDef);

                view.SetBossTelegraphAura(info.IsActive, info.ElementColor);
                if (i == primaryIdx) primaryTelegraph = info;
            }

            _hud.SetBossTelegraphVisual(primaryTelegraph);
        }

        private void ClearEnemyTelegraphBeforeAction(int enemyIndex)
        {
            var view = GetActorView(false, enemyIndex);
            if (view != null) view.SetBossTelegraphAura(false, Color.clear);
            if (_hud != null && _hud.PrimaryBossHeaderEnemyIndex == enemyIndex)
            {
                _hud.SetBossTelegraphVisual(default);
            }
        }

        /// <summary>
        /// Checks whether any living Cinema Boss crossed the 50% (Phase 2) or 25% (Phase 3) HP threshold
        /// during the just-completed action group, and executes a crisp 0.95s Phase Evolution beat.
        /// Pure audiovisual crescendo — never modifies HP, stats, or AI!
        /// </summary>
        private IEnumerator CheckAndPlayBossPhaseShiftRoutine(List<BattleLogEntry> group, float spd)
        {
            if (_session == null || group == null) yield break;

            int shiftedIdx = -1;
            int newPhase = 1;

            for (int i = 0; i < group.Count; i++)
            {
                var entry = group[i];
                if (entry.TargetIsPlayer || entry.IsHeal || entry.IsRevive || entry.Missed) continue;
                int idx = entry.TargetIndex;
                if (idx < 0 || idx >= _session.Enemies.Count) continue;
                var boss = _session.Enemies[idx];
                if (!boss.IsActive || !HD2DBossCinemaCatalog.IsCinemaBoss(boss)) continue;

                if (!HD2DBossCinemaCatalog.ShowsHealthPhases(boss.ActorId)) continue;

                int hpForCheck = Mathf.Min(entry.TargetHpAfter, boss.Hp);
                if (hpForCheck <= 0) continue;

                int computedPhase = HD2DBossCinemaCatalog.ComputePhaseFromHp(hpForCheck, boss.MaxHp);
                int prevPhase = _bossTriggeredPhase.TryGetValue(idx, out int stored) ? stored : 1;
                if (computedPhase > prevPhase)
                {
                    _bossTriggeredPhase[idx] = computedPhase;
                    shiftedIdx = idx;
                    newPhase = computedPhase;
                    break;
                }
            }

            if (shiftedIdx < 0) yield break;

            var shiftedBoss = _session.Enemies[shiftedIdx];
            var bossView = GetActorView(false, shiftedIdx);
            bool isEpic = HD2DBossCinemaCatalog.IsEpicTier(shiftedBoss);
            var theme = HD2DBossCinemaCatalog.ResolveTheme(shiftedBoss.ActorId, isEpic);
            HD2DBossCinemaCatalog.SplitBossTitle(shiftedBoss.BossTitle, shiftedBoss.Name, out _, out string displayName);
            string quote = newPhase >= 3 ? theme.Phase3Quote : theme.Phase2Quote;

            if (bossView != null)
            {
                if (bossView.HasBossPoseSheet) bossView.SetBossPose(BossBattlePose.IntroReveal);
                _stage.FocusCameraOnBossPhaseShift(bossView.CenterWorldPos);
                bossView.SetBossPhaseRim(newPhase, theme.RimShiftColor);
                bossView.PlayBossIntroPulse(theme.PrimaryColor, 0.78f);
                _stage.PulseVfxLight(bossView.CenterWorldPos, theme.PrimaryColor, 15f, 9.2f, 0.95f);
            }

            _stage.SetBossPhaseAtmosphere(newPhase, theme.RimShiftColor, theme.HazeShiftColor);
            _stage.PulseCinematicPostFx(0.16f, 0.02f, 0.10f, 0.12f, 0.68f);
            _stage.TriggerCameraShake(newPhase >= 3 ? 0.095f : 0.070f, 0.24f);
            HD2DAudioManager.Instance?.PlayPortalWarp();
            _hud.ShowBossPhaseQuote(displayName, quote, theme.PrimaryColor, 2.3f);

            yield return new WaitForSeconds(0.88f / Mathf.Max(1f, spd * 0.85f));
            if (bossView != null && bossView.HasBossPoseSheet) bossView.RestoreIdleOrGuardPose();
            _stage.ResetCameraToWide();
            yield return new WaitForSeconds(0.18f / spd);
        }

        private bool ShouldTriggerEpicBossFinisher(int enemyIndex)
        {
            if (_bossFinisherPlayed || _session == null) return false;
            if (enemyIndex < 0 || enemyIndex >= _session.Enemies.Count) return false;
            var enemy = _session.Enemies[enemyIndex];
            if (!HD2DBossCinemaCatalog.IsCinemaBoss(enemy)) return false;
            return HD2DBossCinemaCatalog.CountAliveCinemaBosses(_session, excludeEnemyIndex: enemyIndex) == 0;
        }

        // Offline recording can run faster than wall time. Use the duration
        // of a captured frame for the same unscaled hit-stop and recoil.
        private static float WitchFrameDuration => Time.captureDeltaTime > 0f
            ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        // Simultaneous kills share one camera and clock. Every defeated boss still plays its own exit.
        private IEnumerator PlayBossDefeatRoutine(HD2DBattleActorView view, int index, bool final, float speed)
        {
            if (view == null) yield break;
            var actor = _session.Enemies[index];
            var theme = HD2DBossCinemaCatalog.ResolveTheme(actor.ActorId, HD2DBossCinemaCatalog.IsEpicTier(actor));
            bool witch = theme.Defeat.Motion == BossExit.NightMoths && view.HasBossPoseSheet;
            WitchFarewell farewell = null;
            if (final) _bossFinisherPlayed = true;
            try
            {
                view.SetBossTelegraphAura(false, Color.clear);
                // The forest encounter ends in retreat. Keep the finishing
                // attack on screen for the impact, then release the cloak.
                if (witch && final)
                {
                    _bossSlowMoActive = true;
                    Time.timeScale = 0.025f;
                    view.BeginBossDefeat(theme);
                    view.SetBossDefeatProgress(theme, 0f);
                    _stage.TriggerCameraShake(0.082f, 0.19f);
                    // A critical melee swing can already carry this exact sound.
                    // Only add the witch's emphasis when the attack used another cue.
                    const string impact = "Play_SFX_Battle_Crit";
                    var audio = HD2DAudioManager.Instance;
                    if (audio != null && audio.LastPlayedAction != impact) audio.PlaySfx(impact);
                    for (float stop = 0; stop < 0.060f; stop += WitchFrameDuration)
                        yield return null;
                }
                else
                {
                    yield return WaitUnscaledOrSkip(0.10f, allowSkip: false);
                    view.BeginBossDefeat(theme);
                }
                if (final)
                {
                    _hud.SetBossTelegraphVisual(default);
                    _vfx?.EndWitchEntrance();
                    _vfx?.ClearLingeringCombatVfxForBossFinisher();
                    _hud.SetFinisherLetterbox(true);
                    if (witch) _hud.FinishImpactNumber(view.TopWorldPos);
                    _bossSlowMoActive = true;
                    Time.timeScale = witch ? 1f : 0.18f;
                    _stage.FocusCameraOnBossFinisher(view.CenterWorldPos, view.HasBossPoseSheet);
                    if (!witch)
                    {
                        _stage.TriggerCameraShake(0.075f, 0.19f);
                        HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Battle_Crit");
                    }
                    _stage.PulseCinematicPostFx(0.03f, 0.012f, 0.07f, 0.06f, 0.38f);
                }

                float duration = Mathf.Max(1.3f, theme.Defeat.Duration) * (final ? 1f : 0.76f / Mathf.Max(1f, speed));
                if (witch)
                    farewell = new WitchFarewell(transform, final ? _stage : null, view.transform.position, view.VisualBodyHeight);
                else if (_vfx != null)
                    _vfx.PlayBossDefeat(theme, view.FootWorldPos, view.VisualBodyHeight, duration);
                for (float elapsed = 0; elapsed < duration; elapsed += witch ? WitchFrameDuration : Time.unscaledDeltaTime)
                {
                    float u = elapsed / duration;
                    // The witch's follow-through runs on her own clock. Release
                    // combat at contact so the attacker's hit flash can expire.
                    if (final && !witch)
                        Time.timeScale = Mathf.SmoothStep(0.18f, 1f, Mathf.InverseLerp(0.21f, 0.55f, u));
                    if (view != null)
                    {
                        if (witch && final) _stage.FollowWitchDeparture(view.CenterWorldPos, u);
                        view.SetBossDefeatProgress(theme, u);
                        farewell?.Render(u);
                    }
                    yield return null;
                }
                if (view != null) view.SetAlive(false);
                if (final)
                {
                    // Re-resolve the header before releasing the letterbox, or the
                    // empty bar reappears for one beat between the flock and victory.
                    if (witch) _hud.BindOrRefreshPrimaryBossHeader();
                    _stage.RestoreBossArenaLighting();
                    _hud.SetFinisherLetterbox(false);
                    _stage.ResetCameraToWide();
                    yield return WaitUnscaledOrSkip(0.34f, allowSkip: false);
                }
            }
            finally
            {
                farewell?.Dispose();
                if (witch && view != null) view.EndWitchFarewell();
                if (witch && final && _stage != null) _stage.EndWitchDeparture();
                if (final)
                {
                    RestoreTimeScaleIfNeeded();
                    _hud?.SetFinisherLetterbox(false);
                }
            }
        }
    }
}
