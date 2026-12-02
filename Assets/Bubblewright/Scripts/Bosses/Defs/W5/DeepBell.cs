using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 5, the Deep Bell (design spec, World 5): an enormous upturned bell on a lift, one phase per storey. Only
    /// its clapper hurts it. Phase 1, Rising (storey 0, 10): each toll fires a ring with a gap and lifts it a tile, each
    /// core hit sinks it half a tile, and at the ceiling it crushes whoever is above the mouth and drops back. Phase 2,
    /// Lights out (storey 1, 10): the lamps are out; a shot lamp lights its corner for a while, and the bell, hunting along
    /// the floor, can only be seen and hurt inside the light. Phase 3, Belfry (storey 2, 12): it hangs from chains mouth
    /// down and swings, firing a ring and smashing the platforms at each end of its arc. A phase's end opens the hatch to
    /// the next storey.
    /// </summary>
    [Preserve]
    public sealed class DeepBell : BossDef
    {
        public const string ArenaName = "w5_deep_bell";
        public const int UpPose = 0, DownPose = 1;
        public const float HalfW = 4f, HalfH = 3.2f;
        const float WallW = 1.2f, BaseH = 1.4f;
        /// <summary>How far the bell sways from the middle in phase 1.</summary>
        public const float SwayX = 2f;

        public static float FloorTop(int storey) => storey <= 0 ? 0f : 14f * storey + 1f;
        public static float Ceiling(int storey) => 14f * (storey + 1);
        static Tuning T => Tuning.I;

        /// <summary>The four wall lamps of storey 1, lower and upper on each wall.</summary>
        public static readonly Vector2[] LampPos =
        {
            new Vector2(-15.3f, 18.5f), new Vector2(-15.3f, 23.5f), new Vector2(15.3f, 18.5f), new Vector2(15.3f, 23.5f),
        };

        public override int World => 5;
        public override string Name => "The Deep Bell";
        public override Vector2 Size => new Vector2(HalfW * 2f, HalfH * 2f);
        public override string ArenaId => ArenaName;
        public override Vector2? StartSpot => new Vector2(0f, T.bellStartLevel - HalfH);
        public override bool ContactFromParts => true;

        /// <summary>The clapper where it stays put to be shot from the floor: at the start of phase 1 and at the bottom of the swing.</summary>
        public override IReadOnlyList<Vector2> CoreSpots => new[]
        {
            new Vector2(0f, T.bellStartLevel - HalfH - 0.7f),
            new Vector2(0f, 42f - T.bellChainLength + 0.7f),
        };

        public override PlaceholderArt.BossSprites Sprites(Theme theme) => DeepBellArt.For(theme);

        protected override BossPhase[] BuildPhases(bool hard) => new BossPhase[]
        {
            new Rising { name = "Rising", hp = 10, opensHatch = 0 },
            new LightsOut { name = "Lights out", hp = 10, opensHatch = 1 },
            new Belfry { name = "Belfry", hp = 12 },
        };

        public override void BuildParts(Boss boss, bool hard)
        {
            SetShape(boss, UpPose);
            boss.Visual = new DeepBellRig(boss);
        }

        /// <summary>The bell rises through the floor to its start spot.</summary>
        public override Vector2? EntrancePosition(Boss boss, float k)
        {
            boss.Hidden = k < 0.2f;
            return new Vector2(0f, Mathf.Lerp(-HalfH - 1f, StartSpot.Value.y, k));
        }

        // ------------------------------------------------------------------ shape

        /// <summary>
        /// The bell's parts, mouth up (UpPose) or mouth down. The clapper is first, so a shot that touches it counts as the
        /// clapper. The clapper and the bowl's floor are harmless to touch: Wick can fall into the mouth and out of the bell.
        /// </summary>
        public static void SetShape(Boss boss, int pose)
        {
            var core = boss.Part("clapper") ?? new BossPart { Name = "clapper", IsCore = true };
            foreach (var old in new List<BossPart>(boss.Parts)) if (!old.Name.StartsWith("lamp")) boss.RemovePart(old);
            bool up = pose == UpPose;
            boss.Pose = pose;
            core.Harmless = true;
            core.Local = up ? new Rect(-1.2f, -1.6f, 2.4f, 2.2f) : new Rect(-1.2f, -0.6f, 2.4f, 2.2f);
            boss.AddPart(core);
            boss.AddPart(new BossPart { Name = "wall left", Local = new Rect(-HalfW, -HalfH, WallW, HalfH * 2f) });
            boss.AddPart(new BossPart { Name = "wall right", Local = new Rect(HalfW - WallW, -HalfH, WallW, HalfH * 2f) });
            boss.AddPart(new BossPart
            {
                Name = "base", Harmless = true,
                Local = new Rect(-HalfW + WallW, up ? -HalfH : HalfH - BaseH, (HalfW - WallW) * 2f, BaseH),
            });
        }

        /// <summary>True when the point is in the storey: Wick has climbed up to it.</summary>
        static bool InStorey(Vector2 wick, int storey) => wick.y >= Ceiling(storey - 1);

        static Vector2 MouthCentre(Boss boss, bool up) => boss.Centre + new Vector2(0f, up ? HalfH : -HalfH);

        static void Ring(Boss boss, Vector2 at, ref int step, bool delayed)
        {
            int n = T.bellRingBullets;
            int gapStart = Mathf.RoundToInt(step * T.bellRingTurn / (360f / n)) % n;
            step++;
            var launches = Patterns.RingWithGap(at, n, gapStart, T.bellRingGap, T.bellRingSpeed);
            if (delayed) for (int i = 0; i < launches.Length; i++) launches[i].delay = 0.35f;
            boss.Stage.Fire(launches);
        }

        // ------------------------------------------------------------------ phase 1: rising

        public sealed class Rising : BossPhase
        {
            float level, target, tollTimer, clock, slamLeft;
            bool told;
            int hitsSeen, ringStep;
            BossPart crush;

            /// <summary>Height of the rim above the floor.</summary>
            public float Level => level;
            public float Target => target;
            public int Tolls { get; private set; }
            public int Slams { get; private set; }
            public bool Slamming => slamLeft > 0f;

            public override void Enter(Boss boss)
            {
                SetShape(boss, UpPose);
                // Kokan's play-test: Wick has to jump over the lip and into the mouth to shoot the clapper, so in this
                // phase touching the bell does not hurt. Its rings and the ceiling crush still do.
                boss.Part("wall left").Harmless = true;
                boss.Part("wall right").Harmless = true;
                level = target = T.bellStartLevel;
                tollTimer = T.bellTollEvery;
                told = false;
                hitsSeen = boss.CoreHits;
                boss.Hidden = false;
                boss.Part("clapper").Open = true;
            }

            public override void Tick(Boss boss, float dt, Vector2 wick, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                clock += dt;
                float k = dt * speedScale * boss.HardRateScale;

                int hits = boss.CoreHits - hitsSeen;
                hitsSeen = boss.CoreHits;
                if (hits > 0 && !Slamming) target = Mathf.Max(T.bellMinLevel, target - hits * T.bellCoreSink);

                tollTimer -= k;
                if (!told && tollTimer <= T.bellTollTell)
                {
                    told = true;
                    var rim = MouthCentre(boss, true);
                    stage.Telegraph(TellKind.EdgeGlow, new Rect(rim.x - 1.5f, rim.y - 0.5f, 3f, 1f), T.bellTollTell, () => Toll(boss));
                }

                level = Mathf.MoveTowards(level, target, T.bellRiseSpeed * dt * speedScale);
                if (!Slamming && level >= T.bellCeilingLevel - 1e-3f) Slam(boss);
                if (slamLeft > 0f)
                {
                    slamLeft -= dt;
                    if (slamLeft <= 0f) RemoveCrush(boss);
                }
                boss.SetPosition(Mathf.Sin(clock * 0.7f) * SwayX, level - HalfH);
                if (crush != null) crush.Local = CrushRect(boss);
            }

            void Toll(Boss boss)
            {
                if (boss.Stage == null) return;
                Tolls++;
                told = false;
                tollTimer = T.bellTollEvery;
                boss.Stage.Impact(MouthCentre(boss, true), 0.5f);
                Ring(boss, MouthCentre(boss, true), ref ringStep, false);
                if (!Slamming) target = Mathf.Min(T.bellCeilingLevel, target + (boss.Hard ? T.bellTollLiftHard : T.bellTollLift));
            }

            /// <summary>From inside the bowl up to the ceiling, across the bell: anyone above the mouth is crushed.</summary>
            Rect CrushRect(Boss boss) => new Rect(-HalfW, HalfH - 2.6f, HalfW * 2f, Ceiling(0) - boss.Centre.y - HalfH + 2.6f);

            void Slam(Boss boss)
            {
                Slams++;
                slamLeft = T.bellSlamTime;
                target = T.bellCeilingLevel - T.bellSlamDrop;
                crush = new BossPart { Name = "crush" };
                crush.Local = CrushRect(boss);
                boss.AddPart(crush);
                boss.Stage?.Impact(MouthCentre(boss, true), 1.4f);
            }

            void RemoveCrush(Boss boss)
            {
                if (crush != null) boss.RemovePart(crush);
                crush = null;
            }

            public override void Exit(Boss boss) => RemoveCrush(boss);
        }

        // ------------------------------------------------------------------ phase 2: lights out

        public sealed class LightsOut : BossPhase
        {
            readonly float[] lit = new float[LampPos.Length];
            readonly float[] glow = new float[LampPos.Length];
            float tollTimer, riseT;
            Vector2 from;
            bool told, entered;
            int ringStep;

            public bool Arrived { get; private set; }
            public float Glow(int lamp) => glow[lamp];
            public bool Lit(int lamp) => lit[lamp] > 0f;

            /// <summary>How well lit a point is, 0 to 1: the strongest lamp's glow fading out toward the edge of its radius.</summary>
            public float LightAt(Vector2 p)
            {
                float best = 0f;
                float r = T.bellLampRadius;
                for (int i = 0; i < LampPos.Length; i++)
                {
                    if (glow[i] <= 0f) continue;
                    float edge = Mathf.Clamp01((r - Vector2.Distance(p, LampPos[i])) / (r * 0.35f));
                    best = Mathf.Max(best, glow[i] * edge);
                }
                return best;
            }

            public override void Enter(Boss boss)
            {
                SetShape(boss, UpPose);
                boss.Part("clapper").Open = false;
                boss.Hidden = false;
                boss.Tilt = 0f;
                from = boss.Centre;
                riseT = 0f;
                tollTimer = T.bellDarkTollEvery;
                told = false;
                entered = true;
                Arrived = false;
                for (int i = 0; i < lit.Length; i++) { lit[i] = 0f; glow[i] = 0f; AddLamp(boss, i); }
                SyncLamps(boss);
            }

            static Rect LampRect(int i) => new Rect(LampPos[i].x - 0.6f, LampPos[i].y - 0.5f, 1.2f, 1f);

            void AddLamp(Boss boss, int i)
            {
                var part = BossPart.WithHealth("lamp" + i, LampRect(i), 1);
                part.Harmless = true;
                part.Open = true;
                boss.AddPart(part);
            }

            static void SyncLamps(Boss boss)
            {
                for (int i = 0; i < LampPos.Length; i++)
                {
                    var part = boss.Part("lamp" + i);
                    if (part != null) part.Local = new Rect(LampRect(i).position - boss.Centre, LampRect(i).size);
                }
            }

            public override void Tick(Boss boss, float dt, Vector2 wick, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null || !entered) return;
                float k = dt * speedScale * boss.HardRateScale;
                float floorY = FloorTop(1) + HalfH;

                // It rises through the floor above to this storey, then waits for Wick to climb up.
                if (riseT < 1f)
                {
                    riseT = Mathf.Min(1f, riseT + dt / 1.2f);
                    var start = new Vector2(6f, floorY);
                    boss.SetPosition(Mathf.Lerp(from.x, start.x, riseT), Mathf.Lerp(from.y, start.y, Ease.OutQuad(riseT)));
                }
                else
                {
                    Arrived = Arrived || InStorey(wick, 1);
                    if (Arrived) Hunt(boss, dt, wick, speedScale, k, floorY);
                }
                TickLamps(boss, dt);
                var core = boss.Part("clapper");
                var clapper = core.World(boss).center;
                core.Open = Arrived && LightAt(clapper) >= 0.5f;
                SyncLamps(boss);
            }

            void Hunt(Boss boss, float dt, Vector2 wick, float speedScale, float k, float floorY)
            {
                float speed = T.bellHuntSpeed * boss.HardSpeedScale * speedScale;
                float x = Mathf.Clamp(Mathf.MoveTowards(boss.Centre.x, wick.x, speed * dt), -T.bellHuntLimit, T.bellHuntLimit);
                boss.SetPosition(x, floorY);
                tollTimer -= k;
                if (!told && tollTimer <= T.bellTollTell)
                {
                    told = true;
                    var rim = MouthCentre(boss, true);
                    boss.Stage.Telegraph(TellKind.EdgeGlow, new Rect(rim.x - 1.5f, rim.y - 0.5f, 3f, 1f), T.bellTollTell, () =>
                    {
                        if (boss.Stage == null) return;
                        told = false;
                        tollTimer = T.bellDarkTollEvery;
                        boss.Stage.Impact(MouthCentre(boss, true), 0.5f);
                        Ring(boss, MouthCentre(boss, true), ref ringStep, false);
                    });
                }
            }

            void TickLamps(Boss boss, float dt)
            {
                float time = boss.Hard ? T.bellLampTimeHard : T.bellLampTime;
                for (int i = 0; i < LampPos.Length; i++)
                {
                    var part = boss.Part("lamp" + i);
                    if (part != null && part.Broken)
                    {
                        boss.RemovePart(part);
                        lit[i] = time;
                        boss.EmitCue(BossCue.CoreOpen, LampPos[i]);
                    }
                    if (lit[i] > 0f)
                    {
                        lit[i] -= dt;
                        if (lit[i] <= 0f) { lit[i] = 0f; AddLamp(boss, i); }
                    }
                    float want = lit[i] > 1f ? 1f : lit[i] > 0f ? lit[i] : 0f;
                    glow[i] = Mathf.MoveTowards(glow[i], want, dt * 4f);
                }
            }

            public override void Exit(Boss boss)
            {
                for (int i = 0; i < LampPos.Length; i++) { var p = boss.Part("lamp" + i); if (p != null) boss.RemovePart(p); lit[i] = glow[i] = 0f; }
            }
        }

        // ------------------------------------------------------------------ phase 3: belfry

        public sealed class Belfry : BossPhase
        {
            float clock, nextEnd, riseT;
            Vector2 from;
            bool told, swinging;
            int ringStep;

            public static Vector2 Pivot => new Vector2(0f, Ceiling(2));
            public int Swings { get; private set; }
            public bool Swinging => swinging;
            /// <summary>The swing angle in degrees at a time since the swing began.</summary>
            public static float AngleAt(float t) => T.bellSwingAngle * Mathf.Sin(2f * Mathf.PI * t / T.bellSwingPeriod);
            public static Vector2 CentreAt(float angle) =>
                Pivot + new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), -Mathf.Cos(angle * Mathf.Deg2Rad)) * T.bellChainLength;

            public override void Enter(Boss boss)
            {
                SetShape(boss, DownPose);
                boss.Part("clapper").Open = false;
                boss.Hidden = false;
                from = boss.Centre;
                riseT = 0f;
                clock = 0f;
                nextEnd = T.bellSwingPeriod * 0.25f;
                told = swinging = false;
            }

            public override void Tick(Boss boss, float dt, Vector2 wick, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                if (riseT < 1f)
                {
                    riseT = Mathf.Min(1f, riseT + dt / 1.5f);
                    var bottom = CentreAt(0f);
                    boss.SetPosition(Mathf.Lerp(from.x, bottom.x, riseT), Mathf.Lerp(from.y, bottom.y, Ease.OutQuad(riseT)));
                    return;
                }
                if (!swinging)
                {
                    if (!InStorey(wick, 2)) return;
                    swinging = true;
                    boss.Part("clapper").Open = true;
                }
                clock += dt * speedScale * boss.HardSpeedScale;
                float angle = AngleAt(clock);
                boss.SetPosition(CentreAt(angle).x, CentreAt(angle).y);
                boss.Tilt = angle;

                if (!told && clock >= nextEnd - T.bellTollTell)
                {
                    told = true;
                    int side = Swings % 2 == 0 ? 1 : -1;
                    var end = CentreAt(side * T.bellSwingAngle);
                    stage.Telegraph(TellKind.RedShadow, new Rect(end.x - HalfW, end.y - HalfH, HalfW * 2f, HalfH * 2f), T.bellTollTell, () => Smash(boss));
                }
            }

            /// <summary>The bell reaches the end of its arc: a ring, and every platform tile it touches is smashed.</summary>
            void Smash(Boss boss)
            {
                if (boss.Stage == null) return;
                Swings++;
                told = false;
                nextEnd += T.bellSwingPeriod * 0.5f;
                var body = boss.Body;
                boss.Stage.Impact(boss.Centre, 1f);
                Ring(boss, boss.Centre, ref ringStep, false);
                if (boss.Hard) Ring(boss, boss.Centre, ref ringStep, true);
                var map = boss.Stage.Map;
                int floorRow = StageMap.StoreyRows * 2;
                for (int r = floorRow + 1; r < map.Rows; r++)
                    for (int c = 0; c < StageMap.Cols; c++)
                        if (map.Get(c, r).kind != TileKind.Empty && StageMap.CellRect(c, r).Overlaps(body))
                            boss.Stage.Arena.BreakTile(c, r);
            }

            public override void Exit(Boss boss) => boss.Tilt = 0f;
        }
    }
}
