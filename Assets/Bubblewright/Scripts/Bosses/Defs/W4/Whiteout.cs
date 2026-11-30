using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 4, the siege boss: a huge frost siege tank, about half the screen wide (design spec, World 4). Only the reactor
    /// on the back of its turret hurts it; the front, the treads and everything else are armour. It faces the way it drives,
    /// so the reactor is always at the back.
    ///
    /// Phase 1, Assault (8): it crashes in under Wick, who starts up on the gallery, and crosses the whole floor crushing
    /// every tile in the rows its hull fills (the low ledges); it comes back from either side after an edge glow. Once each
    /// crossing it brakes for 2.2 s with the reactor right under a window of the gallery. Its turret lobs frost shells in
    /// pairs at wherever Wick stands, the gallery included (each leaves an ice block). The reactor is open while it crosses.
    /// Phase 2, Siege (10): it backs into the right wall, rear to the room, with the reactor under the window beside the
    /// ladder top, and drops three coolant pods on the floor in front of its rear projector. A freeze beam follows Wick's
    /// height, stops at the first pod or tile and leaves ice blocks that melt after 10 s; a pod the beam rests on long enough
    /// freezes and cracks. Slow homing ice missiles. With all three cracked the reactor overheats and opens for 6 s: up the
    /// ladder and down through the window. Phase 3, Overdrive (10): it races end to end faster each pass, spraying a spiral
    /// from the turret, keeping the floor icy; at each end it vents a column of heat straight up from its exhaust while the
    /// reactor stays open: shoot from beside the exhaust, never over it.
    /// </summary>
    [Preserve]
    public sealed class Whiteout : BossDef
    {
        public const string ArenaName = "w4_whiteout_gallery";

        /// <summary>The body in units from its centre (the sprite faces left; facing right mirrors it).</summary>
        public const float HalfLength = 7.9f;
        public const float HalfHeight = 3.6f;

        /// <summary>The reactor's centre and size, the exhaust's top and the turret's middle, facing left.</summary>
        public static readonly Vector2 ReactorLocal = new Vector2(5.2f, 1.9f);
        public static readonly Vector2 ReactorSize = new Vector2(1.8f, 1.4f);
        public static readonly Vector2 ExhaustLocal = new Vector2(6.9f, 2.45f);
        public static readonly Vector2 TurretLocal = new Vector2(1.5f, 1.7f);
        /// <summary>The front end of the cannon (the beam's start) and the missile pod's middle, facing left.</summary>
        public static readonly Vector2 MuzzleLocal = new Vector2(-HalfLength, 1.9f);
        public static readonly Vector2 PodLauncherLocal = new Vector2(3.5f, 3.0f);

        /// <summary>X of the three coolant pods it drops in phase 2, nearest the tank first; they stand on the floor.</summary>
        public static readonly float[] PodX = { -3.6f, -5.6f, -7.6f };
        public const float PodWidth = 1.4f, PodHeight = 1.1f;

        public override int World => 4;
        public override string Name => "The Whiteout";
        public override Vector2 Size => new Vector2(HalfLength * 2f, HalfHeight * 2f);
        public override string ArenaId => ArenaName;
        public override Vector2? StartSpot => new Vector2(0f, HalfHeight);
        public override bool ContactFromParts => true;
        public override PlaceholderArt.BossSprites Sprites(Theme theme) => WhiteoutArt.For(theme);

        /// <summary>
        /// The reactor positions Wick must be able to shoot at: at the two ends of phase 3, and backed into the right wall in
        /// phase 2 (the same spot as the right end).
        /// </summary>
        public override IReadOnlyList<Vector2> CoreSpots => new[]
        {
            ReactorWorld(-Tuning.I.HalfWidth + HalfLength, false),
            ReactorWorld(Tuning.I.HalfWidth - HalfLength, true),
        };

        protected override BossPhase[] BuildPhases(bool hard) => new BossPhase[]
        {
            new Assault { name = "Assault", hp = 8 },
            new Siege { name = "Siege", hp = 10 },
            new Overdrive { name = "Overdrive", hp = 10 },
        };

        public override void BuildParts(Boss boss, bool hard) => SetFacing(boss, false);

        /// <summary>It smashes in through the right side and rolls to the middle; its first move is to keep going left.</summary>
        public override Vector2? EntrancePosition(Boss boss, float k)
        {
            boss.Hidden = false;
            float startX = Tuning.I.HalfWidth + HalfLength + 0.5f;
            return new Vector2(Mathf.Lerp(startX, 0f, k), HalfHeight);
        }

        // ------------------------------------------------------------------ geometry

        /// <summary>A rectangle given for the tank facing left, mirrored about its centre when it faces right.</summary>
        static Rect Local(float x, float y, float w, float h, bool faceRight) => faceRight ? new Rect(-x - w, y, w, h) : new Rect(x, y, w, h);

        static Vector2 Mirror(Vector2 v, bool faceRight) => faceRight ? new Vector2(-v.x, v.y) : v;

        /// <summary>The reactor's world centre for a tank whose centre stands at centreX on the floor.</summary>
        public static Vector2 ReactorWorld(float centreX, bool faceRight) =>
            new Vector2(centreX, HalfHeight) + Mirror(ReactorLocal, faceRight);

        public static Vector2 ExhaustTop(Boss boss) => boss.Centre + Mirror(ExhaustLocal, boss.Flip);
        public static Vector2 Turret(Boss boss) => boss.Centre + Mirror(TurretLocal, boss.Flip);
        public static Vector2 Muzzle(Boss boss) => boss.Centre + Mirror(MuzzleLocal, boss.Flip);
        public static Vector2 PodLauncher(Boss boss) => boss.Centre + Mirror(PodLauncherLocal, boss.Flip);
        /// <summary>The freeze projector on its rear (phase 2 backs into the wall, so the beam goes out into the room) and the way the beam goes.</summary>
        public static Vector2 BeamOrigin(Boss boss) => boss.Centre + Mirror(new Vector2(HalfLength, 1.0f), boss.Flip);
        public static int BeamDir(Boss boss) => boss.Flip ? -1 : 1;

        /// <summary>
        /// Gives the boss its parts facing left or right. The reactor is always the first part, so a shot that touches it and
        /// its neighbour counts as the reactor; it keeps its Open state. Closed, the reactor is armour.
        /// </summary>
        public static void SetFacing(Boss boss, bool faceRight)
        {
            var reactor = boss.Part("reactor") ?? new BossPart { Name = "reactor", IsCore = true };
            var beam = boss.Part("beam");
            foreach (var old in new List<BossPart>(boss.Parts)) boss.RemovePart(old);
            boss.Flip = faceRight;
            reactor.Local = Local(ReactorLocal.x - ReactorSize.x * 0.5f, ReactorLocal.y - ReactorSize.y * 0.5f, ReactorSize.x, ReactorSize.y, faceRight);
            boss.AddPart(reactor);
            boss.AddPart(new BossPart { Name = "turret", Local = Local(-1.6f, 0.6f, 5.9f, 2.0f, faceRight) });
            boss.AddPart(new BossPart { Name = "pod", Local = Local(2.2f, 2.6f, 2.6f, 0.8f, faceRight) });
            boss.AddPart(new BossPart { Name = "cannon", Local = Local(-HalfLength, 1.1f, 6.4f, 1.2f, faceRight) });
            boss.AddPart(new BossPart { Name = "hull", Local = Local(-7.4f, -2.0f, 15.0f, 2.6f, faceRight) });
            boss.AddPart(new BossPart { Name = "fins", Local = Local(5.9f, -2.0f, 2.0f, 4.2f, faceRight) });
            boss.AddPart(new BossPart { Name = "treads", Local = Local(-HalfLength, -HalfHeight, HalfLength * 2f, 1.6f, faceRight) });
            if (beam != null) boss.AddPart(beam);
        }

        static void SetReactor(Boss boss, bool open, bool announce = true)
        {
            var reactor = boss.Part("reactor");
            if (reactor == null) return;
            bool was = reactor.Open;
            reactor.Open = open;
            if (open == was || !announce) return;
            var at = reactor.World(boss).center;
            boss.PopVisual(open ? new Vector2(1.04f, 0.96f) : new Vector2(1.03f, 0.98f), 0.14f);
            boss.EmitCue(open ? BossCue.CoreOpen : BossCue.CoreShut, at);
        }

        // ------------------------------------------------------------------ what it does to the arena

        /// <summary>
        /// Crushes every tile in the rows its hull fills (rows 0 up to whiteoutCrushRows - 1) in the columns between xMin
        /// and xMax; a ledge above those rows is untouched, and so is a ladder. Returns how many tiles went.
        /// </summary>
        public static int Crush(ArenaEvents arena, StageMap map, float xMin, float xMax)
        {
            if (arena == null || map == null) return 0;
            int c0 = Mathf.Max(0, StageMap.Col(xMin));
            int c1 = Mathf.Min(StageMap.Cols - 1, StageMap.Col(xMax - 0.001f));
            int rows = Mathf.Min(Tuning.I.whiteoutCrushRows, map.Rows);
            int broken = 0;
            for (int c = c0; c <= c1; c++)
                for (int r = 0; r < rows; r++)
                    if (map.Get(c, r).kind != TileKind.Empty && arena.BreakTile(c, r)) broken++;
            return broken;
        }

        /// <summary>A coolant pod standing on the floor. The beam must rest on it for whiteoutPodFreeze seconds to crack it.</summary>
        public sealed class Pod
        {
            public float X;
            public float Freeze;
            public bool Cracked;
            public Rect Rect => new Rect(X - PodWidth * 0.5f, 0f, PodWidth, PodHeight);
        }

        /// <summary>
        /// Where the freeze beam ends: it starts at fromX and goes dir (-1 left, +1 right) along a band of the given height
        /// centred on y until the first solid tile, uncracked pod or wall. Ice blocks do not stop it (they are its own work).
        /// hit is the pod it ended on, or null.
        /// </summary>
        public static float TraceBeam(StageMap map, float fromX, int dir, float y, float height, IList<Pod> pods, out Pod hit)
        {
            hit = null;
            float half = Tuning.I.HalfWidth;
            float end = dir > 0 ? half : -half;
            float lo = y - height * 0.5f, hi = y + height * 0.5f;
            int rowLo = Mathf.Max(0, StageMap.Row(lo)), rowHi = Mathf.Max(rowLo, StageMap.Row(hi));
            if (map != null)
            {
                for (int c = StageMap.Col(fromX); c >= 0 && c < StageMap.Cols; c += dir)
                {
                    bool solid = false;
                    for (int r = rowLo; r <= rowHi && !solid; r++)
                        solid = map.IsSolid(c, r) && map.Get(c, r).surface != Surface.Ice;
                    if (!solid) continue;
                    var cell = StageMap.CellRect(c, 0);
                    float edge = dir > 0 ? cell.xMin : cell.xMax;
                    if ((edge - fromX) * dir <= 0f) continue; // behind the muzzle
                    end = edge;
                    break;
                }
            }
            if (pods != null)
                foreach (var pod in pods)
                {
                    if (pod.Cracked) continue;
                    var r = pod.Rect;
                    if (r.yMax <= lo || r.yMin >= hi) continue;
                    float edge = dir > 0 ? r.xMin : r.xMax;
                    if ((edge - fromX) * dir <= 0f || (end - edge) * dir < 0f) continue;
                    end = edge;
                    hit = pod;
                }
            return end;
        }

        /// <summary>
        /// Leaves ice where the beam ends: a block in each row of its band, in the cell just in front of what it hit. They melt
        /// after whiteoutIceLife seconds. Returns how many blocks were added.
        /// </summary>
        public static int PlaceBeamIce(ArenaEvents arena, float endX, int dir, float y, float height)
        {
            if (arena == null) return 0;
            int col = Mathf.Clamp(StageMap.Col(endX - dir * 0.5f), 0, StageMap.Cols - 1);
            int rowLo = Mathf.Max(0, StageMap.Row(y - height * 0.5f)), rowHi = Mathf.Max(rowLo, StageMap.Row(y + height * 0.5f));
            int added = 0;
            for (int r = rowLo; r <= rowHi; r++)
                if (arena.AddTempTile(col, r, TileKind.Solid, Surface.Ice, Tuning.I.whiteoutIceLife)) added++;
            return added;
        }

        /// <summary>The column of heat that stands on the exhaust: a stream with its base at the exhaust's top that goes straight up.</summary>
        public static Launch ExhaustBlast(Vector2 exhaustTop) => new Launch
        {
            kind = BulletKind.Stream,
            position = exhaustTop,
            velocity = Vector2.zero,
            life = Tuning.I.whiteoutVentTime,
        };

        /// <summary>True when a box touches the column of an exhaust blast standing on exhaustTop: directly above it, never beside or below.</summary>
        public static bool BlastHurts(Vector2 exhaustTop, Rect box) =>
            Bullet.Flight.FromLaunch(ExhaustBlast(exhaustTop)).Overlaps(box);

        /// <summary>A frost shell lobbed from the muzzle that comes down at (x, y), on the floor or up on the gallery, and leaves an ice block there.</summary>
        static Launch FrostShell(Boss boss, float x, float y)
        {
            var stage = boss.Stage;
            return Patterns.ArcingShell(Muzzle(boss), new Vector2(x, y), at =>
            {
                var arena = stage?.Arena;
                if (arena == null) return;
                int c = Mathf.Clamp(StageMap.Col(at.x), 0, StageMap.Cols - 1);
                int r = Mathf.Max(0, StageMap.Row(at.y));
                if (!arena.AddTempTile(c, r, TileKind.Solid, Surface.Ice, Tuning.I.whiteoutIceLife))
                    arena.AddTempTile(c, r + 1, TileKind.Solid, Surface.Ice, Tuning.I.whiteoutIceLife);
            });
        }

        /// <summary>A pair of frost shells at Wick: each told by a red shadow where it will come down, then lobbed.</summary>
        static void FireShellPair(Boss boss)
        {
            var stage = boss.Stage;
            if (stage == null) return;
            float x = stage.WickBox.center.x;
            float feet = Mathf.Max(0f, stage.WickBox.yMin); // wherever he stands: the floor, a ledge or the gallery
            float half = Tuning.I.whiteoutShellSpread * 0.5f;
            float edge = Tuning.I.HalfWidth - 0.8f;
            foreach (float landing in new[] { Mathf.Clamp(x - half, -edge, edge), Mathf.Clamp(x + half, -edge, edge) })
            {
                float at = landing;
                stage.Telegraph(TellKind.RedShadow, new Rect(at - 0.8f, feet, 1.6f, 0.4f), Tuning.I.whiteoutShellTell,
                    () => boss.Stage?.Fire(new[] { FrostShell(boss, at, feet + 0.4f) }));
            }
        }

        static bool OnScreen(Boss boss) => Mathf.Abs(boss.Centre.x) < Tuning.I.HalfWidth + HalfLength - 2f;

        /// <summary>True when the boss's centre is far enough out that the whole tank is off the screen.</summary>
        static bool OffScreen(Boss boss) => Mathf.Abs(boss.Centre.x) > Tuning.I.HalfWidth + HalfLength + 0.5f;

        // ------------------------------------------------------------------ phase 1: assault

        /// <summary>Crosses the floor again and again from either side, crushing the low ledges, firing frost shells in pairs.</summary>
        public sealed class Assault : BossPhase
        {
            enum State { Rolling, Halt, Wait, Tell }

            State state;
            bool told, halted;
            int dir = -1, nextSide;
            float timer, shellClock, spark;

            /// <summary>Crossings finished: it went off the screen on the far side.</summary>
            public int Charges { get; private set; }
            public bool Crossing => state == State.Rolling || state == State.Halt;
            /// <summary>True while it has stopped mid-crossing with the reactor under a window of the gallery.</summary>
            public bool Halted => state == State.Halt;
            /// <summary>Crossings in which it halted under a window.</summary>
            public int Halts { get; private set; }

            static Tuning T => Tuning.I;

            public override void Enter(Boss boss)
            {
                // It came in from the right, rolling left: it carries on straight across.
                Charges = 0;
                Halts = 0;
                halted = false;
                dir = -1;
                state = State.Rolling;
                shellClock = T.whiteoutShellEvery;
                boss.Hidden = false;
                boss.ClearAnticipate();
                SetFacing(boss, false);
                SetReactor(boss, true, announce: false);
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                switch (state)
                {
                    case State.Rolling:
                        Roll(boss, dt, speedScale);
                        break;
                    case State.Halt:
                        // It brakes under a window, the turret still firing, then rolls on.
                        timer -= dt * speedScale;
                        boss.Tilt = Mathf.Sin(timer * 20f) * 0.4f;
                        Shells(boss, dt);
                        if (timer <= 0f) { state = State.Rolling; boss.Tilt = 0f; }
                        break;
                    case State.Wait:
                        timer -= dt * speedScale;
                        if (timer <= 0f) { state = State.Tell; told = false; }
                        break;
                    case State.Tell:
                        if (told) break;
                        told = true;
                        StartTell(boss);
                        break;
                }
            }

            public override void Exit(Boss boss)
            {
                // Wherever it was, it stands in view for the stagger.
                float end = Tuning.I.HalfWidth - HalfLength;
                boss.Hidden = false;
                boss.Tilt = 0f;
                boss.SetPosition(Mathf.Clamp(boss.Centre.x, -end, end), HalfHeight);
                SetReactor(boss, false, announce: false);
            }

            void Roll(Boss boss, float dt, float speedScale)
            {
                var stage = boss.Stage;
                float x = boss.Centre.x + dir * T.whiteoutChargeSpeed * boss.HardSpeedScale * speedScale * dt;
                boss.SetPosition(x, HalfHeight + Mathf.Abs(Mathf.Sin(x * 3.1f)) * 0.04f);
                boss.Tilt = -dir * 0.8f;
                if (Crush(stage.Arena, stage.Map, x - HalfLength, x + HalfLength) > 0)
                {
                    stage.Impact(new Vector2(x + dir * HalfLength, 1f), 0.6f);
                    boss.PopVisual(new Vector2(1.02f, 0.98f), 0.08f);
                }
                spark -= dt;
                if (spark <= 0f && !OffScreen(boss))
                {
                    spark = 0.09f;
                    boss.EmitCue(BossCue.ChargeSpark, new Vector2(Mathf.Clamp(x - dir * HalfLength * 0.8f, -T.HalfWidth, T.HalfWidth), 0.1f));
                }
                Shells(boss, dt);
                if (!halted)
                {
                    // Once per crossing it brakes with the reactor right under a window of the gallery.
                    float stop = -dir * T.whiteoutHaltReactorX;
                    float rx = ReactorWorld(x, dir > 0).x;
                    if ((rx - stop) * dir >= 0f)
                    {
                        halted = true;
                        Halts++;
                        boss.SetPosition(x - (rx - stop), HalfHeight);
                        boss.PopVisual(new Vector2(1.06f, 0.95f), 0.18f);
                        boss.Stage.Impact(new Vector2(boss.Centre.x + dir * HalfLength, 0.5f), 0.5f);
                        state = State.Halt;
                        timer = T.whiteoutHaltTime;
                        return;
                    }
                }
                if (!OffScreen(boss) || x * dir < 0f) return;
                // Off the far side: out of sight until the next charge.
                Charges++;
                boss.Hidden = true;
                boss.Tilt = 0f;
                SetReactor(boss, false, announce: false);
                nextSide = Random.value < 0.5f ? -1 : 1;
                if (boss.Hard) nextSide = dir > 0 ? 1 : -1; // it comes back at once from the side it just went off
                state = State.Wait;
                timer = boss.Hard ? 0f : T.whiteoutChargePause;
            }

            void Shells(Boss boss, float dt)
            {
                shellClock -= dt;
                if (shellClock > 0f || !OnScreen(boss)) return;
                shellClock = T.whiteoutShellEvery;
                FireShellPair(boss);
            }

            /// <summary>The screen edge it will come in from glows, then it charges.</summary>
            void StartTell(Boss boss)
            {
                int side = nextSide;
                float half = T.HalfWidth;
                var edge = side < 0 ? new Rect(-half, 0f, 1.2f, 6f) : new Rect(half - 1.2f, 0f, 1.2f, 6f);
                boss.EmitCue(BossCue.ChargeWarn, edge.center);
                boss.Stage.Telegraph(TellKind.EdgeGlow, edge, T.whiteoutChargeTell, () => StartCharge(boss, side));
            }

            void StartCharge(Boss boss, int side)
            {
                dir = side < 0 ? 1 : -1; // from the left edge it rolls right
                SetFacing(boss, dir > 0);
                boss.Hidden = false;
                boss.SetPosition(-dir * (T.HalfWidth + HalfLength + 0.5f), HalfHeight);
                SetReactor(boss, true, announce: false);
                halted = false;
                boss.PopVisual(new Vector2(1.10f, 0.92f), 0.18f);
                boss.EmitCue(BossCue.ChargeStart, new Vector2(side < 0 ? -T.HalfWidth + 0.5f : T.HalfWidth - 0.5f, 1.5f));
                shellClock = T.whiteoutShellEvery * 0.6f;
                state = State.Rolling;
            }
        }

        // ------------------------------------------------------------------ phase 2: siege

        /// <summary>Anchors at the right wall, drops three coolant pods, and sweeps a freeze beam at Wick; frozen pods open the reactor.</summary>
        public sealed class Siege : BossPhase
        {
            enum State { Drive, Settle, BeamTell, Beam, Rest, Overheat }

            const int MaxBeamMarkers = 20;

            State state;
            bool told;
            float timer, beamY, iceClock, lock0;
            int shownBeam;

            public List<Pod> Pods { get; } = new List<Pod>();
            public bool BeamOn => state == State.Beam;
            /// <summary>Where the beam ends now (meaningful while BeamOn).</summary>
            public float BeamEndX { get; private set; }
            public float BeamY => beamY;
            public bool Overheating => state == State.Overheat;
            public bool Anchored => state != State.Drive;
            public int Cracked
            {
                get
                {
                    int n = 0;
                    foreach (var p in Pods) if (p.Cracked) n++;
                    return n;
                }
            }

            static Tuning T => Tuning.I;

            public override void Enter(Boss boss)
            {
                // It backs in from off the right edge and anchors against the right wall, rear to the room: the reactor ends up
                // under the window beside the ladder top, and the freeze projector on its rear faces the pods.
                boss.Hidden = false;
                boss.ClearAnticipate();
                boss.Tilt = 0f;
                SetFacing(boss, true);
                SetReactor(boss, false, announce: false);
                boss.SetPosition(T.HalfWidth + HalfLength + 0.5f, HalfHeight);
                state = State.Drive;
                RemoveBeam(boss);
                Pods.Clear();
                foreach (float x in PodX) Pods.Add(new Pod { X = x });
                ShowPods(boss);
            }

            public override void Exit(Boss boss)
            {
                RemoveBeam(boss);
                HidePods(boss);
                SetReactor(boss, false, announce: false);
                boss.Tilt = 0f;
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                switch (state)
                {
                    case State.Drive:
                        float x = Mathf.MoveTowards(boss.Centre.x, T.whiteoutAnchorX, T.whiteoutDriveSpeed * boss.HardSpeedScale * speedScale * dt);
                        boss.SetPosition(x, HalfHeight);
                        Crush(stage.Arena, stage.Map, x - HalfLength, x + HalfLength);
                        if (Mathf.Abs(x - T.whiteoutAnchorX) < 0.001f)
                        {
                            state = State.Settle;
                            timer = 0.6f;
                            stage.Impact(new Vector2(x + HalfLength, 0.5f), 1f);
                            boss.PopVisual(new Vector2(1.14f, 0.86f), 0.22f);
                        }
                        break;
                    case State.Settle:
                        timer -= dt * speedScale;
                        if (timer <= 0f) StartRest(boss, 0.2f);
                        break;
                    case State.Rest:
                        timer -= dt * speedScale;
                        if (timer <= 0f) { state = State.BeamTell; told = false; }
                        break;
                    case State.BeamTell:
                        if (told) { ShowBeam(boss, BeamOrigin(boss).x, true); break; }
                        told = true;
                        StartBeamTell(boss);
                        break;
                    case State.Beam:
                        TickBeam(boss, dt, speedScale);
                        break;
                    case State.Overheat:
                        timer -= dt * speedScale;
                        if (timer <= 0f || boss.CoreHits >= T.whiteoutHitsPerOverheat) EndOverheat(boss);
                        break;
                }
            }

            // -------- the beam

            void StartBeamTell(Boss boss)
            {
                var stage = boss.Stage;
                beamY = BeamTarget(stage);
                var from = BeamOrigin(boss);
                int dir = BeamDir(boss);
                var end = TraceBeam(stage.Map, from.x, dir, beamY, T.whiteoutBeamHeight, Pods, out _);
                var lane = new Rect(Mathf.Min(from.x, end), beamY - T.whiteoutBeamHeight * 0.5f, Mathf.Abs(end - from.x), T.whiteoutBeamHeight);
                boss.EmitCue(BossCue.ChargeWarn, from);
                stage.Telegraph(TellKind.RedShadow, lane, T.whiteoutBeamTell, () => StartBeam(boss));
            }

            static float BeamTarget(IBossStage stage) =>
                Mathf.Clamp(stage.WickBox.center.y, T.whiteoutBeamYMin, T.whiteoutBeamYMax);

            void StartBeam(Boss boss)
            {
                state = State.Beam;
                timer = T.whiteoutBeamTime;
                iceClock = 0f;
                boss.PopVisual(new Vector2(0.96f, 1.05f), 0.14f);
                boss.EmitCue(BossCue.ChargeStart, BeamOrigin(boss));
                boss.AddPart(new BossPart { Name = "beam" });
                RefreshBeam(boss);
            }

            void TickBeam(Boss boss, float dt, float speedScale)
            {
                var stage = boss.Stage;
                beamY = Mathf.MoveTowards(beamY, BeamTarget(stage), T.whiteoutBeamTrack * speedScale * dt);
                var pod = RefreshBeam(boss);
                if (pod != null)
                {
                    pod.Freeze += dt * speedScale;
                    if (pod.Freeze >= T.whiteoutPodFreeze) Crack(boss, pod);
                }
                iceClock -= dt;
                if (iceClock <= 0f)
                {
                    iceClock = 0.25f;
                    PlaceBeamIce(stage.Arena, BeamEndX, BeamDir(boss), beamY, T.whiteoutBeamHeight);
                }
                if (Cracked >= Pods.Count) { RemoveBeam(boss); StartOverheat(boss); return; }
                timer -= dt * speedScale;
                if (timer <= 0f) { RemoveBeam(boss); StartRest(boss, T.whiteoutBeamRest); }
            }

            /// <summary>Traces the beam from the muzzle, sets its part and its markers, and returns the pod it rests on (or null).</summary>
            Pod RefreshBeam(Boss boss)
            {
                var stage = boss.Stage;
                var from = BeamOrigin(boss);
                int dir = BeamDir(boss);
                float end = TraceBeam(stage.Map, from.x, dir, beamY, T.whiteoutBeamHeight, Pods, out var pod);
                BeamEndX = end;
                var beam = boss.Part("beam");
                if (beam != null)
                {
                    var world = new Rect(Mathf.Min(from.x, end), beamY - T.whiteoutBeamHeight * 0.5f, Mathf.Abs(end - from.x), T.whiteoutBeamHeight);
                    beam.Local = new Rect(world.position - boss.Centre, world.size);
                }
                ShowBeam(boss, from.x, false);
                return pod;
            }

            void ShowBeam(Boss boss, float fromX, bool dim)
            {
                int dir = BeamDir(boss);
                float end = dim ? TraceBeam(boss.Stage.Map, fromX, dir, beamY, T.whiteoutBeamHeight, Pods, out _) : BeamEndX;
                int n = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(end - fromX)), 0, MaxBeamMarkers);
                var sprite = WhiteoutArt.BeamSegment(dim);
                for (int i = 0; i < MaxBeamMarkers; i++)
                {
                    if (i < n) boss.SetMarker("beam" + i, sprite, new Vector2(fromX + dir * (i + 0.5f), beamY), true);
                    else boss.ShowMarker("beam" + i, false);
                }
                shownBeam = n;
            }

            void RemoveBeam(Boss boss)
            {
                var beam = boss.Part("beam");
                if (beam != null) boss.RemovePart(beam);
                for (int i = 0; i < MaxBeamMarkers; i++) boss.ShowMarker("beam" + i, false);
                shownBeam = 0;
            }

            void StartRest(Boss boss, float rest)
            {
                state = State.Rest;
                timer = rest;
                if (rest < T.whiteoutBeamRest) return;
                // A salvo of slow homing ice missiles from the pod on the turret roof, shown by an edge glow first.
                var stage = boss.Stage;
                var at = PodLauncher(boss);
                stage.Telegraph(TellKind.EdgeGlow, new Rect(at.x - 1.3f, at.y - 0.4f, 2.6f, 0.9f), T.whiteoutMissileTell, () => FireMissiles(boss));
            }

            void FireMissiles(Boss boss)
            {
                var stage = boss.Stage;
                int n = boss.Hard ? T.whiteoutMissilesHard : T.whiteoutMissiles;
                var from = PodLauncher(boss) + Vector2.up * 0.4f;
                var launches = new Launch[n];
                for (int i = 0; i < n; i++)
                {
                    float spread = (i - (n - 1) * 0.5f) * 22f;
                    var dir = Quaternion.Euler(0f, 0f, spread) * Vector2.up;
                    launches[i] = Patterns.HomingMissile(from, dir, T.whiteoutMissileTurn, T.whiteoutMissileLife);
                    launches[i].delay = i * T.whiteoutMissileGap;
                }
                stage.Fire(launches);
                boss.PopVisual(new Vector2(0.98f, 1.03f), 0.12f);
            }

            // -------- pods and the reactor

            void Crack(Boss boss, Pod pod)
            {
                pod.Cracked = true;
                int i = Pods.IndexOf(pod);
                boss.SetMarker("pod" + i, WhiteoutArt.Pod(boss.Theme, true), new Vector2(pod.X, 0f), true);
                boss.EmitCue(BossCue.CoreShut, new Vector2(pod.X, 0.6f));
                boss.Stage.Impact(new Vector2(pod.X, 0.4f), 0.4f);
            }

            void ShowPods(Boss boss)
            {
                for (int i = 0; i < Pods.Count; i++)
                    boss.SetMarker("pod" + i, WhiteoutArt.Pod(boss.Theme, Pods[i].Cracked), new Vector2(Pods[i].X, 0f), true);
            }

            void HidePods(Boss boss)
            {
                for (int i = 0; i < Pods.Count; i++) boss.ShowMarker("pod" + i, false);
            }

            void StartOverheat(Boss boss)
            {
                state = State.Overheat;
                timer = T.whiteoutOverheat;
                boss.CoreHits = 0;
                SetReactor(boss, true);
                boss.EmitCue(BossCue.Tiring, ReactorWorld(boss.Centre.x, boss.Flip));
            }

            void EndOverheat(Boss boss)
            {
                SetReactor(boss, false);
                foreach (var p in Pods) { p.Cracked = false; p.Freeze = 0f; }
                ShowPods(boss);
                StartRest(boss, T.whiteoutBeamRest);
            }
        }

        // ------------------------------------------------------------------ phase 3: overdrive

        /// <summary>Races end to end faster each pass with the reactor open, spraying a spiral; vents a heat column at each end.</summary>
        public sealed class Overdrive : BossPhase
        {
            enum State { Run, VentTell, Vent, VentRest }

            State state;
            bool told, spiralOn;
            int dir = -1;
            float timer, spiralClock, shellClock, spiralAngle;

            /// <summary>Runs finished: it reached the end of the floor and vented.</summary>
            public int Passes { get; private set; }
            public bool Venting => state == State.Vent;
            public float Speed => Mathf.Min(Tuning.I.whiteoutDriveMax, Tuning.I.whiteoutDriveStart + Tuning.I.whiteoutDriveStep * Passes);

            static Tuning T => Tuning.I;
            static float EndX => T.HalfWidth - HalfLength;

            public override void Enter(Boss boss)
            {
                dir = -1;
                Passes = 0;
                state = State.Run;
                spiralOn = false;
                spiralClock = 0f;
                shellClock = T.whiteoutShellEvery * 1.4f;
                boss.Hidden = false;
                boss.ClearAnticipate();
                boss.Tilt = 0f;
                SetFacing(boss, false);
                SetReactor(boss, true);
                // The turret spins up first: a glow on the turret, then the spiral.
                var stage = boss.Stage;
                var at = Turret(boss);
                stage?.Telegraph(TellKind.EdgeGlow, new Rect(at.x - 1.5f, at.y - 0.5f, 3f, 1f), 0.6f, () => spiralOn = true);
            }

            public override void Exit(Boss boss)
            {
                boss.Tilt = 0f;
                SetReactor(boss, false, announce: false);
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                if (spiralOn) Spiral(boss, dt, speedScale);
                if (boss.Hard && state == State.Run)
                {
                    shellClock -= dt;
                    if (shellClock <= 0f)
                    {
                        shellClock = T.whiteoutShellEvery * 1.4f;
                        FireShellPair(boss);
                    }
                }
                switch (state)
                {
                    case State.Run:
                        Run(boss, dt, speedScale);
                        break;
                    case State.VentTell:
                        if (told) break;
                        told = true;
                        var top = ExhaustTop(boss);
                        var column = new Rect(top.x - 0.6f, top.y, 1.2f, Mathf.Max(1f, T.arenaHeight - top.y));
                        stage.Telegraph(TellKind.DustColumn, column, T.whiteoutVentTell, () => Vent(boss));
                        boss.SetAnticipate(new Vector2(1.03f, 0.97f), new Vector2(0f, -0.06f));
                        break;
                    case State.Vent:
                        timer -= dt * speedScale;
                        if (timer <= 0f)
                        {
                            state = State.VentRest;
                            timer = T.whiteoutVentRest;
                        }
                        break;
                    case State.VentRest:
                        timer -= dt * speedScale;
                        if (timer <= 0f) Turn(boss);
                        break;
                }
            }

            void Run(Boss boss, float dt, float speedScale)
            {
                var stage = boss.Stage;
                float x = boss.Centre.x + dir * Speed * boss.HardSpeedScale * speedScale * dt;
                x = Mathf.Clamp(x, -EndX, EndX);
                boss.SetPosition(x, HalfHeight + Mathf.Abs(Mathf.Sin(x * 3.1f)) * 0.04f);
                boss.Tilt = -dir * 0.8f;
                Crush(stage.Arena, stage.Map, x - HalfLength, x + HalfLength);
                FreezeTreads(stage, x);
                boss.EmitCue(BossCue.ChargeSpark, new Vector2(x - dir * HalfLength * 0.8f, 0.1f));
                if (x * dir < EndX - 0.001f) return;
                // At the end of the run it rears and vents.
                state = State.VentTell;
                told = false;
                boss.Tilt = 0f;
            }

            /// <summary>Every ground column under the treads turns to ice.</summary>
            static void FreezeTreads(IBossStage stage, float x)
            {
                int c0 = Mathf.Max(0, StageMap.Col(x - HalfLength));
                int c1 = Mathf.Min(StageMap.Cols - 1, StageMap.Col(x + HalfLength - 0.001f));
                for (int c = c0; c <= c1; c++)
                    if (stage.Map != null && stage.Map.GetGround(c) != Surface.Ice)
                        stage.Arena?.SetSurface(c, -1, Surface.Ice);
            }

            void Vent(Boss boss)
            {
                boss.ClearAnticipate();
                boss.PopVisual(new Vector2(0.94f, 1.08f), 0.2f);
                boss.Stage.Fire(new[] { ExhaustBlast(ExhaustTop(boss)) });
                boss.Stage.Impact(ExhaustTop(boss), 0.7f);
                boss.EmitCue(BossCue.Emerge, ExhaustTop(boss));
                state = State.Vent;
                timer = T.whiteoutVentTime;
            }

            void Turn(Boss boss)
            {
                Passes++;
                dir = -dir;
                SetFacing(boss, dir > 0);
                boss.PopVisual(new Vector2(1.08f, 0.94f), 0.16f);
                state = State.Run;
            }

            /// <summary>The turret sprays a slow spiral: arms evenly spaced, turning a little every volley.</summary>
            void Spiral(Boss boss, float dt, float speedScale)
            {
                spiralClock -= dt * speedScale;
                if (spiralClock > 0f) return;
                spiralClock = T.whiteoutSpiralEvery;
                spiralAngle += T.whiteoutSpiralTurn;
                int arms = Mathf.Max(1, T.whiteoutSpiralArms);
                boss.Stage.Fire(Patterns.Spiral(Turret(boss), arms, spiralAngle, T.whiteoutSpiralSpeed));
            }
        }
    }
}
