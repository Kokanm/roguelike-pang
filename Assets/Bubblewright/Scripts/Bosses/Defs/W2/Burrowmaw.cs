using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 2, the creature: a giant root grub with bark plates (design spec, World 2). Its sap sac, on its tail, is the
    /// core; in phase 2 its head becomes a second core while a thorn nut has cracked it.
    ///
    /// Phase 1, Breach (7): a dust column on the floor, then 1 s later it leaps out of the soil in a long arc, sprays a
    /// pebble fan from the top and dives back in; the sac sticks out of the hole for a moment (open). Its whole body hurts.
    /// Phase 2, Strangle (7): it coils up a trunk and crawls the high branches, breaking every branch it crosses, and
    /// spits seed pods that burst into rings with a gap. Three thorn nuts hang from the canopy: shoot one loose and it drops
    /// on the head when the grub crawls under it, cracking the bark so the head is a core for 4 s. Phase 3, Sinkhole (8):
    /// the whole floor caves in. It circles in the pit and lunges up through the gap where dust falls; flying through,
    /// both ends are cores. On the hard road phases 1 and 3 show two dust columns (one is a fake), the pods come in
    /// pairs and one nut is missing.
    /// </summary>
    [Preserve]
    public sealed class Burrowmaw : BossDef
    {
        public const string ArenaName = "w2_burrowmaw_grove";

        /// <summary>The sprite and part sets: the grub flat (head right), upright (head up), a tail sticking out of a hole, with a core lit or not.</summary>
        public const int HorizSac = 0, VertSac = 1, TailOut = 2, HorizHead = 3, VertHead = 4, VertBoth = 5;

        public const float HalfLength = 3.5f;
        public const float HalfWidth = 1.2f;

        /// <summary>Wick-facing y of the high branch row's top (row 7 is 7 to 8); the grub crawls with its belly on it.</summary>
        public const int HighRow = 7;
        public const float CrawlY = HighRow + 1f + HalfWidth;
        /// <summary>X of the grub's centre when it climbs a trunk: its flank against the face.</summary>
        public const float TrunkX = 13f - HalfWidth - 0.05f;
        /// <summary>Wick-safe columns of the floor it leaps and lunges between.</summary>
        public const float EdgeX = 11f;
        /// <summary>Columns each trunk fills at a wall.</summary>
        public const int TrunkCols = 3;
        /// <summary>Centre height of the tail sticking out of a hole: the stalk stands on the floor.</summary>
        public const float TailY = 1.4f;

        /// <summary>X of the three thorn nuts hanging from the canopy, and their height.</summary>
        public static readonly float[] NutX = { -8f, 0f, 8f };
        public const float NutY = 12.5f;
        public const float NutSize = 0.9f;

        public override int World => 2;
        public override string Name => "Burrowmaw";
        public override Vector2 Size => new Vector2(HalfLength * 2f, HalfWidth * 2f);
        public override string ArenaId => ArenaName;
        public override Vector2? StartSpot => new Vector2(0f, HalfWidth);
        public override bool ContactFromParts => true;

        public override PlaceholderArt.BossSprites Sprites(Theme theme) => BurrowmawArt.For(theme);

        protected override BossPhase[] BuildPhases(bool hard) => new BossPhase[]
        {
            new Breach { name = "Breach", hp = 7 },
            new Strangle { name = "Strangle", hp = 7 },
            new Sinkhole { name = "Sinkhole", hp = 8 },
        };

        public override void BuildParts(Boss boss, bool hard)
        {
            SetShape(boss, HorizSac, 1, true);
        }

        /// <summary>Rises out of the floor at the middle in one long leap and lands on its belly (the first thing phase 1 does is dive).</summary>
        public override Vector2? EntrancePosition(Boss boss, float k)
        {
            var end = StartSpot.Value;
            const float hiddenUntil = 0.35f;
            boss.Hidden = k < hiddenUntil;
            if (boss.Hidden)
            {
                if (Mathf.FloorToInt(k * 24f) % 3 == 0) boss.Stage?.Puff(new Vector2(0f, 0.2f));
                return new Vector2(0f, -HalfWidth);
            }
            float t = Mathf.Clamp01((k - hiddenUntil) / (1f - hiddenUntil));
            boss.Tilt = Mathf.Lerp(38f, -38f, t) * (1f - t * t * t);
            return new Vector2(0f, end.y + Tuning.I.burrowArcPeak * 4f * t * (1f - t));
        }

        // ------------------------------------------------------------------ shapes

        /// <summary>A rectangle of a horizontal shape, mirrored about the centre when it faces left.</summary>
        static Rect H(float x, float y, float w, float h, int dir) => dir >= 0 ? new Rect(x, y, w, h) : new Rect(-x - w, y, w, h);

        /// <summary>A rectangle of an upright shape: head at the top when up, at the bottom when not (the grub falls head first).</summary>
        static Rect V(float x, float y, float w, float h, bool up) => up ? new Rect(x, y, w, h) : new Rect(x, -y - h, w, h);

        static readonly string[] BodyParts = { "sac", "head", "bark", "stalk" };

        /// <summary>
        /// Gives the boss the parts of a shape. The sac comes first, then the head, then the armour, so a shot that touches
        /// the sac and the bark counts as the sac. A core keeps its Open state; the nuts (not listed in BodyParts) stay.
        /// </summary>
        public static void SetShape(Boss boss, int shape, int dir, bool up)
        {
            var sac = boss.Part("sac") ?? new BossPart { Name = "sac", IsCore = true };
            var head = boss.Part("head") ?? new BossPart { Name = "head", IsCore = true };
            foreach (var name in BodyParts)
            {
                var old = boss.Part(name);
                if (old != null) boss.RemovePart(old);
            }
            sac.Harmless = false;
            head.Harmless = false;
            bool vertical = shape == VertSac || shape == VertHead || shape == VertBoth;
            boss.Pose = shape;
            boss.Flip = !vertical && shape != TailOut && dir < 0;
            if (shape == TailOut)
            {
                sac.Local = new Rect(-1.4f, -0.2f, 2.8f, 1.6f);
                sac.Harmless = true;
                boss.AddPart(sac);
                boss.AddPart(new BossPart { Name = "stalk", Harmless = true, Local = new Rect(-0.4f, -1.4f, 0.8f, 1.2f) });
                return;
            }
            if (vertical)
            {
                head.Local = V(-1.1f, 1.9f, 2.2f, 1.6f, up);
                sac.Local = V(-0.9f, -3.5f, 1.8f, 1.6f, up);
                boss.AddPart(sac);
                boss.AddPart(head);
                boss.AddPart(new BossPart { Name = "bark", Local = V(-HalfWidth, -1.9f, HalfWidth * 2f, 3.8f, up) });
                return;
            }
            sac.Local = H(-HalfLength, -0.9f, 1.6f, 1.8f, dir);
            head.Local = H(1.9f, -1.1f, 1.6f, 2.2f, dir);
            boss.AddPart(sac);
            boss.AddPart(head);
            boss.AddPart(new BossPart { Name = "bark", Local = H(-1.9f, -HalfWidth, 3.8f, HalfWidth * 2f, dir) });
        }

        /// <summary>Which sprite set shows the lit core: the sac, the head, or both (a lunge).</summary>
        static void Lit(Boss boss, bool horizontal)
        {
            var sac = boss.Part("sac");
            var head = boss.Part("head");
            bool s = sac != null && sac.Open, h = head != null && head.Open;
            if (boss.Pose == TailOut) return;
            if (horizontal) boss.Pose = h && !s ? HorizHead : HorizSac;
            else boss.Pose = s && h ? VertBoth : h ? VertHead : VertSac;
        }

        static Vector2 CoreAt(Boss boss, string name)
        {
            var part = boss.Part(name);
            return part != null ? part.World(boss).center : boss.Centre;
        }

        static void SetCore(Boss boss, string name, bool open)
        {
            var part = boss.Part(name);
            if (part == null || part.Open == open) return;
            part.Open = open;
            if (open)
            {
                boss.ClearAnticipate();
                boss.PopVisual(new Vector2(1.08f, 0.92f), 0.16f);
                boss.EmitCue(BossCue.CoreOpen, CoreAt(boss, name));
            }
            else
            {
                boss.EmitCue(BossCue.CoreShut, CoreAt(boss, name));
            }
        }

        static void CloseCores(Boss boss)
        {
            SetCore(boss, "sac", false);
            SetCore(boss, "head", false);
        }

        /// <summary>The dust column of a breach, a lunge or a trunk climb: a 2.8-wide column where it will come out.</summary>
        static Rect DustAt(float x, float height) => new Rect(x - 1.4f, 0f, 2.8f, height);

        // ------------------------------------------------------------------ phase 1: breach

        /// <summary>
        /// A dust column, 1 s later a leap out of the floor along the ground with a pebble fan from the top of the arc, and
        /// a dive; the sac sticks out of the hole it dived into. On the hard road a second column shows, one of them fake.
        /// </summary>
        public sealed class Breach : BossPhase
        {
            enum State { Under, Tell, Arc, Exposed }

            State state = State.Under;
            float timer, u, clockT;
            float fromX, toX;
            bool fanned;
            int lastDir = 1;

            static Tuning T => Tuning.I;

            /// <summary>X of the column that will really breach, or last did; NaN before the first.</summary>
            public float ColumnX { get; private set; } = float.NaN;
            /// <summary>X of the fake column on the hard road, NaN when none is showing.</summary>
            public float FakeX { get; private set; } = float.NaN;
            public int Breaches { get; private set; }
            public bool Underground => state == State.Under || state == State.Tell;
            public int Pebbles { get; private set; }

            public override void Enter(Boss boss)
            {
                boss.ClearAnticipate();
                boss.Tilt = 0f;
                CloseCores(boss);
                SetShape(boss, HorizSac, 1, true);
                GoUnder(boss);
            }

            void GoUnder(Boss boss)
            {
                boss.Hidden = true;
                boss.Tilt = 0f;
                state = State.Under;
                timer = T.burrowUnder;
                FakeX = float.NaN;
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                float k = dt * speedScale * boss.HardRateScale;
                clockT += dt;
                switch (state)
                {
                    case State.Under:
                        boss.Hidden = true; // after the intro landing it dives out of sight
                        timer -= k;
                        if (timer <= 0f) StartTell(boss, stage);
                        break;
                    case State.Tell:
                        break; // the tell's own timer fires the breach
                    case State.Arc:
                        TickArc(boss, stage, dt * speedScale * boss.HardSpeedScale);
                        break;
                    case State.Exposed:
                        timer -= k;
                        boss.Tilt = Mathf.Sin(clockT * 7f) * 2f;
                        if (timer <= 0f || boss.CoreHits >= T.burrowHitsPerOpening)
                        {
                            CloseCores(boss);
                            boss.Stage.Puff(new Vector2(boss.Centre.x, 0.3f));
                            boss.EmitCue(BossCue.Dive, new Vector2(boss.Centre.x, 0.4f));
                            GoUnder(boss);
                        }
                        break;
                }
            }

            public override void Exit(Boss boss)
            {
                CloseCores(boss);
                boss.Tilt = 0f;
                boss.Hidden = false;
                float x = Mathf.Clamp(float.IsNaN(toX) ? 0f : toX, -EdgeX, EdgeX);
                SetShape(boss, TailOut, 1, true);
                boss.SetPosition(x, TailY);
            }

            /// <summary>A leap starts at Wick's column and runs toward the middle, never into a trunk.</summary>
            void StartTell(Boss boss, IBossStage stage)
            {
                state = State.Tell;
                float x0 = Mathf.Clamp(stage.WickBox.center.x, -EdgeX + 1f, EdgeX - 1f);
                int dir = Mathf.Abs(x0) < 2f ? -lastDir : (x0 > 0f ? -1 : 1);
                lastDir = dir;
                float x1 = Mathf.Clamp(x0 + dir * T.burrowArcSpan, -EdgeX, EdgeX);
                ColumnX = x0;
                fromX = x0;
                toX = x1;
                int leapDir = x1 >= x0 ? 1 : -1;
                stage.Telegraph(TellKind.DustColumn, DustAt(x0, 3.5f), T.burrowBreachTell, () => Burst(boss, x0, leapDir));
                if (boss.Hard)
                {
                    float fake = Mathf.Clamp(-x0, -EdgeX, EdgeX);
                    if (Mathf.Abs(fake - x0) < 4f) fake = x0 > 0f ? x0 - 6f : x0 + 6f;
                    FakeX = fake;
                    stage.Telegraph(TellKind.DustColumn, DustAt(fake, 3.5f), T.burrowFakeTell, () => stage.Puff(new Vector2(fake, 0.4f)));
                }
            }

            void Burst(Boss boss, float x0, int dir)
            {
                Breaches++;
                boss.Hidden = false;
                SetShape(boss, HorizSac, dir, true);
                boss.SetPosition(x0, HalfWidth);
                u = 0f;
                fanned = false;
                boss.PopVisual(new Vector2(0.82f, 1.22f), 0.22f);
                boss.EmitCue(BossCue.Emerge, new Vector2(x0, 0.5f));
                boss.Stage.Impact(new Vector2(x0, 0f), 0.7f);
                state = State.Arc;
            }

            /// <summary>The arc: it climbs nose first, sprays pebbles at the top, comes down tail first and dives into the floor.</summary>
            void TickArc(Boss boss, IBossStage stage, float step)
            {
                u += step / Mathf.Max(0.1f, T.burrowArcTime);
                float s = Mathf.Clamp01(u);
                float x = Mathf.Lerp(fromX, toX, s);
                float y = HalfWidth + T.burrowArcPeak * 4f * s * (1f - s);
                boss.SetPosition(x, y);
                float dx = Mathf.Max(0.5f, Mathf.Abs(toX - fromX));
                boss.Tilt = Mathf.Clamp(Mathf.Atan2(T.burrowArcPeak * 4f * (1f - 2f * s), dx) * Mathf.Rad2Deg, -50f, 50f);
                bool descending = s > 0.5f;
                SetCore(boss, "sac", descending);
                if (descending && !fanned)
                {
                    fanned = true;
                    var fan = Patterns.Fan(boss.Centre, stage.WickBox.center, T.bulletSpeed, T.burrowPebbles, T.burrowPebbleSpread);
                    Pebbles += fan.Length;
                    stage.Fire(fan);
                    boss.EmitCue(BossCue.Cough, boss.Centre);
                }
                if (u < 1f) return;
                Land(boss, stage);
            }

            /// <summary>It dives; the tail comes out last and sticks out of the hole, the sac lit.</summary>
            void Land(Boss boss, IBossStage stage)
            {
                CloseCores(boss);
                SetShape(boss, TailOut, 1, true);
                boss.Tilt = 0f;
                boss.SetPosition(toX, TailY);
                boss.CoreHits = 0;
                SetCore(boss, "sac", true);
                Lit(boss, true);
                boss.PopVisual(new Vector2(1.15f, 0.85f), 0.2f);
                stage.Impact(new Vector2(toX, 0f), 0.7f);
                timer = T.burrowSacTime;
                state = State.Exposed;
            }
        }

        // ------------------------------------------------------------------ phase 2: strangle

        public enum NutState { Hanging, Loose, Falling, Gone }

        sealed class Nut
        {
            public float x, y = NutY;
            public NutState state = NutState.Hanging;
            public BossPart part;
            public float regrow;
            public bool retired;
        }

        /// <summary>
        /// Coils up a trunk, crawls the high branches (breaking each one it crosses) to the other trunk, climbs down and
        /// dives; spits seed pods while it crawls. A shot nut comes loose and falls on its head when it crawls beneath.
        /// </summary>
        public sealed class Strangle : BossPhase
        {
            enum State { Under, DustTell, ClimbUp, CrawlTell, Crawl, ClimbDown }

            readonly Nut[] nuts = new Nut[NutX.Length];
            State state;
            float timer, podClock, headTimer, clockT;
            int side = -1;      // the trunk it climbs: -1 left, +1 right
            int crawlDir = 1;
            bool tellGiven;

            static Tuning T => Tuning.I;

            public int Passes { get; private set; }
            public int Pods { get; private set; }
            public bool HeadOpen { get; private set; }
            public int NutsHanging { get { int n = 0; foreach (var nut in nuts) if (nut != null && nut.state == NutState.Hanging) n++; return n; } }
            public int NutsLoose { get { int n = 0; foreach (var nut in nuts) if (nut != null && nut.state == NutState.Loose) n++; return n; } }
            public int NutsLanded { get; private set; }
            public bool Crawling => state == State.Crawl;

            /// <summary>The nut in a slot, for tests and the view.</summary>
            public Vector2 NutAt(int i) => new Vector2(nuts[i].x, nuts[i].y);
            public NutState NutStateOf(int i) => nuts[i].state;

            public override void Enter(Boss boss)
            {
                CloseCores(boss);
                boss.ClearAnticipate();
                boss.Tilt = 0f;
                for (int i = 0; i < nuts.Length; i++)
                {
                    var nut = new Nut { x = NutX[i] };
                    // The hard road has one fewer thorn nut: the middle one never grows.
                    if (boss.Hard && i == 1) { nut.state = NutState.Gone; nut.retired = true; }
                    nuts[i] = nut;
                    if (nut.state == NutState.Hanging) Hang(boss, nut, i);
                    ShowNut(boss, i);
                }
                side = -1;
                GoUnder(boss);
            }

            void Hang(Boss boss, Nut nut, int i)
            {
                nut.state = NutState.Hanging;
                nut.y = NutY;
                nut.part = BossPart.WithHealth("nut" + i, NutRect(boss, nut), 1);
                nut.part.Open = true;
                nut.part.Harmless = true;
                boss.AddPart(nut.part);
            }

            static Rect NutWorld(Nut nut) => new Rect(nut.x - NutSize * 0.5f, nut.y - NutSize * 0.5f, NutSize, NutSize);

            static Rect NutRect(Boss boss, Nut nut) => new Rect(NutWorld(nut).position - boss.Centre, NutWorld(nut).size);

            void ShowNut(Boss boss, int i)
            {
                var nut = nuts[i];
                bool visible = nut.state != NutState.Gone;
                float shake = nut.state == NutState.Loose ? Mathf.Sin(clockT * 40f + i) * 0.06f : 0f;
                boss.SetMarker("nut" + i, BurrowmawArt.Nut(boss.Theme), new Vector2(nut.x + shake, nut.y), visible);
            }

            void GoUnder(Boss boss)
            {
                boss.Hidden = true;
                boss.Tilt = 0f;
                state = State.Under;
                timer = T.burrowUnder;
            }

            float TrunkSideX => side * TrunkX;

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                float k = dt * speedScale * boss.HardRateScale;
                float move = dt * speedScale * boss.HardSpeedScale;
                clockT += dt;
                TickNuts(boss, dt);
                TickHead(boss, k);
                switch (state)
                {
                    case State.Under:
                        timer -= k;
                        if (timer <= 0f)
                        {
                            state = State.DustTell;
                            float x = TrunkSideX;
                            stage.Telegraph(TellKind.DustColumn, DustAt(x, 3.5f), T.burrowBreachTell, () => Emerge(boss));
                        }
                        break;
                    case State.DustTell:
                        break;
                    case State.ClimbUp:
                        boss.SetPosition(TrunkSideX, Mathf.Min(CrawlY, boss.Centre.y + T.burrowClimbSpeed * move));
                        boss.Tilt = 0f;
                        if (boss.Centre.y >= CrawlY - 1e-3f) StartCrawlTell(boss, stage);
                        break;
                    case State.CrawlTell:
                        break; // the tell's own timer starts the crawl
                    case State.Crawl:
                        TickCrawl(boss, stage, move, k);
                        break;
                    case State.ClimbDown:
                        float y = Mathf.Max(HalfLength, boss.Centre.y - T.burrowClimbSpeed * move);
                        boss.SetPosition(-side * TrunkX, y);
                        if (y <= HalfLength + 1e-3f)
                        {
                            boss.Stage.Puff(new Vector2(-side * TrunkX, 0.3f));
                            boss.EmitCue(BossCue.Dive, new Vector2(-side * TrunkX, 0.4f));
                            side = -side;
                            GoUnder(boss);
                        }
                        break;
                }
            }

            public override void Exit(Boss boss)
            {
                CloseCores(boss);
                HeadOpen = false;
                boss.Tilt = 0f;
                boss.Hidden = false;
                foreach (var nut in nuts)
                {
                    if (nut?.part != null) boss.RemovePart(nut.part);
                    if (nut != null) nut.state = NutState.Gone;
                }
                for (int i = 0; i < nuts.Length; i++) boss.ShowMarker("nut" + i, false);
                SetShape(boss, TailOut, 1, true);
                boss.SetPosition(Mathf.Clamp(boss.Centre.x, -EdgeX, EdgeX), TailY);
            }

            void Emerge(Boss boss)
            {
                boss.Hidden = false;
                SetShape(boss, VertSac, 1, true);
                Lit(boss, false);
                boss.SetPosition(TrunkSideX, HalfLength);
                boss.PopVisual(new Vector2(0.8f, 1.25f), 0.22f);
                boss.EmitCue(BossCue.Emerge, new Vector2(TrunkSideX, 0.5f));
                boss.Stage.Impact(new Vector2(TrunkSideX, 0f), 0.6f);
                crawlDir = -side;
                state = State.ClimbUp;
            }

            /// <summary>At the top of the trunk a red shadow runs along the branch row, then it turns and crawls.</summary>
            void StartCrawlTell(Boss boss, IBossStage stage)
            {
                state = State.CrawlTell;
                SetShape(boss, HorizSac, crawlDir, true);
                boss.SetPosition(side * (13f - HalfLength * 0.5f - 1.5f), CrawlY);
                var lane = new Rect(-13f, HighRow, 26f, 0.5f);
                stage.Telegraph(TellKind.RedShadow, lane, T.burrowCrawlTell, () =>
                {
                    state = State.Crawl;
                    podClock = T.burrowPodEvery * 0.5f;
                    boss.EmitCue(BossCue.Step, boss.Centre);
                });
            }

            /// <summary>The grub crawls to the far trunk, breaking the branch tiles under its body as it goes.</summary>
            void TickCrawl(Boss boss, IBossStage stage, float move, float k)
            {
                float x = boss.Centre.x + crawlDir * T.burrowCrawlSpeed * move;
                float limit = 13f - HalfLength - 0.5f;
                bool done = crawlDir * x >= limit;
                x = done ? crawlDir * limit : x;
                boss.SetPosition(x, CrawlY + Mathf.Abs(Mathf.Sin(clockT * 8f)) * 0.1f);
                boss.Tilt = Mathf.Sin(clockT * 6f) * 2.5f;
                BreakUnder(boss, stage);
                podClock -= k;
                if (podClock <= 0f)
                {
                    podClock = T.burrowPodEvery;
                    SpitPod(boss, stage, 0f);
                    if (boss.Hard) SpitPod(boss, stage, x > 0f ? -5f : 5f);
                }
                if (done) StartClimbDown(boss);
            }

            /// <summary>Breaks every branch tile of the high row under the body (any tile: a boss breaks solid ones too).</summary>
            void BreakUnder(Boss boss, IBossStage stage)
            {
                if (stage.Arena == null) return;
                float x = boss.Centre.x;
                int c0 = StageMap.Col(x - HalfLength), c1 = StageMap.Col(x + HalfLength);
                // The trunks (columns 0-2 and 29-31) are never touched: the grub climbs them.
                for (int c = Mathf.Max(TrunkCols, c0); c <= Mathf.Min(StageMap.Cols - 1 - TrunkCols, c1); c++)
                    if (stage.Arena.BreakTile(c, HighRow)) boss.Stage.Impact(new Vector2(x, HighRow + 0.5f), 0.25f);
            }

            void StartClimbDown(Boss boss)
            {
                SetShape(boss, VertSac, 1, false);
                boss.Tilt = 180f;
                Lit(boss, false);
                boss.SetPosition(-side * TrunkX, CrawlY);
                state = State.ClimbDown;
                Passes++;
            }

            /// <summary>A seed pod lobbed at Wick: a red shadow where it will land, then a ring with a gap bursts from the soil.</summary>
            void SpitPod(Boss boss, IBossStage stage, float offset)
            {
                Pods++;
                float tx = Mathf.Clamp(stage.WickBox.center.x + offset, -12f, 12f);
                var landing = new Vector2(tx, 0.7f);
                var from = CoreAt(boss, "head");
                stage.Telegraph(TellKind.RedShadow, new Rect(tx - 1f, 0f, 2f, 0.4f), T.burrowPodTell, () =>
                {
                    var pod = Patterns.ArcingShell(from, landing, at => BurstPod(stage, at));
                    stage.Fire(new[] { pod });
                });
                boss.EmitCue(BossCue.Cough, from);
            }

            void BurstPod(IBossStage stage, Vector2 at)
            {
                int slots = Mathf.Max(4, T.burrowPodRingSlots);
                int gap = Mathf.Clamp(T.burrowPodRingGap, 0, slots - 1);
                int gapStart = slots / 4 - gap / 2 + Random.Range(-1, 2); // the gap points up, and turns a little
                stage.Fire(Patterns.RingWithGap(at + Vector2.up * 0.3f, slots, gapStart, gap, T.bulletSpeed * 0.85f));
            }

            /// <summary>Nuts: a shot one comes loose, a loose one falls when the head is under it, a fallen one opens the head.</summary>
            void TickNuts(Boss boss, float dt)
            {
                for (int i = 0; i < nuts.Length; i++)
                {
                    var nut = nuts[i];
                    switch (nut.state)
                    {
                        case NutState.Hanging:
                            nut.part.Local = NutRect(boss, nut);
                            if (nut.part.Broken)
                            {
                                boss.RemovePart(nut.part);
                                nut.part = null;
                                nut.state = NutState.Loose;
                            }
                            break;
                        case NutState.Loose:
                            if (!boss.Hidden && boss.Part("head") != null)
                            {
                                var head = boss.Part("head").World(boss);
                                if (Mathf.Abs(head.center.x - nut.x) < 0.9f && head.yMin < nut.y) nut.state = NutState.Falling;
                            }
                            break;
                        case NutState.Falling:
                            nut.y -= T.burrowNutFall * dt;
                            var h = boss.Hidden ? default : boss.Part("head")?.World(boss) ?? default;
                            if (!boss.Hidden && h.width > 0f && h.Overlaps(NutWorld(nut)))
                            {
                                NutsLanded++;
                                OpenHead(boss);
                                Spent(nut);
                            }
                            else if (nut.y < 0.5f) Spent(nut);
                            break;
                        case NutState.Gone:
                            if (nut.retired) break;
                            nut.regrow -= dt;
                            if (nut.regrow <= 0f) Hang(boss, nut, i);
                            break;
                    }
                    ShowNut(boss, i);
                }
            }

            void Spent(Nut nut)
            {
                nut.state = NutState.Gone;
                nut.regrow = T.burrowNutRegrow;
            }

            /// <summary>The bark cracks open: the head is a core for burrowHeadOpen seconds, or until it has taken its hits.</summary>
            void OpenHead(Boss boss)
            {
                HeadOpen = true;
                headTimer = T.burrowHeadOpen;
                boss.CoreHits = 0;
                SetCore(boss, "head", true);
                Lit(boss, boss.Pose == HorizSac || boss.Pose == HorizHead);
            }

            void TickHead(Boss boss, float k)
            {
                if (!HeadOpen) return;
                headTimer -= k;
                if (headTimer > 0f && boss.CoreHits < T.burrowHitsPerOpening) return;
                HeadOpen = false;
                SetCore(boss, "head", false);
                Lit(boss, boss.Pose == HorizSac || boss.Pose == HorizHead);
            }
        }

        // ------------------------------------------------------------------ phase 3: sinkhole

        /// <summary>
        /// The floor caves in. It circles in the pit and lunges up through it where dust falls; in the air its head and its
        /// sac are both open (a harpoon from below meets the lowest end, a shot from above the highest).
        /// </summary>
        public sealed class Sinkhole : BossPhase
        {
            enum State { Collapse, Under, Tell, Lunge }

            State state;
            float timer, s;
            float x;
            bool flipped;

            static Tuning T => Tuning.I;

            /// <summary>True once every ground column is a gap.</summary>
            public bool Collapsed { get; private set; }
            public int Lunges { get; private set; }
            public float ColumnX { get; private set; } = float.NaN;
            public float FakeX { get; private set; } = float.NaN;
            public bool InAir => state == State.Lunge;

            public override void Enter(Boss boss)
            {
                CloseCores(boss);
                boss.ClearAnticipate();
                boss.Tilt = 0f;
                boss.Hidden = true;
                Collapsed = false;
                state = State.Collapse;
                var stage = boss.Stage;
                if (stage == null) return;
                // A red shadow along the floor, then the whole floor goes: Wick climbs onto a branch or a ladder.
                var floor = new Rect(-16f, 0f, 32f, 0.5f);
                stage.Telegraph(TellKind.RedShadow, floor, T.burrowCollapseTell, () => CaveIn(boss, stage));
            }

            void CaveIn(Boss boss, IBossStage stage)
            {
                stage.Arena?.OpenFloorGap(0, StageMap.Cols - 1);
                stage.Impact(Vector2.zero, 1.4f);
                Collapsed = true;
                state = State.Under;
                timer = T.burrowUnder;
            }

            public override void Tick(Boss boss, float dt, Vector2 target, float speedScale, int bubblesAlive)
            {
                var stage = boss.Stage;
                if (stage == null) return;
                float k = dt * speedScale * boss.HardRateScale;
                switch (state)
                {
                    case State.Collapse:
                        break;
                    case State.Under:
                        timer -= k;
                        if (timer <= 0f) StartTell(boss, stage);
                        break;
                    case State.Tell:
                        break;
                    case State.Lunge:
                        TickLunge(boss, stage, dt * speedScale * boss.HardSpeedScale);
                        break;
                }
            }

            public override void Exit(Boss boss)
            {
                CloseCores(boss);
                boss.Tilt = 0f;
            }

            void StartTell(Boss boss, IBossStage stage)
            {
                state = State.Tell;
                float lx = Mathf.Clamp(stage.WickBox.center.x + Random.Range(-2.5f, 2.5f), -EdgeX, EdgeX);
                ColumnX = lx;
                stage.Telegraph(TellKind.DustColumn, DustAt(lx, 6f), T.burrowLungeTell, () => Burst(boss, lx));
                FakeX = float.NaN;
                if (!boss.Hard) return;
                float fake = Mathf.Clamp(-lx, -EdgeX, EdgeX);
                if (Mathf.Abs(fake - lx) < 4f) fake = lx > 0f ? lx - 6f : lx + 6f;
                FakeX = fake;
                stage.Telegraph(TellKind.DustColumn, DustAt(fake, 6f), T.burrowFakeTell, () => stage.Puff(new Vector2(fake, 0.4f)));
            }

            void Burst(Boss boss, float lx)
            {
                Lunges++;
                x = lx;
                s = 0f;
                flipped = false;
                boss.Hidden = false;
                SetShape(boss, VertBoth, 1, true);
                boss.CoreHits = 0;
                SetCore(boss, "sac", true);
                SetCore(boss, "head", true);
                Lit(boss, false);
                boss.Tilt = 0f;
                boss.SetPosition(x, LungeY(0f));
                boss.EmitCue(BossCue.Emerge, new Vector2(x, 0.5f));
                boss.Stage.Impact(new Vector2(x, 0f), 0.8f);
                state = State.Lunge;
            }

            static float LungeY(float t) => -HalfLength - 1f + (T.burrowLungePeak + HalfLength + 1f) * 4f * t * (1f - t);

            /// <summary>It rises head first, turns over at the top and falls tail first... whichever end is lowest meets Wick's harpoon.</summary>
            void TickLunge(Boss boss, IBossStage stage, float step)
            {
                s += step / Mathf.Max(0.3f, T.burrowLungeTime);
                float t = Mathf.Clamp01(s);
                boss.SetPosition(x, LungeY(t));
                if (t > 0.5f && !flipped)
                {
                    flipped = true;
                    SetShape(boss, VertBoth, 1, false);
                    boss.Tilt = 180f;
                    Lit(boss, false);
                }
                if (boss.CoreHits >= T.burrowHitsPerOpening) CloseCores(boss);
                // Fully below the floor line it is out of sight.
                boss.Hidden = boss.Centre.y + HalfLength < 0f;
                if (s < 1f) return;
                CloseCores(boss);
                boss.Hidden = true;
                boss.Tilt = 0f;
                boss.EmitCue(BossCue.Dive, new Vector2(x, 0.4f));
                state = State.Under;
                timer = T.burrowUnder;
            }
        }
    }
}
