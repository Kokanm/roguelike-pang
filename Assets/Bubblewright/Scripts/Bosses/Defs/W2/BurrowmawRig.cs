using UnityEngine;

namespace Bubblewright
{
    /// <summary>What Burrowmaw is currently doing, used by BurrowmawRig to drive its mechanical worm segments.</summary>
    public enum BurrowmawAction
    {
        IntroArc,
        Arc,
        TailOut,
        ClimbUp,
        CrawlTell,
        Crawl,
        ClimbDown,
        Lunge,
        StaggerFall,
        StaggerGround,
    }

    /// <summary>
    /// Procedural pixel-art mechanical worm rig for Burrowmaw:
    /// - Renders the glowing sap sac tail, each remaining bark-and-steel armour plate (3 -> 2 -> 1), flexing mechanical
    ///   accordion joints between segments, cycling underside grip claws, and an armoured head with snapping mandibles
    ///   onto a reusable 15 PPU pixel-grid texture with crisp 1 px ink outlines.
    /// - Drives distinct mechanical worm motion per state: serpentine arc bending in flight, inchworm S-wave + accordion
    ///   crawl along branches, peristaltic trunk climbing, wiggling TailOut stalk, tumbling phase-break fall, and
    ///   sprawled ground stagger twitches.
    /// - Animates a detached tumbling bark plate flying off at each phase break.
    /// Strictly visual: never alters Boss.Centre, Boss.Body or any BossPart collision box.
    /// </summary>
    public sealed class BurrowmawRig : IBossVisual
    {
        const int Ppu = 15;
        const int CanvasW = 160;
        const int CanvasH = 160;
        const int OriginX = 80;
        const int OriginY = 80;
        const int MaxSegments = Burrowmaw.MaxPlates + 2; // sac + up to 3 plates + head

        struct SegPose
        {
            public Vector2 localPos; // in world units relative to boss visual centre (axis-aligned world axes)
            public float angle;      // radians, direction from tail toward head
            public float length;
            public float halfWidth;
            public int kind;         // 0 = sac, 1 = plate, 2 = head
            public int plateIndex;
        }

        readonly SpriteRenderer bodySr;
        readonly Texture2D tex;
        readonly Sprite sprite;
        readonly Color32[] pixels;
        readonly Color32[] copy;
        int dirtyMinX, dirtyMinY, dirtyMaxX, dirtyMaxY;
        int lastHash;
        bool hasDrawn;

        // Detached tumbling bark plate shown when a phase breaks.
        readonly SpriteRenderer shedSr;
        bool shedActive;
        Vector2 shedPos;
        Vector2 shedVel;
        float shedAngle;
        float shedSpin;
        float shedTimer;
        const float ShedDuration = 1.15f;

        readonly SegPose[] segs = new SegPose[MaxSegments];
        int segCount;

        readonly Color32 barkFill, barkCap, barkShade, accentRing, visorDark;

        BurrowmawAction action = BurrowmawAction.IntroArc;
        float actionProgress;
        float clock;
        float coughJawTimer;
        float groundBounceTimer;

        // Per-boss stagger fall physics (from wherever Burrowmaw was when a phase broke down to HalfWidth).
        bool fallActive;
        bool fallLanded;
        bool fallBounced;
        float fallVelX;
        float fallVelY;

        public BurrowmawAction Action => action;
        public int SegmentCount => segCount;
        public bool PlateShedActive => shedActive;
        public bool StaggerFallLanded => fallLanded;

        public BurrowmawRig(Boss boss)
        {
            var theme = boss.Theme;
            barkFill = theme != null ? theme.tileFill : Palette.SteelDark;
            barkCap = theme != null ? theme.tileCap : Palette.Steel;
            barkShade = theme != null ? theme.tileShade : Palette.Deep;
            visorDark = theme != null ? theme.skyTop : Palette.Deep;

            var a = theme != null ? theme.accent : Palette.Lemon;
            bool cream = a.r == Palette.Cream.r && a.g == Palette.Cream.g && a.b == Palette.Cream.b;
            accentRing = cream && theme != null ? theme.tileCap : a;

            pixels = new Color32[CanvasW * CanvasH];
            copy = new Color32[CanvasW * CanvasH];
            tex = new Texture2D(CanvasW, CanvasH, TextureFormat.RGBA32, false)
            {
                name = "BurrowmawRig_Tex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            sprite = Sprite.Create(tex, new Rect(0, 0, CanvasW, CanvasH),
                new Vector2(OriginX / (float)CanvasW, OriginY / (float)CanvasH), Ppu, 0, SpriteMeshType.FullRect);
            sprite.name = "BurrowmawRig_Sprite";

            var go = new GameObject("BurrowmawBodyRig");
            go.transform.SetParent(boss.transform, false);
            bodySr = go.AddComponent<SpriteRenderer>();
            bodySr.sprite = sprite;
            Sorting.Apply(bodySr, Layer.Bubbles, 50);
            Game.ApplySpriteMaterial(bodySr);

            var shedGo = new GameObject("BurrowmawShedPlate");
            shedGo.transform.SetParent(boss.transform, false);
            shedSr = shedGo.AddComponent<SpriteRenderer>();
            shedSr.sprite = BurrowmawArt.LoosePlate(theme);
            Sorting.Apply(shedSr, Layer.Bubbles, 52);
            Game.ApplySpriteMaterial(shedSr);
            shedSr.enabled = false;

            boss.VisualReplacesBody = true;
        }

        public void SetAction(BurrowmawAction next, float progress = 0f)
        {
            if (next == BurrowmawAction.StaggerGround && action != BurrowmawAction.StaggerGround)
                groundBounceTimer = 0.35f;
            action = next;
            actionProgress = Mathf.Clamp01(progress);
        }

        /// <summary>Snaps the mechanical mandibles wide open when coughing pebbles or spitting seed pods.</summary>
        public void TriggerCough()
        {
            coughJawTimer = 0.28f;
        }

        /// <summary>Launches a visible detached bark plate tumbling off the boss at a phase break.</summary>
        public void TriggerPlateShed(Vector2 fromWorld, int dir)
        {
            shedActive = true;
            shedPos = fromWorld + Vector2.up * 0.4f;
            shedVel = new Vector2((dir >= 0 ? -1f : 1f) * 4.2f, 9.5f);
            shedAngle = 0f;
            shedSpin = (dir >= 0 ? 1f : -1f) * 420f;
            shedTimer = ShedDuration;
            shedSr.enabled = true;
        }

        /// <summary>Starts the gravity-driven fall from wherever Burrowmaw was when a phase broke.</summary>
        public void BeginStaggerFall(float startX, float startY, bool poppedOutOfHole)
        {
            fallActive = true;
            fallLanded = false;
            fallBounced = false;
            // Drift gently inward if near a trunk so the body settles cleanly on open ground.
            fallVelX = Mathf.Abs(startX) > 7f ? -Mathf.Sign(startX) * 1.8f : 0f;
            fallVelY = poppedOutOfHole ? 6.2f : 3.2f;
            SetAction(BurrowmawAction.StaggerFall);
        }

        /// <summary>Advances the stagger fall under gravity until Burrowmaw thuds and settles on the floor.</summary>
        public void TickStaggerFall(Boss boss, float dt)
        {
            if (!fallActive || dt <= 0f) return;
            if (fallLanded)
            {
                SetAction(BurrowmawAction.StaggerGround);
                return;
            }
            const float Gravity = 34f;
            fallVelY -= Gravity * dt;
            float x = Mathf.Clamp(boss.Centre.x + fallVelX * dt, -Burrowmaw.EdgeX, Burrowmaw.EdgeX);
            float y = boss.Centre.y + fallVelY * dt;
            if (y <= Burrowmaw.HalfWidth)
            {
                y = Burrowmaw.HalfWidth;
                if (!fallBounced)
                {
                    fallBounced = true;
                    float impactSpeed = Mathf.Abs(fallVelY);
                    fallVelY = Mathf.Clamp(impactSpeed * 0.20f, 1.8f, 3.6f);
                    fallVelX *= 0.35f;
                    boss.PopVisual(new Vector2(1.22f, 0.78f), 0.24f);
                    boss.Stage?.Impact(new Vector2(x, 0f), 0.9f);
                }
                else
                {
                    fallLanded = true;
                    fallVelX = 0f;
                    fallVelY = 0f;
                    boss.Tilt = 0f;
                    SetAction(BurrowmawAction.StaggerGround);
                }
            }
            else
            {
                boss.Tilt = Mathf.Clamp(fallVelY * 2.1f, -32f, 22f);
                SetAction(BurrowmawAction.StaggerFall);
            }
            boss.SetPosition(x, y);
        }

        public void EndStaggerFall()
        {
            fallActive = false;
            fallLanded = false;
            fallBounced = false;
        }

        /// <summary>Current local offset of segment i (for inspection and tests).</summary>
        public Vector2 GetSegmentOffset(int i) => i >= 0 && i < segCount ? segs[i].localPos : Vector2.zero;

        // ------------------------------------------------------------------ tick

        public void Tick(Boss boss, float dt)
        {
            if (dt <= 0f) return;
            clock += dt;
            if (coughJawTimer > 0f) coughJawTimer = Mathf.Max(0f, coughJawTimer - dt);
            if (groundBounceTimer > 0f) groundBounceTimer = Mathf.Max(0f, groundBounceTimer - dt);

            if (shedActive)
            {
                shedTimer -= dt;
                shedVel.y -= 28f * dt;
                shedPos += shedVel * dt;
                shedAngle += shedSpin * dt;
                if (shedPos.y <= 0.55f && shedVel.y < 0f)
                {
                    shedPos.y = 0.55f;
                    shedVel.y = -shedVel.y * 0.35f;
                    shedVel.x *= 0.65f;
                    shedSpin *= 0.6f;
                }
                if (shedTimer <= 0f)
                {
                    shedActive = false;
                    shedSr.enabled = false;
                }
            }

            ComputeSegments(boss);
        }

        // ------------------------------------------------------------------ segment kinematics

        void ComputeSegments(Boss boss)
        {
            int shape = Burrowmaw.ShapeOf(boss);
            int plates = Burrowmaw.Plates(boss);
            if (shape == Burrowmaw.TailOut)
            {
                segCount = 1;
                segs[0] = new SegPose
                {
                    localPos = new Vector2(Mathf.Sin(clock * 7.5f) * 0.14f, Mathf.Sin(clock * 15f) * 0.05f),
                    angle = Mathf.PI * 0.5f + Mathf.Sin(clock * 7.5f) * 0.14f,
                    kind = 0,
                };
                return;
            }

            segCount = plates + 2;
            bool vertical = shape == Burrowmaw.VertSac || shape == Burrowmaw.VertHead || shape == Burrowmaw.VertBoth;
            bool climbingDown = vertical && action == BurrowmawAction.ClimbDown;
            float dir = boss.Flip ? -1f : 1f;

            // Base spine axis: along +X (flipped by dir) when horizontal, or along +Y/-Y when vertical.
            float baseAngle;
            if (vertical)
            {
                baseAngle = climbingDown ? -Mathf.PI * 0.5f : Mathf.PI * 0.5f;
            }
            else
            {
                float tiltRad = (boss.Flip ? -boss.Tilt : boss.Tilt) * Mathf.Deg2Rad;
                baseAngle = (dir >= 0f ? 0f : Mathf.PI) + tiltRad;
            }

            Vector2 fwd = new Vector2(Mathf.Cos(baseAngle), Mathf.Sin(baseAngle));
            // Dorsal normal (points "up" from the worm's back when horizontal, or outward from trunk when vertical).
            Vector2 up = vertical
                ? new Vector2(boss.Centre.x < 0f ? 1f : -1f, 0f)
                : new Vector2(-fwd.y * dir, fwd.x * dir);

            // Accordion compression & wave parameters per action.
            float accordion = 1f;
            float waveAmp = 0.14f;
            float waveFreq = 9f;
            float waveStep = 1.25f;
            float archCurvature = 0f;
            float jitterAmp = 0f;

            if (boss.Dying)
            {
                waveAmp = 0.34f;
                waveFreq = 26f;
                waveStep = 1.8f;
                jitterAmp = 0.12f;
            }
            else
            {
                switch (action)
                {
                    case BurrowmawAction.IntroArc:
                    case BurrowmawAction.Arc:
                    case BurrowmawAction.Lunge:
                        // Smooth curved spine bending along the flight trajectory + serpentine wriggle.
                        archCurvature = action == BurrowmawAction.Lunge ? -0.34f : -0.26f;
                        waveAmp = 0.22f;
                        waveFreq = 13.5f;
                        waveStep = 1.15f;
                        accordion = 1.02f + Mathf.Sin(clock * 11f) * 0.04f;
                        break;
                    case BurrowmawAction.ClimbUp:
                    case BurrowmawAction.ClimbDown:
                        // Peristaltic mechanical worm climb: clear lateral S-wave + rhythmic bunching.
                        waveAmp = 0.28f;
                        waveFreq = 12.5f;
                        waveStep = 1.35f;
                        accordion = 0.96f + Mathf.Sin(clock * 10f) * 0.08f;
                        break;
                    case BurrowmawAction.CrawlTell:
                        // Coiled up tight in anticipation, vibrating before lunging onto the branches.
                        accordion = Mathf.Lerp(1f, 0.84f, Ease.InQuad(actionProgress));
                        waveAmp = 0.10f;
                        waveFreq = 24f;
                        jitterAmp = 0.06f * actionProgress;
                        break;
                    case BurrowmawAction.Crawl:
                        // Mechanical inchworm / centipede crawl: traveling dorsal hump + accordion stretch.
                        waveAmp = 0.30f;
                        waveFreq = 10.5f;
                        waveStep = 1.30f;
                        accordion = 0.96f + Mathf.Sin(clock * 10.5f) * 0.07f;
                        break;
                    case BurrowmawAction.StaggerFall:
                        // Limp, curved tumble while falling to the floor.
                        archCurvature = 0.24f;
                        waveAmp = 0.16f;
                        waveFreq = 14f;
                        accordion = 0.98f;
                        break;
                    case BurrowmawAction.StaggerGround:
                        // Sprawled on the floor with decaying impact ripple and occasional mechanical twitch.
                        float ripple = groundBounceTimer > 0f ? (groundBounceTimer / 0.35f) * 0.22f : 0f;
                        waveAmp = 0.05f + ripple;
                        waveFreq = 18f;
                        accordion = 0.95f;
                        jitterAmp = 0.04f;
                        break;
                }
            }

            // Compute uncurved longitudinal centres from tail (-half) to head (+half).
            float barkHalf = Burrowmaw.PlateLength * plates * 0.5f;
            Vector3 scale = boss.transform.localScale;
            float sx = Mathf.Clamp(scale.x, 0.7f, 1.35f);
            float sy = Mathf.Clamp(scale.y, 0.7f, 1.35f);

            for (int i = 0; i < segCount; i++)
            {
                float sPos;
                float len, hw;
                int kind;
                int plateIdx = -1;

                if (i == 0)
                {
                    sPos = -barkHalf - Burrowmaw.EndLength * 0.5f;
                    len = Burrowmaw.EndLength;
                    hw = 0.88f;
                    kind = 0;
                }
                else if (i == segCount - 1)
                {
                    sPos = barkHalf + Burrowmaw.EndLength * 0.5f;
                    len = Burrowmaw.EndLength;
                    hw = 1.06f;
                    kind = 2;
                }
                else
                {
                    plateIdx = i - 1;
                    sPos = -barkHalf + (plateIdx + 0.5f) * Burrowmaw.PlateLength;
                    len = Burrowmaw.PlateLength * 0.94f;
                    hw = Burrowmaw.HalfWidth * 0.96f;
                    kind = 1;
                }

                // Normalized coordinate [-1, 1] from tail to head.
                float norm = (segCount > 1) ? (i / (float)(segCount - 1)) * 2f - 1f : 0f;
                float phase = clock * waveFreq - i * waveStep;

                // Longitudinal peristaltic compression (each segment nudges slightly along spine).
                float along = sPos * accordion + Mathf.Cos(phase) * (action == BurrowmawAction.Crawl || action == BurrowmawAction.ClimbUp || action == BurrowmawAction.ClimbDown ? 0.09f : 0.03f);
                // Transverse wave + parabolic spine arch.
                float wave = Mathf.Sin(phase) * waveAmp;
                if (action == BurrowmawAction.Crawl)
                {
                    // Inchworm hump arches upward off the branch rather than dipping into it.
                    wave = Mathf.Abs(Mathf.Sin(phase * 0.5f)) * waveAmp * 1.1f - waveAmp * 0.2f;
                }
                float arch = archCurvature * (norm * norm - 0.35f);
                float jitter = jitterAmp > 0f ? Mathf.Sin(clock * 43f + i * 2.7f) * jitterAmp : 0f;
                float perp = wave + arch + jitter;

                Vector2 pos = fwd * along + up * perp;
                // Apply Boss squash/stretch spring cleanly in world space.
                pos = new Vector2(pos.x * sx, pos.y * sy);

                segs[i] = new SegPose
                {
                    localPos = pos,
                    angle = baseAngle,
                    length = len,
                    halfWidth = hw,
                    kind = kind,
                    plateIndex = plateIdx,
                };
            }

            // Orient each segment tangent to its neighbours so plates genuinely tilt into the wave & arc.
            for (int i = 0; i < segCount; i++)
            {
                Vector2 tangent;
                if (i == 0) tangent = segs[1].localPos - segs[0].localPos;
                else if (i == segCount - 1) tangent = segs[i].localPos - segs[i - 1].localPos;
                else tangent = segs[i + 1].localPos - segs[i - 1].localPos;
                if (tangent.sqrMagnitude > 1e-4f)
                    segs[i].angle = Mathf.Atan2(tangent.y, tangent.x);
            }
        }

        // ------------------------------------------------------------------ visual sync & rasterization

        public void Sync(Boss boss, bool starkFlash, Color tint)
        {
            // Keep tumbling shed bark plate positioned in world space independent of Boss squash/tilt/hidden.
            Vector3 bossScale = boss.transform.localScale;
            Vector3 invScale = new Vector3(
                Mathf.Abs(bossScale.x) > 1e-4f ? 1f / bossScale.x : 1f,
                Mathf.Abs(bossScale.y) > 1e-4f ? 1f / bossScale.y : 1f,
                1f);

            if (shedActive)
            {
                shedSr.enabled = true;
                shedSr.transform.position = new Vector3(shedPos.x, shedPos.y, 0f);
                shedSr.transform.rotation = Quaternion.Euler(0f, 0f, shedAngle);
                shedSr.transform.localScale = invScale;
                float alpha = Mathf.Clamp01(shedTimer / 0.35f);
                shedSr.color = new Color(1f, 1f, 1f, alpha);
            }
            else
            {
                shedSr.enabled = false;
            }

            bool visible = boss.BodyVisible && !boss.Hidden;
            bodySr.enabled = visible;
            if (!visible) return;

            // Keep the worm rig axis-aligned on the world 15 PPU pixel grid.
            bodySr.transform.position = boss.transform.position;
            bodySr.transform.rotation = Quaternion.identity;
            bodySr.transform.localScale = invScale;
            bodySr.color = starkFlash ? Color.white : tint;

            if (segCount == 0) ComputeSegments(boss);

            var sacPart = boss.Part("sac");
            var headPart = boss.Part("head");
            bool sacLit = sacPart != null && sacPart.Open;
            bool headLit = headPart != null && headPart.Open;
            bool tailOut = Burrowmaw.ShapeOf(boss) == Burrowmaw.TailOut;
            float jawOpen = ComputeJawOpen(boss);
            int clawPhase = Mathf.FloorToInt(clock * 12f) & 3;
            bool showClaws = action == BurrowmawAction.Crawl || action == BurrowmawAction.ClimbUp || action == BurrowmawAction.ClimbDown;

            int hash = ComputeHash(tailOut, sacLit, headLit, starkFlash, jawOpen, showClaws ? clawPhase : -1, boss.Flip);
            if (hasDrawn && hash == lastHash) return;
            lastHash = hash;

            ClearDirty();

            int minX = CanvasW, minY = CanvasH, maxX = -1, maxY = -1;
            if (tailOut)
                PaintTailOut(sacLit, starkFlash, ref minX, ref minY, ref maxX, ref maxY);
            else
                PaintWorm(boss, sacLit, headLit, starkFlash, jawOpen, showClaws, ref minX, ref minY, ref maxX, ref maxY);

            if (maxX >= minX && maxY >= minY)
            {
                int ox0 = Mathf.Max(0, minX - 1);
                int oy0 = Mathf.Max(0, minY - 1);
                int ox1 = Mathf.Min(CanvasW - 1, maxX + 1);
                int oy1 = Mathf.Min(CanvasH - 1, maxY + 1);
                if (!starkFlash)
                    OutlineRect(pixels, copy, ox0, oy0, ox1, oy1, Palette.Ink);
                dirtyMinX = ox0;
                dirtyMinY = oy0;
                dirtyMaxX = ox1;
                dirtyMaxY = oy1;
                hasDrawn = true;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
        }

        float ComputeJawOpen(Boss boss)
        {
            if (boss.Dying) return 0.6f + 0.35f * Mathf.Abs(Mathf.Sin(clock * 22f));
            if (boss.Staggering) return 0.12f;
            if (coughJawTimer > 0f) return Mathf.Lerp(0.25f, 1f, coughJawTimer / 0.28f);
            switch (action)
            {
                case BurrowmawAction.CrawlTell:
                    return 0.25f + 0.55f * Mathf.Abs(Mathf.Sin(clock * 24f));
                case BurrowmawAction.Crawl:
                    return 0.15f + 0.45f * Mathf.Abs(Mathf.Sin(clock * 7.5f));
                case BurrowmawAction.Arc:
                case BurrowmawAction.Lunge:
                case BurrowmawAction.IntroArc:
                    return 0.55f + 0.2f * Mathf.Sin(clock * 14f);
                default:
                    return 0.15f + 0.15f * Mathf.Abs(Mathf.Sin(clock * 5f));
            }
        }

        int ComputeHash(bool tailOut, bool sacLit, bool headLit, bool starkFlash, float jawOpen, int clawPhase, bool flip)
        {
            unchecked
            {
                int h = (tailOut ? 1 : 0) | (sacLit ? 2 : 0) | (headLit ? 4 : 0) | (starkFlash ? 8 : 0) | (flip ? 16 : 0);
                h = h * 31 + Mathf.RoundToInt(jawOpen * 12f);
                h = h * 31 + clawPhase;
                h = h * 31 + segCount;
                for (int i = 0; i < segCount; i++)
                {
                    h = h * 31 + Mathf.RoundToInt(segs[i].localPos.x * Ppu);
                    h = h * 31 + Mathf.RoundToInt(segs[i].localPos.y * Ppu);
                    h = h * 31 + Mathf.RoundToInt(segs[i].angle * 24f);
                }
                return h;
            }
        }

        void ClearDirty()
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

        // ------------------------------------------------------------------ pixel painting

        void PaintTailOut(bool sacLit, bool starkFlash, ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            float sway = segs[0].localPos.x * Ppu;
            float bob = segs[0].localPos.y * Ppu;

            Color32 fill = starkFlash ? Palette.Cream : barkFill;
            Color32 cap = starkFlash ? Palette.Cream : barkCap;
            Color32 shade = starkFlash ? Palette.Cream : barkShade;
            Color32 steel = starkFlash ? Palette.Cream : Palette.Steel;
            Color32 steelD = starkFlash ? Palette.Cream : Palette.SteelDark;

            // Ground hole & upturned earth mound at y = -1.4u (-21 px).
            float baseY = OriginY - 1.35f * Ppu;
            DrawEllipse(OriginX, baseY, 17f, 3.6f, starkFlash ? Palette.Cream : Palette.Deep, ref minX, ref minY, ref maxX, ref maxY);
            DrawDisc(OriginX - 12f, baseY + 2f, 3.8f, fill, ref minX, ref minY, ref maxX, ref maxY);
            DrawDisc(OriginX - 12f, baseY + 3f, 2.2f, cap, ref minX, ref minY, ref maxX, ref maxY);
            DrawDisc(OriginX + 12f, baseY + 2f, 3.8f, fill, ref minX, ref minY, ref maxX, ref maxY);
            DrawDisc(OriginX + 12f, baseY + 3f, 2.2f, cap, ref minX, ref minY, ref maxX, ref maxY);

            // Articulated wiggling stalk (3 stacked rings swaying from base to sac).
            for (int k = 0; k < 3; k++)
            {
                float t = (k + 0.5f) / 3f;
                float sx = OriginX + sway * t;
                float sy = baseY + 3.5f + k * 6.5f + bob * t;
                DrawOrientedBox(sx, sy, 6.2f, 3.4f, 0f, fill, cap, shade, ref minX, ref minY, ref maxX, ref maxY);
                if (!starkFlash)
                    DrawOrientedBox(sx, sy - 2.4f, 5.2f, 1.2f, 0f, steelD, steel, steelD, ref minX, ref minY, ref maxX, ref maxY);
            }

            // Glowing sap sac perched on top, bobbing and swaying.
            float sacX = OriginX + sway * 1.15f;
            float sacY = OriginY + 0.55f * Ppu + bob;
            PaintSac(sacX, sacY, 1.35f * Ppu, 0.80f * Ppu, sacLit, starkFlash, ref minX, ref minY, ref maxX, ref maxY);
        }

        void PaintWorm(Boss boss, bool sacLit, bool headLit, bool starkFlash, float jawOpen, bool showClaws,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            Color32 steelD = starkFlash ? Palette.Cream : Palette.SteelDark;
            Color32 steel = starkFlash ? Palette.Cream : Palette.Steel;
            Color32 steelL = starkFlash ? Palette.Cream : Palette.SteelLight;
            Color32 fill = starkFlash ? Palette.Cream : barkFill;
            Color32 cap = starkFlash ? Palette.Cream : barkCap;
            Color32 shade = starkFlash ? Palette.Cream : barkShade;

            // 1. Mechanical accordion joints connecting adjacent segments (drawn behind the plates).
            for (int i = 0; i < segCount - 1; i++)
            {
                Vector2 a = segs[i].localPos;
                Vector2 b = segs[i + 1].localPos;
                Vector2 mid = (a + b) * 0.5f;
                float ang = Mathf.Atan2(b.y - a.y, b.x - a.x);
                float mx = OriginX + mid.x * Ppu;
                float my = OriginY + mid.y * Ppu;
                DrawOrientedBox(mx, my, 5.8f, 10.5f, ang, steelD, steel, Palette.Deep, ref minX, ref minY, ref maxX, ref maxY);
                // Metallic piston rib in the joint centre.
                if (!starkFlash)
                    DrawOrientedBox(mx, my, 1.8f, 9.2f, ang, steel, steelL, steelD, ref minX, ref minY, ref maxX, ref maxY);
            }

            // 2. Underside mechanical grip claws (when crawling or climbing).
            if (showClaws)
            {
                float dir = boss.Flip ? -1f : 1f;
                for (int i = 1; i < segCount - 1; i++)
                {
                    var s = segs[i];
                    float cos = Mathf.Cos(s.angle), sin = Mathf.Sin(s.angle);
                    // Belly normal (opposite of dorsal).
                    float bx = sin * dir, by = -cos * dir;
                    float cycle = clock * 13f - i * 1.6f;
                    float stride = Mathf.Sin(cycle) * 3.0f;
                    float lift = Mathf.Max(0f, Mathf.Cos(cycle)) * 2.2f;
                    float px = OriginX + s.localPos.x * Ppu + cos * stride + bx * (s.halfWidth * Ppu + 1.5f - lift);
                    float py = OriginY + s.localPos.y * Ppu + sin * stride + by * (s.halfWidth * Ppu + 1.5f - lift);
                    DrawDisc(px, py, 2.3f, steelD, ref minX, ref minY, ref maxX, ref maxY);
                    if (!starkFlash)
                        DrawDisc(px, py, 1.1f, steelL, ref minX, ref minY, ref maxX, ref maxY);
                }
            }

            // 3. Draw segments back-to-front: Tail Sap Sac -> Bark Plates -> Armoured Head.
            for (int i = 0; i < segCount; i++)
            {
                var s = segs[i];
                float cx = OriginX + s.localPos.x * Ppu;
                float cy = OriginY + s.localPos.y * Ppu;
                float cos = Mathf.Cos(s.angle), sin = Mathf.Sin(s.angle);
                bool flipY = cos < -0.15f; // keep pale highlight on top edge when facing left
                float dorsalSign = flipY ? -1f : 1f;
                float nx = -sin * dorsalSign, ny = cos * dorsalSign;

                if (s.kind == 0)
                {
                    // Tail sap sac (slightly elongated along segment tangent).
                    PaintSac(cx, cy, s.length * 0.50f * Ppu, s.halfWidth * Ppu, sacLit, starkFlash, ref minX, ref minY, ref maxX, ref maxY);
                }
                else if (s.kind == 1)
                {
                    // Bark & steel armour plate.
                    float hl = s.length * 0.50f * Ppu;
                    float hw = s.halfWidth * Ppu;
                    DrawOrientedBox(cx, cy, hl, hw, s.angle, fill, cap, shade, dorsalSign, ref minX, ref minY, ref maxX, ref maxY);
                    if (!starkFlash)
                    {
                        // Mechanical steel rib band + bright rivet across the plate middle.
                        DrawOrientedBox(cx, cy, 2.2f, hw - 1.2f, s.angle, steelD, steel, Palette.Deep, dorsalSign, ref minX, ref minY, ref maxX, ref maxY);
                        DrawDisc(cx + nx * 2.5f, cy + ny * 2.5f, 1.5f, steelL, ref minX, ref minY, ref maxX, ref maxY);
                        DrawDisc(cx - nx * 4.5f, cy - ny * 4.5f, 1.4f, steel, ref minX, ref minY, ref maxX, ref maxY);
                    }
                    // Dorsal thorn on top of each bark plate.
                    float tx = cx + nx * (hw + 1.8f);
                    float ty = cy + ny * (hw + 1.8f);
                    DrawOrientedBox(tx, ty, 3.0f, 1.8f, s.angle, shade, cap, shade, dorsalSign, ref minX, ref minY, ref maxX, ref maxY);
                }
                else
                {
                    // Armoured head with snapping mechanical mandibles and visor/core.
                    float hl = s.length * 0.50f * Ppu;
                    float hw = s.halfWidth * Ppu;

                    // Upper & lower articulated mandibles extending from the snout.
                    float snoutX = cx + cos * (hl - 1f);
                    float snoutY = cy + sin * (hl - 1f);
                    float spread = Mathf.Lerp(0.18f, 0.58f, jawOpen);
                    float jLen = 7.2f;
                    for (int m = -1; m <= 1; m += 2)
                    {
                        float jAng = s.angle + m * spread;
                        float baseX = snoutX + nx * (m * 5.2f);
                        float baseY = snoutY + ny * (m * 5.2f);
                        float tipX = baseX + Mathf.Cos(jAng) * jLen;
                        float tipY = baseY + Mathf.Sin(jAng) * jLen;
                        DrawCapsule(baseX, baseY, tipX, tipY, 2.4f, 1.1f, steelD, steelL, ref minX, ref minY, ref maxX, ref maxY);
                    }

                    // Head carapace.
                    DrawOrientedBox(cx, cy, hl, hw, s.angle, fill, cap, shade, dorsalSign, ref minX, ref minY, ref maxX, ref maxY);
                    if (!starkFlash)
                    {
                        // Steel brow collar at the back of the head.
                        DrawOrientedBox(cx - cos * (hl - 2.6f), cy - sin * (hl - 2.6f), 2.4f, hw - 1.2f, s.angle, steelD, steel, Palette.Deep, dorsalSign, ref minX, ref minY, ref maxX, ref maxY);
                    }

                    // Visor slit (shut) or glowing core disc (open).
                    float vx = cx + cos * 2.2f;
                    float vy = cy + sin * 2.2f;
                    if (headLit)
                    {
                        DrawDisc(vx, vy, 8.8f, starkFlash ? Palette.Cream : accentRing, ref minX, ref minY, ref maxX, ref maxY);
                        DrawDisc(vx, vy, 6.8f, Palette.Cream, ref minX, ref minY, ref maxX, ref maxY);
                        if (!starkFlash)
                            DrawDisc(vx + nx * 2f - cos * 1.5f, vy + ny * 2f - sin * 1.5f, 1.8f, steelL, ref minX, ref minY, ref maxX, ref maxY);
                    }
                    else if (!starkFlash)
                    {
                        DrawOrientedBox(vx, vy, 6.2f, 2.3f, s.angle, visorDark, visorDark, visorDark, dorsalSign, ref minX, ref minY, ref maxX, ref maxY);
                        // Subtle pulsing mechanical sensor glint inside the visor slit.
                        float glintPulse = 0.5f + 0.5f * Mathf.Sin(clock * 6f);
                        if (glintPulse > 0.35f)
                            DrawDisc(vx + cos * 2.2f, vy + sin * 2.2f, 1.4f, accentRing, ref minX, ref minY, ref maxX, ref maxY);
                    }
                }
            }
        }

        void PaintSac(float cx, float cy, float rx, float ry, bool lit, bool starkFlash,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            if (starkFlash)
            {
                DrawEllipse(cx, cy, rx, ry, Palette.Cream, ref minX, ref minY, ref maxX, ref maxY);
                return;
            }
            if (lit)
            {
                float pulse = FeelSettings.ReduceFlash ? 0f : Mathf.Sin(clock * 12f) * 0.6f;
                DrawEllipse(cx, cy, rx + pulse, ry + pulse, accentRing, ref minX, ref minY, ref maxX, ref maxY);
                DrawEllipse(cx, cy, Mathf.Max(2f, rx - 2.0f), Mathf.Max(2f, ry - 2.0f), Palette.Cream, ref minX, ref minY, ref maxX, ref maxY);
                DrawDisc(cx - rx * 0.22f, cy + ry * 0.28f, 1.9f, Palette.SteelLight, ref minX, ref minY, ref maxX, ref maxY);
            }
            else
            {
                DrawEllipse(cx, cy, rx, ry, Palette.SteelDark, ref minX, ref minY, ref maxX, ref maxY);
                DrawEllipse(cx, cy, Mathf.Max(2f, rx - 2.6f), Mathf.Max(2f, ry - 2.6f), Palette.Steel, ref minX, ref minY, ref maxX, ref maxY);
                DrawDisc(cx - rx * 0.25f, cy + ry * 0.30f, 1.6f, Palette.SteelLight, ref minX, ref minY, ref maxX, ref maxY);
            }
        }

        // ------------------------------------------------------------------ low-level pixel rasterizers

        void DrawOrientedBox(float cx, float cy, float halfL, float halfW, float angle,
            Color32 main, Color32 top, Color32 bottom,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
            => DrawOrientedBox(cx, cy, halfL, halfW, angle, main, top, bottom, 1f, ref minX, ref minY, ref maxX, ref maxY);

        void DrawOrientedBox(float cx, float cy, float halfL, float halfW, float angle,
            Color32 main, Color32 top, Color32 bottom, float dorsalSign,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            float rBound = Mathf.Sqrt(halfL * halfL + halfW * halfW) + 1f;
            int bx0 = Mathf.Max(1, Mathf.FloorToInt(cx - rBound));
            int by0 = Mathf.Max(1, Mathf.FloorToInt(cy - rBound));
            int bx1 = Mathf.Min(CanvasW - 2, Mathf.CeilToInt(cx + rBound));
            int by1 = Mathf.Min(CanvasH - 2, Mathf.CeilToInt(cy + rBound));
            if (bx0 > bx1 || by0 > by1) return;

            for (int y = by0; y <= by1; y++)
            {
                float dy = y + 0.5f - cy;
                int row = y * CanvasW;
                for (int x = bx0; x <= bx1; x++)
                {
                    float dx = x + 0.5f - cx;
                    float u = dx * cos + dy * sin;
                    float v = (-dx * sin + dy * cos) * dorsalSign;
                    if (Mathf.Abs(u) > halfL || Mathf.Abs(v) > halfW) continue;
                    // Slightly round the 4 corners for a chunky organic-mechanical carapace silhouette.
                    float cu = Mathf.Max(0f, Mathf.Abs(u) - (halfL - 2.0f));
                    float cv = Mathf.Max(0f, Mathf.Abs(v) - (halfW - 2.0f));
                    if (cu * cu + cv * cv > 4.2f) continue;

                    pixels[row + x] = v > halfW * 0.48f ? top : v < -halfW * 0.55f ? bottom : main;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        void DrawEllipse(float cx, float cy, float rx, float ry, Color32 col,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
        {
            if (rx <= 0.2f || ry <= 0.2f) return;
            int bx0 = Mathf.Max(1, Mathf.FloorToInt(cx - rx));
            int by0 = Mathf.Max(1, Mathf.FloorToInt(cy - ry));
            int bx1 = Mathf.Min(CanvasW - 2, Mathf.CeilToInt(cx + rx));
            int by1 = Mathf.Min(CanvasH - 2, Mathf.CeilToInt(cy + ry));
            float invRx = 1f / rx, invRy = 1f / ry;
            for (int y = by0; y <= by1; y++)
            {
                float dy = (y + 0.5f - cy) * invRy;
                float dy2 = dy * dy;
                int row = y * CanvasW;
                for (int x = bx0; x <= bx1; x++)
                {
                    float dx = (x + 0.5f - cx) * invRx;
                    if (dx * dx + dy2 > 1f) continue;
                    pixels[row + x] = col;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        void DrawDisc(float cx, float cy, float r, Color32 col,
            ref int minX, ref int minY, ref int maxX, ref int maxY)
            => DrawEllipse(cx, cy, r, r, col, ref minX, ref minY, ref maxX, ref maxY);

        void DrawCapsule(float x0, float y0, float x1, float y1, float r0, float r1,
            Color32 main, Color32 light,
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
            for (int y = by0; y <= by1; y++)
            {
                float py = y + 0.5f;
                int row = y * CanvasW;
                for (int x = bx0; x <= bx1; x++)
                {
                    float px = x + 0.5f;
                    float t = abLenSq > 1e-4f ? Mathf.Clamp01(((px - x0) * abx + (py - y0) * aby) / abLenSq) : 0f;
                    float dx = px - (x0 + abx * t);
                    float dy = py - (y0 + aby * t);
                    float r = r0 + (r1 - r0) * t;
                    if (dx * dx + dy * dy > r * r) continue;
                    pixels[row + x] = t > 0.65f ? light : main;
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
            DestroyAsset(sprite);
            DestroyAsset(tex);
        }

        static void DestroyAsset(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
