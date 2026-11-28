using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 6, the final boss: the furnace that heats the whole run (design spec, World 6). Five storeys, five phases,
    /// one per storey, with lava rising from the bottom of the arena the whole fight and stopping at the bottom of
    /// storey 5. The hatch to the next storey opens when a phase ends. Phases 2, 4 and 5 are won on a segment of core
    /// health (12, 14, 18); phases 1 and 3 are won by breaking parts (the two elbows, the three bellows).
    ///
    /// Phase 1, Hammers (storey 1): two arms slam where Wick stands (red shadow first), each slam breaks the platform,
    /// sends a ground wave each way, throws a fan of sparks and raises a spike strip; the elbow glows for 2 s after.
    /// Phase 2, Pour (storey 2): the crucible pours a stream that sweeps one lane; the three wall valves, each turned
    /// by a shot, move the pour one lane over, and when all three are turned it runs into the cooling vat and the steam
    /// cracks the crucible open: the core shows for 4 s. Phase 3, Bellows (storey 3): three bellows blow fire columns
    /// up from the vent nearest Wick; their grills are open only between breaths. Phase 4, Quench (storey 4): the core
    /// flies between platform edges and opens for 3 s after each landing, with a spiral between. Phase 5, Heart
    /// (storey 5): all core, a turning spiral, aimed bursts and rings with a gap, faster as its health falls, on the
    /// last islands of floor.
    /// </summary>
    [Preserve]
    public sealed partial class CrucibleForge : BossDef
    {
        public const string ArenaName = "w6_crucible_forge";
        public const int StoreyCount = 5;

        /// <summary>Row of storey s's floor tile, and the y of its base (0 is the ground storey).</summary>
        public static float Base(int storey) => storey * (float)StageMap.StoreyRows;
        /// <summary>Where a storey's floor surface is: the ground for storey 0, the top of its floor row above.</summary>
        public static float Floor(int storey) => storey <= 0 ? 0f : Base(storey) + 1f;
        public static float Ceiling(int storey) => Base(storey) + StageMap.StoreyRows;
        /// <summary>The lava stops at the bottom of the top storey.</summary>
        public static float LavaStop => Base(StoreyCount - 1);

        /// <summary>The boss's body when the fight starts: the machine's heart, high over the first storey's middle.</summary>
        public static readonly Vector2 StartPoint = new Vector2(0f, 10f);

        public override int World => 6;
        public override string Name => "The Crucible Forge";
        public override Vector2 Size => new Vector2(6f, 4f);
        public override string ArenaId => ArenaName;
        public override Vector2? StartSpot => StartPoint;
        public override bool ContactFromParts => true;
        public override float Clock => Tuning.I.forgeClock;

        /// <summary>The cores that stay put or land where Wick can shoot them from the floor: the crucible's, and each landing in storey 4.</summary>
        public override IReadOnlyList<Vector2> CoreSpots
        {
            get
            {
                var spots = new List<Vector2> { Pour.CoreCentre };
                foreach (var s in Quench.Spots) spots.Add(s.Centre);
                return spots;
            }
        }

        public override PlaceholderArt.BossSprites Sprites(Theme theme) => ForgeArt.For(theme);

        /// <summary>It is already there: no slide in, the back wall just wakes up.</summary>
        public override Vector2? EntrancePosition(Boss boss, float k) => StartPoint;

        protected override BossPhase[] BuildPhases(bool hard) => new BossPhase[]
        {
            new Hammers { name = "Hammers", hp = 0, opensHatch = 0 },
            new Pour { name = "Pour", hp = 12, opensHatch = 1 },
            new Bellows { name = "Bellows", hp = 0, opensHatch = 2 },
            new Quench { name = "Quench", hp = 14, opensHatch = 3 },
            new Heart { name = "Heart", hp = 18 },
        };

        public override void BuildParts(Boss boss, bool hard)
        {
            boss.Visual = new ForgeRig(boss);
        }

        // ------------------------------------------------------------------ shared helpers

        static Tuning T => Tuning.I;

        /// <summary>A rectangle given in world units, as the boss's local part rectangle (parts are relative to its centre).</summary>
        static Rect Rel(Boss boss, float x, float y, float w, float h) => new Rect(x - boss.Centre.x, y - boss.Centre.y, w, h);

        static void ClearParts(Boss boss)
        {
            foreach (var p in new List<BossPart>(boss.Parts)) boss.RemovePart(p);
        }

        /// <summary>True when Wick is in the storey (a phase waits for him to climb up before it starts).</summary>
        static bool WickIn(Boss boss, int storey)
        {
            if (storey <= 0) return true;
            return boss.Stage.WickBox.center.y >= Base(storey);
        }

        static int HardHp(Boss boss, int hp) => boss.Hard ? Mathf.CeilToInt(hp * T.hardBossHpScale) : hp;

        static BossPart OpenPart(Boss boss, string name)
        {
            var p = boss.Part(name);
            if (p != null && !p.Broken) p.Open = true;
            return p;
        }

        // ------------------------------------------------------------------ phase 1: hammers

        /// <summary>
        /// Two arms from the side walls slam down where Wick stands. Each slam breaks the platform under him (or hits the
        /// floor), sends a ground wave both ways, throws a fan of sparks and raises a spike strip, and the elbow glows
        /// for forgeSlamRest seconds: shoot it from below. Break both elbows. The lava starts to rise when this phase
        /// begins.
        /// </summary>
        public sealed class Hammers : BossPhase
        {
            public const float HeadW = 3f, HeadH = 1.6f;
            public const float ElbowX = 13.6f, ElbowY = 8.4f, ElbowW = 2.2f, ElbowH = 1.5f;
            static readonly string[] ElbowNames = { "elbowL", "elbowR" };
            static readonly string[] HeadNames = { "headL", "headR" };

            enum ArmPhase { Idle, Tell, Down, Lift }

            sealed class Arm
            {
                public int index;
                public ArmPhase phase;
                public float timer, x, fromY, surface;
            }

            readonly Arm[] arms = { new Arm { index = 0 }, new Arm { index = 1 } };
            bool lavaStarted;
            float wait = 1f;
            int next;
            int maxElbowHp;

            /// <summary>How many slams have landed.</summary>
            public int Slams { get; private set; }
            /// <summary>The slam's hammer head for the rig: where it is while it is raised, telling or down. Null when not shown.</summary>
            public Vector2? HeadAt(int arm)
            {
                var a = arms[arm];
                switch (a.phase)
                {
                    case ArmPhase.Tell: return new Vector2(a.x, a.surface + 4.5f);
                    case ArmPhase.Down: return new Vector2(a.x, a.surface + HeadH * 0.5f);
                    default: return new Vector2((arm == 0 ? -1f : 1f) * 9f, 12f);
                }
            }

            static Tuning T => Tuning.I;

            public override void Enter(Boss boss)
            {
                boss.Hidden = false;
                boss.SetPosition(StartPoint.x, StartPoint.y);
                ClearParts(boss);
                maxElbowHp = HardHp(boss, T.forgeElbowHp);
                for (int i = 0; i < 2; i++)
                {
                    float x = (i == 0 ? -ElbowX - ElbowW * 0.5f : ElbowX - ElbowW * 0.5f);
                    boss.AddPart(BossPart.WithHealth(ElbowNames[i], Rel(boss, x, ElbowY, ElbowW, ElbowH), maxElbowHp));
                }
            }

            BossPart Elbow(Boss boss, int i) => boss.Part(ElbowNames[i]);

            bool ElbowBroken(Boss boss, int i)
            {
                var e = Elbow(boss, i);
                return e == null || e.Broken;
            }

            public override bool Done(Boss boss) => ElbowBroken(boss, 0) && ElbowBroken(boss, 1);

            public override float Fill(Boss boss)
            {
                float total = 0f;
                for (int i = 0; i < 2; i++) { var e = Elbow(boss, i); if (e != null) total += e.Hp; }
                return Mathf.Clamp01(total / Mathf.Max(1f, 2f * maxElbowHp));
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                if (!lavaStarted)
                {
                    lavaStarted = true;
                    stage.Arena?.StartRisingHazard(T.forgeLavaStart, T.forgeLavaSpeed * boss.HardSpeedScale, LavaStop);
                }
                float k = dt * speedScale * boss.HardRateScale;
                bool busy = false;
                foreach (var a in arms)
                {
                    TickArm(boss, a, k);
                    if (a.phase != ArmPhase.Idle) busy = true;
                }
                if (busy) return;
                wait -= k;
                if (wait > 0f) return;
                if (boss.Hard)
                {
                    // Both hammers come down together.
                    foreach (var a in arms) if (!ElbowBroken(boss, a.index)) Begin(boss, a);
                }
                else
                {
                    var a = arms[next];
                    next = 1 - next;
                    if (ElbowBroken(boss, a.index)) a = arms[next];
                    if (!ElbowBroken(boss, a.index)) Begin(boss, a);
                }
                wait = T.forgeArmGap;
            }

            void TickArm(Boss boss, Arm a, float k)
            {
                if (a.phase == ArmPhase.Down)
                {
                    a.timer -= k;
                    if (a.timer > 0f) return;
                    var e = Elbow(boss, a.index);
                    if (e != null) e.Open = false;
                    var head = boss.Part(HeadNames[a.index]);
                    if (head != null) boss.RemovePart(head);
                    a.phase = ArmPhase.Lift;
                    a.timer = 0.4f;
                }
                else if (a.phase == ArmPhase.Lift)
                {
                    a.timer -= k;
                    if (a.timer <= 0f) a.phase = ArmPhase.Idle;
                }
            }

            /// <summary>Locks where Wick stands, shows the red shadow there, and slams when it ends.</summary>
            void Begin(Boss boss, Arm a)
            {
                var stage = boss.Stage;
                var wick = stage.WickBox;
                a.x = Mathf.Clamp(wick.center.x, -14f, 14f);
                a.fromY = wick.yMin + 0.05f;
                a.surface = stage.Map.FloorBelow(a.x, a.fromY);
                a.phase = ArmPhase.Tell;
                var shadow = new Rect(a.x - HeadW * 0.5f, a.surface, HeadW, 0.4f);
                stage.Telegraph(TellKind.RedShadow, shadow, T.forgeSlamTell, () => Slam(boss, a));
            }

            /// <summary>
            /// The hammer lands. On a platform it breaks the tiles under it and a spike strip rises on the surface below; on
            /// the floor the strip rises there. Ground waves run both ways from the edges of the head, and sparks fan up.
            /// </summary>
            void Slam(Boss boss, Arm a)
            {
                var stage = boss.Stage;
                if (a.phase != ArmPhase.Tell) return;
                var map = stage.Map;
                var arena = stage.Arena;
                int half = Mathf.Max(0, T.forgeSlamHalfCols);
                int c = StageMap.Col(a.x);
                int row = Mathf.RoundToInt(a.surface) - 1; // the tile it hit; -1 is the ground
                bool platform = row >= 0 && row < StageMap.StoreyRows - 1; // never a storey's cap row
                Slams++;

                var waves = new List<Launch>();
                foreach (int dir in new[] { -1, 1 })
                    waves.AddRange(Patterns.GroundWave(a.surface, StageMap.CenterX(Mathf.Clamp(c + dir * (half + 1), 0, StageMap.Cols - 1)), dir));
                stage.Fire(waves.ToArray());

                if (platform)
                {
                    for (int cc = c - half; cc <= c + half; cc++)
                    {
                        var cell = map.Get(cc, row);
                        if (cell.kind != TileKind.Empty) arena?.BreakTile(cc, row);
                    }
                    float below = map.FloorBelow(a.x, a.surface - 0.05f);
                    int belowRow = Mathf.RoundToInt(below) - 1;
                    RaiseStrip(arena, c, half, belowRow);
                }
                else
                {
                    RaiseStrip(arena, c, half, -1);
                }

                var from = new Vector2(a.x, a.surface + HeadH);
                stage.Fire(Patterns.Fan(from, from + Vector2.up * 5f, T.bulletSpeed, T.forgeSparkCount, T.forgeSparkSpread));
                stage.Impact(new Vector2(a.x, a.surface), 1f);
                boss.EmitCue(BossCue.EntranceLand, new Vector2(a.x, a.surface));

                var head = new BossPart { Name = HeadNames[a.index], Local = Rel(boss, a.x - HeadW * 0.5f, a.surface, HeadW, HeadH) };
                boss.AddPart(head);
                var elbow = OpenPart(boss, ElbowNames[a.index]);
                if (elbow != null && elbow.Open) boss.EmitCue(BossCue.CoreOpen, elbow.World(boss).center);
                a.phase = ArmPhase.Down;
                a.timer = T.forgeSlamRest;
            }

            static void RaiseStrip(ArenaEvents arena, int c, int half, int row)
            {
                if (arena == null) return;
                if (!arena.AddSpikeStrip(c - half, row, half * 2 + 1)) arena.AddSpikeStrip(c, row, 1);
            }

            public override void Exit(Boss boss)
            {
                foreach (var name in HeadNames)
                {
                    var head = boss.Part(name);
                    if (head != null) boss.RemovePart(head);
                }
                foreach (var a in arms) a.phase = ArmPhase.Idle;
            }
        }

        // ------------------------------------------------------------------ phase 2: pour

        /// <summary>
        /// The crucible tips and pours a stream that sweeps one lane of the storey, and throws molten drops at Wick.
        /// Three valves on the walls, each turned by a shot, move the pour one lane over per valve; with all three turned
        /// it runs into the cooling vat and the steam cracks the crucible open: its core shows for forgeCoreOpen seconds.
        /// </summary>
        public sealed class Pour : BossPhase
        {
            public const int Storey = 1;
            /// <summary>Middle of the pour's lane for 0, 1, 2 and 3 valves turned; lane 3 is the cooling vat.</summary>
            public static readonly float[] LaneX = { -6f, -1f, 4f, 10f };
            public static readonly float[] ValveX = { -14.5f, -9.5f, 14.5f };
            public const int VatLane = 3;
            public const float VatMinX = 7.5f, VatMaxX = 12.5f;
            public static readonly Vector2 CoreCentre = new Vector2(0f, 22.5f);
            public const float CoreSize = 2.4f;

            enum State { Rest, Tell, Sweep, Steam, Cracked }

            State state = State.Rest;
            float timer = 1f, dropClock = 1.5f;
            int sweepDir = 1;

            /// <summary>The lane the current (or last) pass runs along.</summary>
            public int Lane { get; private set; }
            /// <summary>How many passes have swept.</summary>
            public int Passes { get; private set; }
            /// <summary>How many times the vat has cracked the crucible.</summary>
            public int Cracks { get; private set; }
            public bool Cracked => state == State.Cracked;
            /// <summary>True from the tell to the end of a sweep (the rig tips the crucible).</summary>
            public bool Pouring => state == State.Tell || state == State.Sweep || state == State.Steam;

            static Tuning T => Tuning.I;

            public override void Enter(Boss boss)
            {
                boss.Hidden = false;
                boss.SetPosition(CoreCentre.x, CoreCentre.y);
                ClearParts(boss);
                // The core is first, so a harpoon that touches it counts it before the shell around it.
                boss.AddPart(new BossPart { Name = "core", Local = Rel(boss, CoreCentre.x - CoreSize * 0.5f, CoreCentre.y - CoreSize * 0.5f, CoreSize, CoreSize), IsCore = true });
                boss.AddPart(new BossPart { Name = "rimL", Local = Rel(boss, -3.4f, 21.3f, 2.2f, 3.6f) });
                boss.AddPart(new BossPart { Name = "rimR", Local = Rel(boss, 1.2f, 21.3f, 2.2f, 3.6f) });
                boss.AddPart(new BossPart { Name = "lid", Local = Rel(boss, -3.4f, 24.9f, 6.8f, 1f) });
                for (int i = 0; i < ValveX.Length; i++)
                {
                    var valve = BossPart.WithHealth("valve" + i, Rel(boss, ValveX[i] - 0.8f, 21.8f, 1.6f, 1.6f), 1);
                    valve.Harmless = true;
                    valve.Open = true;
                    boss.AddPart(valve);
                }
                state = State.Rest;
                timer = 1f;
            }

            /// <summary>How many valves have been turned (hit once).</summary>
            public int Turned(Boss boss)
            {
                int n = 0;
                for (int i = 0; i < ValveX.Length; i++)
                {
                    var v = boss.Part("valve" + i);
                    if (v != null && v.Broken) n++;
                }
                return n;
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null || !WickIn(boss, Storey)) return;
                float k = dt * speedScale * boss.HardRateScale;
                switch (state)
                {
                    case State.Rest:
                        dropClock -= k;
                        if (dropClock <= 0f)
                        {
                            dropClock = T.forgeDropGap;
                            ThrowDrops(boss);
                        }
                        timer -= k;
                        if (timer <= 0f) StartPass(boss);
                        break;
                    case State.Sweep:
                        timer -= k;
                        if (timer <= 0f) { state = State.Rest; timer = T.forgePourRest; }
                        break;
                    case State.Steam:
                        timer -= k;
                        if (timer <= 0f) Crack(boss);
                        break;
                    case State.Cracked:
                        timer -= k;
                        if (timer <= 0f) Mend(boss);
                        break;
                }
            }

            /// <summary>Molten drops from the spout, aimed at Wick, told by a glow at the spout.</summary>
            void ThrowDrops(Boss boss)
            {
                var stage = boss.Stage;
                var spout = boss.Centre + new Vector2(2.2f, -0.2f);
                var glow = new Rect(spout.x - 0.5f, spout.y - 0.5f, 1f, 1f);
                int count = T.forgeDropCount + (boss.Hard ? 1 : 0);
                stage.Telegraph(TellKind.EdgeGlow, glow, 0.6f, () =>
                    stage.Fire(Patterns.Burst(spout, stage.WickBox.center, T.bulletSpeed, count, 0.25f)));
            }

            /// <summary>Lights the lane the valves have set, drops a Gloop from the pipe, and sweeps when the tell ends.</summary>
            void StartPass(Boss boss)
            {
                var stage = boss.Stage;
                Lane = Mathf.Min(Turned(boss), VatLane);
                state = State.Tell;
                var lane = new Rect(LaneX[Lane] - T.forgePourHalfWidth, Floor(Storey), T.forgePourHalfWidth * 2f, 0.4f);
                stage.Telegraph(TellKind.RedShadow, lane, T.forgePourTell, () => Sweep(boss));
                if (stage.BubblesAlive < T.bossMaxBubbles)
                    stage.Arena?.FirePipe(PipeSpot.TopMiddle, T.forgePipeTier, Storey);
            }

            void Sweep(Boss boss)
            {
                if (state != State.Tell) return;
                Passes++;
                float cx = LaneX[Lane];
                float hw = T.forgePourHalfWidth;
                float speed = T.forgePourSpeed * boss.HardSpeedScale;
                sweepDir = -sweepDir;
                boss.Stage.Fire(new[] { Patterns.SweepStream(cx - hw * sweepDir, cx + hw * sweepDir, speed, Floor(Storey)) });
                boss.Stage.Puff(new Vector2(cx, Floor(Storey) + 0.3f));
                if (Lane == VatLane)
                {
                    state = State.Steam;
                    timer = T.forgeVatTime;
                }
                else
                {
                    state = State.Sweep;
                    timer = hw * 2f / speed;
                }
            }

            /// <summary>The pour ran into the vat: steam cracks the crucible and the core shows.</summary>
            void Crack(Boss boss)
            {
                Cracks++;
                state = State.Cracked;
                timer = T.forgeCoreOpen;
                var core = boss.Part("core");
                if (core != null) core.Open = true;
                boss.Opening = false;
                boss.CoreHits = 0;
                boss.PopVisual(new Vector2(1.1f, 0.9f), 0.2f);
                boss.EmitCue(BossCue.CoreOpen, boss.Centre);
                boss.Stage.Puff(new Vector2((VatMinX + VatMaxX) * 0.5f, Floor(Storey) + 1f));
                boss.Stage.Puff(boss.Centre);
            }

            /// <summary>The core shuts and the valves swing back.</summary>
            void Mend(Boss boss)
            {
                var core = boss.Part("core");
                if (core != null) core.Open = false;
                boss.EmitCue(BossCue.CoreShut, boss.Centre);
                for (int i = 0; i < ValveX.Length; i++)
                {
                    var v = boss.Part("valve" + i);
                    if (v == null) continue;
                    v.Hp = v.MaxHp;
                    v.Open = true;
                }
                state = State.Rest;
                timer = T.forgePourRest;
            }

            public override void Exit(Boss boss)
            {
                boss.CloseAllParts();
            }
        }
    }
}
