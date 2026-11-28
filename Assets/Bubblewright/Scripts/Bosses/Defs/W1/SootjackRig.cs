using UnityEngine;

namespace Bubblewright
{
    /// <summary>What Sootjack is currently doing, used by SootjackRig to drive its spider legs, pipe lid and furnace glow.</summary>
    public enum SootjackAction
    {
        IntroAir,
        Stand,
        Walk,
        StompTell,
        StompImpact,
        CoughTell,
        Tired,
        HopTell,
        HopAir,
        Perch,
        Hover,
        Charge,
    }

    /// <summary>
    /// Procedural pixel-art animation rig for Sootjack:
    /// - Four articulated 2-bone IK mechanical spider legs (2 darker rear legs behind the stove, 2 brighter foreground legs
    ///   bolted onto the stove's front corners) rendered onto reusable pixel-grid textures with crisp 1 px ink outlines.
    /// - True alternating diagonal spider gait on the roof (planted feet stay locked to the roof while the body moves,
    ///   rocks, squashes and recoils; swinging legs lift in high spider arcs).
    /// - Expressive poses for every phase: rearing up for stomps, crouching for coughs & hops, trailing/tucking mid-air,
    ///   gripping chimney rims while forelegs coil over the drop, kicking in the flue updraft, and folding back along the
    ///   charging sled.
    /// - Hinged iron chimney damper lid that chatters on smoke puffs and flips open on coughs, plus breathing furnace glow
    ///   inside the visor slit and open belly grate.
    /// Strictly visual: never alters Boss.Centre, Boss.Body or any BossPart collision box.
    /// </summary>
    public sealed class SootjackRig : IBossVisual
    {
        const int Ppu = 15;
        const int CanvasW = 192;
        const int CanvasH = 120;
        const int OriginX = 96;
        const int OriginY = 68;

        struct LegSpec
        {
            public int side;          // -1 rear/left (unflipped), +1 front/right (unflipped)
            public bool isFront;      // true = foreground layer (order 52), false = background layer (order 48)
            public int gaitGroup;     // 0 or 1: diagonal spider pairing (BackLeft+FrontRight vs BackRight+FrontLeft)
            public Vector2 hipLocal;  // attachment point on the unflipped stove
            public float restFootX;   // ideal foot X relative to Centre on flat roof
            public float perchFootX;  // local foot X when gripping chimney/platform in PerchPose
            public float femurLen;    // upper spider segment
            public float tibiaLen;    // lower spider segment
            public float strideTrig;  // horizontal drift before taking a step
            public float phaseOffset; // out-of-phase timing for hover kicking & spasm
        }

        struct LegState
        {
            public Vector2 hipWorld;
            public Vector2 kneeWorld;
            public Vector2 footWorld;
            public Vector2 stepFrom;
            public Vector2 stepTo;
            public float stepT;        // 0..1 while swinging, >= 1 when planted
            public float stepDuration;
            public float stepLift;
            public bool clawCurled;    // curled downward/inward when airborne or folded
        }

        // Four spider legs: BackLeft (0), BackRight (1), FrontLeft (2), FrontRight (3).
        // Archway under the belly (|x| < 2.6) stays completely clear so Wick can walk under and shoot the grate.
        static readonly LegSpec[] Specs =
        {
            new LegSpec { side = -1, isFront = false, gaitGroup = 0, hipLocal = new Vector2(-2.25f, -0.10f), restFootX = -4.15f, perchFootX = -4.05f, femurLen = 2.35f, tibiaLen = 3.55f, strideTrig = 0.85f, phaseOffset = 0.0f },
            new LegSpec { side = +1, isFront = false, gaitGroup = 1, hipLocal = new Vector2(+2.25f, -0.10f), restFootX = +4.15f, perchFootX = +3.75f, femurLen = 2.35f, tibiaLen = 3.55f, strideTrig = 0.85f, phaseOffset = 1.7f },
            new LegSpec { side = -1, isFront = true,  gaitGroup = 1, hipLocal = new Vector2(-2.75f, -0.35f), restFootX = -3.05f, perchFootX = -3.00f, femurLen = 2.05f, tibiaLen = 3.25f, strideTrig = 0.72f, phaseOffset = 3.1f },
            new LegSpec { side = +1, isFront = true,  gaitGroup = 0, hipLocal = new Vector2(+2.75f, -0.35f), restFootX = +3.05f, perchFootX = +3.20f, femurLen = 2.05f, tibiaLen = 3.25f, strideTrig = 0.72f, phaseOffset = 4.6f },
        };

        sealed class LegLayer
        {
            public readonly SpriteRenderer sr;
            public readonly Texture2D tex;
            public readonly Sprite sprite;
            public readonly Color32[] pixels;
            public readonly Color32[] copy;
            public int dirtyMinX, dirtyMinY, dirtyMaxX, dirtyMaxY;
            public int lastHash;
            public bool hasDrawn;

            public LegLayer(Transform parent, string name, int sortOrder)
            {
                pixels = new Color32[CanvasW * CanvasH];
                copy = new Color32[CanvasW * CanvasH];
                tex = new Texture2D(CanvasW, CanvasH, TextureFormat.RGBA32, false)
                {
                    name = name + "_Tex",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                sprite = Sprite.Create(tex, new Rect(0, 0, CanvasW, CanvasH),
                    new Vector2(OriginX / (float)CanvasW, OriginY / (float)CanvasH), Ppu, 0, SpriteMeshType.FullRect);
                sprite.name = name + "_Sprite";

                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                Sorting.Apply(sr, Layer.Bubbles, sortOrder);
                Game.ApplySpriteMaterial(sr);
            }

            public void ClearDirty()
            {
                if (!hasDrawn) return;
                int x0 = Mathf.Clamp(dirtyMinX, 0, CanvasW - 1);
                int x1 = Mathf.Clamp(dirtyMaxX, 0, CanvasW - 1);
                int y0 = Mathf.Clamp(dirtyMinY, 0, CanvasH - 1);
                int y1 = Mathf.Clamp(dirtyMaxY, 0, CanvasH - 1);
                var clear = Palette.Clear;
                for (int y = y0; y <= y1; y++)
                {
                    int row = y * CanvasW;
                    for (int x = x0; x <= x1; x++) pixels[row + x] = clear;
                }
                hasDrawn = false;
            }

            public void Dispose()
            {
                DestroyAsset(sprite);
                DestroyAsset(tex);
            }
        }

        readonly LegLayer backLayer;
        readonly LegLayer frontLayer;
        readonly SpriteRenderer lidSr;
        readonly SpriteRenderer visorGlowSr;
        readonly SpriteRenderer grateGlowSr;
        readonly Sprite lidSprite;
        readonly Sprite lidFlashSprite;
        readonly Color32 rustColor;

        readonly LegState[] legs = new LegState[4];
        SootjackAction action = SootjackAction.IntroAir;
        SootjackAction lastAction = SootjackAction.IntroAir;
        float actionProgress;
        float stompSlamTimer;
        float clock;
        float lastBossX;
        float bossVelX;
        int lastPose = -1;
        bool lastFlip;
        bool wasHidden = true;
        bool initialized;

        // Hinged iron damper lid on the chimney pipe.
        float lidAngle;
        float lidVel;

        public int LegCount => legs.Length;
        public int StepsTaken { get; private set; }
        public float LidAngle => lidAngle;
        public SootjackAction Action => action;

        public SootjackRig(Boss boss)
        {
            rustColor = Palette.Mix(boss.Theme.tileFill, Palette.Hex(0x8A4B32), 0.7f);
            backLayer = new LegLayer(boss.transform, "SootjackBackLegs", 48);
            frontLayer = new LegLayer(boss.transform, "SootjackFrontLegs", 52);

            lidSprite = SootjackArt.PipeLid(boss.Theme, false);
            lidFlashSprite = SootjackArt.PipeLid(boss.Theme, true);
            lidSr = CreateChildSprite(boss.transform, "PipeLid", lidSprite, 51);
            visorGlowSr = CreateChildSprite(boss.transform, "VisorEmber", SootjackArt.VisorEmber(), 51);
            grateGlowSr = CreateChildSprite(boss.transform, "GrateEmber", SootjackArt.GrateEmber(), 51);
        }

        static SpriteRenderer CreateChildSprite(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            Sorting.Apply(sr, Layer.Bubbles, order);
            Game.ApplySpriteMaterial(sr);
            return sr;
        }

        /// <summary>Updates the current high-level boss action (called by Sootjack's phases).</summary>
        public void SetAction(SootjackAction next, float progress = 0f)
        {
            action = next;
            actionProgress = Mathf.Clamp01(progress);
        }

        /// <summary>Slams the raised front legs down hard on a stomp impact.</summary>
        public void TriggerStomp()
        {
            action = SootjackAction.StompImpact;
            actionProgress = 0f;
            stompSlamTimer = 0.22f;
            lidVel = Mathf.Max(lidVel, 180f);
        }

        /// <summary>Flips the hinged chimney damper lid wide open when coughing out a soot fan.</summary>
        public void TriggerCough()
        {
            lidVel = 460f;
        }

        /// <summary>Chatters the chimney lid subtly on each smoke puff.</summary>
        public void TriggerPuff()
        {
            lidVel = Mathf.Max(lidVel, 130f);
        }

        /// <summary>Returns the current world-space joints of leg i (0..3) for inspection and tests.</summary>
        public (Vector2 hip, Vector2 knee, Vector2 foot, float femurLen, float tibiaLen) GetLegJoints(int i)
        {
            var l = legs[i];
            var s = Specs[i];
            return (l.hipWorld, l.kneeWorld, l.footWorld, s.femurLen, s.tibiaLen);
        }

        // ------------------------------------------------------------------ tick

        public void Tick(Boss boss, float dt)
        {
            if (dt <= 0f) return;
            clock += dt;

            // Compute smoothed horizontal body velocity for gait stride lead.
            if (initialized)
            {
                float rawVx = (boss.Centre.x - lastBossX) / Mathf.Max(1e-4f, dt);
                bossVelX = Mathf.Lerp(bossVelX, Mathf.Clamp(rawVx, -16f, 16f), Mathf.Clamp01(dt * 14f));
            }
            else
            {
                bossVelX = 0f;
            }
            lastBossX = boss.Centre.x;

            bool resetPose = !initialized || boss.Pose != lastPose || boss.Flip != lastFlip || (wasHidden && !boss.Hidden);
            bool justLandedOnPerch = lastAction == SootjackAction.HopAir && action == SootjackAction.Perch;
            bool justLandedFromIntro = lastAction == SootjackAction.IntroAir && boss.Entered;
            lastPose = boss.Pose;
            lastFlip = boss.Flip;
            wasHidden = boss.Hidden;
            lastAction = action;

            if (stompSlamTimer > 0f) stompSlamTimer = Mathf.Max(0f, stompSlamTimer - dt);

            UpdateLid(boss, dt);
            UpdateHips(boss);

            if (resetPose || justLandedOnPerch || justLandedFromIntro)
            {
                SnapFeetToPose(boss);
                initialized = true;
            }

            if (boss.Hidden) return;

            if (boss.Dying)
                TickDyingLegs(boss, dt);
            else if (boss.Staggering)
                TickStaggerLegs(boss, dt);
            else if (!boss.Entered)
                TickAirLegs(boss, dt, 0.5f, reachingDown: true);
            else if (boss.Pose == Sootjack.ChargePose)
                TickChargeLegs(boss, dt);
            else if (action == SootjackAction.HopAir)
                TickAirLegs(boss, dt, actionProgress, reachingDown: actionProgress > 0.62f);
            else if (boss.Pose == Sootjack.PerchPose)
                TickPerchLegs(boss, dt);
            else if (action == SootjackAction.Hover)
                TickHoverLegs(boss, dt);
            else
                TickRoofLegs(boss, dt);

            SolveAllIK(boss);
        }

        void UpdateLid(Boss boss, float dt)
        {
            // Panting / tiring / staggering chatters the chimney damper lid.
            float target = 0f;
            if (boss.Dying)
                target = 25f + Mathf.Sin(clock * 38f) * 20f;
            else if (boss.Staggering)
                target = 16f + Mathf.Sin(clock * 22f) * 10f;
            else if (action == SootjackAction.CoughTell)
                target = Mathf.Lerp(0f, 14f, Ease.InQuad(actionProgress)) + Mathf.Sin(clock * 26f) * 3f;
            else if (action == SootjackAction.Tired || boss.Opening || boss.AnyCoreOpen)
                target = 10f + Mathf.Abs(Mathf.Sin(clock * 9f)) * 12f;

            float spring = (target - lidAngle) * 150f - lidVel * 14f;
            lidVel += spring * dt;
            lidAngle = Mathf.Clamp(lidAngle + lidVel * dt, 0f, 65f);
        }

        void UpdateHips(Boss boss)
        {
            Vector2 bodyPos = boss.transform.position;
            Vector3 scale = boss.transform.localScale;
            float rad = (boss.Flip ? -boss.Tilt : boss.Tilt) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            float flipSign = boss.Flip ? -1f : 1f;

            for (int i = 0; i < 4; i++)
            {
                Vector2 local = Specs[i].hipLocal;
                if (boss.Pose == Sootjack.ChargePose)
                    local = new Vector2(Specs[i].side * (Specs[i].isFront ? 2.5f : 1.7f), -0.15f);
                float sx = local.x * flipSign * scale.x;
                float sy = local.y * scale.y;
                float rx = sx * cos - sy * sin;
                float ry = sx * sin + sy * cos;
                legs[i].hipWorld = new Vector2(bodyPos.x + rx, bodyPos.y + ry);
            }
        }

        void SnapFeetToPose(Boss boss)
        {
            float flipSign = boss.Flip ? -1f : 1f;
            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                var spec = Specs[i];
                leg.stepT = 1f;
                leg.clawCurled = false;

                if (boss.Pose == Sootjack.ChargePose)
                {
                    leg.footWorld = ChargeFootTarget(boss, i);
                    leg.clawCurled = true;
                }
                else if (!boss.Entered || action == SootjackAction.Hover || action == SootjackAction.HopAir)
                {
                    leg.footWorld = new Vector2(boss.Centre.x + spec.restFootX * flipSign, boss.Centre.y - Sootjack.HalfHeight);
                    leg.clawCurled = true;
                }
                else if (boss.Pose == Sootjack.PerchPose)
                {
                    leg.footWorld = PerchFootTarget(boss, i);
                    leg.clawCurled = spec.side > 0;
                }
                else
                {
                    leg.footWorld = new Vector2(boss.Centre.x + spec.restFootX * flipSign, 0f);
                }
                leg.stepFrom = leg.stepTo = leg.footWorld;
            }
            SolveAllIK(boss);
        }

        // ------------------------------------------------------------------ leg controllers per state

        void TickRoofLegs(Boss boss, float dt)
        {
            float flipSign = boss.Flip ? -1f : 1f;
            float cx = boss.Centre.x;
            bool walking = action == SootjackAction.Walk;
            bool rearing = action == SootjackAction.StompTell;
            bool slamming = stompSlamTimer > 0f;
            bool bracing = action == SootjackAction.CoughTell || action == SootjackAction.Tired || action == SootjackAction.HopTell;

            // Extra stance widening on cough inhale, tired sag, or crouch.
            float extraSpread = 0f;
            if (action == SootjackAction.CoughTell) extraSpread = 0.28f * Ease.InQuad(actionProgress);
            else if (action == SootjackAction.Tired) extraSpread = 0.35f;
            else if (action == SootjackAction.HopTell) extraSpread = -0.18f * Ease.InQuad(actionProgress); // coiling inward like a jumping spider

            // Advance active steps first.
            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                if (leg.stepT < 1f)
                {
                    leg.stepT = Mathf.Min(1f, leg.stepT + dt / Mathf.Max(0.04f, leg.stepDuration));
                    float hx = Ease.OutCubic(leg.stepT);
                    float arc = Mathf.Sin(leg.stepT * Mathf.PI) * leg.stepLift;
                    leg.footWorld = new Vector2(Mathf.Lerp(leg.stepFrom.x, leg.stepTo.x, hx), Mathf.Lerp(leg.stepFrom.y, leg.stepTo.y, hx) + arc);
                    leg.clawCurled = leg.stepT > 0.12f && leg.stepT < 0.88f;
                    if (leg.stepT >= 1f)
                    {
                        leg.footWorld = leg.stepTo;
                        leg.clawCurled = false;
                    }
                }
            }

            // Front legs rear up menacingly during StompTell, then slam back to y = 0 on StompImpact!
            if (rearing)
            {
                float u = Ease.InQuad(actionProgress);
                for (int i = 0; i < 4; i++)
                {
                    ref var leg = ref legs[i];
                    var spec = Specs[i];
                    float side = spec.side * flipSign;
                    leg.stepT = 1f;
                    if (spec.isFront)
                    {
                        float targetX = cx + side * Mathf.Lerp(Mathf.Abs(spec.restFootX), 2.55f, u);
                        float targetY = Mathf.Lerp(0f, 1.35f, u) + Mathf.Sin(clock * 28f + spec.phaseOffset) * 0.04f * u;
                        leg.footWorld = Vector2.Lerp(leg.footWorld, new Vector2(targetX, targetY), Mathf.Clamp01(dt * 18f));
                        leg.clawCurled = u > 0.2f;
                    }
                    else
                    {
                        // Back legs immediately plant wide onto the roof to brace the rearing stove.
                        leg.footWorld.y = 0f;
                        leg.clawCurled = false;
                    }
                }
                return;
            }

            if (slamming)
            {
                for (int i = 0; i < 4; i++)
                {
                    ref var leg = ref legs[i];
                    var spec = Specs[i];
                    float side = spec.side * flipSign;
                    leg.stepT = 1f;
                    float targetX = cx + side * (Mathf.Abs(spec.restFootX) + (spec.isFront ? 0.22f : 0.12f));
                    leg.footWorld = new Vector2(
                        Mathf.MoveTowards(leg.footWorld.x, targetX, dt * 16f),
                        Mathf.MoveTowards(leg.footWorld.y, 0f, dt * 28f));
                    leg.clawCurled = leg.footWorld.y > 0.1f;
                }
                return;
            }

            // Alternating diagonal spider gait while walking (or square-up step when standing).
            float lead = walking ? Mathf.Clamp(bossVelX * 0.16f, -0.75f, 0.75f) : 0f;
            float speedFactor = boss.Hard ? 1.18f : 1f;
            float duration = (walking ? 0.15f : 0.14f) / speedFactor;

            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                var spec = Specs[i];
                float side = spec.side * flipSign;
                float idealX = cx + side * (Mathf.Abs(spec.restFootX) + extraSpread) + lead;

                // Safety snap if the boss teleported (e.g., tests or scene reset).
                if (Vector2.Distance(leg.footWorld, leg.hipWorld) > spec.femurLen + spec.tibiaLen + 1.5f)
                {
                    leg.footWorld = new Vector2(idealX, 0f);
                    leg.stepFrom = leg.stepTo = leg.footWorld;
                    leg.stepT = 1f;
                    leg.clawCurled = false;
                    continue;
                }

                if (leg.stepT < 1f) continue;

                // Keep planted feet glued to the roof.
                leg.footWorld.y = Mathf.MoveTowards(leg.footWorld.y, 0f, dt * 16f);
                leg.clawCurled = false;

                float drift = Mathf.Abs(leg.footWorld.x - idealX);
                float trigger = walking ? spec.strideTrig : (bracing ? 0.55f : 0.65f);
                if (drift > trigger && CanStartStep(spec.gaitGroup))
                {
                    leg.stepFrom = leg.footWorld;
                    leg.stepTo = new Vector2(idealX, 0f);
                    leg.stepT = 0f;
                    leg.stepDuration = duration;
                    leg.stepLift = walking ? (spec.isFront ? 0.90f : 0.72f) : 0.52f;
                    StepsTaken++;
                }
            }
        }

        /// <summary>
        /// Diagonal spider gait rule: allow a leg in gaitGroup to lift only when the opposite diagonal pair is planted
        /// (or past 68% of its swing), guaranteeing at least two spider feet grip the roof at all times.
        /// </summary>
        bool CanStartStep(int gaitGroup)
        {
            for (int i = 0; i < 4; i++)
                if (Specs[i].gaitGroup != gaitGroup && legs[i].stepT < 0.68f)
                    return false;
            return true;
        }

        Vector2 PerchFootTarget(Boss boss, int i)
        {
            var spec = Specs[i];
            float flipSign = boss.Flip ? -1f : 1f;
            float perchY = boss.Centre.y + Sootjack.BellyLocalY - Sootjack.LegH;
            if (spec.side < 0)
            {
                // Back pair grips the chimney top / high platform rim solidly.
                return new Vector2(boss.Centre.x + spec.perchFootX * flipSign, perchY);
            }
            // Front pair (hanging over open air) coils defensively beside the leaning stove, clear of the belly grate.
            float breathe = Mathf.Sin(clock * (action == SootjackAction.Tired ? 11f : 4.2f) + spec.phaseOffset);
            float coilX = spec.isFront ? 3.85f : 4.25f;
            float coilY = (spec.isFront ? -1.25f : -0.65f) + breathe * 0.14f;
            if (action == SootjackAction.HopTell)
            {
                float u = Ease.InQuad(actionProgress);
                coilX -= 0.25f * u;
                coilY += 0.22f * u;
            }
            return new Vector2(boss.Centre.x + coilX * flipSign, boss.Centre.y + coilY);
        }

        void TickPerchLegs(Boss boss, float dt)
        {
            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                var spec = Specs[i];
                leg.stepT = 1f;
                Vector2 target = PerchFootTarget(boss, i);
                leg.footWorld = Vector2.Lerp(leg.footWorld, target, Mathf.Clamp01(dt * 16f));
                leg.clawCurled = spec.side > 0;
            }
        }

        void TickAirLegs(Boss boss, float dt, float progress, bool reachingDown)
        {
            float flipSign = boss.Flip ? -1f : 1f;
            // Launch stretches legs out, apex tucks them under/wide, landing reaches feet toward the perch.
            float tuck = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                var spec = Specs[i];
                leg.stepT = 1f;
                float spread = Mathf.Abs(spec.restFootX) + (reachingDown ? 0.25f : -0.45f * tuck);
                float drop = reachingDown ? Sootjack.HalfHeight + 0.25f : Mathf.Lerp(Sootjack.HalfHeight + 0.15f, 1.85f, tuck);
                float kick = Mathf.Sin(clock * 12f + spec.phaseOffset) * 0.16f;
                Vector2 target = new Vector2(
                    boss.Centre.x + spec.side * flipSign * spread - Mathf.Clamp(bossVelX * 0.08f, -0.7f, 0.7f),
                    boss.Centre.y - drop + kick);
                leg.footWorld = Vector2.Lerp(leg.footWorld, target, Mathf.Clamp01(dt * 14f));
                leg.clawCurled = true;
            }
        }

        void TickHoverLegs(Boss boss, float dt)
        {
            float flipSign = boss.Flip ? -1f : 1f;
            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                var spec = Specs[i];
                leg.stepT = 1f;
                float wave = Mathf.Sin(clock * 10.5f + spec.phaseOffset);
                float kick = Mathf.Cos(clock * 10.5f + spec.phaseOffset);
                float xOff = spec.side * flipSign * (Mathf.Abs(spec.restFootX) + 0.35f + wave * 0.45f);
                float yOff = -Sootjack.HalfHeight + 0.15f + kick * 0.42f;
                Vector2 target = new Vector2(boss.Centre.x + xOff, Mathf.Max(0.15f, boss.Centre.y + yOff));
                leg.footWorld = Vector2.Lerp(leg.footWorld, target, Mathf.Clamp01(dt * 14f));
                leg.clawCurled = true;
            }
        }

        Vector2 ChargeFootTarget(Boss boss, int i)
        {
            var spec = Specs[i];
            float dir = boss.Flip ? -1f : 1f; // +1 moving right, -1 moving left
            // Fold all 4 spider legs tightly backward along the sled flanks, strictly within sled height [0, sootChargeHeight].
            float rumble = Mathf.Sin(clock * 32f + spec.phaseOffset) * 0.06f;
            float xBack = spec.side < 0 ? -3.65f : 0.25f;
            if (!spec.isFront) xBack -= 0.40f;
            float yLow = (spec.isFront ? 0.14f : 0.36f) + rumble;
            return new Vector2(boss.Centre.x + xBack * dir, Mathf.Clamp(yLow, 0.05f, Tuning.I.sootChargeHeight - 0.15f));
        }

        void TickChargeLegs(Boss boss, float dt)
        {
            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                leg.stepT = 1f;
                Vector2 target = ChargeFootTarget(boss, i);
                leg.footWorld = Vector2.Lerp(leg.footWorld, target, Mathf.Clamp01(dt * 24f));
                leg.clawCurled = true;
            }
        }

        void TickStaggerLegs(Boss boss, float dt)
        {
            float flipSign = boss.Flip ? -1f : 1f;
            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                var spec = Specs[i];
                leg.stepT = 1f;
                float tremor = Mathf.Sin(clock * 28f + spec.phaseOffset) * 0.08f;
                if (boss.Pose == Sootjack.PerchPose)
                {
                    Vector2 target = PerchFootTarget(boss, i) + new Vector2(tremor, tremor * 0.5f);
                    leg.footWorld = Vector2.Lerp(leg.footWorld, target, Mathf.Clamp01(dt * 12f));
                    leg.clawCurled = spec.side > 0;
                }
                else
                {
                    float targetX = boss.Centre.x + spec.side * flipSign * (Mathf.Abs(spec.restFootX) + 0.4f) + tremor;
                    leg.footWorld = Vector2.Lerp(leg.footWorld, new Vector2(targetX, 0f), Mathf.Clamp01(dt * 10f));
                    leg.clawCurled = false;
                }
            }
        }

        void TickDyingLegs(Boss boss, float dt)
        {
            float flipSign = boss.Flip ? -1f : 1f;
            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                var spec = Specs[i];
                leg.stepT = 1f;
                float spasmX = Mathf.Sin(clock * 26f + spec.phaseOffset * 1.3f) * 0.55f;
                float spasmY = Mathf.Abs(Mathf.Sin(clock * 19f + spec.phaseOffset)) * 0.95f;
                Vector2 target = new Vector2(
                    boss.Centre.x + spec.side * flipSign * (Mathf.Abs(spec.restFootX) + 0.3f) + spasmX,
                    Mathf.Max(0f, boss.Centre.y - Sootjack.HalfHeight + spasmY));
                leg.footWorld = Vector2.Lerp(leg.footWorld, target, Mathf.Clamp01(dt * 18f));
                leg.clawCurled = spasmY > 0.25f;
            }
        }

        // ------------------------------------------------------------------ 2-bone analytical IK

        void SolveAllIK(Boss boss)
        {
            float flipSign = boss.Flip ? -1f : 1f;
            bool charge = boss.Pose == Sootjack.ChargePose;
            for (int i = 0; i < 4; i++)
            {
                ref var leg = ref legs[i];
                var spec = Specs[i];
                float bendSign = charge ? -flipSign : spec.side * flipSign;
                float l1 = charge ? spec.femurLen * 0.58f : spec.femurLen;
                float l2 = charge ? spec.tibiaLen * 0.58f : spec.tibiaLen;
                Solve2BoneIK(leg.hipWorld, ref leg.footWorld, l1, l2, bendSign, out leg.kneeWorld);
                if (charge)
                {
                    // Clamp tucked knees cleanly inside the charging sled's vertical silhouette.
                    leg.kneeWorld.y = Mathf.Clamp(leg.kneeWorld.y, 0.2f, Tuning.I.sootChargeHeight - 0.1f);
                }
            }
        }

        /// <summary>
        /// Exact 2-bone analytical IK. Clamps foot reach inside [|l1-l2|+eps, l1+l2-eps] and chooses the elbow/knee
        /// solution that arches outward-and-upward like a spider leg (controlled by bendSign).
        /// </summary>
        public static void Solve2BoneIK(Vector2 hip, ref Vector2 foot, float l1, float l2, float bendSign, out Vector2 knee)
        {
            Vector2 delta = foot - hip;
            float d = delta.magnitude;
            float minD = Mathf.Abs(l1 - l2) + 0.04f;
            float maxD = l1 + l2 - 0.04f;

            Vector2 dir = d > 1e-4f ? delta / d : Vector2.down;
            if (d > maxD)
            {
                d = maxD;
                foot = hip + dir * d;
            }
            else if (d < minD)
            {
                d = minD;
            }

            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            Vector2 perp = new Vector2(-dir.y, dir.x) * (bendSign >= 0f ? 1f : -1f);
            knee = hip + (dir * cosA + perp * sinA) * l1;
        }

        // ------------------------------------------------------------------ visual sync & pixel rasterization

        public void Sync(Boss boss, bool starkFlash, Color tint)
        {
            bool visible = boss.BodyVisible && !boss.Hidden;
            backLayer.sr.enabled = visible;
            frontLayer.sr.enabled = visible;

            // Keep pipe lid & furnace glow aligned with the stove body.
            bool sled = boss.Pose == Sootjack.ChargePose;
            bool showLid = visible && !sled;
            lidSr.enabled = showLid;
            if (showLid)
            {
                float sign = boss.Flip ? -1f : 1f;
                lidSr.sprite = starkFlash ? lidFlashSprite : lidSprite;
                lidSr.color = starkFlash ? Color.white : tint;
                lidSr.flipX = boss.Flip;
                lidSr.transform.localPosition = new Vector3(1.55f * sign, 3.20f, 0f);
                lidSr.transform.localRotation = Quaternion.Euler(0f, 0f, sign * lidAngle);
            }

            // Breathing furnace ember inside the visor slit & open belly grate.
            bool showGlow = visible && !starkFlash && !sled;
            visorGlowSr.enabled = showGlow;
            if (showGlow)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(clock * (boss.AnyCoreOpen ? 12f : 4.5f));
                float alpha;
                if (boss.Staggering) alpha = 0.15f + 0.15f * Mathf.Abs(Mathf.Sin(clock * 24f));
                else if (action == SootjackAction.CoughTell) alpha = Mathf.Lerp(0.35f, 0.95f, Ease.InQuad(actionProgress));
                else if (action == SootjackAction.StompTell) alpha = Mathf.Lerp(0.30f, 0.80f, Ease.InQuad(actionProgress));
                else if (boss.AnyCoreOpen || boss.Opening) alpha = 0.55f + 0.35f * pulse;
                else alpha = 0.22f + 0.18f * pulse;
                if (FeelSettings.ReduceFlash) alpha *= 0.7f;
                visorGlowSr.color = new Color(1f, 0.84f, 0.55f, alpha);
                visorGlowSr.transform.localPosition = new Vector3(0f, 0.51f, 0f);
            }

            bool showGrateGlow = showGlow && boss.AnyCoreOpen;
            grateGlowSr.enabled = showGrateGlow;
            if (showGrateGlow)
            {
                float pulse = 0.45f + 0.45f * Mathf.Sin(clock * 14f);
                if (FeelSettings.ReduceFlash) pulse *= 0.65f;
                grateGlowSr.color = new Color(1f, 0.92f, 0.72f, pulse);
                grateGlowSr.transform.localPosition = new Vector3(0f, Sootjack.BellyLocalY + Sootjack.BellyH * 0.5f, 0f);
            }

            if (!visible) return;

            // Keep both leg layers axis-aligned on the world 15 PPU pixel grid (counter-rotating & counter-scaling Boss).
            Vector3 bossPos = boss.transform.position;
            Vector3 bossScale = boss.transform.localScale;
            Vector3 invScale = new Vector3(
                Mathf.Abs(bossScale.x) > 1e-4f ? 1f / bossScale.x : 1f,
                Mathf.Abs(bossScale.y) > 1e-4f ? 1f / bossScale.y : 1f,
                1f);
            PositionLayer(backLayer, bossPos, invScale, starkFlash ? Color.white : tint);
            PositionLayer(frontLayer, bossPos, invScale, starkFlash ? Color.white : tint);

            // Re-anchor hips to exact transformed boss body right before rasterizing so hips never lag a frame behind squash/recoil!
            UpdateHips(boss);
            if (!initialized)
            {
                SnapFeetToPose(boss);
                initialized = true;
            }
            SolveAllIK(boss);

            Vector2 origin = bossPos;
            RenderLayer(backLayer, origin, isFrontLayer: false, starkFlash);
            RenderLayer(frontLayer, origin, isFrontLayer: true, starkFlash);
        }

        static void PositionLayer(LegLayer layer, Vector3 bossPos, Vector3 invScale, Color tint)
        {
            layer.sr.transform.position = bossPos;
            layer.sr.transform.rotation = Quaternion.identity;
            layer.sr.transform.localScale = invScale;
            layer.sr.color = tint;
        }

        void RenderLayer(LegLayer layer, Vector2 originWorld, bool isFrontLayer, bool starkFlash)
        {
            int idxA = isFrontLayer ? 2 : 0;
            int idxB = isFrontLayer ? 3 : 1;

            int hash = starkFlash ? 1 : 0;
            hash = HashLeg(hash, legs[idxA], originWorld);
            hash = HashLeg(hash, legs[idxB], originWorld);
            if (layer.hasDrawn && hash == layer.lastHash) return;
            layer.lastHash = hash;

            layer.ClearDirty();

            int minX = CanvasW, minY = CanvasH, maxX = -1, maxY = -1;
            PaintSpiderLeg(layer.pixels, legs[idxA], Specs[idxA], originWorld, isFrontLayer, starkFlash, ref minX, ref minY, ref maxX, ref maxY);
            PaintSpiderLeg(layer.pixels, legs[idxB], Specs[idxB], originWorld, isFrontLayer, starkFlash, ref minX, ref minY, ref maxX, ref maxY);

            if (maxX >= minX && maxY >= minY)
            {
                // Expand by 1 px for the crisp ink outline.
                int ox0 = Mathf.Max(0, minX - 1);
                int oy0 = Mathf.Max(0, minY - 1);
                int ox1 = Mathf.Min(CanvasW - 1, maxX + 1);
                int oy1 = Mathf.Min(CanvasH - 1, maxY + 1);
                if (!starkFlash)
                    OutlineRect(layer.pixels, layer.copy, ox0, oy0, ox1, oy1, Palette.Ink);
                layer.dirtyMinX = ox0;
                layer.dirtyMinY = oy0;
                layer.dirtyMaxX = ox1;
                layer.dirtyMaxY = oy1;
                layer.hasDrawn = true;
            }

            layer.tex.SetPixels32(layer.pixels);
            layer.tex.Apply(false, false);
        }

        static int HashLeg(int hash, in LegState leg, Vector2 origin)
        {
            unchecked
            {
                hash = hash * 31 + Mathf.RoundToInt((leg.hipWorld.x - origin.x) * Ppu);
                hash = hash * 31 + Mathf.RoundToInt((leg.hipWorld.y - origin.y) * Ppu);
                hash = hash * 31 + Mathf.RoundToInt((leg.kneeWorld.x - origin.x) * Ppu);
                hash = hash * 31 + Mathf.RoundToInt((leg.kneeWorld.y - origin.y) * Ppu);
                hash = hash * 31 + Mathf.RoundToInt((leg.footWorld.x - origin.x) * Ppu);
                hash = hash * 31 + Mathf.RoundToInt((leg.footWorld.y - origin.y) * Ppu);
                hash = hash * 31 + (leg.clawCurled ? 1 : 0);
                return hash;
            }
        }

        void PaintSpiderLeg(
            Color32[] pixels,
            in LegState leg,
            in LegSpec spec,
            Vector2 originWorld,
            bool front,
            bool starkFlash,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            float hx = OriginX + (leg.hipWorld.x - originWorld.x) * Ppu;
            float hy = OriginY + (leg.hipWorld.y - originWorld.y) * Ppu;
            float kx = OriginX + (leg.kneeWorld.x - originWorld.x) * Ppu;
            float ky = OriginY + (leg.kneeWorld.y - originWorld.y) * Ppu;
            float fx = OriginX + (leg.footWorld.x - originWorld.x) * Ppu;
            float fy = OriginY + (leg.footWorld.y - originWorld.y) * Ppu;

            Color32 main = starkFlash ? Palette.Cream : (front ? Palette.Steel : Palette.SteelDark);
            Color32 light = starkFlash ? Palette.Cream : (front ? Palette.SteelLight : Palette.Steel);
            Color32 dark = starkFlash ? Palette.Cream : (front ? Palette.SteelDark : Palette.Deep);
            Color32 bolt = starkFlash ? Palette.Cream : (front ? Palette.SteelLight : Palette.Steel);

            // 1. Tapered upper spider femur (hip -> knee)
            float fR0 = front ? 2.7f : 2.1f;
            float fR1 = front ? 2.1f : 1.6f;
            DrawTaperedCapsule(pixels, hx, hy, kx, ky, fR0, fR1, main, light, dark, ref minX, ref minY, ref maxX, ref maxY);

            // 2. Tapered lower spider tibia (knee -> pointed foot)
            float tR0 = front ? 2.1f : 1.6f;
            float tR1 = front ? 1.1f : 0.9f;
            DrawTaperedCapsule(pixels, kx, ky, fx, fy, tR0, tR1, main, light, dark, ref minX, ref minY, ref maxX, ref maxY);

            // 3. Iron hip socket & riveted mechanical knee joint
            float hipR = front ? 3.2f : 2.4f;
            DrawDisc(pixels, hx, hy, hipR, dark, ref minX, ref minY, ref maxX, ref maxY);
            DrawDisc(pixels, hx, hy, hipR * 0.45f, bolt, ref minX, ref minY, ref maxX, ref maxY);

            float kneeR = front ? 3.3f : 2.5f;
            DrawDisc(pixels, kx, ky, kneeR, dark, ref minX, ref minY, ref maxX, ref maxY);
            DrawDisc(pixels, kx, ky, kneeR - 1.0f, main, ref minX, ref minY, ref maxX, ref maxY);
            DrawDisc(pixels, kx, ky, 1.1f, bolt, ref minX, ref minY, ref maxX, ref maxY);
            if (!starkFlash && front)
            {
                // Subtle rust fleck near the femur mid-point for Sootjack's weathered iron character.
                float mx = Mathf.Lerp(hx, kx, 0.55f);
                float my = Mathf.Lerp(hy, ky, 0.55f);
                DrawDisc(pixels, mx, my, 1.4f, rustColor, ref minX, ref minY, ref maxX, ref maxY);
            }

            // 4. Spider claw foot (splayed flat grip on floor, or pointed talon when lifted/curled)
            if (!leg.clawCurled)
            {
                float toeSpan = front ? 4.2f : 3.2f;
                DrawTaperedCapsule(pixels, fx - toeSpan, fy + 1.0f, fx + toeSpan, fy + 1.0f, 1.2f, 1.2f, dark, main, dark, ref minX, ref minY, ref maxX, ref maxY);
            }
            else
            {
                float dirX = fx - kx, dirY = fy - ky;
                float len = Mathf.Sqrt(dirX * dirX + dirY * dirY);
                if (len > 1e-3f) { dirX /= len; dirY /= len; }
                else { dirX = 0f; dirY = -1f; }
                DrawTaperedCapsule(pixels, fx, fy, fx + dirX * 2.5f, fy + dirY * 2.5f, 1.1f, 0.6f, dark, main, dark, ref minX, ref minY, ref maxX, ref maxY);
            }
        }

        static void DrawTaperedCapsule(
            Color32[] pixels,
            float x0, float y0, float x1, float y1,
            float r0, float r1,
            Color32 main, Color32 light, Color32 dark,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            float maxR = Mathf.Max(r0, r1) + 0.6f;
            int bx0 = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(x0, x1) - maxR));
            int by0 = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(y0, y1) - maxR));
            int bx1 = Mathf.Min(CanvasW - 2, Mathf.CeilToInt(Mathf.Max(x0, x1) + maxR));
            int by1 = Mathf.Min(CanvasH - 2, Mathf.CeilToInt(Mathf.Max(y0, y1) + maxR));
            if (bx0 > bx1 || by0 > by1) return;

            float abx = x1 - x0, aby = y1 - y0;
            float abLenSq = abx * abx + aby * aby;
            float abLen = Mathf.Sqrt(Mathf.Max(1e-4f, abLenSq));
            // Upward-ish normal so the top bevel catches the highlight.
            float nx = -aby / abLen, ny = abx / abLen;
            if (ny < 0f) { nx = -nx; ny = -ny; }

            for (int y = by0; y <= by1; y++)
            {
                float py = y + 0.5f;
                int row = y * CanvasW;
                for (int x = bx0; x <= bx1; x++)
                {
                    float px = x + 0.5f;
                    float apx = px - x0, apy = py - y0;
                    float t = abLenSq > 1e-4f ? Mathf.Clamp01((apx * abx + apy * aby) / abLenSq) : 0f;
                    float cx = x0 + abx * t;
                    float cy = y0 + aby * t;
                    float dx = px - cx, dy = py - cy;
                    float r = r0 + (r1 - r0) * t;
                    if (dx * dx + dy * dy > r * r) continue;

                    float bevel = dx * nx + dy * ny;
                    pixels[row + x] = bevel > r * 0.35f ? light : bevel < -r * 0.35f ? dark : main;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        static void DrawDisc(
            Color32[] pixels,
            float cx, float cy, float r, Color32 col,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            int bx0 = Mathf.Max(1, Mathf.FloorToInt(cx - r));
            int by0 = Mathf.Max(1, Mathf.FloorToInt(cy - r));
            int bx1 = Mathf.Min(CanvasW - 2, Mathf.CeilToInt(cx + r));
            int by1 = Mathf.Min(CanvasH - 2, Mathf.CeilToInt(cy + r));
            float rSq = r * r;
            for (int y = by0; y <= by1; y++)
            {
                float dy = y + 0.5f - cy;
                int row = y * CanvasW;
                for (int x = bx0; x <= bx1; x++)
                {
                    float dx = x + 0.5f - cx;
                    if (dx * dx + dy * dy > rSq) continue;
                    pixels[row + x] = col;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        static void OutlineRect(Color32[] pixels, Color32[] copy, int x0, int y0, int x1, int y1, Color32 ink)
        {
            for (int y = y0; y <= y1; y++)
            {
                int row = y * CanvasW;
                for (int x = x0; x <= x1; x++) copy[row + x] = pixels[row + x];
            }
            for (int y = y0; y <= y1; y++)
            {
                int row = y * CanvasW;
                for (int x = x0; x <= x1; x++)
                {
                    if (copy[row + x].a > 0) continue;
                    bool touches =
                        (x > x0 && copy[row + x - 1].a > 0) ||
                        (x < x1 && copy[row + x + 1].a > 0) ||
                        (y > y0 && copy[row - CanvasW + x].a > 0) ||
                        (y < y1 && copy[row + CanvasW + x].a > 0);
                    if (touches) pixels[row + x] = ink;
                }
            }
        }

        public void Dispose()
        {
            backLayer.Dispose();
            frontLayer.Dispose();
        }

        static void DestroyAsset(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
