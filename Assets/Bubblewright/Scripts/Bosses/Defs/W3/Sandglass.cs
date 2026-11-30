using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 3: a brass hourglass engine that hangs over the dunes and is the stage clock (design spec, World 3). Only the
    /// valve in its neck hurts it.
    /// Phase 1, Pour (8): it hangs by two counterweight chains and pours a continuous sand waterfall into a dune in the
    /// middle of the floor while four turrets fire a slow spiral. Cutting one chain drops that counterweight and swings
    /// the hourglass like a heavy pendulum toward the remaining chain, sweeping its sand pour while the winch strains to
    /// haul it back. Cut both chains within 3 s (1.5 s on the hard road) and it flips: the neck valve opens for 5 s, the
    /// dune drains back upward and the storm clock gains 20 s.
    /// Phase 2, Spin (8): free of the chains it ratchets between upright and flat while drifting, locking flat for a clear
    /// window with its brass shutters swung wide open around the glowing core, and visibly dropping telegraphed sand blocks
    /// every quarter turn that crumble after 5 s.
    /// Phase 3, Scarab (10): the glass shatters and the core bursts out as an articulated 6-legged brass scarab that
    /// skitters unpredictably in both directions, feints, hops on the floor, pounces diagonally between ceiling and floor,
    /// dashes wall-to-wall, drops glass shards from the ceiling and cracks every platform it touches. Its core is open on
    /// BOTH the floor and the ceiling (and during hops/pounce recovery).
    /// </summary>
    [Preserve]
    public sealed class Sandglass : BossDef
    {
        public const string ArenaName = "w3_sandglass_hall";
        public const int UprightPose = 0, FlippedPose = 1, ScarabPose = 2;

        /// <summary>Half the hourglass's width and height in units (25% smaller than original 2.6 x 4.05).</summary>
        public const float HalfW = 1.95f, HalfH = 3.04f;
        /// <summary>Where it hangs: its centre when the fight starts and during phase 1 (generous headroom over the dune).</summary>
        public static readonly Vector2 Hang = new Vector2(0f, 9.2f);
        /// <summary>The cuttable outer chain shackles sit directly above the left/right platforms (x = ±9.5..±14.2) at ChainY.</summary>
        public const float ChainY = 12.0f, ChainH = 0.65f, ChainStart = 9.5f, ChainEnd = 14.2f, PulleyX = 14.2f;
        /// <summary>The valve in the neck, in units from the centre (upright vs flat-locked).</summary>
        const float ValveHalfW = 0.8f, ValveHalfH = 0.45f;
        const float ValveFlatHalfW = 1.05f, ValveFlatHalfH = 0.6f;
        /// <summary>The spout: the open column under the neck, matching ValveHalfW so shots aimed at the valve never clip the bulb.</summary>
        const float SpoutHalf = ValveHalfW;

        public override int World => 3;
        public override string Name => "The Sandglass";
        public override Vector2 Size => new Vector2(HalfW * 2f, HalfH * 2f);
        public override string ArenaId => ArenaName;
        public override Vector2? StartSpot => Hang;
        public override bool ContactFromParts => true;

        /// <summary>The valve while it hangs: Wick shoots up the spout from the floor (the dune stops under it).</summary>
        public override IReadOnlyList<Vector2> CoreSpots => new[] { Hang };

        public override PlaceholderArt.BossSprites Sprites(Theme theme) => SandglassArt.For(theme);

        protected override BossPhase[] BuildPhases(bool hard) => new BossPhase[]
        {
            new Pour { name = "Pour", hp = 3 },
            new Spin { name = "Spin", hp = 8 },
            new Scarab { name = "Scarab", hp = 10 },
        };

        public override void BuildParts(Boss boss, bool hard)
        {
            SetGlass(boss, false);
            AddChains(boss);
            boss.Visual = new SandglassRig(boss);
        }

        /// <summary>It is lowered from the top on a rod.</summary>
        public override Vector2? EntrancePosition(Boss boss, float k) => Vector2.Lerp(Hang + Vector2.up * 9f, Hang, k);

        static Tuning T => Tuning.I;
        static SandglassRig Rig(Boss boss) => boss.Visual as SandglassRig;

        // ------------------------------------------------------------------ parts

        /// <summary>
        /// The glass's parts, upright or lying flat. The valve is always first, so a harpoon that touches it and the glass
        /// next to it counts as the valve, and it keeps its Open state. Closed, the valve is armour. Upright, the lower
        /// bulb is two walls with the spout between them, so the harpoon reaches the valve straight up the spout.
        /// </summary>
        public static void SetGlass(Boss boss, bool flat, bool openBottom = false)
        {
            var valve = boss.Part("valve") ?? new BossPart { Name = "valve", IsCore = true };
            foreach (var old in new List<BossPart>(boss.Parts)) boss.RemovePart(old);
            if (flat)
            {
                valve.Local = new Rect(-ValveFlatHalfW, -ValveFlatHalfH, ValveFlatHalfW * 2f, ValveFlatHalfH * 2f);
                boss.AddPart(valve);
                // Lying on its side the bulbs are left and right of the neck: nothing is under the valve.
                boss.AddPart(new BossPart { Name = "bulb left", Local = new Rect(-HalfH, -HalfW, HalfH - ValveFlatHalfW, HalfW * 2f) });
                boss.AddPart(new BossPart { Name = "bulb right", Local = new Rect(ValveFlatHalfW, -HalfW, HalfH - ValveFlatHalfW, HalfW * 2f) });
                return;
            }
            if (openBottom)
            {
                // Phase 1 chain-cut stun: the entire lower half opens up so shots anywhere into the exposed bottom hit the core.
                float innerW = HalfW - 0.2f;
                valve.Local = new Rect(-innerW, -HalfH + 0.1f, innerW * 2f, HalfH + ValveHalfH - 0.1f);
                boss.AddPart(valve);
                boss.AddPart(new BossPart { Name = "upper", Local = new Rect(-HalfW, ValveHalfH, HalfW * 2f, HalfH - ValveHalfH) });
                return;
            }
            valve.Local = new Rect(-ValveHalfW, -ValveHalfH, ValveHalfW * 2f, ValveHalfH * 2f);
            boss.AddPart(valve);
            boss.AddPart(new BossPart { Name = "upper", Local = new Rect(-HalfW, ValveHalfH, HalfW * 2f, HalfH - ValveHalfH) });
            boss.AddPart(new BossPart { Name = "belt left", Local = new Rect(-HalfW, -0.6f, HalfW - ValveHalfW, 0.6f + ValveHalfH) });
            boss.AddPart(new BossPart { Name = "belt right", Local = new Rect(ValveHalfW, -0.6f, HalfW - ValveHalfW, 0.6f + ValveHalfH) });
            boss.AddPart(new BossPart { Name = "lower left", Local = new Rect(-HalfW, -HalfH, HalfW - SpoutHalf, HalfH - 0.6f) });
            boss.AddPart(new BossPart { Name = "lower right", Local = new Rect(SpoutHalf, -HalfH, HalfW - SpoutHalf, HalfH - 0.6f) });
        }

        /// <summary>The two outer chain shackles above the side platforms/ladders: 1 HP each, harmless by touch.</summary>
        static void AddChains(Boss boss)
        {
            float y = ChainY - Hang.y - ChainH * 0.5f;
            float w = ChainEnd - ChainStart;
            foreach (var (name, x) in new[] { ("chain left", -ChainEnd), ("chain right", ChainStart) })
            {
                if (boss.Part(name) != null) continue;
                var part = BossPart.WithHealth(name, new Rect(x, y, w, ChainH), 1);
                part.Open = true;
                part.Harmless = true;
                boss.AddPart(part);
            }
        }

        static void SyncChainPartOffsets(Boss boss, Vector2 offsetFromHang)
        {
            // Keep the cuttable shackles anchored in world space near the pulleys even while the hourglass swings.
            float y = ChainY - boss.Centre.y - ChainH * 0.5f;
            float w = ChainEnd - ChainStart;
            var left = boss.Part("chain left");
            if (left != null) left.Local = new Rect(-ChainEnd - boss.Centre.x, y, w, ChainH);
            var right = boss.Part("chain right");
            if (right != null) right.Local = new Rect(ChainStart - boss.Centre.x, y, w, ChainH);
        }

        static void CloseValve(Boss boss, bool announce = true)
        {
            var valve = boss.Part("valve");
            if (valve == null) return;
            bool was = valve.Open;
            valve.Open = false;
            if (announce && was)
            {
                boss.PopVisual(new Vector2(1.04f, 0.96f), 0.12f);
                boss.EmitCue(BossCue.CoreShut, valve.World(boss).center);
            }
        }

        static void OpenValve(Boss boss)
        {
            var valve = boss.Part("valve");
            if (valve == null || valve.Open) return;
            valve.Open = true;
            boss.PopVisual(new Vector2(1.06f, 0.94f), 0.16f);
            boss.EmitCue(BossCue.CoreOpen, valve.World(boss).center);
        }

        // ------------------------------------------------------------------ the spiral

        /// <summary>
        /// The turrets' (and later the jets') spiral: an edge glow, then glassVolleyWaves rings of arms, each turned a little
        /// further, then a rest. Slow enough to walk through. The owner says where the arms start and whether it may fire.
        /// </summary>
        sealed class SpiralGun
        {
            float timer = 1.2f;
            bool busy;

            public void Reset(float firstIn) { timer = firstIn; busy = false; }

            public void Tick(Boss boss, float k, System.Func<float> startAngle, System.Func<bool> mayFire)
            {
                if (busy) return;
                timer -= k;
                if (timer > 0f || boss.Stage == null) return;
                busy = true;
                var glow = new Rect(boss.Centre.x - HalfW, boss.Centre.y - HalfH, HalfW * 2f, HalfH * 2f);
                boss.Stage.Telegraph(TellKind.EdgeGlow, glow, T.glassVolleyTell, () =>
                {
                    busy = false;
                    timer = T.glassVolleyWaves * T.glassVolleyGap + T.glassVolleyRest;
                    if (!mayFire()) return;
                    Fire(boss, startAngle());
                });
            }

            static void Fire(Boss boss, float angle)
            {
                int arms = boss.Hard ? T.glassSpiralArmsHard : T.glassSpiralArms;
                var shots = new List<Launch>();
                for (int w = 0; w < T.glassVolleyWaves; w++)
                {
                    var ring = Patterns.Spiral(boss.Centre, arms, angle + w * T.glassVolleyStep, T.glassSpiralSpeed);
                    for (int i = 0; i < ring.Length; i++) ring[i].delay = w * T.glassVolleyGap;
                    shots.AddRange(ring);
                }
                boss.Stage.Fire(shots.ToArray());
                boss.Stage.Puff(boss.Centre);
                Rig(boss)?.TriggerTurretFlash();
            }
        }

        // ------------------------------------------------------------------ phase 1: pour

        /// <summary>
        /// Three escalating beats (3 HP total, 1/3 HP per beat):
        /// - Beat 0: climb either side platform and cut its outer chain shackle → valve opens (5 s), run to center &amp; hit once.
        /// - Beat 1: climb the opposite platform and cut the second chain → valve opens (5 s), run to center &amp; hit once.
        /// - Beat 2: cut BOTH platform chains within glassChainWindow (6 s; 4.5 s hard) — cutting the first swings the
        ///   hourglass like a pendulum; cutting the second flips it upside-down and opens the valve for the final hit.
        /// </summary>
        public sealed class Pour : BossPhase
        {
            enum State { Hang, Stunned }

            State state = State.Hang;
            int step;         // 0 = cut either chain, 1 = cut opposite chain, 2 = cut both within window
            int firstSide;    // -1 = left cut in beat 0, +1 = right cut in beat 0
            int pendingSide;  // side cut to trigger current stun on beat 0
            bool dangling;    // true during beat 0/1 single-chain stun: stays tilted on one chain & spills sand faster
            int dangleSide;   // +1 dangling right (left cut), -1 dangling left (right cut)
            float clock, stunLeft, duneTimer, leftCutAt = -1f, rightCutAt = -1f, angle;
            float swingBlend; // -1 swung left (right cut), 0 centred, +1 swung right (left cut)
            float swingVel;
            readonly SpiralGun gun = new SpiralGun();
            readonly List<Vector2Int> dune = new List<Vector2Int>();

            /// <summary>True while it lies flipped or dangling open with the valve exposed.</summary>
            public bool Flipped => state == State.Stunned;
            /// <summary>True while dangling from one chain with its valve open (beats 0 and 1).</summary>
            public bool Dangling => state == State.Stunned && dangling;
            public int Flips { get; private set; }
            /// <summary>Current beat of the 3-step puzzle (0 = first chain, 1 = second chain, 2 = both chains).</summary>
            public int Step => step;
            /// <summary>How many rows of the dune stand now.</summary>
            public int DuneRows { get; private set; }
            /// <summary>Non-zero while hanging from a single chain (+1 swung right, -1 swung left).</summary>
            public int SwingSide => dangling ? dangleSide
                : leftCutAt >= 0f && rightCutAt < 0f ? 1
                : rightCutAt >= 0f && leftCutAt < 0f ? -1 : 0;

            float Window(Boss boss) => boss.Hard ? T.glassChainWindowHard : T.glassChainWindow;

            public override void Enter(Boss boss)
            {
                state = State.Hang;
                step = 0;
                firstSide = 0;
                pendingSide = 0;
                dangling = false;
                dangleSide = 0;
                clock = 0f;
                leftCutAt = rightCutAt = -1f;
                swingBlend = 0f;
                swingVel = 0f;
                duneTimer = T.glassDuneGrowTime * 0.5f;
                gun.Reset(1.4f);
                boss.Hidden = false;
                boss.Flip = false;
                boss.Pose = UprightPose;
                boss.CoreHits = 0;
                SetGlass(boss, false);
                AddChains(boss);
                ApplyStepChainLocks(boss);
                CloseValve(boss, false);
                SyncRig(boss);
            }

            void ApplyStepChainLocks(Boss boss)
            {
                var left = boss.Part("chain left");
                var right = boss.Part("chain right");
                if (left != null) left.Open = step != 1 || firstSide > 0;   // locked in beat 1 if left was cut first
                if (right != null) right.Open = step != 1 || firstSide < 0; // locked in beat 1 if right was cut first
            }

            void StepPendulum(Boss boss, float dt, float targetSwing)
            {
                float springK = targetSwing != 0f ? 28f : 18f;
                float damping = 6.2f;
                swingVel += ((targetSwing - swingBlend) * springK - swingVel * damping) * dt;
                swingBlend += swingVel * dt;

                float swingX = swingBlend * T.glassSwingShift;
                float swingDip = -Mathf.Abs(swingBlend) * 0.4f;
                float idleBob = Mathf.Sin(clock * 1.6f) * 0.1f;
                boss.SetPosition(Hang.x + swingX, Hang.y + swingDip + idleBob);
                boss.Tilt = swingBlend * T.glassSwingAngle + Mathf.Sin(clock * (targetSwing != 0f ? 5.5f : 1.1f)) * (targetSwing != 0f ? 4.5f : 1.2f);
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                clock += dt;

                if (state == State.Stunned)
                {
                    if (dangling)
                    {
                        // Still dangles on the remaining chain and spills sand faster!
                        StepPendulum(boss, dt, dangleSide);
                        GrowDune(boss, dt * 1.85f, stage);
                    }
                    else
                    {
                        // Full flip (beat 2): returns smoothly to centre upside-down
                        swingBlend = Mathf.MoveTowards(swingBlend, 0f, dt * 5f);
                        boss.SetPosition(Hang.x + swingBlend * T.glassSwingShift, Hang.y + Mathf.Sin(clock * 1.6f) * 0.1f);
                        boss.Tilt = Mathf.Sin(clock * 14f) * 1.5f * Mathf.Clamp01(stunLeft);
                    }
                    stunLeft -= dt;
                    SyncRig(boss);

                    // On beats 0 and 1, landing 1 core hit (1/3 of Phase 1 HP) advances to the next beat and closes the valve!
                    if (step < 2 && boss.CoreHits >= 1)
                    {
                        if (step == 0) firstSide = pendingSide;
                        step++;
                        Recover(boss);
                        return;
                    }
                    if (stunLeft <= 0f) Recover(boss);
                    return;
                }

                CheckChains(boss);
                if (state == State.Stunned) { SyncRig(boss); return; }

                StepPendulum(boss, dt, SwingSide);
                SyncChainPartOffsets(boss, boss.Centre - Hang);

                // Spills sand faster whenever dangling from a single chain!
                GrowDune(boss, dt * (SwingSide != 0 ? 1.85f : 1f), stage);
                float k = dt * speedScale * boss.HardRateScale;
                gun.Tick(boss, k, () => angle, () => state == State.Hang);
                angle += dt * 20f;
                SyncRig(boss);
            }

            void SyncRig(Boss boss)
            {
                var rig = Rig(boss);
                if (rig == null) return;
                float win = Window(boss);
                float leftT = leftCutAt >= 0f ? Mathf.Clamp01((clock - leftCutAt) / win) : 0f;
                float rightT = rightCutAt >= 0f ? Mathf.Clamp01((clock - rightCutAt) / win) : 0f;
                bool fullFlipped = state == State.Stunned && !dangling;
                bool leftIntact = !fullFlipped && (dangling ? dangleSide < 0 : leftCutAt < 0f);
                bool rightIntact = !fullFlipped && (dangling ? dangleSide > 0 : rightCutAt < 0f);
                bool leftOpen = !dangling && (boss.Part("chain left")?.Open ?? false);
                bool rightOpen = !dangling && (boss.Part("chain right")?.Open ?? false);
                float pourRate = SwingSide != 0 ? 1.85f : 1f;
                rig.SetPhase1State(fullFlipped, SwingSide != 0, DuneRows, T.glassDuneRows,
                    leftIntact, rightIntact, leftOpen, rightOpen, leftT, rightT, pourRate);
            }

            /// <summary>Beat 0: either chain opens the valve. Beat 1: the opposite chain opens it. Beat 2: both within window.</summary>
            void CheckChains(Boss boss)
            {
                var left = boss.Part("chain left");
                var right = boss.Part("chain right");
                if (left == null || right == null) return;

                if (step < 2)
                {
                    if (left.Broken)
                    {
                        if (step == 0) pendingSide = -1;
                        swingVel += 2.2f;
                        Flip(boss, fullFlip: false, cutSide: -1);
                        return;
                    }
                    if (right.Broken)
                    {
                        if (step == 0) pendingSide = 1;
                        swingVel -= 2.2f;
                        Flip(boss, fullFlip: false, cutSide: 1);
                        return;
                    }
                    return;
                }

                // Beat 2: both chains must be cut within Window(boss) (6 s calm, 4.5 s hard)
                if (left.Broken && leftCutAt < 0f)
                {
                    leftCutAt = clock;
                    swingVel += 2.2f;
                    boss.PopVisual(new Vector2(1.06f, 0.94f), 0.14f);
                    boss.EmitCue(BossCue.CoreShut, left.World(boss).center);
                }
                if (right.Broken && rightCutAt < 0f)
                {
                    rightCutAt = clock;
                    swingVel -= 2.2f;
                    boss.PopVisual(new Vector2(1.06f, 0.94f), 0.14f);
                    boss.EmitCue(BossCue.CoreShut, right.World(boss).center);
                }

                if (left.Broken && right.Broken)
                {
                    if (Mathf.Abs(leftCutAt - rightCutAt) <= Window(boss) + 1e-4f) { Flip(boss, fullFlip: true, cutSide: 0); return; }
                    TieUp(boss, leftCutAt < rightCutAt ? left : right, leftCutAt < rightCutAt ? "chain left" : "chain right");
                    return;
                }
                BossPart lone = left.Broken ? left : right.Broken ? right : null;
                if (lone == null) return;
                float since = clock - (left.Broken ? leftCutAt : rightCutAt);
                if (since > Window(boss)) TieUp(boss, lone, left.Broken ? "chain left" : "chain right");
            }

            void TieUp(Boss boss, BossPart chain, string name)
            {
                chain.Hp = chain.MaxHp;
                chain.Open = true;
                if (name == "chain left") leftCutAt = -1f; else rightCutAt = -1f;
                boss.PopVisual(new Vector2(0.95f, 1.06f), 0.14f);
                boss.EmitCue(BossCue.CoreShut, chain.World(boss).center);
            }

            void Flip(Boss boss, bool fullFlip, int cutSide)
            {
                state = State.Stunned;
                dangling = !fullFlip;
                dangleSide = fullFlip ? 0 : -cutSide; // cutting left (-1) dangles right (+1)
                stunLeft = T.glassFlipStun;
                Flips++;
                leftCutAt = rightCutAt = -1f;
                if (fullFlip) swingVel = 0f;
                boss.Stage.AddTime(fullFlip ? T.glassFlipBonus : T.glassFlipBonus * 0.5f);
                boss.Pose = fullFlip ? FlippedPose : UprightPose;
                boss.CoreHits = 0;
                SetGlass(boss, false, openBottom: true);
                OpenValve(boss);
                boss.PopVisual(new Vector2(0.9f, 1.12f), 0.3f);
                boss.Stage.Impact(boss.Centre, fullFlip ? 1f : 0.75f);
                if (fullFlip) PourBack(boss);
            }

            void Recover(Boss boss)
            {
                state = State.Hang;
                dangling = false;
                dangleSide = 0;
                boss.Pose = UprightPose;
                boss.CoreHits = 0;
                SetGlass(boss, false, openBottom: false);
                CloseValve(boss);
                AddChains(boss);
                ApplyStepChainLocks(boss);
                duneTimer = T.glassDuneGrowTime * 0.5f;
                gun.Reset(1.2f);
                boss.PopVisual(new Vector2(1.08f, 0.93f), 0.2f);
                SyncRig(boss);
            }

            public override void Exit(Boss boss) => PourBack(boss);
            public override void OnBreak(Boss boss) => PourBack(boss);

            // ---- the dune

            static int DuneFirst(int row) => StageMap.Cols / 2 - 3 + row;
            static int DuneLast(int row) => StageMap.Cols / 2 + 2 - row;

            /// <summary>Another row of sand every glassDuneGrowTime, narrower than the one under it; a row waits while Wick stands in it.</summary>
            void GrowDune(Boss boss, float dt, IBossStage stage)
            {
                if (DuneRows >= T.glassDuneRows) return;
                duneTimer -= dt;
                if (duneTimer > 0f) return;
                bool blocked = false;
                for (int c = DuneFirst(DuneRows); c <= DuneLast(DuneRows); c++)
                {
                    var cell = new Vector2Int(c, DuneRows);
                    if (dune.Contains(cell)) continue;
                    if (stage.Arena.AddTempTile(c, DuneRows, TileKind.Solid, Surface.Sand, 9999f)) dune.Add(cell);
                    else blocked = true;
                }
                if (blocked) { duneTimer = 0.25f; return; }
                DuneRows++;
                duneTimer = T.glassDuneGrowTime;
                boss.EmitCue(BossCue.CurtainDrop, new Vector2(0f, DuneRows));
            }

            /// <summary>The dune pours back in: its tiles blink and are gone.</summary>
            void PourBack(Boss boss)
            {
                var arena = boss.Stage?.Arena;
                if (arena != null)
                    foreach (var cell in dune) arena.CrumbleTile(cell.x, cell.y, T.glassDuneDrain);
                dune.Clear();
                DuneRows = 0;
            }
        }

        // ------------------------------------------------------------------ phase 2: spin

        /// <summary>
        /// Ratchets between upright and flat while drifting. When it hits horizontal (90° / 270°) it locks flat for
        /// glassFlatPause seconds with brass shutters swung wide open around the glowing core, and every quarter turn
        /// it telegraphs and visibly drops a sand block that sticks and crumbles after 5 s.
        /// </summary>
        public sealed class Spin : BossPhase
        {
            enum SpinState { Turning, FlatPause }

            SpinState state;
            float driftClock, turnElapsed, pauseLeft;
            float startAngle, targetAngle, angle;
            int quarter;
            readonly SpiralGun gun = new SpiralGun();

            /// <summary>Degrees turned since the phase began; 0 and 180 are upright, 90 and 270 lie flat.</summary>
            public float Angle => angle;
            /// <summary>True while ratcheted flat with shutters wide open.</summary>
            public bool FlatLocked => state == SpinState.FlatPause;

            float QuarterTime => Mathf.Max(0.25f, T.glassSpinPeriod * 0.25f);
            float PauseTime(Boss boss) => boss.Hard ? T.glassFlatPauseHard : T.glassFlatPause;

            public override void Enter(Boss boss)
            {
                state = SpinState.Turning;
                driftClock = 0f;
                turnElapsed = 0f;
                pauseLeft = 0f;
                startAngle = 0f;
                targetAngle = 90f;
                angle = 0f;
                quarter = 0;
                gun.Reset(1.6f);
                boss.Hidden = false;
                boss.Flip = false;
                boss.Pose = UprightPose;
                boss.CoreHits = 0;
                SetGlass(boss, false);
                CloseValve(boss, false);
                Rig(boss)?.SetPhase2State(false, 0f);
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                float move = dt * speedScale * boss.HardSpeedScale;

                // Drift gently across the arena — slows down while locked flat so Wick can reliably punish the open core!
                float driftScale = state == SpinState.FlatPause ? 0.35f : 1f;
                driftClock += move * driftScale;
                float drift = driftClock / Mathf.Max(1f, T.glassDriftPeriod) * Mathf.PI * 2f;
                boss.SetPosition(
                    Hang.x + Mathf.Sin(drift) * T.glassDriftX,
                    T.glassDriftY + Mathf.Sin(driftClock * 1.3f) * T.glassDriftBob);

                if (state == SpinState.FlatPause)
                {
                    pauseLeft -= dt * speedScale;
                    boss.Tilt = angle;
                    float warn = pauseLeft < 0.45f ? 1f - Mathf.Clamp01(pauseLeft / 0.45f) : 0f;
                    Rig(boss)?.SetPhase2State(true, warn);
                    if (pauseLeft <= 0f)
                    {
                        state = SpinState.Turning;
                        startAngle = angle;
                        targetAngle = angle + 90f;
                        turnElapsed = 0f;
                        CloseValve(boss);
                        SetGlass(boss, false);
                    }
                }
                else
                {
                    turnElapsed += move;
                    float t = Mathf.Clamp01(turnElapsed / QuarterTime);
                    // Smooth ratchet ease-in-out so it accelerates and clicks cleanly into each 90° stop
                    float eased = t * t * (3f - 2f * t);
                    angle = Mathf.Lerp(startAngle, targetAngle, eased);
                    boss.Tilt = angle;
                    Rig(boss)?.SetPhase2State(false, 0f);

                    if (t >= 1f)
                    {
                        angle = targetAngle;
                        quarter++;
                        ScheduleBlockDrop(boss);
                        bool landedFlat = (quarter % 2) == 1;
                        if (landedFlat)
                        {
                            state = SpinState.FlatPause;
                            pauseLeft = PauseTime(boss);
                            SetGlass(boss, true);
                            OpenValve(boss);
                            Rig(boss)?.SetPhase2State(true, 0f);
                        }
                        else
                        {
                            startAngle = angle;
                            targetAngle = angle + 90f;
                            turnElapsed = 0f;
                            boss.PopVisual(new Vector2(0.95f, 1.05f), 0.1f);
                        }
                    }
                }

                gun.Tick(boss, dt * speedScale * boss.HardRateScale, () => angle + 90f, () => true);
            }

            /// <summary>
            /// Telegraphs a landing shadow on the floor/platform, visibly drops a falling sand block from the boss,
            /// and solidifies temporary sand tiles when it lands.
            /// </summary>
            static void ScheduleBlockDrop(Boss boss)
            {
                var stage = boss.Stage;
                if (stage == null || stage.Map == null) return;
                int width = Mathf.Max(1, T.glassBlockWidth);
                int first = Mathf.Clamp(StageMap.Col(boss.Centre.x) - (width - 1) / 2, 0, StageMap.Cols - width);
                int landRow = -1;
                for (int i = 0; i < width; i++)
                {
                    int r = LandingRow(stage.Map, first + i, boss.Centre.y);
                    if (r > landRow) landRow = r;
                }
                if (landRow < 0) return;

                float worldX0 = first - T.HalfWidth;
                var shadowRect = new Rect(worldX0, landRow, width, 1f);
                Vector2 fromPos = boss.Centre + Vector2.down * 1.2f;
                Vector2 toPos = shadowRect.center;
                float lead = stage.Telegraph(TellKind.RedShadow, shadowRect, T.glassBlockTell, () =>
                {
                    if (boss.Stage == null || boss.Stage.Map == null) return;
                    bool placedAny = false;
                    for (int i = 0; i < width; i++)
                    {
                        int c = Mathf.Clamp(first + i, 0, StageMap.Cols - 1);
                        int r = LandingRow(boss.Stage.Map, c, boss.Centre.y);
                        if (r >= 0 && boss.Stage.Arena.AddTempTile(c, r, TileKind.Solid, Surface.Sand, T.glassBlockLife))
                            placedAny = true;
                    }
                    if (placedAny)
                    {
                        boss.Stage.Puff(toPos);
                        boss.EmitCue(BossCue.CurtainDrop, toPos);
                    }
                });
                Rig(boss)?.SpawnFallingBlock(fromPos, toPos, lead, width);
            }

            /// <summary>The row a block dropped from fromY lands in: on the first tile under it, or the floor.</summary>
            static int LandingRow(StageMap map, int c, float fromY)
            {
                int r = Mathf.Clamp(Mathf.FloorToInt(fromY), 0, map.Rows - 1);
                while (r > 0 && map.Get(c, r - 1).kind == TileKind.Empty) r--;
                return map.Get(c, r).kind == TileKind.Empty ? r : -1;
            }

            public override void Exit(Boss boss)
            {
                boss.Tilt = 0f;
                boss.Flip = false;
            }
        }

        // ------------------------------------------------------------------ phase 3: scarab

        /// <summary>The edge of the room the scarab is currently clinging to.</summary>
        public enum ScarabSurface { Floor, RightWall, Ceiling, LeftWall }

        /// <summary>
        /// The glass shatters and the core bursts out as an articulated 6-legged brass scarab that moves
        /// unpredictably in multiple directions (bidirectional skitters, feint reversals, floor hops, diagonal
        /// ceiling/floor pounces, and wall-to-wall dashes) and is vulnerable on BOTH the floor and the ceiling.
        /// </summary>
        public sealed class Scarab : BossPhase
        {
            enum State { Rest, Skitter, TurnTell, PounceTell, Pounce, DashTell, WallDash, HopTell, Hop, Recover }

            const float HalfLong = 0.95f, HalfShort = 0.55f;

            State state;
            int dir = 1; // +1 clockwise around perimeter, -1 counter-clockwise
            float s, skitterBudget, restLeft, shardTimer, hopTime, hopDur;
            Vector2 moveFrom, moveTo;
            float moveElapsed, moveDur;
            ScarabSurface landingSurface;
            bool told, shardsLive, shardTold;
            int lastSpecial = -1;
            readonly HashSet<int> cracked = new HashSet<int>();

            public ScarabSurface Surface { get; private set; }
            /// <summary>Current travel direction around the perimeter (+1 CW, -1 CCW).</summary>
            public int TravelDir => dir;
            /// <summary>Completed special moves or skitter segments.</summary>
            public int MovesCompleted { get; private set; }
            /// <summary>Diagonal pounces launched across the arena.</summary>
            public int Pounces { get; private set; }
            /// <summary>Mid-air wall-to-wall dashes launched.</summary>
            public int WallDashes { get; private set; }
            /// <summary>Feint direction reversals performed.</summary>
            public int TurnBacks { get; private set; }
            /// <summary>Erratic floor hops performed.</summary>
            public int Hops { get; private set; }
            /// <summary>True while airborne (pounce, wall-dash, or hop).</summary>
            public bool Airborne => state == State.Pounce || state == State.WallDash || state == State.Hop;
            /// <summary>True while flying horizontally wall-to-wall across the arena.</summary>
            public bool FlyingAcross => state == State.WallDash;

            static float LeftX => -(T.HalfWidth - HalfShort);
            static float RightX => T.HalfWidth - HalfShort;
            static float FloorY => HalfShort;
            static float CeilY => T.arenaHeight - HalfShort;
            static float Along => RightX - LeftX;
            static float Up => CeilY - FloorY;
            static float Loop => 2f * (Along + Up);

            public override void Enter(Boss boss)
            {
                Vector2 shatterAt = boss.Centre;
                boss.Hidden = false;
                boss.Flip = false;
                boss.Pose = ScarabPose;
                boss.CoreHits = 0;
                state = State.Rest;
                dir = Random.value < 0.5f ? 1 : -1;
                told = false;
                restLeft = 0.5f;
                skitterBudget = 12f;
                s = Along * 0.5f;
                shardsLive = shardTold = false;
                Surface = ScarabSurface.Floor;
                MovesCompleted = Pounces = WallDashes = TurnBacks = Hops = 0;
                lastSpecial = -1;
                cracked.Clear();
                SetScarab(boss, Surface);
                PlaceOnPerimeter(boss);
                SyncCoreOpen(boss);
                Rig(boss)?.TriggerShatter(shatterAt);
                boss.Stage?.Impact(boss.Centre, 1f);
                boss.EmitCue(BossCue.Emerge, boss.Centre);
                SyncRig(boss, 0f);
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                float k = dt * speedScale * boss.HardSpeedScale;
                float currentSpeed = 0f;

                switch (state)
                {
                    case State.Rest:
                        restLeft -= dt;
                        if (restLeft <= 0f && !told)
                        {
                            told = true;
                            var glow = new Rect(boss.Centre.x - 1.8f, boss.Centre.y - 1f, 3.6f, 2f);
                            stage.Telegraph(TellKind.EdgeGlow, glow, T.glassScarabTell, () =>
                            {
                                state = State.Skitter;
                                skitterBudget = Random.Range(9f, 17f);
                                boss.EmitCue(BossCue.ChargeStart, boss.Centre);
                            });
                            boss.EmitCue(BossCue.ChargeWarn, boss.Centre);
                        }
                        break;

                    case State.Skitter:
                        currentSpeed = SpeedHere();
                        AdvancePerimeter(boss, k, dir);
                        skitterBudget -= currentSpeed * k;
                        if (skitterBudget <= 0f) ChooseNextMove(boss, target);
                        break;

                    case State.TurnTell:
                    case State.PounceTell:
                    case State.DashTell:
                    case State.HopTell:
                        break;

                    case State.Pounce:
                    case State.WallDash:
                        currentSpeed = T.glassPounceSpeed;
                        TickAirborne(boss, dt * speedScale * boss.HardSpeedScale);
                        break;

                    case State.Hop:
                        currentSpeed = T.glassScarabSpeed;
                        TickHop(boss, dt * speedScale * boss.HardSpeedScale);
                        break;

                    case State.Recover:
                        restLeft -= dt;
                        if (restLeft <= 0f)
                        {
                            state = State.Skitter;
                            // Pick a fresh direction after recovering so it doesn't feel looped
                            dir = Random.value < 0.5f ? 1 : -1;
                            skitterBudget = Random.Range(8f, 15f);
                        }
                        break;
                }

                SyncCoreOpen(boss);
                Shards(boss, k, stage);
                Crack(boss, stage);
                SyncRig(boss, currentSpeed);
            }

            float SpeedHere() => Surface == ScarabSurface.Ceiling ? T.glassScarabCeilingSpeed : T.glassScarabSpeed;

            void SyncCoreOpen(Boss boss)
            {
                var valve = boss.Part("valve");
                if (valve == null) return;
                // Vulnerable on the floor, on the ceiling, during hops, during horizontal wall-to-wall flights, and on recovery!
                bool open = state == State.Recover
                    || state == State.Hop
                    || state == State.HopTell
                    || state == State.WallDash
                    || ((state == State.Rest || state == State.Skitter || state == State.TurnTell)
                        && (Surface == ScarabSurface.Floor || Surface == ScarabSurface.Ceiling));
                if (open && !valve.Open) OpenValve(boss);
                else if (!open && valve.Open) CloseValve(boss, false);
            }

            void SyncRig(Boss boss, float speed)
            {
                var rig = Rig(boss);
                if (rig == null) return;
                SandglassAction act = state == State.Pounce || state == State.WallDash || state == State.Hop
                    ? SandglassAction.ScarabAirborne
                    : state == State.TurnTell || state == State.PounceTell || state == State.DashTell || state == State.HopTell
                        ? SandglassAction.ScarabTelegraph
                        : state == State.Recover || state == State.Rest
                            ? SandglassAction.ScarabRecover
                            : SandglassAction.ScarabSkitter;
                rig.SetPhase3State(act, speed, state == State.Pounce || state == State.WallDash);
            }

            void AdvancePerimeter(Boss boss, float k, int moveDir)
            {
                float step = SpeedHere() * k;
                s = (s + moveDir * step) % Loop;
                if (s < 0f) s += Loop;
                PlaceOnPerimeter(boss);
            }

            void ChooseNextMove(Boss boss, Vector2 target)
            {
                MovesCompleted++;
                float roll = Random.value;

                if (Surface == ScarabSurface.Ceiling)
                {
                    // From the ceiling: diagonal pounce down toward Wick's area, OR feint-reverse along the ceiling
                    if (lastSpecial != 0 && roll < 0.62f)
                    {
                        lastSpecial = 0;
                        BeginPounce(boss, target, ScarabSurface.Floor);
                        return;
                    }
                    lastSpecial = 1;
                    BeginFeint(boss);
                    return;
                }

                if (Surface == ScarabSurface.Floor)
                {
                    // From the floor: erratic hop, diagonal pounce up to ceiling, or feint-reverse
                    if (lastSpecial != 2 && roll < 0.38f)
                    {
                        lastSpecial = 2;
                        BeginHop(boss);
                        return;
                    }
                    if (lastSpecial != 0 && roll < 0.72f)
                    {
                        lastSpecial = 0;
                        BeginPounce(boss, target, ScarabSurface.Ceiling);
                        return;
                    }
                    lastSpecial = 1;
                    BeginFeint(boss);
                    return;
                }

                // On a vertical wall (LeftWall / RightWall): wall-to-wall dash if at mid-height, else keep skittering or pounce
                if (boss.Centre.y >= 2.2f && boss.Centre.y <= CeilY - 2f && lastSpecial != 3 && roll < 0.75f)
                {
                    lastSpecial = 3;
                    BeginWallDash(boss);
                    return;
                }
                skitterBudget = Random.Range(7f, 13f);
            }

            void BeginFeint(Boss boss)
            {
                TurnBacks++;
                state = State.TurnTell;
                var glow = new Rect(boss.Centre.x - 1.6f, boss.Centre.y - 1.2f, 3.2f, 2.4f);
                boss.Stage.Telegraph(TellKind.EdgeGlow, glow, T.glassTurnBackPause, () =>
                {
                    dir = -dir;
                    state = State.Skitter;
                    skitterBudget = T.glassTurnBackDist + Random.Range(2f, 6f);
                    boss.EmitCue(BossCue.ChargeStart, boss.Centre);
                });
                boss.EmitCue(BossCue.ChargeWarn, boss.Centre);
            }

            void BeginHop(Boss boss)
            {
                Hops++;
                state = State.HopTell;
                moveFrom = boss.Centre;
                float hopDist = Random.Range(5f, 8.5f) * (dir >= 0 ? 1f : -1f);
                float destX = Mathf.Clamp(boss.Centre.x + hopDist, LeftX + 1f, RightX - 1f);
                // If too close to edge, hop inward instead
                if (Mathf.Abs(destX - boss.Centre.x) < 2.5f)
                {
                    dir = -dir;
                    destX = Mathf.Clamp(boss.Centre.x + Random.Range(5f, 8f) * dir, LeftX + 1f, RightX - 1f);
                }
                moveTo = new Vector2(destX, FloorY);
                hopTime = 0f;
                hopDur = 0.52f;

                // Clear crouch-and-landing indicator before the scarab leaps!
                var crouchGlow = new Rect(boss.Centre.x - 1.5f, boss.Centre.y - 0.8f, 3.0f, 1.8f);
                var landShadow = new Rect(destX - 1.1f, 0f, 2.2f, 1.0f);
                boss.Stage.Telegraph(TellKind.RedShadow, landShadow, T.glassHopTell, null);
                boss.Stage.Telegraph(TellKind.EdgeGlow, crouchGlow, T.glassHopTell, () =>
                {
                    state = State.Hop;
                    boss.PopVisual(new Vector2(0.84f, 1.2f), 0.14f);
                    boss.EmitCue(BossCue.HopLaunch, boss.Centre);
                });
                boss.PopVisual(new Vector2(1.24f, 0.74f), 0.16f);
                boss.EmitCue(BossCue.ChargeWarn, boss.Centre);
            }

            void TickHop(Boss boss, float k)
            {
                hopTime += k;
                float t = Mathf.Clamp01(hopTime / hopDur);
                float x = Mathf.Lerp(moveFrom.x, moveTo.x, t);
                float y = FloorY + Mathf.Sin(t * Mathf.PI) * T.glassHopHeight;
                boss.SetPosition(x, y);
                boss.Tilt = (dir >= 0 ? -1f : 1f) * Mathf.Cos(t * Mathf.PI) * 18f;
                boss.Flip = dir < 0;
                if (t >= 1f)
                {
                    s = Mathf.Clamp(moveTo.x - LeftX, 0f, Along);
                    Surface = ScarabSurface.Floor;
                    SetScarab(boss, Surface);
                    PlaceOnPerimeter(boss);
                    boss.Stage?.Puff(boss.Centre);
                    boss.EmitCue(BossCue.Step, boss.Centre);
                    state = State.Skitter;
                    skitterBudget = Random.Range(7f, 13f);
                }
            }

            void BeginPounce(Boss boss, Vector2 target, ScarabSurface destSurface)
            {
                Pounces++;
                state = State.PounceTell;
                landingSurface = destSurface;
                moveFrom = boss.Centre;
                // Aim near Wick's X (with slight offset so it's readable & dodgeable), clamped to arena
                float aimX = Mathf.Clamp(target.x + Random.Range(-2.5f, 2.5f), LeftX + 1.5f, RightX - 1.5f);
                float aimY = destSurface == ScarabSurface.Floor ? FloorY : CeilY;
                moveTo = new Vector2(aimX, aimY);

                var bodyGlow = new Rect(boss.Centre.x - 1.6f, boss.Centre.y - 1.2f, 3.2f, 2.4f);
                var landShadow = new Rect(aimX - 1.2f, destSurface == ScarabSurface.Floor ? 0f : T.arenaHeight - 1.2f, 2.4f, 1.2f);
                boss.Stage.Telegraph(TellKind.RedShadow, landShadow, T.glassPounceTell, null);
                boss.Stage.Telegraph(TellKind.EdgeGlow, bodyGlow, T.glassPounceTell, () =>
                {
                    state = State.Pounce;
                    moveElapsed = 0f;
                    moveDur = Mathf.Max(0.25f, Vector2.Distance(moveFrom, moveTo) / Mathf.Max(4f, T.glassPounceSpeed));
                    shardsLive = false;
                    shardTold = false;
                    boss.EmitCue(BossCue.ChargeStart, boss.Centre);
                });
                boss.EmitCue(BossCue.ChargeWarn, boss.Centre);
            }

            void BeginWallDash(Boss boss)
            {
                WallDashes++;
                state = State.DashTell;
                bool fromLeft = Surface == ScarabSurface.LeftWall;
                landingSurface = fromLeft ? ScarabSurface.RightWall : ScarabSurface.LeftWall;
                moveFrom = boss.Centre;
                moveTo = new Vector2(fromLeft ? RightX : LeftX, boss.Centre.y);

                var lane = new Rect(-T.HalfWidth, boss.Centre.y - 0.8f, T.HalfWidth * 2f, 1.6f);
                boss.Stage.Telegraph(TellKind.LitLane, lane, T.glassPounceTell, () =>
                {
                    state = State.WallDash;
                    moveElapsed = 0f;
                    moveDur = Mathf.Max(0.3f, Vector2.Distance(moveFrom, moveTo) / Mathf.Max(4f, T.glassPounceSpeed));
                    SetScarabAirborne(boss);
                    OpenValve(boss);
                    boss.EmitCue(BossCue.ChargeStart, boss.Centre);
                });
                boss.EmitCue(BossCue.ChargeWarn, boss.Centre);
            }

            void TickAirborne(Boss boss, float k)
            {
                moveElapsed += k;
                float t = Mathf.Clamp01(moveElapsed / moveDur);
                Vector2 pos = Vector2.Lerp(moveFrom, moveTo, t);
                boss.SetPosition(pos.x, pos.y);
                Vector2 vel = moveTo - moveFrom;
                if (state == State.WallDash)
                {
                    // Always fly inverted during horizontal wall-to-wall dashes so the glowing open core faces DOWN toward Wick!
                    boss.Tilt = 180f;
                    boss.Flip = vel.x > 0f;
                }
                else
                {
                    boss.Flip = false;
                    boss.Tilt = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg;
                }

                if (t >= 1f)
                {
                    // Snap onto the landing surface and enter brief open recovery
                    Surface = landingSurface;
                    s = PerimeterFor(landingSurface, moveTo);
                    SetScarab(boss, Surface);
                    PlaceOnPerimeter(boss);
                    boss.Stage?.Impact(boss.Centre, 0.7f);
                    boss.PopVisual(new Vector2(1.18f, 0.82f), 0.16f);
                    state = State.Recover;
                    restLeft = T.glassPounceRecover;
                }
            }

            static float PerimeterFor(ScarabSurface surf, Vector2 pos)
            {
                switch (surf)
                {
                    case ScarabSurface.Floor: return Mathf.Clamp(pos.x - LeftX, 0f, Along);
                    case ScarabSurface.RightWall: return Along + Mathf.Clamp(pos.y - FloorY, 0f, Up);
                    case ScarabSurface.Ceiling: return Along + Up + Mathf.Clamp(RightX - pos.x, 0f, Along);
                    default: return 2f * Along + Up + Mathf.Clamp(CeilY - pos.y, 0f, Up);
                }
            }

            /// <summary>Puts the scarab on the perimeter at s, facing its current travel direction.</summary>
            void PlaceOnPerimeter(Boss boss)
            {
                ScarabSurface now;
                Vector2 at;
                float tilt;
                if (s < Along) { now = ScarabSurface.Floor; at = new Vector2(LeftX + s, FloorY); tilt = 0f; }
                else if (s < Along + Up) { now = ScarabSurface.RightWall; at = new Vector2(RightX, FloorY + (s - Along)); tilt = 90f; }
                else if (s < 2f * Along + Up) { now = ScarabSurface.Ceiling; at = new Vector2(RightX - (s - Along - Up), CeilY); tilt = 180f; }
                else { now = ScarabSurface.LeftWall; at = new Vector2(LeftX, CeilY - (s - 2f * Along - Up)); tilt = 270f; }

                if (now != Surface)
                {
                    Surface = now;
                    SetScarab(boss, now);
                    if (now == ScarabSurface.Ceiling && !shardTold) TellShards(boss);
                    if (now != ScarabSurface.Ceiling) { shardsLive = false; shardTold = false; }
                    boss.EmitCue(BossCue.Step, at);
                }
                else if (now == ScarabSurface.Ceiling && !shardTold)
                {
                    TellShards(boss);
                }

                boss.SetPosition(at.x, at.y);
                boss.Tilt = tilt;
                boss.Flip = dir < 0;
            }

            /// <summary>The ceiling is lit before shards begin falling from it.</summary>
            void TellShards(Boss boss)
            {
                shardTold = true;
                var strip = new Rect(-T.HalfWidth, T.arenaHeight - 2f, T.HalfWidth * 2f, 2f);
                boss.Stage.Telegraph(TellKind.LitLane, strip, T.bossCurtainTell, () => shardsLive = true);
            }

            void Shards(Boss boss, float k, IBossStage stage)
            {
                if (!shardsLive || Surface != ScarabSurface.Ceiling || state != State.Skitter) return;
                shardTimer -= k;
                if (shardTimer > 0f) return;
                shardTimer = T.glassShardEvery;
                var from = boss.Centre + Vector2.down * 0.6f;
                stage.Fire(new[]
                {
                    new Launch { kind = BulletKind.Aimed, position = from, velocity = Vector2.down * T.glassShardSpeed },
                });
            }

            /// <summary>A platform the scarab touches cracks along its whole run, from the touched tile outward, and is gone.</summary>
            void Crack(Boss boss, IBossStage stage)
            {
                var map = stage.Map;
                if (map == null) return;
                bool wall = !Airborne && (Surface == ScarabSurface.RightWall || Surface == ScarabSurface.LeftWall);
                float hw = wall ? HalfShort : HalfLong, hh = wall ? HalfLong : HalfShort;
                var c = boss.Centre;
                int c0 = StageMap.Col(c.x - hw + 0.01f), c1 = StageMap.Col(c.x + hw - 0.01f);
                int r0 = Mathf.Clamp(Mathf.FloorToInt(c.y - hh + 0.01f), 0, map.Rows - 1);
                int r1 = Mathf.Clamp(Mathf.FloorToInt(c.y + hh - 0.01f), 0, map.Rows - 1);
                for (int r = r0; r <= r1; r++)
                    for (int col = Mathf.Max(0, c0); col <= Mathf.Min(StageMap.Cols - 1, c1); col++)
                    {
                        if (map.Get(col, r).kind == TileKind.Empty || cracked.Contains(r * 64 + col)) continue;
                        for (int stepDir = -1; stepDir <= 1; stepDir += 2)
                            for (int x = col; x >= 0 && x < StageMap.Cols && map.Get(x, r).kind != TileKind.Empty; x += stepDir)
                            {
                                if (!cracked.Add(r * 64 + x)) continue;
                                stage.Arena.CrumbleTile(x, r, T.glassCrack + 0.08f * Mathf.Abs(x - col));
                            }
                    }
            }

            /// <summary>Mid-air horizontal flight hitbox: core covers the entire underside so upward harpoons from the floor always hit it.</summary>
            static void SetScarabAirborne(Boss boss)
            {
                var valve = boss.Part("valve") ?? new BossPart { Name = "valve", IsCore = true };
                foreach (var old in new List<BossPart>(boss.Parts)) boss.RemovePart(old);
                valve.Local = new Rect(-HalfLong, -HalfShort - 0.15f, HalfLong * 2f, HalfShort + 0.55f);
                boss.AddPart(valve);
                boss.AddPart(new BossPart { Name = "shell", Local = new Rect(-HalfLong, -HalfShort, HalfLong * 2f, HalfShort * 2f) });
            }

            /// <summary>The scarab's parts for a surface: the core is its back (facing the room), then the shell.</summary>
            static void SetScarab(Boss boss, ScarabSurface surface)
            {
                var valve = boss.Part("valve") ?? new BossPart { Name = "valve", IsCore = true };
                foreach (var old in new List<BossPart>(boss.Parts)) boss.RemovePart(old);
                Rect core, shell;
                switch (surface)
                {
                    case ScarabSurface.Floor:
                        // Generous top-facing core so Wick can jump & shoot down (or hit with mines/arc weapons) cleanly!
                        core = new Rect(-0.75f, 0.0f, 1.5f, 0.65f);
                        shell = new Rect(-HalfLong, -HalfShort, HalfLong * 2f, HalfShort * 2f);
                        break;
                    case ScarabSurface.Ceiling:
                        core = new Rect(-0.75f, -0.65f, 1.5f, 0.65f);
                        shell = new Rect(-HalfLong, -HalfShort, HalfLong * 2f, HalfShort * 2f);
                        break;
                    case ScarabSurface.RightWall:
                        core = new Rect(-0.6f, -0.65f, 0.6f, 1.3f);
                        shell = new Rect(-HalfShort, -HalfLong, HalfShort * 2f, HalfLong * 2f);
                        break;
                    default:
                        core = new Rect(0.0f, -0.65f, 0.6f, 1.3f);
                        shell = new Rect(-HalfShort, -HalfLong, HalfShort * 2f, HalfLong * 2f);
                        break;
                }
                valve.Local = core;
                boss.AddPart(valve);
                boss.AddPart(new BossPart { Name = "shell", Local = shell });
            }

            public override void Exit(Boss boss)
            {
                boss.Tilt = 0f;
                boss.Flip = false;
            }
        }
    }
}
