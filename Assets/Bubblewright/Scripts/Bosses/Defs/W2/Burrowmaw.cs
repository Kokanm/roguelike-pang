using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 2, the creature: a giant root grub with bark plates (design spec, World 2). Its sap sac, on its tail, is the
    /// core; in phase 2 its head becomes a second core while a thorn nut has cracked it.
    ///
    /// The grub has three bark plates between its head and its sac; one falls off at each phase break, so it is shorter
    /// every phase.
    ///
    /// Phase 1, Breach (7): a dust column on the floor, then 1 s later it leaps out of the soil in a long arc, sprays a
    /// pebble fan from the top and dives back in; the sac sticks out of the hole for a moment (open). Its whole body hurts.
    /// Phase 2, Strangle (7): it coils up a trunk and crawls the high branches, breaking every branch it crosses, and
    /// spits seed pods that burst into rings with a gap. Three thorn nuts hang from the canopy: shoot one loose and it drops
    /// on the head when the grub crawls under it, cracking the bark so the head is a core for 4 s. Phase 3, Sinkhole (8):
    /// the whole floor caves in. Down to one plate, it circles in the pit and leaps out where dust falls, in a
    /// high arc over Wick's column; in the air both ends are cores, so a harpoon from a branch meets one. On the hard road phases 1 and 3 show two dust columns (one is a fake), the pods come in
    /// pairs and one nut is missing.
    /// </summary>
    [Preserve]
    public sealed class Burrowmaw : BossDef
    {
        public const string ArenaName = "w2_burrowmaw_grove";

        /// <summary>The sprite and part sets: the grub flat (head right), upright (head up), a tail sticking out of a hole, with a core lit or not.</summary>
        public const int HorizSac = 0, VertSac = 1, TailOut = 2, HorizHead = 3, VertHead = 4, VertBoth = 5, HorizBoth = 6;
        /// <summary>Sprite sets per plate count: Boss.Pose is the shape plus Shapes times the plates it has lost.</summary>
        public const int Shapes = 7;

        /// <summary>Bark plates left: 3 in phase 1, 2 in phase 2, 1 in phase 3. A plate falls off when a phase ends.</summary>
        public static int Plates(Boss boss) => Mathf.Clamp(MaxPlates - boss.PhaseIndex - (boss.Staggering ? 1 : 0), 1, MaxPlates);
        /// <summary>Half the grub's length with this many plates.</summary>
        public static float HalfLengthOf(int plates) => EndLength + PlateLength * plates * 0.5f;
        public static float Half(Boss boss) => HalfLengthOf(Plates(boss));
        /// <summary>The shape a pose shows (HorizSac to HorizBoth), whatever its plate count.</summary>
        public static int ShapeOf(Boss boss) => boss.Pose % Shapes;

        /// <summary>Half the length of the whole grub at the start (three bark plates); it starts the fight this long.</summary>
        public const float HalfLength = EndLength + PlateLength * 1.5f;
        /// <summary>The head and the sac are each this long; between them sit the bark plates, one of which falls off at each phase break.</summary>
        public const float EndLength = 1.6f;
        public const float PlateLength = 1.25f;
        public const int MaxPlates = 3;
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
            boss.Visual = new BurrowmawRig(boss);
        }

        static BurrowmawRig Rig(Boss boss) => boss.Visual as BurrowmawRig;

        public override void TickStagger(Boss boss, float dt)
        {
            Rig(boss)?.TickStaggerFall(boss, dt);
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
            Rig(boss)?.SetAction(BurrowmawAction.IntroArc, t);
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
        public static void SetShape(Boss boss, int shape, int dir, bool up, int plates = 0)
        {
            if (plates <= 0) plates = Plates(boss);
            plates = Mathf.Clamp(plates, 1, MaxPlates);
            float b = PlateLength * plates * 0.5f; // half the bark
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
            boss.Pose = shape + Shapes * (MaxPlates - plates);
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
                head.Local = V(-1.1f, b, 2.2f, EndLength, up);
                sac.Local = V(-0.9f, -b - EndLength, 1.8f, EndLength, up);
                boss.AddPart(sac);
                boss.AddPart(head);
                boss.AddPart(new BossPart { Name = "bark", Local = V(-HalfWidth, -b, HalfWidth * 2f, b * 2f, up) });
                return;
            }
            sac.Local = H(-b - EndLength, -0.9f, EndLength, 1.8f, dir);
            head.Local = H(b, -1.1f, EndLength, 2.2f, dir);
            boss.AddPart(sac);
            boss.AddPart(head);
            boss.AddPart(new BossPart { Name = "bark", Local = H(-b, -HalfWidth, b * 2f, HalfWidth * 2f, dir) });
        }

        /// <summary>Which sprite set shows the lit core: the sac, the head, or both (a lunge).</summary>
        static void Lit(Boss boss, bool horizontal)
        {
            var sac = boss.Part("sac");
            var head = boss.Part("head");
            bool s = sac != null && sac.Open, h = head != null && head.Open;
            if (ShapeOf(boss) == TailOut) return;
            int lost = boss.Pose / Shapes * Shapes;
            if (horizontal) boss.Pose = lost + (s && h ? HorizBoth : h ? HorizHead : HorizSac);
            else boss.Pose = lost + (s && h ? VertBoth : h ? VertHead : VertSac);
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

        /// <summary>
        /// The phase is over: a bark plate detaches and tumbles off, and the grub falls under gravity from wherever it
        /// currently is down to the floor (intangible with no hitbox while falling and laying stunned through the stagger).
        /// </summary>
        static void ShedPlate(Boss boss, float fallbackX)
        {
            int plates = Mathf.Clamp(MaxPlates - (boss.PhaseIndex + 1), 1, MaxPlates);
            bool wasHidden = boss.Hidden;
            bool wasTailOut = ShapeOf(boss) == TailOut;
            float startX = Mathf.Clamp(wasHidden ? fallbackX : boss.Centre.x, -EdgeX, EdgeX);
            float startY = wasHidden ? HalfWidth + 0.15f : Mathf.Max(HalfWidth, boss.Centre.y);
            int dir = boss.Flip ? -1 : 1;

            boss.Hidden = false;
            boss.Intangible = true;
            boss.Tilt = 0f;
            SetShape(boss, HorizSac, dir, true, plates);
            boss.SetPosition(startX, startY);
            boss.PopVisual(new Vector2(1.16f, 0.86f), 0.20f);

            var rig = Rig(boss);
            rig?.TriggerPlateShed(new Vector2(startX, startY), dir);
            rig?.BeginStaggerFall(startX, startY, poppedOutOfHole: wasHidden || wasTailOut || startY <= TailY + 0.6f);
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
                boss.Intangible = false;
                Rig(boss)?.EndStaggerFall();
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
                ShedPlate(boss, float.IsNaN(toX) ? 0f : toX);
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
                Rig(boss)?.SetAction(BurrowmawAction.Arc, 0f);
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
                Rig(boss)?.SetAction(BurrowmawAction.Arc, s);
                bool descending = s > 0.5f;
                SetCore(boss, "sac", descending);
                if (descending && !fanned)
                {
                    fanned = true;
                    var fan = Patterns.Fan(boss.Centre, stage.WickBox.center, T.bulletSpeed, T.burrowPebbles, T.burrowPebbleSpread);
                    Pebbles += fan.Length;
                    stage.Fire(fan);
                    boss.EmitCue(BossCue.Cough, boss.Centre);
                    Rig(boss)?.TriggerCough();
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
                Rig(boss)?.SetAction(BurrowmawAction.TailOut, 0f);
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
            float timer, podClock, headTimer, clockT, crawlTellElapsed, crawlTellTotal;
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
                boss.Intangible = false;
                Rig(boss)?.EndStaggerFall();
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
                        Rig(boss)?.SetAction(BurrowmawAction.ClimbUp);
                        if (boss.Centre.y >= CrawlY - 1e-3f) StartCrawlTell(boss, stage);
                        break;
                    case State.CrawlTell:
                        crawlTellElapsed += dt;
                        Rig(boss)?.SetAction(BurrowmawAction.CrawlTell, crawlTellElapsed / Mathf.Max(0.05f, crawlTellTotal));
                        break; // the tell's own timer starts the crawl
                    case State.Crawl:
                        TickCrawl(boss, stage, move, k);
                        break;
                    case State.ClimbDown:
                        float y = Mathf.Max(Half(boss), boss.Centre.y - T.burrowClimbSpeed * move);
                        boss.SetPosition(-side * TrunkX, y);
                        Rig(boss)?.SetAction(BurrowmawAction.ClimbDown);
                        if (y <= Half(boss) + 1e-3f)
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
                foreach (var nut in nuts)
                {
                    if (nut?.part != null) boss.RemovePart(nut.part);
                    if (nut != null) nut.state = NutState.Gone;
                }
                for (int i = 0; i < nuts.Length; i++) boss.ShowMarker("nut" + i, false);
                ShedPlate(boss, boss.Centre.x);
            }

            void Emerge(Boss boss)
            {
                boss.Hidden = false;
                SetShape(boss, VertSac, 1, true);
                Lit(boss, false);
                boss.SetPosition(TrunkSideX, Half(boss));
                boss.PopVisual(new Vector2(0.8f, 1.25f), 0.22f);
                boss.EmitCue(BossCue.Emerge, new Vector2(TrunkSideX, 0.5f));
                boss.Stage.Impact(new Vector2(TrunkSideX, 0f), 0.6f);
                crawlDir = -side;
                Rig(boss)?.SetAction(BurrowmawAction.ClimbUp);
                state = State.ClimbUp;
            }

            /// <summary>At the top of the trunk a red shadow runs along the branch row, then it turns and crawls.</summary>
            void StartCrawlTell(Boss boss, IBossStage stage)
            {
                state = State.CrawlTell;
                crawlTellElapsed = 0f;
                SetShape(boss, HorizSac, crawlDir, true);
                boss.SetPosition(side * (13f - Half(boss) - 0.2f), CrawlY);
                var lane = new Rect(-13f, HighRow, 26f, 0.5f);
                crawlTellTotal = stage.Telegraph(TellKind.RedShadow, lane, T.burrowCrawlTell, () =>
                {
                    state = State.Crawl;
                    podClock = T.burrowPodEvery * 0.5f;
                    boss.EmitCue(BossCue.Step, boss.Centre);
                    Rig(boss)?.SetAction(BurrowmawAction.Crawl);
                });
                Rig(boss)?.SetAction(BurrowmawAction.CrawlTell, 0f);
            }

            /// <summary>The grub crawls to the far trunk, breaking the branch tiles under its body as it goes.</summary>
            void TickCrawl(Boss boss, IBossStage stage, float move, float k)
            {
                float x = boss.Centre.x + crawlDir * T.burrowCrawlSpeed * move;
                float limit = 13f - Half(boss) - 0.5f;
                bool done = crawlDir * x >= limit;
                x = done ? crawlDir * limit : x;
                boss.SetPosition(x, CrawlY + Mathf.Abs(Mathf.Sin(clockT * 8f)) * 0.1f);
                boss.Tilt = Mathf.Sin(clockT * 6f) * 2.5f;
                Rig(boss)?.SetAction(BurrowmawAction.Crawl);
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
                int c0 = StageMap.Col(x - Half(boss)), c1 = StageMap.Col(x + Half(boss));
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
                Rig(boss)?.TriggerCough();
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
                Lit(boss, ShapeOf(boss) == HorizSac || ShapeOf(boss) == HorizHead);
            }

            void TickHead(Boss boss, float k)
            {
                if (!HeadOpen) return;
                headTimer -= k;
                if (headTimer > 0f && boss.CoreHits < T.burrowHitsPerOpening) return;
                HeadOpen = false;
                SetCore(boss, "head", false);
                Lit(boss, ShapeOf(boss) == HorizSac || ShapeOf(boss) == HorizHead);
            }
        }

        // ------------------------------------------------------------------ phase 3: sinkhole

        /// <summary>
        /// The floor caves in. Down to its last plate, it circles in the pit and leaps out of it where dust falls, in a high
        /// arc over Wick's column, spraying pebbles from the top; in the air its head and sac are both open, so a harpoon
        /// from a branch or a ladder under the arc meets a core.
        /// </summary>
        public sealed class Sinkhole : BossPhase
        {
            enum State { Collapse, Under, Tell, Lunge }

            State state;
            float timer, s;
            float fromX, toX;
            bool fanned;
            int lastDir = 1;

            static Tuning T => Tuning.I;

            /// <summary>True once every ground column is a gap.</summary>
            public bool Collapsed { get; private set; }
            public int Lunges { get; private set; }
            /// <summary>Where the last lunge leaves the pit and where it lands back in it.</summary>
            public float ColumnX { get; private set; } = float.NaN;
            public float LandX => toX;
            public float FakeX { get; private set; } = float.NaN;
            public bool InAir => state == State.Lunge;

            public override void Enter(Boss boss)
            {
                boss.Intangible = false;
                Rig(boss)?.EndStaggerFall();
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
                    case State.Tell:
                        break; // a tell's own timer moves it on
                    case State.Under:
                        boss.Hidden = true;
                        timer -= k;
                        if (timer <= 0f) StartTell(boss, stage);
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

            /// <summary>
            /// It leaves the pit half a span on the middle side of Wick and flies out past him toward the nearer trunk, so it
            /// comes up away from him and its high glide is over his column. Both ends stay inside the trunks.
            /// </summary>
            void StartTell(Boss boss, IBossStage stage)
            {
                state = State.Tell;
                float wx = Mathf.Clamp(stage.WickBox.center.x, -EdgeX, EdgeX);
                int dir = Mathf.Abs(wx) < 2f ? -lastDir : (wx > 0f ? 1 : -1);
                lastDir = dir;
                float half = T.burrowLungeSpan * 0.5f;
                float x0 = Mathf.Clamp(wx - dir * half, -EdgeX, EdgeX);
                float x1 = Mathf.Clamp(x0 + dir * T.burrowLungeSpan, -EdgeX, EdgeX);
                ColumnX = x0;
                fromX = x0;
                toX = x1;
                stage.Telegraph(TellKind.DustColumn, DustAt(x0, 6f), T.burrowLungeTell, () => Burst(boss, stage));
                FakeX = float.NaN;
                if (!boss.Hard) return;
                float fake = Mathf.Clamp(x1, -EdgeX, EdgeX);
                if (Mathf.Abs(fake - x0) < 4f) fake = x0 > 0f ? x0 - 6f : x0 + 6f;
                FakeX = fake;
                stage.Telegraph(TellKind.DustColumn, DustAt(fake, 6f), T.burrowFakeTell, () => stage.Puff(new Vector2(fake, 0.4f)));
            }

            void Burst(Boss boss, IBossStage stage)
            {
                Lunges++;
                s = 0f;
                fanned = false;
                int dir = toX >= fromX ? 1 : -1;
                boss.Hidden = false;
                SetShape(boss, HorizSac, dir, true);
                boss.CoreHits = 0;
                SetCore(boss, "sac", true);
                SetCore(boss, "head", true);
                Lit(boss, true);
                boss.SetPosition(fromX, LungeY(0f));
                boss.EmitCue(BossCue.Emerge, new Vector2(fromX, 0.5f));
                stage.Impact(new Vector2(fromX, 0f), 0.8f);
                Rig(boss)?.SetAction(BurrowmawAction.Lunge, 0f);
                state = State.Lunge;
            }

            /// <summary>
            /// Centre height t of the way (0 to 1) through a lunge: it shoots up out of the pit, glides high near burrowLungePeak
            /// for most of the arc, and plunges back (1 - (2t - 1)^4, flatter on top than a parabola).
            /// </summary>
            public static float LungeY(float t)
            {
                float m = 2f * t - 1f;
                return -HalfWidth - 0.5f + (T.burrowLungePeak + HalfWidth + 0.5f) * (1f - m * m * m * m);
            }

            void TickLunge(Boss boss, IBossStage stage, float step)
            {
                s += step / Mathf.Max(0.3f, T.burrowLungeTime);
                float t = Mathf.Clamp01(s);
                boss.SetPosition(Mathf.Lerp(fromX, toX, t), LungeY(t));
                float dx = Mathf.Max(0.5f, Mathf.Abs(toX - fromX));
                float rise = T.burrowLungePeak + HalfWidth + 0.5f;
                float m = 2f * t - 1f;
                boss.Tilt = Mathf.Clamp(Mathf.Atan2(-rise * 8f * m * m * m, dx) * Mathf.Rad2Deg, -70f, 70f);
                Rig(boss)?.SetAction(BurrowmawAction.Lunge, t);
                if (t >= 0.5f && !fanned)
                {
                    fanned = true;
                    var fan = Patterns.Fan(boss.Centre, stage.WickBox.center, T.bulletSpeed, T.burrowPebbles, T.burrowPebbleSpread);
                    stage.Fire(fan);
                    boss.EmitCue(BossCue.Cough, boss.Centre);
                    Rig(boss)?.TriggerCough();
                }
                if (boss.CoreHits >= T.burrowHitsPerOpening) { CloseCores(boss); Lit(boss, true); }
                if (s < 1f) return;
                CloseCores(boss);
                boss.Hidden = true;
                boss.Tilt = 0f;
                boss.EmitCue(BossCue.Dive, new Vector2(toX, 0.4f));
                state = State.Under;
                timer = T.burrowUnder;
            }
        }
    }
}
