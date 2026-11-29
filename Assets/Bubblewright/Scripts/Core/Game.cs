using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if BW_URP
using UnityEngine.Rendering.Universal;
#endif

namespace Bubblewright
{
    /// <summary>
    /// The pause menu and the debug panel live in Game.Menus.cs.
    /// Builds and runs the prototype entirely from code: camera, stage, Wick, harpoons, bubbles,
    /// touch controls and HUD. A run is a few generated stages with a pick-one-of-three upgrade between them;
    /// losing every heart ends the run, and the next one starts again from stage 1. Drop it on an empty GameObject, or just press Play in any scene: if no Game
    /// exists one is created automatically.
    ///
    /// Units: 1 unit = 15 art pixels. Floor at y = 0, ceiling at y = 14, walls at x = -16 and +16.
    /// The ground strip (thumb controls) is y = -4 to 0.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public partial class Game : MonoBehaviour
    {
        enum State { Title, Select, Intro, Play, Clear, Pick, Path, Over }
        const string BestScoreKey = "Bubblewright.BestScore";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (FindAnyObjectByType<Game>() == null) new GameObject("Game").AddComponent<Game>();
        }

        Tuning T => Tuning.I;
        GameInput input = new GameInput();
        readonly List<Bubble> bubbles = new List<Bubble>();
        readonly List<Bubble> hitBubbles = new List<Bubble>(); // swelling during the hit-stop, popped when it ends

        Camera cam;
        Transform world, bubbleRoot;
        Wick wick;
        readonly List<Harpoon> harpoons = new List<Harpoon>();
        Effects fx;
        StageView stageView;
        TouchControlsView touchView;

        State state;
        float stateTime;
        HitStopTracker hitStop;
        float slowMo;
        TraumaShake cameraShake;
        bool turnedForCelebration, celebrating;
        float shotTimer;
        float stormClock, stormBanner;
        bool storm;
        Run run;
        int bestScore;
        bool newBest;
        string newUnlocks; // names of characters this finished run opened, for the run complete screen
        List<Upgrade> choices = new List<Upgrade>();
        int selected, lastMoveDir;
        int picksLeft; // cards still to take in this pick (2 after the boss of a hard world)
        readonly Rect[] cardRects = new Rect[4]; // GUI space, written by OnGUI, read by TickPick
        bool showHitboxes;
        Vector3 cameraHome;

        // ------------------------------------------------------------------ setup

        void Awake()
        {
            active = this;
            Application.targetFrameRate = 60; // mobile defaults to 30
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;

            cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
            }
            ConfigureCamera(cam);
            cameraHome = cam.transform.position;

            world = new GameObject("World").transform;
            world.SetParent(transform, false);

            background = new GameObject("Stage Background").AddComponent<SpriteRenderer>();
            background.transform.SetParent(world, false);
            Sorting.Apply(background, Layer.Sky);
            ApplySpriteMaterial(background);
            ApplyTheme(Themes.ForWorld(1));

            stageView = StageView.Create(world);
            bubbleRoot = new GameObject("Bubbles").transform;
            bubbleRoot.SetParent(world, false);
            harpoons.Add(Harpoon.Create(world, HitTile));
            fx = Effects.Create(world);
            wick = Wick.Create(world, fx);
            Sfx.Create(transform);
            touchView = TouchControlsView.Create(world, cam);

            try { bestScore = PlayerPrefs.GetInt(BestScoreKey, 0); } catch { bestScore = 0; }
            OpenTitle();
        }

        void OnEnable() => PrepareAfterReload();

        /// <summary>
        /// A script reload restores serializable fields, including the private state enum, and drops
        /// everything it cannot serialize. The run is one of those, so a gameplay state with no run
        /// is not a run: go back to the title instead of drawing hearts from it.
        /// </summary>
        void PrepareAfterReload()
        {
            active = this;
            if (input == null) input = new GameInput();
            if (generatedSpikes == null) generatedSpikes = new List<StageMap.SpikeStrip>();
            if (debugEntries == null) debugEntries = new List<DebugEntry>();
            if (announcedMarkers == null) announcedMarkers = new HashSet<WaveDirector.Marker>();
            if (choices == null) choices = new List<Upgrade>();
            if (run != null || state == State.Title || state == State.Select || wick == null) return;
            state = State.Title; // a repaint during OpenTitle must not see a gameplay state and come back in
            OpenTitle();
        }

        /// <summary>
        /// Orthographic camera framing the 32 x 18 unit screen (arena + ground strip) at 480 x 270,
        /// with URP's Pixel Perfect Camera (upscale render texture) when URP is installed.
        /// Wider or taller screens show extra scenery around it.
        /// </summary>
        public static void ConfigureCamera(Camera cam)
        {
            var t = Tuning.I;
            cam.orthographic = true;
            cam.orthographicSize = t.referenceResolution.y * 0.5f / t.pixelsPerUnit; // 9
            cam.transform.position = new Vector3(0f, (t.arenaHeight - t.groundStrip) * 0.5f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Ink;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
#if BW_URP
            var ppc = cam.GetComponent<PixelPerfectCamera>();
            if (ppc == null) ppc = cam.gameObject.AddComponent<PixelPerfectCamera>();
            ppc.assetsPPU = t.pixelsPerUnit;
            ppc.refResolutionX = t.referenceResolution.x;
            ppc.refResolutionY = t.referenceResolution.y;
            ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
            ppc.cropFrame = PixelPerfectCamera.CropFrame.None;
#endif
        }

        public const string SpriteUnlitShader = "Universal Render Pipeline/2D/Sprite-Unlit-Default";
        static Material spriteMaterial;
        static bool spriteMaterialChecked;

        /// <summary>
        /// Under the URP 2D renderer, use the unlit sprite material so the prototype needs no 2D lights.
        /// Under any other pipeline, keep Unity's default sprite material.
        /// </summary>
        public static void ApplySpriteMaterial(SpriteRenderer sr)
        {
            if (!spriteMaterialChecked)
            {
                spriteMaterialChecked = true;
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    // Created by the project setup in Resources, so builds always include the shader.
                    spriteMaterial = Resources.Load<Material>("SpriteUnlit");
                    if (spriteMaterial == null)
                    {
                        var shader = Shader.Find(SpriteUnlitShader);
                        if (shader != null) spriteMaterial = new Material(shader) { name = "Sprite-Unlit (Bubblewright)" };
                    }
                }
            }
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
        }

        /// <summary>Permadeath: a new run starts from stage 1 with full hearts and no upgrades.</summary>
        void StartRun(Character character)
        {
            Unlocks.RememberCharacter(character);
            run = new Run(Random.Range(1, 1000000), character);
            newBest = false;
            newUnlocks = null;
            testStageIndex = -1;
            StartStage();
        }

        /// <summary>Builds the stage for the current run. A debug override (F3 or NEXT STAGE) shows one authored stage with no mirror and no Lucky.</summary>
        void StartStage()
        {
            touchView.gameObject.SetActive(true);
            StagePlan plan = testStageIndex >= 0
                ? StagePicker.Build(run, run.Stage, testStageIndex)
                : StagePicker.Build(run, run.Stage);
            LoadStage(plan);
            SaveGame.Save(run);
        }

        void ApplyRunUpgrades()
        {
            var debuff = run.CurrentDebuff; // a hard world's debuff holds for every stage of that world
            wick.SetCharacter(run.Character);
            wick.BaseRunSpeed = run.Character.BaseRunSpeed;
            wick.BaseInvulnerable = run.Character.BaseInvulnerable;
            wick.SpeedMultiplier = run.EffectiveSpeedMultiplier;
            wick.ExtraInvulnerable = run.ExtraInvulnerable;
            wick.AirJumps = run.AirJumps;
            wick.InvulnerableScale = debuff?.invulnerableScale ?? 1f;
            while (harpoons.Count < run.Shots) harpoons.Add(Harpoon.Create(world, HitTile));
            foreach (var h in harpoons)
            {
                h.BaseSpeed = run.Character.BaseHarpoonSpeed;
                h.SpeedMultiplier = run.HarpoonSpeedMultiplier * (debuff?.harpoonSpeedScale ?? 1f);
                h.WidthMultiplier = run.HarpoonWidthMultiplier;
                h.HoldTime = run.CableHold;
            }
        }

        void HideHarpoons()
        {
            foreach (var h in harpoons) h.Hide();
        }

        void TickHarpoons(float dt)
        {
            foreach (var h in harpoons) h.Tick(dt);
        }

        void SetState(State s)
        {
            state = s;
            stateTime = 0f;
            if (s != State.Play) HideWaveMarkers();
        }

        Bubble SpawnBubble(BubbleKind kind, int tier, Vector2 pos, int dir, float vy, bool child, bool ceramic = false,
            bool pogo = false, bool steel = false, ClingerMount mount = ClingerMount.Ceiling, bool patient = false)
        {
            // The velocity is given at creation so a kind's OnSpawn can read the direction.
            var v = new Vector2(dir * T.BubbleSpeedX(kind, tier), vy);
            var b = Bubble.Create(bubbleRoot, kind, tier, pos, v, child, ceramic, pogo, steel, mount, patient);
            bubbles.Add(b);
            return b;
        }

        /// <summary>Bubbles that must be popped to clear the stage: all but steel Pogos.</summary>
        int RequiredBubbles()
        {
            int n = 0;
            for (int i = 0; i < bubbles.Count; i++) if (!bubbles[i].Steel) n++;
            return n;
        }

        // ------------------------------------------------------------------ loop

        void Update()
        {
            PrepareAfterReload();
            if (run == null && state != State.Title && state != State.Select) return;
            input.Update();
            HandleDebugKeys();
            stageView.Tick();

            // Phones are locked to landscape; if we still end up in portrait, pause behind a prompt.
            if (Screen.height > Screen.width)
            {
                touchView.Refresh(input, T, false, camPanY);
                return;
            }

            if (UpdatePause())
            {
                touchView.Refresh(input, T, state == State.Play && wick.NearLadder, camPanY);
                return;
            }

            float realDt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f) * DebugTimeScale.Scale(debug.slowMoStep);

            if (hitStop.Active) // hit-stop: buffer presses so input never feels dropped, and keep decaying camera shake
            {
                if (state == State.Play) hitStop.BufferInput(input.JumpPressed, input.FirePressed, input.WeaponPressed);
                hitStop.Step(realDt);
                UpdateCamera(dt, realDt);
                touchView.Refresh(input, T, state == State.Play && wick.NearLadder, camPanY);
                return;
            }
            PopHitBubbles();
            PopHitRollers();
            if (slowMo > 0f)
            {
                slowMo -= dt;
                dt *= 0.5f;
            }
            stateTime += dt;

            switch (state)
            {
                case State.Title: TickTitle(dt); break;
                case State.Select: TickSelect(dt); break;
                case State.Intro: TickIntro(dt); break;
                case State.Play: TickPlay(dt); break;
                case State.Clear: TickClear(dt); break;
                case State.Pick: TickPick(dt); break;
                case State.Path: TickPath(dt); break;
                case State.Over: TickOver(dt); break;
            }

            fx.Tick(dt);
            UpdateCamera(dt, realDt);
            if (state != State.Title && state != State.Select) touchView.Refresh(input, T, state == State.Play && wick.NearLadder, camPanY);
        }

        void TickIntro(float dt)
        {
            // Faces the camera at stage start. Any input starts the turn, and input is live from then on.
            wick.Tick(0f, 0f, dt, false);
            if (boss != null) TickBossIntro(dt);
            if (stateTime >= T.introTime || input.AnyInput || input.Move != 0f || input.Climb != 0f || input.FireHeld)
            {
                wick.Waving = false;
                wick.Turn(false);
                SetState(State.Play);
            }
        }

        bool playJumpPressed, playFirePressed, playWeaponPressed;

        void TickPlay(float dt)
        {
            playJumpPressed = input.JumpPressed;
            playFirePressed = input.FirePressed;
            playWeaponPressed = input.WeaponPressed;
            hitStop.ConsumeBuffers(ref playJumpPressed, ref playFirePressed, ref playWeaponPressed);

            wick.GapDamageEnabled = !debug.god;
            if (Map != null) SyncStoreys(wick.FeetY);
            wick.Tick(input.Move, input.Climb, playJumpPressed, dt, true);
            WickFeet = wick.transform.position;
            WickBox = wick.Hitbox;
            if (wick.ConsumeGapFall()) AfterWickHurt(); // a gap took a heart: same freeze, sound and game over as any hit
            if (state != State.Play) return;
            if (Map != null)
            {
                SyncStoreys(wick.FeetY);
                Map.IncludeHatches = false;
            }

            // Up to run.Shots cables at once. Holding fire spaces extra cables out so they do not stack on one spot.
            shotTimer += dt;
            Harpoon free = null;
            bool anyActive = false;
            for (int i = 0; i < run.Shots && i < harpoons.Count; i++)
            {
                if (harpoons[i].Active) anyActive = true;
                else if (free == null) free = harpoons[i];
            }
            // He fires on the ground, on ladders and in the air. Holding Down in the air fires straight down instead.
            bool shootDown = wick.Mode == Mode.Fall && input.MoveY < 0f;
            var shotTip = shootDown ? wick.DownShotStart : wick.LauncherTip;
            bool canFire = !Map.IsSolid(StageMap.Col(shotTip.x), StageMap.Row(shotTip.y));
            if (canFire && HarpoonReady(free != null) && (playFirePressed || (T.holdToRefire && input.FireHeld && (!anyActive || shotTimer >= T.multiShotGap))))
            {
                bool fired = FireHeadVolley(); // a held harpoon head fires its own volley instead (Game.Weapons.cs)
                if (!fired && free != null)
                {
                    if (shootDown) free.FireDown(shotTip);
                    else free.Fire(shotTip, wick.Mode == Mode.Fall ? -1 : ChipColumn());
                    fired = true;
                }
                if (fired)
                {
                    shotTimer = 0f;
                    wick.OnFire();
                    fx.MuzzleFlash(shotTip);
                    Sfx.Play(Sound.Fire);
                }
            }
            TickWeapons(dt);
            TickHarpoons(dt);
            TickPickups(dt);

            if (!debug.freezeTimer && !(boss != null && boss.Dying)) stormClock += dt;
            if (!storm && stormClock >= StageTimeLimit) StartStorm();
            if (stormBanner > 0f) stormBanner -= dt;

            for (int i = 0; i < bubbles.Count; i++)
            {
                var b = bubbles[i];
                if (b != null && IsStoreyAwake(b.HomeStorey)) b.Tick(BubbleDt(dt));
            }
            TickRollers(dt);
            TickWaves(dt);

            foreach (var h in harpoons)
            {
                if (!h.Active) continue;
                for (int i = 0; i < bubbles.Count; i++)
                {
                    if (bubbles[i].Steel && h.Hits(bubbles[i]))
                    {
                        // A steel Pogo: the harpoon glances off.
                        h.Hide();
                        fx.Sparks(bubbles[i].Position, Palette.SteelLight, Palette.Cream, 5, Vector2.down, 4.5f, 110f);
                        AddTrauma(T.smallTrauma * 0.5f);
                        Sfx.Play(Sound.Clink, 1.05f, 0.55f);
                        break;
                    }
                    if (!bubbles[i].CanBeHit || h.Ignores(bubbles[i]) || !h.Hits(bubbles[i])) continue;
                    h.Spend(bubbles[i]); // a Skewer Harpoon stays up for more
                    Hit(bubbles[i]);
                    break;
                }
            }

            HarpoonHitsRollers();

            spikes?.Tick(dt);
            TickFrost(dt);
            TickArena(dt);
            Flames?.Tick(Map, dt);

            if (!debug.god && !wick.Invulnerable && !wick.Dead)
            {
                var box = wick.Hitbox;
                foreach (var b in bubbles)
                {
                    if (b == null || !b.CanHurt || !IsStoreyAwake(b.HomeStorey) || !b.Overlaps(box)) continue;
                    HurtWick(b.Position.x, storm ? T.stormDamage : 1);
                    break;
                }
            }
            RollersHurtWick(); // does nothing if a bubble already made him safe this frame

            // Spikes always take one heart, including during the storm. A bubble hit this frame already made him safe.
            if (spikes != null && !debug.god && !wick.Invulnerable && !wick.Dead &&
                spikes.Hurts(wick.Hitbox, out float spikeX))
                HurtWick(spikeX, 1);

            // Flames hurt like spikes: one heart, also during the storm.
            if (Flames != null && !debug.god && !wick.Invulnerable && !wick.Dead &&
                Flames.Hurts(wick.Hitbox, out float flameX))
                HurtWick(flameX, 1);

            // A boss stage is cleared by the boss falling (after its defeat sequence), not by an empty bubble list.
            // A normal stage needs every bubble and every rolling balloon gone (hit ones stay in their lists until they pop).
            bool cleared = boss != null ? TickBossPlay(dt) : StageClearedWithWaves(RequiredBubbles() + hitBubbles.Count, RequiredRollers(), WavesDone);
            if (state == State.Play && cleared)
            {
                slowMo = T.lastPopSlowMo;
                run.Hearts = wick.Hearts;
                ClearWeaponShots();
                if (run.IsLastStage)
                {
                    SaveGame.Delete();
                    RecordScore();
                    UnlockCharactersForFinishedRun();
                }
                SetState(State.Clear);
            }
        }

        // ------------------------------------------------------------------ storm timer

        float StageTimeLimit => run.IsBossStage ? StagePicker.BossTime(run.World, run.IsHard) : StagePicker.StageTime(run.Stage, run.IsHard) * stageTimeScale;

        /// <summary>A boss gave the clock more time (IBossStage.AddTime): it goes back, and a storm already begun ends if the clock is back under the limit.</summary>
        void AddStormTime(float seconds) => stormClock = BossFight.ExtendClock(stormClock, seconds, StageTimeLimit, ref storm);

        /// <summary>The storm speeds every bubble up by playing their motion faster; their arcs stay the same shape.</summary>
        float BubbleDt(float dt) => storm ? dt * T.stormSpeed : dt;

        /// <summary>The clock ran out: bubbles go fast and hit harder until the stage is cleared.</summary>
        void StartStorm()
        {
            storm = true;
            stormClock = Mathf.Max(stormClock, StageTimeLimit);
            stormBanner = 1.8f;
            AddFeedback(FeedbackTier.Large);
            Sfx.Play(Sound.PhaseBreak, 0.85f, 0.85f);
            for (int i = 0; i < bubbles.Count; i++)
                if (bubbles[i] != null && IsStoreyAwake(bubbles[i].HomeStorey)) bubbles[i].OnStorm();
        }

        void TickClear(float dt)
        {
            wick.Tick(0f, 0f, dt, false);
            TickHarpoons(dt);
            TickDoors(dt);
            if (!turnedForCelebration && slowMo <= 0f)
            {
                turnedForCelebration = true;
                wick.Turn(true);
            }
            if (turnedForCelebration && !celebrating && wick.FacingFront && stateTime > T.lastPopSlowMo * 0.5f + T.turnTime)
            {
                celebrating = true;
                wick.Celebrate();
                fx.Confetti(new Vector2(wick.transform.position.x, wick.FeetY + 2.5f), 40);
                Sfx.Play(Sound.Clear);
                OpenDoors(); // the exit door appears, or the road doors show their marks, and they slide open behind the banner
            }
            if (stateTime > 1.2f && input.ConfirmPressed)
            {
                if (run.IsLastStage) OpenTitle();
                else OpenPick();
            }
        }

        void TickOver(float dt)
        {
            wick.Tick(0f, 0f, dt, false);
            if (Map != null) Map.IncludeHatches = false;
            for (int i = 0; i < bubbles.Count; i++)
            {
                var b = bubbles[i];
                if (b != null && IsStoreyAwake(b.HomeStorey)) b.Tick(BubbleDt(dt));
            }
            TickRollers(dt);
            if (stateTime > 0.8f && input.ConfirmPressed) OpenTitle();
        }

        void RecordScore()
        {
            if (run.Score <= bestScore) return;
            bestScore = run.Score;
            newBest = true;
            try { PlayerPrefs.SetInt(BestScoreKey, bestScore); PlayerPrefs.Save(); } catch { }
        }

        // ------------------------------------------------------------------ upgrade pick

        void OpenPick()
        {
            bool rich = run.IsRichPick;
            choices = run.RollChoices(rich ? Mathf.Min(T.hardRewardCards, cardRects.Length) : 3, rich);
            picksLeft = rich ? Mathf.Min(T.hardRewardPicks, choices.Count) : 1;
            if (choices.Count == 0)
            {
                FinishPick();
                return;
            }
            selected = choices.Count / 2;
            lastMoveDir = (int)Mathf.Sign(input.Move) * (input.Move != 0f ? 1 : 0);
            for (int i = 0; i < cardRects.Length; i++) cardRects[i] = Rect.zero;
            SetState(State.Pick);
        }

        /// <summary>Tap or click a card; or left/right then Enter, Space or pad A; or press 1-3.</summary>
        void TickPick(float dt)
        {
            wick.Tick(0f, 0f, dt, false);
            TickDoors(dt);
            int dir = input.Move > 0f ? 1 : input.Move < 0f ? -1 : 0;
            bool moved = dir != 0 && dir != lastMoveDir;
            lastMoveDir = dir;
            if (stateTime < 0.35f) return; // so a tap meant for the clear screen does not pick a card

            if (moved) selected = (selected + dir + choices.Count) % choices.Count;
            if (input.DebugSpawn >= 1 && input.DebugSpawn <= choices.Count) { Choose(input.DebugSpawn - 1); return; }
            if (input.TapPosition is Vector2 tap)
            {
                var gui = new Vector2(tap.x, Screen.height - tap.y);
                for (int i = 0; i < choices.Count; i++)
                    if (cardRects[i].Contains(gui)) { Choose(i); return; }
            }
            if (input.KeyConfirmPressed) Choose(selected);
        }

        void Choose(int i)
        {
            run.Take(choices[i]);
            Sfx.Play(Sound.Pop, 1.6f, 0.8f);
            choices.RemoveAt(i);
            picksLeft--;
            if (picksLeft > 0 && choices.Count > 0)
            {
                // The rest of the cards stay for the second pick.
                selected = Mathf.Clamp(i, 0, choices.Count - 1);
                for (int c = 0; c < cardRects.Length; c++) cardRects[c] = Rect.zero;
                stateTime = 0f; // short pause so the same tap does not pick again
                return;
            }
            FinishPick();
        }

        void NextStage()
        {
            run.Stage++;
            testStageIndex = -1;
            StartStage();
        }

        /// <summary>The bubble swells and the game freezes for the hit-stop; it pops when the freeze ends.</summary>
        void Hit(Bubble b)
        {
            if (b.AbsorbHit())
            {
                // A ceramic bubble cracks: the shot is spent, nothing pops yet.
                fx.Sparks(b.Position, Palette.Cream, Palette.Pearl, 6, Vector2.down, 4.5f, 130f);
                AddTrauma(T.smallTrauma * 0.75f);
                Sfx.Play(Sound.Clink, 0.85f, 0.65f);
                return;
            }
            b.Swell(T.popSwell);
            hitBubbles.Add(b);
            hitStop.Trigger(T.popHitStop);
            if (b.Tier == 0) AddTrauma(T.mediumTrauma); // XL pops punch cleanly without shaking on tiny tiers
            else if (b.Tier == 1) AddTrauma(T.smallTrauma);
        }

        void PopHitBubbles()
        {
            if (hitBubbles.Count == 0) return;
            foreach (var b in hitBubbles) Pop(b);
            hitBubbles.Clear();
        }

        /// <summary>Pops a bubble with its normal effect and score. Without children when the boss fell and the rest pop by themselves.</summary>
        void Pop(Bubble b, bool spawnChildren = true)
        {
            bubbles.Remove(b);
            var kind = T.Kind(b.Kind);
            run.AddScore(T.tiers[b.Tier].score);
            if (b.Kind == BubbleKind.Lucky) run.AddScore(500); // placeholder reward

            fx.Pop(b.Position, b.Tier, kind.color, T.popSwell);
            Sfx.Play(Sound.Pop, 1f + b.Tier * 0.2f, 0.8f);

            int next = b.Tier + 1;
            if (spawnChildren && next < T.tiers.Length)
            {
                float g = T.Gravity(b.Kind, next);
                float kick = Mathf.Sqrt(2f * g * T.childKickHeight);
                float childR = T.tiers[next].diameter * 0.5f;
                int count = Mathf.Max(1, kind.children);
                int parentDir = b.Velocity.x >= 0f ? 1 : -1;
                for (int i = 0; i < count; i++)
                {
                    // Up and out: first child left, second right; a Trigloop's third follows the parent, kicked higher.
                    // A Pogo's third child stays on the parent's spot.
                    int dir = i == 0 ? -1 : i == 1 ? 1 : parentDir;
                    float vy = i >= 2 ? kick * T.trigloopMiddleKick : kick;
                    var pos = b.Position + new Vector2(b.Pogo && i >= 2 ? 0f : dir * childR * 0.5f, 0f);
                    pos.y = Mathf.Max(pos.y, childR);
                    Map.ResolveCircle(ref pos, childR);
                    var child = SpawnBubble(b.Kind, next, pos, dir, vy, true, false, b.Pogo);
                    child.InheritHomeStorey(b);
                    if (b.Pogo && i < 2) child.StartHop(dir * PogoHopSpeed(b.Kind, next, pos, vy), PogoHopDistance(next));
                }
            }
            if (spawnChildren) MaybeDropCrate(b.Position, T.weaponDropChance);
            Destroy(b.gameObject);
        }

        /// <summary>How far a Pogo child hops sideways after a pop.</summary>
        float PogoHopDistance(int tier) => T.pogoHopWidths * T.tiers[tier].diameter;

        /// <summary>The sideways speed that carries a Pogo child about its hop distance before it first lands.</summary>
        float PogoHopSpeed(BubbleKind kind, int tier, Vector2 pos, float vy)
        {
            float g = T.Gravity(kind, tier);
            float r = T.tiers[tier].diameter * 0.5f;
            float floor = Map != null ? Mathf.Max(0f, Map.FloorBelow(pos.x, pos.y - r + 0.01f)) : 0f;
            float drop = Mathf.Max(0f, pos.y - r - floor);
            // Time to rise with vy and fall back down to the floor: vy / g up, then sqrt(2 * height / g) down.
            float flight = vy / g + Mathf.Sqrt(2f * (drop + vy * vy / (2f * g)) / g);
            if (kind == BubbleKind.Drifter) flight = 0.4f; // no gravity: the hop is a short sideways push
            return PogoHopDistance(tier) / Mathf.Max(0.2f, flight);
        }

        void AddTrauma(float amount) => cameraShake.Add(amount);

        void AddFeedback(FeedbackTier tier)
        {
            switch (tier)
            {
                case FeedbackTier.Small: cameraShake.Add(T.smallTrauma); break;
                case FeedbackTier.Medium: cameraShake.Add(T.mediumTrauma); break;
                case FeedbackTier.Large: cameraShake.Add(T.largeTrauma); break;
            }
        }

        void UpdateCamera(float dt, float realDt)
        {
            if (!hitStop.Active) TickStoreyPan(dt);
            var pos = cameraHome;
            pos.y += camPanY;
            Vector2 offset = cameraShake.Tick(realDt, T.shakeDecay, T.maxShakePixels, T.pixelsPerUnit, FeelSettings.ShakeStrength);
            pos.x += offset.x;
            pos.y += offset.y;
            cam.transform.position = pos;
            if (background != null)
                background.transform.localPosition = new Vector3(0f, camPanY, 0f);
            PlaceFloorStrip();
        }

        void HandleDebugKeys()
        {
            if (input.DebugToggleHitboxes) showHitboxes = !showHitboxes;
            if (input.DebugTestLayoutPressed && (state == State.Play || state == State.Intro))
                CycleTestStage();
            if (input.DebugSpawn > 0 && !paused && (state == State.Play || state == State.Intro))
            {
                if (input.DebugSpawn == 5) DebugSpawnRoller();
                else if (input.DebugSpawn == 6) DebugSpawnRoller(steel: true);
                else if (input.DebugSpawn == 7) DebugSpawn(BubbleKind.Gloop, true);
                else if (input.DebugSpawn == 8) DebugSpawnRoller(ceramic: true);
                else if (input.DebugSpawn == 9) DebugDropCrate();
                else DebugSpawn((BubbleKind)(input.DebugSpawn - 1));
            }
        }

        void DebugSpawn(BubbleKind kind, bool ceramic = false)
        {
            float x = Random.Range(-T.HalfWidth + 3f, T.HalfWidth - 3f);
            SpawnBubble(kind, Tuning.I.Kind(kind).largestTier, new Vector2(x, 9f), Random.value < 0.5f ? -1 : 1, 0f, false, ceramic);
        }

        void DebugSpawnPogo(BubbleKind kind, bool steel = false)
        {
            float x = Random.Range(-T.HalfWidth + 3f, T.HalfWidth - 3f);
            int tier = steel ? Mathf.Clamp(T.pogoSteelTier, 0, T.tiers.Length - 1) : Tuning.I.Kind(kind).largestTier;
            SpawnBubble(kind, tier, new Vector2(x, 9f), 1, 0f, false, false, true, steel);
        }

        // ------------------------------------------------------------------ HUD (placeholder, OnGUI)

        GUIStyle textStyle;
        Texture2D whiteTex;

        void OnGUI()
        {
            PrepareAfterReload();
            if (run == null && state != State.Title && state != State.Select) return;

            int k = DebugPanelLayout.Scale(Screen.width, Screen.height);
            if (textStyle == null)
            {
                textStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, wordWrap = false };
                whiteTex = Texture2D.whiteTexture;
            }
            textStyle.fontSize = 8 * k;

            if (Screen.height > Screen.width)
            {
                GUI.color = Palette.Ink;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), whiteTex);
                GUI.color = Color.white;
                Centered("Turn your phone sideways", Screen.height * 0.5f, 10 * k, Palette.Cream);
                return;
            }

            if (state == State.Title)
            {
                DrawTitle(k);
                if (showHitboxes) DrawHitboxes(k);
                return;
            }
            if (state == State.Select)
            {
                DrawSelect(k);
                return;
            }

            // Arena corners in screen space (the arena may not fill wide screens). The pan keeps them on this screen.
            Vector2 anchor = HudAnchorWorld(camPanY);
            Vector2 topLeft = WorldToGui(anchor);
            Vector2 topRight = WorldToGui(new Vector2(-anchor.x, anchor.y));
            float pad = 6 * k;

            // On a boss stage the health bar takes the top of the screen and the rest of the HUD moves down under it.
            float hudDrop = boss != null ? 14 * k : 0f;

            // Hearts as little flames, top left
            var flame = PlaceholderArt.I.Flame;
            var ft = flame.texture;
            for (int i = 0; i < run.MaxHearts; i++)
            {
                GUI.color = i < wick.Hearts ? Color.white : new Color(1f, 1f, 1f, 0.25f);
                GUI.DrawTexture(new Rect(topLeft.x + pad + i * (ft.width + 2) * k, topLeft.y + pad + hudDrop, ft.width * k, ft.height * k), ft);
            }
            GUI.color = Color.white;
            float heartsEnd = topLeft.x + pad + run.MaxHearts * (ft.width + 2) * k;
            heartsEnd += DrawWeaponHud(heartsEnd, topLeft.y + pad + hudDrop, k); // held weapon and head, with their ammo
            Label(StageLabel(), heartsEnd + 4 * k, topLeft.y + pad + 2 * k + hudDrop, UiText.Primary, TextAnchor.UpperLeft, 200 * k);

            // Pause button in the top right corner, the score just left of it.
            pauseButtonRect = new Rect(topRight.x - pad - 14 * k, topLeft.y + pad - k + hudDrop, 14 * k, 14 * k);
            DrawPauseButton(pauseButtonRect, k);
            Label($"{run.Score:000000}", pauseButtonRect.x - 6 * k - 200 * k, topLeft.y + pad + 2 * k + hudDrop, UiText.Primary, TextAnchor.UpperRight, 200 * k);

            if (state != State.Path) DrawStormTimer(topLeft, topRight, pad, k);
            if (boss != null && state != State.Path && state != State.Pick) DrawBossBar(topLeft, topRight, pad, k);
            var hardDebuff = run.CurrentDebuff;
            if (hardDebuff != null)
                Label($"HARD ROAD: {hardDebuff.Name.ToUpperInvariant()}", topLeft.x + pad, topLeft.y + pad + 16 * k + hudDrop, UiText.Warning, TextAnchor.UpperLeft, 300 * k);
            string cheats = DebugSummary();
            if (cheats != null) Label(cheats, topLeft.x + pad, topLeft.y + pad + (hardDebuff != null ? 26 : 16) * k + hudDrop, UiText.Warning, TextAnchor.UpperLeft, 300 * k);

            bool touchUi = Application.isMobilePlatform || input.TouchUsed;
            // The pause screen lists the items and controls in full (Game.Items.cs), so the footer hides while paused.
            if (!touchUi && !paused)
            {
                Vector2 strip = WorldToGui(new Vector2(-T.HalfWidth, camPanY - T.groundStrip * 0.5f));
                Label("A/D or Left/Right: move   W/S or Up/Down: climb   Space: fire   L/Shift: jump   I/U: weapon   Pad: stick/d-pad + A, B/Y jump, RT/RB weapon   1-4: spawn   5: roller   6: steel   7: ceramic   8: ceramic roller   9: weapon crate   F1: hitboxes   F3: next stage",
                    strip.x + pad, strip.y - 10 * k, UiText.Secondary, TextAnchor.UpperLeft, Screen.width);
                Label($"BUILD: {run.BuildSummary()}", strip.x + pad, strip.y + 2 * k, UiText.Primary, TextAnchor.UpperLeft, Screen.width);
            }
            string best = newBest ? $"NEW BEST {bestScore}" : $"BEST {bestScore}";

            switch (state)
            {
                case State.Intro when boss != null && !paused:
                    Plate(Screen.height * 0.32f - 6 * k, (run.IsHard ? 62 : 52) * k, k);
                    Centered($"WORLD {run.World}", Screen.height * 0.32f, 16 * k, UiText.Primary);
                    Centered(run.WorldName.ToUpperInvariant(), Screen.height * 0.32f + 20 * k, 8 * k, UiText.Accent);
                    Centered(boss.Name, Screen.height * 0.32f + 32 * k, 12 * k, UiText.Primary);
                    if (run.IsHard) Centered($"HARD ROAD  ·  {run.CurrentDebuff.Text}", Screen.height * 0.32f + 46 * k, 8 * k, UiText.Warning);
                    break;
                case State.Intro when run.StageInWorld == 1 && !paused:
                    Plate(Screen.height * 0.32f - 6 * k, (run.IsHard ? 48 : 38) * k, k);
                    Centered($"WORLD {run.World}", Screen.height * 0.32f, 16 * k, UiText.Primary);
                    Centered(run.WorldName.ToUpperInvariant(), Screen.height * 0.32f + 20 * k, 8 * k, UiText.Accent);
                    if (run.IsHard) Centered($"HARD ROAD  ·  {run.CurrentDebuff.Text}", Screen.height * 0.32f + 30 * k, 8 * k, UiText.Warning);
                    break;
                case State.Clear when stateTime > 0.4f:
                    if (stateTime > 1.2f) Plate(Screen.height * 0.32f - 6 * k, (run.IsLastStage ? (newUnlocks != null ? 62 : 50) : 38) * k, k);
                    {
                        // Drops in from above the arena and bounces to rest.
                        float drop = Mathf.Clamp01((stateTime - 0.4f) / Mathf.Max(0.01f, T.bannerDropTime));
                        float y = Mathf.LerpUnclamped(topLeft.y - 20 * k, Screen.height * 0.32f, EaseOutBounce(drop));
                        Centered(run.IsLastStage ? "RUN COMPLETE" : run.IsBossStage ? "WORLD CLEAR" : "STAGE CLEAR", y, 16 * k, Palette.Cream);
                    }
                    if (stateTime > 1.2f)
                    {
                        float y0 = Screen.height * 0.32f + 22 * k;
                        if (run.IsLastStage)
                        {
                            Centered($"{run.Character.name.ToUpperInvariant()}    SCORE {run.Score}    {best}", y0, 8 * k, UiText.Accent);
                            float yy = y0 + 12 * k;
                            if (newUnlocks != null)
                            {
                                Centered($"NEW CHARACTER: {newUnlocks.ToUpperInvariant()}", yy, 8 * k, UiText.Accent);
                                yy += 12 * k;
                            }
                            Centered(touchUi ? "Tap to continue" : "Press R, Enter or Start to continue", yy, 8 * k, UiText.Secondary);
                        }
                        else Centered(touchUi ? "Tap to pick an upgrade" : "Press R, Enter or Start to pick an upgrade", y0, 8 * k, UiText.Secondary);
                    }
                    break;
                case State.Pick:
                    DrawPick(k, touchUi);
                    break;
                case State.Path:
                    DrawPath(k, touchUi);
                    break;
                case State.Over:
                    Plate(Screen.height * 0.32f - 6 * k, (stateTime > 0.8f ? 74 : 26) * k, k);
                    Centered("THE FLAME WENT OUT", Screen.height * 0.32f, 14 * k, UiText.Primary);
                    if (stateTime > 0.8f)
                    {
                        float y0 = Screen.height * 0.32f + 20 * k;
                        Centered($"WORLD {run.World}-{run.StageInWorld}    SCORE {run.Score}    {best}", y0, 8 * k, UiText.Accent);
                        Centered($"{run.Character.name.ToUpperInvariant()}  ·  BUILD: {run.BuildSummary()}", y0 + 12 * k, 8 * k, UiText.Primary);
                        Centered(touchUi ? "Tap to continue" : "Press R, Enter or Start to continue", y0 + 24 * k, 8 * k, UiText.Secondary);
                        Centered($"seed {run.Seed}", y0 + 36 * k, 8 * k, UiText.Secondary);
                    }
                    break;
            }

            if (stormBanner > 0f && state == State.Play)
            {
                Plate(Screen.height * 0.32f - 6 * k, 38 * k, k);
                Centered("STORM!", Screen.height * 0.32f, 16 * k, UiText.Warning);
                Centered(boss != null ? $"The boss and its bullets are faster, and bullets take {T.stormDamage} hearts" : $"Bubbles are faster and take {T.stormDamage} hearts",
                    Screen.height * 0.32f + 20 * k, 8 * k, UiText.Primary);
            }

            DrawWeaponBanner(k);
            if (showHitboxes) DrawHitboxes(k);
            if (paused) DrawPause(k, touchUi);
        }

        /// <summary>"WORLD 2-3 FOREST", or "WORLD 2 BOSS" on the last stage of a world.</summary>
        string StageLabel()
        {
            string label = run.IsBossStage ? $"WORLD {run.World} BOSS" : $"WORLD {run.World}-{run.StageInWorld} {run.WorldName.ToUpperInvariant()}";
            if (Map != null && Map.Storeys > 1) label += $"   FLOOR {activeStorey + 1}/{Map.Storeys}";
            return label;
        }

        string NextStageLabel()
        {
            int next = run.Stage + 1;
            int w = Run.WorldOf(next), i = Run.StageInWorldOf(next);
            return Run.IsBossStageNumber(next) ? $"WORLD {w} BOSS" : $"WORLD {w}-{i} {Run.WorldNameOf(w).ToUpperInvariant()}";
        }

        /// <summary>A thin bar across the top of the arena: mint, then blinking lemon near the end, coral once the storm hits.</summary>
        void DrawStormTimer(Vector2 topLeft, Vector2 topRight, float pad, int k)
        {
            float limit = Mathf.Max(1f, StageTimeLimit);
            float left = Mathf.Max(0f, limit - stormClock);
            var track = new Rect(topLeft.x + pad, topLeft.y + 2 * k, topRight.x - topLeft.x - 2 * pad, 2 * k);
            FillRect(track, WithAlpha(Palette.Ink, UiText.TimerTrackAlpha));

            bool warn = !storm && left <= T.stormWarning;
            bool blinkOff = warn && Mathf.FloorToInt(Time.unscaledTime * 4f) % 2 == 1 && !paused;
            Color fill = storm ? Palette.Coral : warn ? Palette.Lemon : Palette.Mint;
            if (storm) fill.a = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 10f);
            float w = storm ? track.width : track.width * (left / limit);
            if (!blinkOff) FillRect(new Rect(track.x, track.y, w, track.height), fill);

            string text = storm ? "STORM" : $"{Mathf.FloorToInt(Mathf.Ceil(left) / 60f)}:{Mathf.CeilToInt(left) % 60:00}";
            // On a boss stage the text moves down to the row under the health bar.
            Centered(text, topLeft.y + pad + 2 * k + (boss != null ? 4 * k : 0), 8 * k, storm || warn ? UiText.Warning : UiText.Primary);
            DrawWavePips(topLeft, topRight, pad, k);
        }

        GUIStyle cardStyle;
        Vector2 lastMouse;

        /// <summary>
        /// Three cards over a dimmed stage. On desktop the card under the mouse (or picked with the keys) glows
        /// as a whole: halo, mint border, lighter fill and a small lift. Phones have no hover, so no card is lit there.
        /// Placeholder look until the real UI pass.
        /// </summary>
        void DrawPick(int k, bool touchUi)
        {
            FillRect(new Rect(0, 0, Screen.width, Screen.height), WithAlpha(Palette.Ink, UiText.DimAlpha));
            float cy = Screen.height * 0.5f;
            string pickTitle = run.IsRichPick
                ? $"HARD ROAD REWARD: PICK {picksLeft}"
                : $"{(run.IsBossStage ? "WORLD " + run.World : "STAGE " + run.World + "-" + run.StageInWorld)} CLEAR  ·  PICK ONE";
            Centered(pickTitle, cy - 68 * k, 12 * k, UiText.Primary);

            if (cardStyle == null) cardStyle = new GUIStyle(textStyle) { wordWrap = true, fontStyle = FontStyle.Normal, alignment = TextAnchor.UpperLeft };
            cardStyle.fontSize = 8 * k;

            // Four cards still fit the 480 px reference width: shrink the gap, then the card.
            int cardCount = Mathf.Max(1, choices.Count);
            float gap = (cardCount > 3 ? 6 : 10) * k;
            float w = Mathf.Min(120 * k, Mathf.Floor(((T.referenceResolution.x - 12) * k - (cardCount - 1) * gap) / cardCount));
            float h = 84 * k;
            float x0 = (Screen.width - (choices.Count * w + (choices.Count - 1) * gap)) * 0.5f;
            float top = cy - 44 * k;
            bool canHover = !Application.isMobilePlatform;

            // Hit-test against the resting card positions, so the lift never makes the hover flicker.
            // Only a moving mouse takes the highlight, so a resting cursor does not fight the arrow keys.
            Vector2 mouse = Event.current.mousePosition;
            bool mouseMoved = (mouse - lastMouse).sqrMagnitude > 0.5f;
            lastMouse = mouse;
            for (int i = 0; i < choices.Count; i++)
            {
                cardRects[i] = new Rect(x0 + i * (w + gap), top, w, h);
                if (canHover && mouseMoved && cardRects[i].Contains(mouse)) selected = i;
            }

            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f);
            for (int i = 0; i < choices.Count; i++)
            {
                bool lit = canHover && i == selected;
                var r = cardRects[i];
                if (lit)
                {
                    r.y -= 2 * k;
                    for (int g = 4; g >= 1; g--) // soft halo around the whole card, outermost first
                        FillRect(Grow(r, g * k), WithAlpha(Palette.Mint, 0.12f * pulse * (5 - g) / 4f));
                }
                int border = lit ? 2 * k : k;
                bool rare = choices[i].Rarity == Rarity.Rare;
                FillRect(r, lit ? Palette.Mint : rare ? Palette.Lemon : Palette.Lilac);
                var inner = Grow(r, -border);
                FillRect(inner, lit ? UiText.CardFillHover : UiText.CardFill);

                var u = choices[i];
                if (rare) Label("RARE", inner.xMax - 28 * k, inner.y + 2 * k, UiText.Warning, TextAnchor.UpperLeft, 26 * k);
                var iconBox = new Rect(inner.x + 5 * k, inner.y + 5 * k, 22 * k, 22 * k);
                FillRect(iconBox, Palette.Ink);
                if (lit) FillRect(Grow(iconBox, -k), WithAlpha(Palette.Mint, 0.15f));
                int iconPx = PlaceholderArt.UpgradeIconSize;
                GUI.DrawTexture(new Rect(iconBox.x + 2 * k, iconBox.y + 2 * k, iconPx * k, iconPx * k), PlaceholderArt.I.UpgradeIcon(u.Name));

                int n = run.TimesTaken(u);
                string title = u.Max > 1 && n > 0 ? $"{u.Name} {n + 1}" : u.Name;
                Label(title, iconBox.xMax + 5 * k, iconBox.y + 6 * k, lit ? UiText.Accent : UiText.Primary, TextAnchor.UpperLeft, inner.xMax - iconBox.xMax - 8 * k);
                SetTextColor(cardStyle, lit ? UiText.Primary : UiText.Secondary);
                GUI.Label(new Rect(inner.x + 6 * k, iconBox.yMax + 4 * k, inner.width - 12 * k, inner.yMax - iconBox.yMax - 6 * k), u.Text, cardStyle);
                if (!touchUi) Label($"{i + 1}", inner.xMax - 10 * k, inner.yMax - 14 * k, UiText.Secondary, TextAnchor.UpperLeft, 10 * k);
            }

            Centered($"HEARTS {run.Hearts}/{run.MaxHearts}    NEXT: {NextStageLabel()}", top + h + 10 * k, 8 * k, UiText.Secondary);
            Centered(touchUi ? "Tap a card" : "Left/right and Enter, 1-3, or click a card", top + h + 22 * k, 8 * k, UiText.Secondary);
        }

        /// <summary>A dark band behind banner text, so it reads over stars, the moon and bubbles.</summary>
        void Plate(float y, float height, int k)
        {
            float w = Mathf.Min(Screen.width, 300 * k);
            FillRect(new Rect((Screen.width - w) * 0.5f, y, w, height), WithAlpha(Palette.Ink, UiText.PlateAlpha));
        }

        static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + 2 * by, r.height + 2 * by);

        static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        /// <summary>Same colour in every state, so IMGUI never recolours just the label under the mouse.</summary>
        static void SetTextColor(GUIStyle style, Color c)
        {
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = c;
            style.onNormal.textColor = style.onHover.textColor = style.onActive.textColor = style.onFocused.textColor = c;
        }

        void FillRect(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, whiteTex);
            GUI.color = Color.white;
        }

        static float EaseOutBounce(float t)
        {
            const float n = 7.5625f, d = 2.75f;
            if (t < 1f / d) return n * t * t;
            if (t < 2f / d) { t -= 1.5f / d; return n * t * t + 0.75f; }
            if (t < 2.5f / d) { t -= 2.25f / d; return n * t * t + 0.9375f; }
            t -= 2.625f / d;
            return n * t * t + 0.984375f;
        }

        Vector2 WorldToGui(Vector2 world)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            return new Vector2(s.x, Screen.height - s.y);
        }

        void Label(string text, float x, float y, Color color, TextAnchor anchor, float width)
        {
            textStyle.alignment = anchor;
            var r = new Rect(x, y, width, textStyle.fontSize * 2f);
            SetTextColor(textStyle, Palette.Ink);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, textStyle);
            SetTextColor(textStyle, color);
            GUI.Label(r, text, textStyle);
        }

        void Centered(string text, float y, int size, Color color)
        {
            int old = textStyle.fontSize;
            textStyle.fontSize = size;
            Label(text, 0f, y, color, TextAnchor.UpperCenter, Screen.width);
            textStyle.fontSize = old;
        }

        void DrawHitboxes(int k)
        {
            DrawStageHitboxes();
            DrawBossHitboxes();
            spikes?.ForEachRaisedHurtBox(DrawSpikeHurtBox);
            Flames?.ForEachHurtBox(DrawFlameHurtBox);
            DrawWorldRect(wick.Hitbox, Palette.Mint);
            foreach (var b in bubbles)
            {
                float r = b.Radius;
                DrawWorldRect(new Rect(b.Position.x - r, b.Position.y - r, r * 2f, r * 2f), Palette.Cream);
            }
            DrawRollerHitboxes();
        }

        void DrawWorldRect(Rect r, Color c)
        {
            Vector2 a = WorldToGui(new Vector2(r.xMin, r.yMax));
            Vector2 b = WorldToGui(new Vector2(r.xMax, r.yMin));
            GUI.color = c;
            GUI.DrawTexture(new Rect(a.x, a.y, b.x - a.x, 1), whiteTex);
            GUI.DrawTexture(new Rect(a.x, b.y, b.x - a.x, 1), whiteTex);
            GUI.DrawTexture(new Rect(a.x, a.y, 1, b.y - a.y), whiteTex);
            GUI.DrawTexture(new Rect(b.x, a.y, 1, b.y - a.y), whiteTex);
            GUI.color = Color.white;
        }
    }
}
