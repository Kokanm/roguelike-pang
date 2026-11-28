using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    public sealed partial class CrucibleForge
    {
        // ------------------------------------------------------------------ phase 3: bellows

        /// <summary>
        /// Three bellows on the back wall blow fire columns up from the vents in the floor. Each breathes in turn: its
        /// grill is open between breaths and shut during one; the column rises from the vent nearest Wick when the breath
        /// began, told by dust first. Shoot each grill while it is open; with all three silent the phase ends.
        /// </summary>
        public sealed class Bellows : BossPhase
        {
            public const int Storey = 2;
            public static readonly float[] VentX = { -9f, 0f, 9f };
            public const float BellowsY = 35.2f, BellowsW = 3.2f, BellowsH = 2.2f;
            public static readonly Vector2 Centre = new Vector2(0f, 36f);

            enum State { Silent, Tell, Breath }

            sealed class Bel
            {
                public State state;
                public float timer;
                public float ventX;
            }

            readonly Bel[] bels = { new Bel(), new Bel(), new Bel() };
            int maxHp;

            /// <summary>How many breaths have blown, across all three.</summary>
            public int Breaths { get; private set; }

            static Tuning T => Tuning.I;

            public static string PartName(int i) => "bellows" + i;

            /// <summary>The vent column at x. Which vent is nearest to a given x.</summary>
            public static float NearestVent(float x)
            {
                float best = VentX[0];
                foreach (float v in VentX) if (Mathf.Abs(v - x) < Mathf.Abs(best - x)) best = v;
                return best;
            }

            /// <summary>True while bellows i is mid-breath (its grill is shut and the fire column burns).</summary>
            public bool Breathing(int i) => bels[i].state == State.Breath;
            public bool Telling(int i) => bels[i].state == State.Tell;
            public float VentOf(int i) => bels[i].ventX;

            public override void Enter(Boss boss)
            {
                boss.Hidden = false;
                boss.SetPosition(Centre.x, Centre.y);
                ClearParts(boss);
                maxHp = HardHp(boss, T.forgeBellowsHp);
                for (int i = 0; i < VentX.Length; i++)
                {
                    var part = BossPart.WithHealth(PartName(i), Rel(boss, VentX[i] - BellowsW * 0.5f, BellowsY, BellowsW, BellowsH), maxHp);
                    part.Open = true;
                    boss.AddPart(part);
                    bels[i].state = State.Silent;
                    bels[i].timer = 1f + i * T.forgeBellowsStagger; // they breathe one after the other
                }
            }

            public override bool Done(Boss boss)
            {
                for (int i = 0; i < VentX.Length; i++)
                {
                    var p = boss.Part(PartName(i));
                    if (p != null && !p.Broken) return false;
                }
                return true;
            }

            public override float Fill(Boss boss)
            {
                float total = 0f;
                for (int i = 0; i < VentX.Length; i++) { var p = boss.Part(PartName(i)); if (p != null) total += p.Hp; }
                return Mathf.Clamp01(total / Mathf.Max(1f, VentX.Length * (float)maxHp));
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null || !WickIn(boss, Storey)) return;
                float k = dt * speedScale * boss.HardRateScale;
                for (int i = 0; i < bels.Length; i++)
                {
                    var part = boss.Part(PartName(i));
                    if (part == null || part.Broken) continue;
                    var b = bels[i];
                    switch (b.state)
                    {
                        case State.Silent:
                            part.Open = true;
                            b.timer -= k;
                            if (b.timer <= 0f) BeginBreath(boss, i);
                            break;
                        case State.Breath:
                            b.timer -= k;
                            if (b.timer <= 0f)
                            {
                                b.state = State.Silent;
                                b.timer = boss.Hard ? T.forgeBellowsSilentHard : T.forgeBellowsSilent;
                                part.Open = true;
                                boss.EmitCue(BossCue.CoreOpen, part.World(boss).center);
                            }
                            break;
                    }
                }
            }

            /// <summary>The grill shuts and dust shows where the column will rise: the vent nearest Wick right now.</summary>
            void BeginBreath(Boss boss, int i)
            {
                var stage = boss.Stage;
                var part = boss.Part(PartName(i));
                var b = bels[i];
                part.Open = false;
                b.state = State.Tell;
                b.ventX = NearestVent(stage.WickBox.center.x);
                float vx = b.ventX;
                boss.EmitCue(BossCue.CoreShut, part.World(boss).center);
                stage.Telegraph(TellKind.DustColumn, new Rect(vx - 1f, Floor(Storey), 2f, 3.5f), T.forgeBreathTell, () => Breathe(boss, i, vx));
            }

            void Breathe(Boss boss, int i, float vx)
            {
                var b = bels[i];
                if (b.state != State.Tell) return;
                Breaths++;
                b.state = State.Breath;
                b.timer = T.forgeBreathTime;
                const float sway = 0.6f;
                boss.Stage.Fire(new[] { Patterns.SweepStream(vx - sway * 0.5f, vx + sway * 0.5f, sway / Mathf.Max(0.1f, T.forgeBreathTime), Floor(Storey)) });
                boss.Stage.Impact(new Vector2(vx, Floor(Storey)), 0.6f);
                boss.EmitCue(BossCue.Emerge, new Vector2(vx, Floor(Storey) + 0.5f));
            }

            public override void Exit(Boss boss) => boss.CloseAllParts();
        }

        // ------------------------------------------------------------------ phase 4: quench

        /// <summary>
        /// The core drops out of the machine and flies between the edges of the storey's platforms. Wick shoots it from
        /// below, where it hangs over the edge: it opens for forgeLandOpen seconds after each landing. A spiral turns
        /// between landings and Gloops drop from the pipes at the top left and right.
        /// </summary>
        public sealed class Quench : BossPhase
        {
            public const int Storey = 3;
            public const float CoreSize = 2.4f;

            /// <summary>A platform edge the core lands on, leaning out over open air: its centre is 0.4 past the edge.</summary>
            public struct Spot
            {
                public string Name;
                public float EdgeX, Surface;
                public int Dir;
                public Vector2 Centre => new Vector2(EdgeX + Dir * 0.4f, Surface + CoreSize * 0.5f);
            }

            public static readonly Spot[] Spots =
            {
                new Spot { Name = "left platform, left edge", EdgeX = -11f, Surface = 48f, Dir = -1 },
                new Spot { Name = "left platform, right edge", EdgeX = -6f, Surface = 48f, Dir = 1 },
                new Spot { Name = "middle platform, left edge", EdgeX = -4f, Surface = 52f, Dir = -1 },
                new Spot { Name = "middle platform, right edge", EdgeX = 4f, Surface = 52f, Dir = 1 },
                new Spot { Name = "right platform, left edge", EdgeX = 6f, Surface = 48f, Dir = -1 },
                new Spot { Name = "right platform, right edge", EdgeX = 11f, Surface = 48f, Dir = 1 },
            };

            enum State { Wait, Tell, Flying, Landed }

            State state = State.Wait;
            float timer = 2f, flight, spiralClock, pipeClock;
            int current = -1, target = -1;
            float angle;
            bool leftPipe = true;
            Vector2 from;

            /// <summary>The landing it is on (or last was on); -1 before the first.</summary>
            public int Landings { get; private set; }
            public int SpotIndex => current;
            public bool Landed => state == State.Landed;
            public bool Flying => state == State.Flying;

            static Tuning T => Tuning.I;

            public override void Enter(Boss boss)
            {
                boss.Hidden = false;
                boss.SetPosition(0f, Base(Storey) + 11f);
                ClearParts(boss);
                boss.AddPart(new BossPart { Name = "core", Local = new Rect(-CoreSize * 0.5f, -CoreSize * 0.5f, CoreSize, CoreSize), IsCore = true });
                state = State.Wait;
                timer = 2f;
                current = -1;
                spiralClock = T.forgeSpiralGap;
                pipeClock = T.forgePipeEvery;
            }

            public override void Tick(Boss boss, float dt, Vector2 targetPoint, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null || !WickIn(boss, Storey)) return;
                float k = dt * speedScale * boss.HardRateScale;
                var core = boss.Part("core");

                pipeClock -= k;
                if (pipeClock <= 0f)
                {
                    pipeClock = T.forgePipeEvery;
                    if (stage.BubblesAlive < T.bossMaxBubbles)
                        stage.Arena?.FirePipe(leftPipe ? PipeSpot.TopLeft : PipeSpot.TopRight, T.forgePipeTier, Storey);
                    leftPipe = !leftPipe;
                }

                if (state != State.Landed)
                {
                    spiralClock -= k;
                    if (spiralClock <= 0f)
                    {
                        spiralClock = T.forgeSpiralGap;
                        stage.Fire(Patterns.Spiral(boss.Centre, T.forgeSpiralArms, angle, T.bulletSpeed * 0.8f));
                        angle += T.forgeSpiralTurn;
                    }
                }

                switch (state)
                {
                    case State.Wait:
                        timer -= k;
                        if (timer <= 0f) TellFlight(boss);
                        break;
                    case State.Flying:
                        flight += k / Mathf.Max(0.1f, T.forgeFlight);
                        float e = Mathf.Clamp01(flight);
                        var to = Spots[target].Centre;
                        var at = Vector2.Lerp(from, to, e) + Vector2.up * (T.forgeFlightPeak * 4f * e * (1f - e));
                        boss.SetPosition(at.x, at.y);
                        if (flight >= 1f) Land(boss);
                        break;
                    case State.Landed:
                        timer -= k;
                        if (timer <= 0f)
                        {
                            if (core != null) core.Open = false;
                            boss.EmitCue(BossCue.CoreShut, boss.Centre);
                            state = State.Wait;
                            timer = T.forgeLandWait;
                        }
                        break;
                }
            }

            /// <summary>Picks a landing other than this one, lights it, and flies when the glow ends.</summary>
            void TellFlight(Boss boss)
            {
                var stage = boss.Stage;
                int pick;
                do { pick = Random.Range(0, Spots.Length); } while (pick == current && Spots.Length > 1);
                target = pick;
                state = State.Tell;
                var c = Spots[pick].Centre;
                stage.Telegraph(TellKind.EdgeGlow, new Rect(c.x - CoreSize * 0.5f, c.y - CoreSize * 0.5f, CoreSize, CoreSize), 0.6f, () => Fly(boss));
            }

            void Fly(Boss boss)
            {
                if (state != State.Tell) return;
                from = boss.Centre;
                flight = 0f;
                state = State.Flying;
                boss.PopVisual(new Vector2(0.9f, 1.15f), 0.2f);
            }

            void Land(Boss boss)
            {
                var spot = Spots[target];
                boss.SetPosition(spot.Centre.x, spot.Centre.y);
                current = target;
                Landings++;
                var core = boss.Part("core");
                if (core != null) core.Open = true;
                boss.CoreHits = 0;
                boss.PopVisual(new Vector2(1.2f, 0.82f), 0.22f);
                boss.Stage.Impact(new Vector2(spot.Centre.x, spot.Surface), 0.7f);
                boss.EmitCue(BossCue.CoreOpen, boss.Centre);
                state = State.Landed;
                timer = T.forgeLandOpen;
            }

            /// <summary>The storey's floor burns away: only the last islands (and the ladder's) are left as ground. Storey 5 is next.</summary>
            public override void OnBreak(Boss boss)
            {
                var arena = boss.Stage?.Arena;
                if (arena == null) return;
                int row = StageMap.StoreyRows * (StoreyCount - 1);
                for (int c = 0; c < Heart.IslandFrom; c++) arena.BreakTile(c, row);
            }

            public override void Exit(Boss boss) => boss.CloseAllParts();
        }

        // ------------------------------------------------------------------ phase 5: heart

        /// <summary>
        /// All core: it hangs over the last islands of floor, always open, in a bullet hell that comes faster as its
        /// health falls: a turning spiral, aimed bursts and rings with a gap. On the hard road a second spiral turns the
        /// other way.
        /// </summary>
        public sealed class Heart : BossPhase
        {
            public const int Storey = 4;
            /// <summary>Floor columns from here on are kept as the island Wick arrives on (the ladder is on column 29).</summary>
            public const int IslandFrom = 26;
            public const float CoreSize = 4f;
            public static readonly Vector2 Home = new Vector2(0f, 67.8f);

            float life, spiralClock, burstClock, ringClock;
            float angle, angle2;
            int rings;
            int maxHp;

            /// <summary>Volleys of the turning spiral fired so far (both of them on the hard road).</summary>
            public int SpiralVolleys { get; private set; }
            public int Bursts { get; private set; }
            public int RingCount => rings;

            static Tuning T => Tuning.I;

            public override void Enter(Boss boss)
            {
                boss.Hidden = false;
                boss.SetPosition(Home.x, Home.y);
                ClearParts(boss);
                var core = new BossPart { Name = "core", Local = new Rect(-CoreSize * 0.5f, -CoreSize * 0.5f, CoreSize, CoreSize), IsCore = true, Open = true };
                boss.AddPart(core);
                maxHp = hp;
                spiralClock = 1f;
                burstClock = T.forgeBurstEvery;
                ringClock = T.forgeRingEvery;
            }

            /// <summary>1 at full health up to 1 + forgeHeartRamp as its health runs out.</summary>
            public float Rate(Boss boss) => 1f + (1f - Mathf.Clamp01(boss.PhaseHp / (float)Mathf.Max(1, maxHp))) * T.forgeHeartRamp;

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null || !WickIn(boss, Storey)) return;
                float k = dt * speedScale * boss.HardRateScale * Rate(boss);
                life += dt;
                boss.SetPosition(Home.x + Mathf.Sin(life * 0.6f) * T.forgeHeartDrift, Home.y);
                var core = boss.Part("core");
                if (core != null) core.Open = true;

                spiralClock -= k;
                if (spiralClock <= 0f)
                {
                    spiralClock = T.forgeSpiralGap;
                    stage.Fire(Patterns.Spiral(boss.Centre, T.forgeSpiralArms, angle, T.bulletSpeed * 0.8f));
                    angle += T.forgeSpiralTurn;
                    SpiralVolleys++;
                    if (boss.Hard)
                    {
                        stage.Fire(Patterns.Spiral(boss.Centre, T.forgeSpiralArms, angle2, T.bulletSpeed * 0.8f));
                        angle2 -= T.forgeSpiralTurn;
                        SpiralVolleys++;
                    }
                }

                burstClock -= k;
                if (burstClock <= 0f)
                {
                    burstClock = T.forgeBurstEvery;
                    var glow = new Rect(boss.Centre.x - 1f, boss.Centre.y - CoreSize * 0.5f - 0.6f, 2f, 1f);
                    stage.Telegraph(TellKind.EdgeGlow, glow, 0.6f, () =>
                    {
                        Bursts++;
                        stage.Fire(Patterns.Burst(boss.Centre, stage.WickBox.center, T.bulletSpeed, 3, 0.18f));
                    });
                }

                ringClock -= k;
                if (ringClock <= 0f)
                {
                    ringClock = T.forgeRingEvery;
                    int slots = 20;
                    int turn = rings % 3 == 0 ? 0 : (rings % 3 == 1 ? 1 : -1); // the gap turns a little each time
                    int gapStart = slots * 3 / 4 - 1 + turn;
                    rings++;
                    var glow = new Rect(boss.Centre.x - CoreSize * 0.5f, boss.Centre.y - CoreSize * 0.5f, CoreSize, CoreSize);
                    stage.Telegraph(TellKind.EdgeGlow, glow, 0.6f, () =>
                        stage.Fire(Patterns.RingWithGap(boss.Centre, slots, gapStart, 3, T.bulletSpeed * 0.8f)));
                }
            }
        }
    }
}
