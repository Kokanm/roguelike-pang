using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 3: a brass hourglass engine that hangs over the dunes and is the stage clock (design spec, World 3). Only the
    /// valve in its neck hurts it. Phase 1, Pour (8): it hangs by two chains that run over pulleys to counterweights at
    /// the walls; it pours sand into a dune that grows in the middle of the floor while four turrets fire a slow spiral.
    /// Cut both chains within 3 s (1.5 s on the hard road) and it flips: the neck valve is open for 5 s, the dune pours
    /// back in and the storm clock gains 20 s; one chain alone is tied up again. Phase 2, Spin (8): free of the chains it
    /// spins slowly and drifts; the four jets turn with it and every quarter turn it drops a sand block that crumbles
    /// after 5 s; the valve faces the floor only while it lies flat. Phase 3, Scarab (10): the glass shatters and the
    /// core runs out as a brass scarab that laps the room's edges (floor, wall, ceiling, wall), drops glass shards on
    /// the ceiling and cracks every platform it runs over; its back is the core and it faces the room, so it can be hit
    /// only overhead. Hard road: chain window 1.5 s, six spiral arms, the scarab turns back once a lap.
    /// </summary>
    [Preserve]
    public sealed class Sandglass : BossDef
    {
        public const string ArenaName = "w3_sandglass_hall";
        public const int UprightPose = 0, FlippedPose = 1, ScarabPose = 2;

        /// <summary>Half the hourglass's width and height in units; its sprite is 78 x 122 px.</summary>
        public const float HalfW = 2.6f, HalfH = 4.05f;
        /// <summary>Where it hangs: its centre when the fight starts and during phase 1.</summary>
        public static readonly Vector2 Hang = new Vector2(0f, 8.6f);
        /// <summary>The chains run horizontally at this height from the glass's top corners to the pulleys near the walls.</summary>
        public const float ChainY = 12.4f, ChainH = 0.5f, ChainEnd = 13.7f, PulleyX = 14.2f;
        /// <summary>The valve in the neck, in units from the centre.</summary>
        const float ValveHalfW = 0.8f, ValveHalfH = 0.4f;
        /// <summary>The spout: the open column under the neck, half its width.</summary>
        const float SpoutHalf = 0.7f;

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
            new Pour { name = "Pour", hp = 8 },
            new Spin { name = "Spin", hp = 8 },
            new Scarab { name = "Scarab", hp = 10 },
        };

        public override void BuildParts(Boss boss, bool hard)
        {
            SetGlass(boss, false);
            AddChains(boss);
            var t = boss.Theme;
            boss.SetMarker("chain left", SandglassArt.Chain(t), new Vector2(-(HalfW + ChainEnd) * 0.5f, ChainY), true);
            boss.SetMarker("chain right", SandglassArt.Chain(t), new Vector2((HalfW + ChainEnd) * 0.5f, ChainY), true);
            boss.SetMarker("weight left", SandglassArt.Weight(t), new Vector2(-PulleyX, ChainY), true);
            boss.SetMarker("weight right", SandglassArt.Weight(t), new Vector2(PulleyX, ChainY), true);
        }

        /// <summary>It is lowered from the top on a rod.</summary>
        public override Vector2? EntrancePosition(Boss boss, float k) => Vector2.Lerp(Hang + Vector2.up * 9f, Hang, k);

        static Tuning T => Tuning.I;

        // ------------------------------------------------------------------ parts

        /// <summary>
        /// The glass's parts, upright or lying flat. The valve is always first, so a harpoon that touches it and the glass
        /// next to it counts as the valve, and it keeps its Open state. Closed, the valve is armour. Upright, the lower
        /// bulb is two walls with the spout between them, so the harpoon reaches the valve straight up the spout.
        /// </summary>
        public static void SetGlass(Boss boss, bool flat)
        {
            var valve = boss.Part("valve") ?? new BossPart { Name = "valve", IsCore = true };
            foreach (var old in new List<BossPart>(boss.Parts)) boss.RemovePart(old);
            valve.Local = new Rect(-ValveHalfW, -ValveHalfH, ValveHalfW * 2f, ValveHalfH * 2f);
            boss.AddPart(valve);
            if (flat)
            {
                // Lying on its side the bulbs are left and right of the neck: nothing is under the valve.
                boss.AddPart(new BossPart { Name = "bulb left", Local = new Rect(-HalfH, -HalfW, HalfH - ValveHalfW, HalfW * 2f) });
                boss.AddPart(new BossPart { Name = "bulb right", Local = new Rect(ValveHalfW, -HalfW, HalfH - ValveHalfW, HalfW * 2f) });
                return;
            }
            boss.AddPart(new BossPart { Name = "upper", Local = new Rect(-HalfW, ValveHalfH, HalfW * 2f, HalfH - ValveHalfH) });
            boss.AddPart(new BossPart { Name = "belt left", Local = new Rect(-HalfW, -0.75f, HalfW - ValveHalfW, 0.75f + ValveHalfH) });
            boss.AddPart(new BossPart { Name = "belt right", Local = new Rect(ValveHalfW, -0.75f, HalfW - ValveHalfW, 0.75f + ValveHalfH) });
            boss.AddPart(new BossPart { Name = "lower left", Local = new Rect(-HalfW, -HalfH, HalfW - SpoutHalf, HalfH - 0.75f) });
            boss.AddPart(new BossPart { Name = "lower right", Local = new Rect(SpoutHalf, -HalfH, HalfW - SpoutHalf, HalfH - 0.75f) });
        }

        /// <summary>The two chains: a part with one health each that Wick cuts from below. Harmless: they hurt nothing by touch.</summary>
        static void AddChains(Boss boss)
        {
            float y = ChainY - Hang.y - ChainH * 0.5f;
            float w = ChainEnd - HalfW;
            foreach (var (name, x) in new[] { ("chain left", -ChainEnd), ("chain right", HalfW) })
            {
                if (boss.Part(name) != null) continue;
                var part = BossPart.WithHealth(name, new Rect(x, y, w, ChainH), 1);
                part.Open = true;
                part.Harmless = true;
                boss.AddPart(part);
            }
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
            }
        }

        // ------------------------------------------------------------------ phase 1: pour

        /// <summary>It hangs and pours. Cutting both chains in time flips it; the dune grows until then.</summary>
        public sealed class Pour : BossPhase
        {
            enum State { Hang, Stunned }

            State state = State.Hang;
            float clock, stunLeft, duneTimer, leftCutAt = -1f, rightCutAt = -1f, angle;
            readonly SpiralGun gun = new SpiralGun();
            readonly List<Vector2Int> dune = new List<Vector2Int>();

            /// <summary>True while it lies flipped and stunned with the valve open.</summary>
            public bool Flipped => state == State.Stunned;
            public int Flips { get; private set; }
            /// <summary>How many rows of the dune stand now.</summary>
            public int DuneRows { get; private set; }

            float Window(Boss boss) => boss.Hard ? T.glassChainWindowHard : T.glassChainWindow;

            public override void Enter(Boss boss)
            {
                state = State.Hang;
                clock = 0f;
                leftCutAt = rightCutAt = -1f;
                duneTimer = T.glassDuneGrowTime * 0.5f;
                gun.Reset(1.4f);
                boss.Hidden = false;
                boss.Flip = false;
                boss.Pose = UprightPose;
                boss.CoreHits = 0;
                SetGlass(boss, false);
                AddChains(boss);
                foreach (var name in ChainMarkers) boss.ShowMarker(name, true);
                CloseValve(boss, false);
            }

            static readonly string[] ChainMarkers = { "chain left", "chain right", "weight left", "weight right" };

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                clock += dt;
                boss.SetPosition(Hang.x, Hang.y + Mathf.Sin(clock * 1.6f) * 0.1f);
                boss.Tilt = Mathf.Sin(clock * 1.1f) * 1.2f;

                if (state == State.Stunned)
                {
                    stunLeft -= dt;
                    boss.Tilt = Mathf.Sin(clock * 14f) * 1.5f * Mathf.Clamp01(stunLeft);
                    if (stunLeft <= 0f) Recover(boss);
                    return;
                }

                CheckChains(boss);
                if (state == State.Stunned) return;
                GrowDune(boss, dt, stage);
                float k = dt * speedScale * boss.HardRateScale;
                gun.Tick(boss, k, () => angle, () => state == State.Hang);
                angle += dt * 20f;
            }

            /// <summary>Notices a chain that has just been cut, flips the glass when both are cut in time, and ties a lone chain up again.</summary>
            void CheckChains(Boss boss)
            {
                var left = boss.Part("chain left");
                var right = boss.Part("chain right");
                if (left == null || right == null) return;
                if (left.Broken && leftCutAt < 0f) { leftCutAt = clock; boss.ShowMarker("chain left", false); boss.EmitCue(BossCue.CoreShut, left.World(boss).center); }
                if (right.Broken && rightCutAt < 0f) { rightCutAt = clock; boss.ShowMarker("chain right", false); boss.EmitCue(BossCue.CoreShut, right.World(boss).center); }

                if (left.Broken && right.Broken)
                {
                    if (Mathf.Abs(leftCutAt - rightCutAt) <= Window(boss) + 1e-4f) { Flip(boss); return; }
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
                boss.ShowMarker(name, true);
            }

            void Flip(Boss boss)
            {
                state = State.Stunned;
                stunLeft = T.glassFlipStun;
                Flips++;
                leftCutAt = rightCutAt = -1f;
                boss.Stage.AddTime(T.glassFlipBonus);
                boss.Pose = FlippedPose;
                boss.CoreHits = 0;
                boss.RemovePart(boss.Part("chain left"));
                boss.RemovePart(boss.Part("chain right"));
                foreach (var name in ChainMarkers) boss.ShowMarker(name, false);
                OpenValve(boss);
                boss.PopVisual(new Vector2(0.9f, 1.12f), 0.3f);
                boss.Stage.Impact(boss.Centre, 1f);
                PourBack(boss);
            }

            void Recover(Boss boss)
            {
                state = State.Hang;
                boss.Pose = UprightPose;
                boss.CoreHits = 0;
                CloseValve(boss);
                AddChains(boss);
                foreach (var name in ChainMarkers) boss.ShowMarker(name, true);
                duneTimer = T.glassDuneGrowTime * 0.5f;
                gun.Reset(1.2f);
                boss.PopVisual(new Vector2(1.08f, 0.93f), 0.2f);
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

        /// <summary>It spins and drifts; the jets turn with it and it drops sand blocks. The valve faces the floor when it lies flat.</summary>
        public sealed class Spin : BossPhase
        {
            float clock, angle;
            int quarter;
            bool flat;
            readonly SpiralGun gun = new SpiralGun();

            /// <summary>Degrees turned since the phase began; 0 and 180 are upright, 90 and 270 lie flat.</summary>
            public float Angle => angle;

            public override void Enter(Boss boss)
            {
                clock = 0f;
                angle = 0f;
                quarter = 0;
                flat = false;
                gun.Reset(1.6f);
                boss.Hidden = false;
                boss.Flip = false;
                boss.Pose = UprightPose;
                boss.CoreHits = 0;
                foreach (var name in new[] { "chain left", "chain right", "weight left", "weight right" }) boss.ShowMarker(name, false);
                SetGlass(boss, false);
                CloseValve(boss, false);
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                float move = dt * speedScale * boss.HardSpeedScale;
                clock += move;
                angle += 360f / Mathf.Max(1f, T.glassSpinPeriod) * move;
                float drift = clock / Mathf.Max(1f, T.glassDriftPeriod) * Mathf.PI * 2f;
                boss.SetPosition(Hang.x + Mathf.Sin(drift) * T.glassDriftX, T.glassDriftY + Mathf.Sin(clock * 1.3f) * T.glassDriftBob);
                boss.Tilt = angle;

                float s = Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad));
                bool nowFlat = s >= 0.7071f;
                if (nowFlat != flat) { flat = nowFlat; SetGlass(boss, flat); }
                bool facing = s >= Mathf.Cos(T.glassFlatWindow * Mathf.Deg2Rad);
                if (facing) OpenValve(boss); else CloseValve(boss);

                int q = Mathf.FloorToInt(angle / 90f);
                if (q != quarter) { quarter = q; DropBlock(boss); }

                gun.Tick(boss, dt * speedScale * boss.HardRateScale, () => angle + 90f, () => true);
            }

            /// <summary>Drops a sand block glassBlockWidth wide under the boss: it falls to the first tile or the floor, sticks, and crumbles.</summary>
            static void DropBlock(Boss boss)
            {
                var stage = boss.Stage;
                int width = Mathf.Max(1, T.glassBlockWidth);
                int first = StageMap.Col(boss.Centre.x) - (width - 1) / 2;
                for (int i = 0; i < width; i++)
                {
                    int c = Mathf.Clamp(first + i, 0, StageMap.Cols - 1);
                    int r = LandingRow(stage.Map, c, boss.Centre.y);
                    if (r >= 0) stage.Arena.AddTempTile(c, r, TileKind.Solid, Surface.Sand, T.glassBlockLife);
                }
                stage.Puff(boss.Centre);
                boss.EmitCue(BossCue.CurtainDrop, boss.Centre);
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

        /// <summary>The edge of the room the scarab is running along; a lap is floor, wall, ceiling, wall.</summary>
        public enum ScarabSurface { Floor, RightWall, Ceiling, LeftWall }

        /// <summary>The glass shatters and the core runs out as a scarab that laps the room's edges.</summary>
        public sealed class Scarab : BossPhase
        {
            enum State { Rest, Run, TurnTell, Back }

            const float HalfLong = 0.95f, HalfShort = 0.55f;

            State state;
            float s, progress, restLeft, shardTimer, backLeft;
            bool told, shardsLive, shardTold, turned;
            readonly HashSet<int> cracked = new HashSet<int>();

            public ScarabSurface Surface { get; private set; }
            /// <summary>Laps finished.</summary>
            public int Laps { get; private set; }
            /// <summary>Times it has turned back on the hard road.</summary>
            public int TurnBacks { get; private set; }

            static float LeftX => -(T.HalfWidth - HalfShort);
            static float RightX => T.HalfWidth - HalfShort;
            static float FloorY => HalfShort;
            static float CeilY => T.arenaHeight - HalfShort;
            static float Along => RightX - LeftX;
            static float Up => CeilY - FloorY;
            static float Loop => 2f * (Along + Up);

            public override void Enter(Boss boss)
            {
                boss.Hidden = false;
                boss.Flip = false;
                boss.Pose = ScarabPose;
                boss.CoreHits = 0;
                state = State.Rest;
                told = false;
                restLeft = 0.6f;
                progress = 0f;
                s = Along * 0.5f;
                shardsLive = shardTold = turned = false;
                Surface = ScarabSurface.Floor;
                Laps = 0;
                TurnBacks = 0;
                SetScarab(boss, Surface);
                Place(boss);
                CloseValve(boss, false);
                boss.Stage?.Impact(boss.Centre, 1f);
                boss.EmitCue(BossCue.Emerge, boss.Centre);
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                float k = dt * speedScale;
                switch (state)
                {
                    case State.Rest:
                        restLeft -= dt;
                        if (restLeft <= 0f && !told)
                        {
                            told = true;
                            var glow = new Rect(boss.Centre.x - 2f, boss.Centre.y - 1f, 4f, 2f);
                            stage.Telegraph(TellKind.EdgeGlow, glow, T.glassScarabTell, () => { state = State.Run; boss.EmitCue(BossCue.ChargeStart, boss.Centre); });
                            boss.EmitCue(BossCue.ChargeWarn, boss.Centre);
                        }
                        break;
                    case State.Run:
                        Advance(boss, k * boss.HardSpeedScale, 1);
                        if (boss.Hard && !turned && progress >= Along + Up && Surface == ScarabSurface.Ceiling) BeginTurnBack(boss);
                        break;
                    case State.TurnTell:
                        break;
                    case State.Back:
                        Advance(boss, k * boss.HardSpeedScale, -1);
                        break;
                }
                Shards(boss, k, stage);
                Crack(boss, stage);
            }

            float SpeedHere() => Surface == ScarabSurface.Ceiling ? T.glassScarabCeilingSpeed : T.glassScarabSpeed;

            void Advance(Boss boss, float k, int dir)
            {
                float step = SpeedHere() * k;
                progress += dir * step;
                if (dir < 0)
                {
                    backLeft -= step;
                    if (backLeft <= 0f) { state = State.Run; boss.Flip = false; }
                }
                if (progress >= Loop)
                {
                    progress -= Loop;
                    Laps++;
                    turned = false;
                    state = State.Rest;
                    told = false;
                    restLeft = T.glassScarabRest;
                }
                s = (Along * 0.5f + progress) % Loop;
                if (s < 0f) s += Loop;
                Place(boss);
            }

            void BeginTurnBack(Boss boss)
            {
                turned = true;
                TurnBacks++;
                state = State.TurnTell;
                var glow = new Rect(boss.Centre.x - 2f, boss.Centre.y - 2f, 4f, 2.5f);
                boss.Stage.Telegraph(TellKind.EdgeGlow, glow, T.glassTurnBackPause, () =>
                {
                    state = State.Back;
                    backLeft = T.glassTurnBackDist;
                    boss.Flip = true;
                });
            }

            /// <summary>Puts the scarab on the loop at s, facing along it, and re-makes its parts when the surface changes.</summary>
            void Place(Boss boss)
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
                    if (now == ScarabSurface.RightWall && !shardTold) TellShards(boss);
                    if (now == ScarabSurface.LeftWall) { shardsLive = false; shardTold = false; }
                    boss.EmitCue(BossCue.Step, at);
                }
                boss.SetPosition(at.x, at.y);
                boss.Tilt = tilt;
                var valve = boss.Part("valve");
                if (valve != null) valve.Open = Surface == ScarabSurface.Ceiling;
            }

            /// <summary>The ceiling is lit before it gets there: glass shards will fall from it.</summary>
            void TellShards(Boss boss)
            {
                shardTold = true;
                var strip = new Rect(-T.HalfWidth, T.arenaHeight - 2f, T.HalfWidth * 2f, 2f);
                boss.Stage.Telegraph(TellKind.LitLane, strip, T.bossCurtainTell, () => shardsLive = true);
            }

            void Shards(Boss boss, float k, IBossStage stage)
            {
                if (!shardsLive || Surface != ScarabSurface.Ceiling || state != State.Run) return;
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
                bool wall = Surface == ScarabSurface.RightWall || Surface == ScarabSurface.LeftWall;
                float hw = wall ? HalfShort : HalfLong, hh = wall ? HalfLong : HalfShort;
                var c = boss.Centre;
                int c0 = StageMap.Col(c.x - hw + 0.01f), c1 = StageMap.Col(c.x + hw - 0.01f);
                int r0 = Mathf.Clamp(Mathf.FloorToInt(c.y - hh + 0.01f), 0, map.Rows - 1);
                int r1 = Mathf.Clamp(Mathf.FloorToInt(c.y + hh - 0.01f), 0, map.Rows - 1);
                for (int r = r0; r <= r1; r++)
                    for (int col = Mathf.Max(0, c0); col <= Mathf.Min(StageMap.Cols - 1, c1); col++)
                    {
                        if (map.Get(col, r).kind == TileKind.Empty || cracked.Contains(r * 64 + col)) continue;
                        for (int dir = -1; dir <= 1; dir += 2)
                            for (int x = col; x >= 0 && x < StageMap.Cols && map.Get(x, r).kind != TileKind.Empty; x += dir)
                            {
                                if (!cracked.Add(r * 64 + x)) continue;
                                stage.Arena.CrumbleTile(x, r, T.glassCrack + 0.08f * Mathf.Abs(x - col));
                            }
                    }
            }

            /// <summary>The scarab's parts for a surface: the core is its back, which faces the room, then the shell.</summary>
            static void SetScarab(Boss boss, ScarabSurface surface)
            {
                var valve = boss.Part("valve") ?? new BossPart { Name = "valve", IsCore = true };
                foreach (var old in new List<BossPart>(boss.Parts)) boss.RemovePart(old);
                Rect core, shell;
                switch (surface)
                {
                    case ScarabSurface.Floor:
                        core = new Rect(-0.6f, 0.05f, 1.2f, 0.5f);
                        shell = new Rect(-HalfLong, -HalfShort, HalfLong * 2f, HalfShort * 2f);
                        break;
                    case ScarabSurface.Ceiling:
                        core = new Rect(-0.6f, -0.55f, 1.2f, 0.5f);
                        shell = new Rect(-HalfLong, -HalfShort, HalfLong * 2f, HalfShort * 2f);
                        break;
                    case ScarabSurface.RightWall:
                        core = new Rect(-0.55f, -0.6f, 0.5f, 1.2f);
                        shell = new Rect(-HalfShort, -HalfLong, HalfShort * 2f, HalfLong * 2f);
                        break;
                    default:
                        core = new Rect(0.05f, -0.6f, 0.5f, 1.2f);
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
