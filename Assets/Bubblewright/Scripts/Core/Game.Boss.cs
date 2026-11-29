using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Boss stages: the boss, its bullets and balloons, damage to the boss, hurt to Wick, the defeat sequence and the
    /// health bar. A boss stage is one flat floor with no generated bubbles; the boss may release ordinary Gloops,
    /// which behave and score like any other bubble. It is cleared when the boss's health reaches 0.
    /// </summary>
    public partial class Game
    {
        Boss boss;
        readonly List<Bullet> bullets = new List<Bullet>();
        bool bossBurst;   // the final burst has happened and the clear flow is next
        Tells tells;      // boss tells and delayed shots; ticks with the boss so hit-stop, slow motion and pause freeze it
        float[] bossBarTrail;
        float bossBarTrailHold;
        float bossBarFlash;
        float coreGlintClock;

        void ClearBoss()
        {
            foreach (var b in bullets) if (b) Destroy(b.gameObject);
            bullets.Clear();
            tells?.Clear();
            tells = null;
            if (boss != null)
            {
                boss.gameObject.SetActive(false);
                Destroy(boss.gameObject);
                boss = null;
            }
            bossBurst = false;
            bossBarTrail = null;
            bossBarTrailHold = bossBarFlash = coreGlintClock = 0f;
        }

        /// <summary>
        /// Called from StartStage after ClearBoss: a boss stage gets a boss of its world, ready to slide in. On the hard
        /// road it is the harder boss (more health, faster walk, faster attacks).
        /// </summary>
        void SetupBoss()
        {
            if (!run.IsBossStage) return;
            boss = Boss.Create(world, BossDef.ForWorld(run.World), CurrentTheme, run.IsHard);
            boss.OnHurt = BossHurt;
            boss.OnClink = BossClink;
            boss.OnPhaseBreak = BossPhaseBreak;
            boss.OnCue = OnBossCue;
            boss.OnShoot = FireBullet;
            boss.OnBouncy = FireBouncy;
            boss.OnBalloon = ReleaseBalloon;
            tells = new Tells(world);
            boss.Stage = new BossStageHost(this);
            bossBarTrail = new float[boss.Phases.Count];
            for (int i = 0; i < bossBarTrail.Length; i++) bossBarTrail[i] = 1f;
            bossBarTrailHold = bossBarFlash = coreGlintClock = 0f;
        }

        /// <summary>The stage as a boss's phases see it (IBossStage): the map and arena events, Wick, patterns, tells and shakes.</summary>
        sealed class BossStageHost : IBossStage
        {
            readonly Game game;
            public BossStageHost(Game game) { this.game = game; }
            public StageMap Map => Game.Map;
            public ArenaEvents Arena => Game.Arena;
            public Rect WickBox => game.wick.Hitbox;
            public int BubblesAlive => game.bubbles.Count;
            public void Fire(Launch[] launches) => game.FirePattern(launches);
            public float Telegraph(TellKind kind, Rect area, float lead, System.Action attack) => game.Telegraph(kind, area, lead, attack);

            public void Impact(Vector2 at, float strength)
            {
                float s = Mathf.Clamp(strength, 0.25f, 1.5f);
                game.AddTrauma(game.T.mediumTrauma * s);
                game.fx.Debris(at, CurrentTheme.tileFill, CurrentTheme.tileCap, Mathf.RoundToInt(7 * s));
                game.fx.StompDust(at, game.boss != null ? game.boss.Size.x * 0.42f : 2.5f, Mathf.Max(2, Mathf.RoundToInt(3 * s)));
                game.fx.Shockwave(at + Vector2.up * 0.25f, Palette.Cream, s >= 0.85f ? 1 : 2, 0.4f, 1.25f * s, 0.24f);
                Sfx.Play(Sound.Stomp, Mathf.Lerp(1.15f, 0.9f, Mathf.Clamp01(s)), Mathf.Clamp01(0.55f + 0.35f * s));
            }

            public void Puff(Vector2 at) => game.fx.Steam(at, Palette.Mist, 1, 2.2f, 0.25f);

            public void AddTime(float seconds) => game.AddStormTime(seconds);
        }

        /// <summary>Maps discrete boss feel cues to proportional SFX, particles and trauma.</summary>
        void OnBossCue(BossCue cue, Vector2 at)
        {
            switch (cue)
            {
                case BossCue.EntranceLand:
                    AddTrauma(T.mediumTrauma * 1.05f);
                    fx.StompDust(at, boss != null ? boss.Size.x * 0.45f : 3f, 3);
                    fx.Debris(at, CurrentTheme.tileFill, CurrentTheme.tileCap, 8);
                    fx.Shockwave(at + Vector2.up * 0.25f, Palette.Cream, 1, 0.45f, 1.35f, 0.26f);
                    Sfx.Play(Sound.Stomp, 0.95f, 0.85f);
                    break;
                case BossCue.Step:
                    fx.Dust(at, 0f);
                    Sfx.Play(Sound.Step, 1f, 0.32f);
                    break;
                case BossCue.Cough:
                    AddTrauma(T.smallTrauma);
                    fx.Sparks(at, Palette.SparkCore, Palette.Coral, 7, Vector2.up, 5.2f, 95f);
                    fx.Steam(at, Palette.Mist, 2, 3f, 0.35f);
                    Sfx.Play(Sound.Cough, 1f, 0.7f);
                    break;
                case BossCue.Tiring:
                    fx.Steam(at, Palette.Cream, 3, 3.2f, 0.4f);
                    Sfx.Play(Sound.Cough, 1.35f, 0.45f);
                    break;
                case BossCue.CoreOpen:
                    fx.HitBurst(at, Palette.Cream, Palette.Lemon, 8);
                    Sfx.Play(Sound.GrateOpen, 1f, 0.8f);
                    break;
                case BossCue.CoreShut:
                    AddTrauma(T.smallTrauma * 0.7f);
                    fx.Sparks(at, Palette.SteelLight, Palette.Steel, 6, Vector2.down, 4.2f, 140f);
                    Sfx.Play(Sound.GrateShut, 1f, 0.7f);
                    break;
                case BossCue.HopLaunch:
                    AddTrauma(T.smallTrauma * 0.9f);
                    fx.StompDust(at, 1.8f, 2);
                    fx.Debris(at, CurrentTheme.tileFill, CurrentTheme.tileCap, 4);
                    Sfx.Play(Sound.Cough, 0.8f, 0.65f);
                    break;
                case BossCue.CurtainDrop:
                    fx.Steam(at + Vector2.up * 1.2f, Palette.Mist, 3, 1.8f, 1.5f);
                    Sfx.Play(Sound.Cough, 0.72f, 0.55f);
                    break;
                case BossCue.PotPuff:
                    fx.Steam(at, Palette.Cream, 2, 3.8f, 0.55f);
                    Sfx.Play(Sound.Step, 1.45f, 0.25f);
                    break;
                case BossCue.Emerge:
                    AddTrauma(T.mediumTrauma * 1.15f);
                    fx.Shockwave(at + Vector2.up * 0.8f, Palette.Lemon, 1, 0.4f, 1.5f, 0.28f);
                    fx.Sparks(at + Vector2.up * 0.5f, Palette.SparkCore, Palette.Cream, 12, Vector2.up, 7f, 120f);
                    Sfx.Play(Sound.Charge, 1.15f, 0.85f);
                    break;
                case BossCue.Dive:
                    fx.Steam(at, Palette.Mist, 4, 2.8f, 0.7f);
                    Sfx.Play(Sound.Cough, 0.75f, 0.55f);
                    break;
                case BossCue.ChargeWarn:
                    fx.Steam(at, Palette.Lemon, 2, 2.5f, 0.3f);
                    Sfx.Play(Sound.Charge, 1.3f, 0.65f);
                    break;
                case BossCue.ChargeStart:
                    AddTrauma(T.mediumTrauma * 0.85f);
                    fx.Sparks(at, Palette.Spark, Palette.SparkCore, 10, Vector2.up, 6f, 110f);
                    Sfx.Play(Sound.Charge, 0.85f, 0.9f);
                    break;
                case BossCue.ChargeSpark:
                    fx.Sparks(at, Palette.SparkCore, Palette.SteelLight, 2, Vector2.up, 3.8f, 70f);
                    fx.Dust(at, 0f);
                    break;
                case BossCue.StaggerSteam:
                    fx.Steam(at, Palette.Cream, 2, 3.2f, 1.2f);
                    Sfx.Play(Sound.Step, 1.3f, 0.22f);
                    break;
            }
        }

        /// <summary>Fires one pattern launch now, or after its delay (the later shots of a burst).</summary>
        void FireLaunch(Launch launch)
        {
            if (launch.delay > 0f && tells != null)
            {
                float delay = launch.delay;
                launch.delay = 0f;
                tells.After(delay, () => FireLaunch(launch));
                return;
            }
            bullets.Add(Bullet.Create(world, launch, CurrentTheme));
        }

        void FirePattern(Launch[] launches)
        {
            foreach (var l in launches) FireLaunch(l);
        }

        /// <summary>
        /// A telegraphed attack: shows the tell over area now and runs attack when it ends, at least bossTellMin
        /// seconds later. Bosses call this for every pattern that has a tell.
        /// </summary>
        float Telegraph(TellKind kind, Rect area, float lead, System.Action attack) =>
            tells != null ? tells.Add(kind, area, lead, attack) : 0f;

        void FireBouncy(Vector2 from, int dirX, int bounces)
        {
            bullets.Add(Bullet.CreateBouncy(world, from, dirX, bounces, CurrentTheme));
        }

        void ReleaseBalloon(Vector2 at, int dir, int tier)
        {
            SpawnBubble(BubbleKind.Gloop, tier, at, dir, 0f, false);
            Sfx.Play(Sound.Bounce, 0.7f, 0.6f);
        }

        void FireBullet(Vector2 from, Vector2 direction)
        {
            bullets.Add(Bullet.Create(world, from, direction * T.bulletSpeed, CurrentTheme));
        }

        float BossSpeedScale => storm ? T.bossStormScale : 1f;

        Vector2 WickCentre => wick.Hitbox.center;

        /// <summary>The boss slides down during the intro; it does not move sideways or shoot yet.</summary>
        void TickBossIntro(float dt)
        {
            boss?.Tick(dt, WickCentre, false);
        }

        /// <summary>One tick of a boss fight in the Play state. Returns true when the stage is cleared and Play should end.</summary>
        bool TickBossPlay(float dt)
        {
            TickBossBarFx(dt);
            if (boss.Dying)
            {
                TickBossDefeat(dt);
                return bossBurst;
            }

            boss.Tick(dt, WickCentre, true, BossSpeedScale, bubbles.Count);
            tells?.Tick(dt * BossSpeedScale);
            TickBullets(dt);
            TickOpenCoreGlint(dt);

            BossFight.HarpoonHits(boss, harpoons);

            if (BossFight.StageCleared(boss, bubbles.Count))
            {
                BeginBossDefeat();
                return false;
            }

            if (!debug.god && !wick.Invulnerable && !wick.Dead)
            {
                if (boss.ContactWith(wick.Hitbox))
                    HurtWick(boss.Centre.x, T.bossContactDamage);
            }
            return false;
        }

        void TickOpenCoreGlint(float dt)
        {
            if (boss == null || boss.Hidden || !boss.AnyCoreOpen)
            {
                coreGlintClock = 0f;
                return;
            }
            coreGlintClock -= dt;
            if (coreGlintClock > 0f) return;
            coreGlintClock = 0.34f;
            foreach (var part in boss.Parts)
            {
                if (!part.IsCore || !part.Open || part.Broken) continue;
                var r = part.World(boss);
                var at = new Vector2(Random.Range(r.xMin + 0.2f, r.xMax - 0.2f), r.center.y);
                fx.Sparkle(at, Palette.Cream);
                break;
            }
        }

        void TickBossBarFx(float dt)
        {
            if (boss == null || bossBarTrail == null) return;
            if (bossBarFlash > 0f) bossBarFlash = Mathf.Max(0f, bossBarFlash - dt);
            if (bossBarTrailHold > 0f)
            {
                bossBarTrailHold = Mathf.Max(0f, bossBarTrailHold - dt);
                return;
            }
            var segs = BossFight.BarSegments(boss, 1f, 0f);
            for (int i = 0; i < segs.Count && i < bossBarTrail.Length; i++)
                bossBarTrail[i] = Mathf.MoveTowards(bossBarTrail[i], segs[i].fill, T.bossBarTrailSpeed * dt);
        }

        void TickBullets(float dt)
        {
            float scale = BossSpeedScale;
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var b = bullets[i];
                b.Tick(dt * scale, WickCentre);
                if (!b.Dead && !wick.Dead && b.CanHurt && b.Overlaps(wick.Hitbox))
                {
                    b.Dead = true;
                    if (!debug.god && !wick.Invulnerable)
                        HurtWick(b.Position.x, storm ? T.stormDamage : 1);
                }
                if (b.Dead || b.Out)
                {
                    Destroy(b.gameObject);
                    bullets.RemoveAt(i);
                }
            }
        }

        /// <summary>An open core took damage (BossFight.Hit calls this through Boss.OnHurt): hit-stop, recoil, trauma, sparks and rising pitch.</summary>
        void BossHurt(int amount, Vector2 at)
        {
            hitStop.Trigger(T.bossHitStopFrames / 60f);
            AddTrauma(T.bossHitTrauma);
            if (boss != null)
            {
                boss.PopVisual(new Vector2(1.15f, 0.87f), 0.16f);
                boss.RecoilUp(0.18f);
            }
            float pitch = 0.92f + Mathf.Clamp(boss != null ? boss.CoreHits - 1 : 0, 0, 4) * 0.12f;
            Sfx.Play(Sound.BossHit, pitch, 0.95f);
            fx.HitBurst(at, Palette.Cream, Palette.SparkCore, 10);
            bossBarTrailHold = T.bossBarTrailDelay;
            bossBarFlash = 0.14f;
        }

        /// <summary>A shot or harpoon clinked off armour or a closed core: steel ricochet sparks, metallic ring, micro-shudder and tiny freeze.</summary>
        void BossClink(Vector2 at)
        {
            hitStop.Trigger(T.bossClinkStopFrames / 60f);
            AddTrauma(T.bossClinkTrauma);
            boss?.PopVisual(new Vector2(1.03f, 0.98f), 0.09f);
            Sfx.Play(Sound.Clink, 1f, 0.65f);
            fx.Sparks(at, Palette.SteelLight, Palette.Cream, 6, Vector2.down, 4.8f, 120f);
        }

        /// <summary>
        /// A phase ended and the boss is about to stagger: every boss bullet clears in a puff, the phase makes its arena change,
        /// a weapon crate falls, and on the calm road a heart does too when Wick is below his maximum.
        /// </summary>
        void BossPhaseBreak(int phaseIndex)
        {
            tells?.Clear();
            var result = BossFight.PhaseBreak(bullets, b =>
            {
                fx.BulletPop(b.Position, Palette.Cream);
                Destroy(b.gameObject);
            }, run.IsHard, wick.Hearts, run.MaxHearts);
            boss.Phases[phaseIndex].OnBreak(boss);
            if (arena != null)
            {
                arena.OpenHatchOf(boss.Phases[phaseIndex]);
                RefreshHatches();
            }
            // A crate and a heart fall in the storey the boss stands in (a five-storey arena fights one storey per phase).
            float storeyBase = Map != null ? Map.StoreyBase(boss.Centre.y) : 0f;
            var drop = new Vector2(Mathf.Clamp(boss.Centre.x, -T.HalfWidth + 2f, T.HalfWidth - 2f), storeyBase + T.arenaHeight - 2f);
            if (result.dropCrate && dropper != null)
            {
                var spec = dropper.RollGuaranteed();
                if (spec != null) SpawnCrate(spec, drop);
            }
            if (result.dropHeart) pickups.Add(Pickup.Create(world, drop + Vector2.right * 2f));
            hitBubbles.Clear();
            hitStop.Trigger(T.bossPhaseBreakHitStop);
            AddTrauma(T.bossPhaseTrauma);
            fx.Shockwave(boss.Centre, Palette.Cream, 0, 0.45f, 1.75f, 0.34f);
            fx.Debris(boss.Centre, CurrentTheme.tileFill, CurrentTheme.tileCap, 14);
            fx.Sparks(boss.Centre, Palette.SparkCore, Palette.Coral, 14, Vector2.up, 7.5f, 360f);
            bossBarTrailHold = T.bossBarTrailDelay * 1.4f;
            bossBarFlash = 0.22f;
            Sfx.Play(Sound.PhaseBreak, 1f, 0.95f);
        }

        /// <summary>Bullets pop away, leftover bubbles pop without children, the boss shudders and sheds sparks/debris.</summary>
        void BeginBossDefeat()
        {
            BossFight.ClearBullets(bullets, b =>
            {
                fx.BulletPop(b.Position, Palette.Cream);
                Destroy(b.gameObject);
            });
            tells?.Clear();
            HideHarpoons();

            // A bubble still swelling in the hit-stop is in the bubble list too, so it pops without children as well.
            BossFight.PopRemaining(bubbles, b => Pop(b, false));
            hitBubbles.Clear();

            run.AddScore(BossFight.ScorePerWorld * run.World);
            boss.BeginDefeat();
            bossDebrisClock = 0f;
            bossDefeatPops = 0;
            hitStop.Trigger(T.bossDefeatHitStop);
            AddTrauma(T.bossPhaseTrauma);
            fx.Shockwave(boss.Centre, Palette.Cream, 0, 0.4f, 1.6f, 0.32f);
            Sfx.Play(Sound.PhaseBreak, 0.85f, 0.95f);
        }

        float bossDebrisClock;
        int bossDefeatPops;

        void TickBossDefeat(float dt)
        {
            boss.Tick(dt, WickCentre, false);
            bossDebrisClock += dt;
            if (bossDebrisClock >= 0.09f && boss.DyingTime < T.bossDeathShake)
            {
                bossDebrisClock = 0f;
                bossDefeatPops++;
                var body = boss.Body;
                var at = new Vector2(Random.Range(body.xMin, body.xMax), Random.Range(body.yMin, body.yMax));
                fx.Debris(at, CurrentTheme.tileFill, CurrentTheme.tileCap, 4);
                fx.Sparks(at, Palette.SparkCore, Palette.Spark, 5, Vector2.up, 5.5f, 360f);
                AddTrauma(T.smallTrauma * 0.9f);
                Sfx.Play(Sound.Pop, 0.9f + bossDefeatPops * 0.14f, 0.65f);
            }
            if (!bossBurst && boss.DyingTime >= T.bossDeathShake)
            {
                bossBurst = true;
                fx.Firework(boss.Centre, 3.8f);
                fx.Shockwave(boss.Centre, Palette.Cream, 0, 0.5f, 2.2f, 0.42f);
                fx.Debris(boss.Centre, CurrentTheme.tileFill, CurrentTheme.tileCap, 32);
                boss.Hide();
                AddTrauma(T.bossDeathTrauma);
                Sfx.Play(Sound.PhaseBreak, 0.7f, 1f);
                Sfx.Play(Sound.Pop, 0.5f, 0.95f);
            }
        }

        // ------------------------------------------------------------------ HUD

        /// <summary>
        /// The boss's health bar under the storm timer: same width, 4 px tall. The track is the timer's track colour,
        /// the fill the theme's tileCap with a 1 px cream leading edge and a trailing damage ghost bar, shrinking from the right.
        /// Name at the left end, hp at the right.
        /// </summary>
        void DrawBossBar(Vector2 topLeft, Vector2 topRight, float pad, int k)
        {
            float left = topLeft.x + pad, width = topRight.x - topLeft.x - 2 * pad;
            float barY = topLeft.y + 5 * k; // just under the timer's 2 px track
            var track = new Rect(left, barY, width, 4 * k);
            // One segment per phase with a 2 px gap; the current one drains, spent ones are empty.
            var segs = BossFight.BarSegments(boss, width, 2 * k);
            for (int i = 0; i < segs.Count; i++)
            {
                var seg = segs[i];
                float sx = Mathf.Round(left + seg.x), sw = Mathf.Round(seg.width);
                FillRect(new Rect(sx, track.y, sw, track.height), WithAlpha(Palette.Ink, UiText.TimerTrackAlpha));
                if (bossBarTrail != null && i < bossBarTrail.Length && bossBarTrail[i] > seg.fill + 0.005f)
                {
                    float tw = Mathf.Round(sw * bossBarTrail[i]);
                    FillRect(new Rect(sx, track.y, tw, track.height), Palette.Coral);
                }
                float w = Mathf.Round(sw * seg.fill);
                if (w <= 0f) continue;
                bool activeFlash = i == boss.PhaseIndex && bossBarFlash > 0f && !FeelSettings.ReduceFlash;
                Color fill = activeFlash ? Color.Lerp(CurrentTheme.tileCap, Palette.Cream, bossBarFlash / 0.14f) : (Color)CurrentTheme.tileCap;
                FillRect(new Rect(sx, track.y, w, track.height), fill);
                FillRect(new Rect(sx + Mathf.Max(0f, w - k), track.y, Mathf.Min(k, w), track.height), Palette.Cream);
            }
            DrawBossPartBars(k);
            // The name and the health sit on the row under the bar, over the sky; the timer text shares that row in the middle.
            float textY = barY + 5 * k;
            Label(boss.Name, left, textY, UiText.Primary, TextAnchor.UpperLeft, 160 * k);
            Label($"{boss.Hp}/{boss.MaxHp}", left + width - 160 * k, textY, UiText.Primary, TextAnchor.UpperRight, 160 * k);
        }

        /// <summary>A small bar over each part that has health of its own (arms, bellows, valves).</summary>
        void DrawBossPartBars(int k)
        {
            foreach (var part in boss.Parts)
            {
                if (!part.HasHealth || part.Broken) continue;
                var r = part.World(boss);
                var at = WorldToGui(new Vector2(r.center.x, r.yMax));
                float w = 16 * k;
                var track = new Rect(Mathf.Round(at.x - w * 0.5f), Mathf.Round(at.y - 5 * k), w, 2 * k);
                FillRect(track, WithAlpha(Palette.Ink, UiText.TimerTrackAlpha));
                FillRect(new Rect(track.x, track.y, Mathf.Round(w * part.Hp / part.MaxHp), track.height), CurrentTheme.tileCap);
            }
        }

        void DrawBossHitboxes()
        {
            if (boss != null)
            {
                DrawWorldRect(boss.Body, Palette.Coral);
                foreach (var part in boss.Parts) DrawWorldRect(part.World(boss), part.IsCore ? Palette.Cream : Palette.SteelLight);
            }
            foreach (var b in bullets)
                DrawWorldRect(new Rect(b.Position.x - b.Radius, b.Position.y - b.Radius, b.Radius * 2f, b.Radius * 2f), Palette.Cream);
        }

        bool DebugBossReady => boss != null && boss.Hp > 0 && !boss.Dying && boss.Entered && state == State.Play;

        void DebugBossAimed() { if (DebugBossReady) boss.FireAimed(WickCentre); }
        void DebugBossBouncy() { if (DebugBossReady) boss.FireBouncy(WickCentre); }
        void DebugBossBalloon() { if (DebugBossReady) boss.ReleaseBalloon(); }

        void DebugBossNextPhase()
        {
            if (DebugBossReady && !boss.Staggering) boss.Damage(boss.PhaseHp);
        }

        bool debugCoresOpen;
        void DebugBossOpenCores()
        {
            if (!DebugBossReady) return;
            debugCoresOpen = !debugCoresOpen;
            boss.SetCoresOpen(debugCoresOpen);
        }

        void DebugBossDamage(int amount)
        {
            if (boss == null || boss.Hp <= 0 || (state != State.Play && state != State.Intro)) return;
            boss.Damage(amount);
        }
    }
}
