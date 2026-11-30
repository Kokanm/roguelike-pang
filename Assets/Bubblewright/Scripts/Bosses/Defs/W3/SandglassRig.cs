using UnityEngine;

namespace Bubblewright
{
    /// <summary>What The Sandglass is currently doing, used by SandglassRig to drive its animations.</summary>
    public enum SandglassAction
    {
        PourHang,
        PourSwinging,
        PourFlipped,
        SpinTurning,
        SpinFlatLock,
        ScarabSkitter,
        ScarabTelegraph,
        ScarabAirborne,
        ScarabRecover,
    }

    /// <summary>
    /// Procedural pixel-art animation rig for World 3's boss (The Sandglass):
    /// - Phase 1 &amp; 2: brass hourglass engine with visibly draining/reversing sand inside both bulbs,
    ///   articulated brass shutter doors around the neck valve that swing wide open with a pulsing core glow
    ///   and downward shimmer cone during Phase 2's flat lock, and recoil glow on the four corner turrets.
    /// - Phase 1 world-space FX: continuous animated sand waterfall pouring from the bottom spout straight onto
    ///   the growing dune (with splash grains at the dune crest, sweeping when tilted, reversing upward when flipped),
    ///   plus dynamic chains connected to the boss's tilted corners, highlighted cuttable weak-links, and dropping
    ///   counterweights on the walls.
    /// - Phase 2 world-space FX: visibly falling sand blocks that drop from the hourglass down into their landing shadow.
    /// - Phase 3: 14-shard glass shatter burst on entry, and an articulated 6-legged brass Scarab with alternating
    ///   tripod leg gait, snapping mandibles, and split wing-cases that open wide to expose the glowing core on
    ///   both the floor and the ceiling.
    /// Strictly visual: never alters Boss.Centre, Boss.Body or any BossPart collision box.
    /// </summary>
    public sealed class SandglassRig : IBossVisual
    {
        const int Ppu = 15;
        const int CanvasW = 144;
        const int CanvasH = 144;
        const int OriginX = 72;
        const int OriginY = 72;

        const int StreamW = 24;
        const int StreamH = 150; // up to 10 units tall at 15 PPU

        const int MaxFallingBlocks = 4;
        const int MaxShards = 14;

        struct FallingBlock
        {
            public bool active;
            public Vector2 from, to;
            public float elapsed, duration;
            public SpriteRenderer sr;
        }

        struct GlassShard
        {
            public bool active;
            public Vector2 pos, vel;
            public float angle, spin, life, maxLife;
            public SpriteRenderer sr;
        }

        readonly Transform root;
        readonly Theme theme;
        readonly Color32 brass, brassMid, brassDark, glassCol, glassEdge, accentRing;

        // Main body pixel-art canvas (hourglass in P1/P2, articulated scarab in P3).
        readonly SpriteRenderer bodySr;
        readonly Texture2D bodyTex;
        readonly Sprite bodySprite;
        readonly Color32[] bodyPixels;
        readonly Color32[] bodyCopy;

        // Soft radial glow halo centred directly on the exposed core (P1, P2, P3).
        readonly SpriteRenderer coreGlowSr;
        readonly Texture2D coreGlowTex;
        readonly Sprite coreGlowSprite;

        // World-space pouring sand waterfall (P1).
        readonly SpriteRenderer streamSr;
        readonly Texture2D streamTex;
        readonly Sprite streamSprite;
        readonly Color32[] streamPixels;

        // World-space dynamic chains & counterweights (P1).
        readonly SpriteRenderer chainLeftSr, chainRightSr;
        readonly SpriteRenderer weightLeftSr, weightRightSr;
        readonly Texture2D chainTex, chainLockedTex;
        readonly Sprite chainSprite, chainLockedSprite;
        readonly Sprite weightSprite;

        // World-space falling sand blocks (P2).
        readonly FallingBlock[] fallingBlocks = new FallingBlock[MaxFallingBlocks];
        readonly Sprite fallingBlockSprite;

        // World-space glass shatter shards (P3 entry).
        readonly GlassShard[] shards = new GlassShard[MaxShards];
        readonly Sprite shardGlassSprite;
        readonly Sprite shardBrassSprite;

        SandglassAction action = SandglassAction.PourHang;
        float clock;
        float shutterOpen;        // 0 = shut, 1 = wide open
        float shutterWarn;        // 0..1 blink intensity right before shutters close
        float sandFill = 0.85f;   // 0..1 how much sand remains in the top bulb
        float duneTopY;           // current height of the dune in world units
        bool pourActive;
        bool pourReverse;
        float pourRate = 1f;
        bool showChains;
        bool leftChainIntact = true;
        bool rightChainIntact = true;
        bool leftChainOpen = true;
        bool rightChainOpen = true;
        float leftWeightY = Sandglass.ChainY;
        float rightWeightY = Sandglass.ChainY;
        float leftWeightVel;
        float rightWeightVel;
        float leftWinchTension;   // 0..1 while winching back
        float rightWinchTension;
        float turretFlash;
        float scarabGait;
        bool scarabTucked;
        int lastBodyHash;
        bool bodyDrawn;

        public SandglassAction Action => action;
        public float ShutterOpen => shutterOpen;
        public int ActiveFallingBlocks
        {
            get
            {
                int n = 0;
                for (int i = 0; i < fallingBlocks.Length; i++) if (fallingBlocks[i].active) n++;
                return n;
            }
        }
        public bool ShatterActive
        {
            get
            {
                for (int i = 0; i < shards.Length; i++) if (shards[i].active) return true;
                return false;
            }
        }

        public SandglassRig(Boss boss)
        {
            theme = boss.Theme ?? Themes.ForWorld(3);
            root = boss.transform;

            brass = theme.tileCap;
            brassMid = theme.tileFill;
            brassDark = theme.tileShade;
            glassCol = Palette.Mix(theme.skyBottom, Palette.SteelLight, 0.32f);
            glassEdge = Palette.Mix(theme.skyBottom, Palette.SteelLight, 0.68f);
            var a = theme.accent;
            bool cream = a.r == Palette.Cream.r && a.g == Palette.Cream.g && a.b == Palette.Cream.b;
            accentRing = cream ? theme.tileCap : a;

            // Body canvas
            bodyPixels = new Color32[CanvasW * CanvasH];
            bodyCopy = new Color32[CanvasW * CanvasH];
            bodyTex = MakeTex("SandglassRig_BodyTex", CanvasW, CanvasH);
            bodySprite = Sprite.Create(bodyTex, new Rect(0, 0, CanvasW, CanvasH),
                new Vector2(OriginX / (float)CanvasW, OriginY / (float)CanvasH), Ppu, 0, SpriteMeshType.FullRect);
            bodySprite.name = "SandglassRig_BodySprite";
            bodySr = MakeRenderer("SandglassBodyRig", root, bodySprite, 50);

            // Soft radial core halo (drawn directly over the exposed weak point, under bullets at 65)
            coreGlowTex = BuildCoreGlowTex(out coreGlowSprite);
            coreGlowSr = MakeRenderer("SandglassCoreGlow", root, coreGlowSprite, 51);
            coreGlowSr.enabled = false;

            // Sand waterfall canvas (pivot at top-centre so it hangs directly from the spout)
            streamPixels = new Color32[StreamW * StreamH];
            streamTex = MakeTex("SandglassRig_StreamTex", StreamW, StreamH);
            streamSprite = Sprite.Create(streamTex, new Rect(0, 0, StreamW, StreamH),
                new Vector2(0.5f, 1f), Ppu, 0, SpriteMeshType.FullRect);
            streamSprite.name = "SandglassRig_StreamSprite";
            streamSr = MakeRenderer("SandglassStream", root, streamSprite, 49);
            streamSr.enabled = false;

            // Dynamic chains & counterweights
            chainTex = BuildChainTex(out chainSprite, true);
            chainLockedTex = BuildChainTex(out chainLockedSprite, false);
            weightSprite = SandglassArt.Weight(theme);
            chainLeftSr = MakeRenderer("SandglassChainL", root, chainSprite, 47);
            chainRightSr = MakeRenderer("SandglassChainR", root, chainSprite, 47);
            weightLeftSr = MakeRenderer("SandglassWeightL", root, weightSprite, 48);
            weightRightSr = MakeRenderer("SandglassWeightR", root, weightSprite, 48);

            // Falling sand blocks (P2)
            fallingBlockSprite = BuildFallingBlockSprite();
            for (int i = 0; i < MaxFallingBlocks; i++)
            {
                fallingBlocks[i].sr = MakeRenderer("SandglassFallBlock_" + i, root, fallingBlockSprite, 51);
                fallingBlocks[i].sr.enabled = false;
            }

            // Glass shatter shards (P3)
            shardGlassSprite = BuildShardSprite(glassEdge, Palette.Cream, "SandglassShardGlass");
            shardBrassSprite = BuildShardSprite(brass, brassDark, "SandglassShardBrass");
            for (int i = 0; i < MaxShards; i++)
            {
                shards[i].sr = MakeRenderer("SandglassShard_" + i, root, (i % 3 == 0) ? shardBrassSprite : shardGlassSprite, 53);
                shards[i].sr.enabled = false;
            }

            boss.VisualReplacesBody = true;
        }

        // ------------------------------------------------------------------ state setters called by Sandglass phases

        public void SetPhase1State(bool flipped, bool swinging, int duneRows, int maxDuneRows,
            bool leftIntact, bool rightIntact, bool leftOpen, bool rightOpen, float leftTension, float rightTension, float streamRate = 1f)
        {
            action = flipped ? SandglassAction.PourFlipped : swinging ? SandglassAction.PourSwinging : SandglassAction.PourHang;
            pourActive = !flipped || duneRows > 0;
            pourReverse = flipped;
            pourRate = Mathf.Max(0.5f, streamRate);
            duneTopY = duneRows;
            float targetFill = flipped ? 0.2f : Mathf.Lerp(0.88f, 0.25f, maxDuneRows > 0 ? (float)duneRows / maxDuneRows : 0f);
            sandFill = Mathf.Lerp(sandFill, targetFill, 0.15f);
            showChains = !flipped;

            if (leftChainIntact && !leftIntact) leftWeightVel = -2.5f;
            if (rightChainIntact && !rightIntact) rightWeightVel = -2.5f;
            leftChainIntact = leftIntact;
            rightChainIntact = rightIntact;
            leftChainOpen = leftOpen;
            rightChainOpen = rightOpen;
            leftWinchTension = leftTension;
            rightWinchTension = rightTension;
            shutterWarn = 0f;
        }

        public void SetPhase2State(bool flatLocked, float warnClosing)
        {
            action = flatLocked ? SandglassAction.SpinFlatLock : SandglassAction.SpinTurning;
            pourActive = false;
            pourReverse = false;
            showChains = false;
            shutterWarn = warnClosing;
            sandFill = 0.55f;
        }

        public void SetPhase3State(SandglassAction scarabAction, float speed, bool tucked)
        {
            action = scarabAction;
            pourActive = false;
            pourReverse = false;
            showChains = false;
            shutterWarn = 0f;
            scarabTucked = tucked;
            if (!tucked && speed > 0.1f) scarabGait += speed * 0.032f;
        }

        public void TriggerTurretFlash() => turretFlash = 0.22f;

        public void SpawnFallingBlock(Vector2 fromWorld, Vector2 toWorld, float duration, int widthTiles)
        {
            for (int i = 0; i < fallingBlocks.Length; i++)
            {
                if (fallingBlocks[i].active) continue;
                fallingBlocks[i] = new FallingBlock
                {
                    active = true,
                    from = fromWorld,
                    to = toWorld,
                    elapsed = 0f,
                    duration = Mathf.Max(0.15f, duration),
                    sr = fallingBlocks[i].sr,
                };
                fallingBlocks[i].sr.transform.localScale = new Vector3(Mathf.Max(1, widthTiles) * 0.5f, 1f, 1f);
                fallingBlocks[i].sr.enabled = true;
                return;
            }
        }

        public void TriggerShatter(Vector2 centre)
        {
            for (int i = 0; i < shards.Length; i++)
            {
                float a = (i / (float)shards.Length) * Mathf.PI * 2f + (i % 2) * 0.18f;
                float spd = 5.5f + (i % 4) * 2.1f;
                shards[i].active = true;
                shards[i].pos = centre + new Vector2(Mathf.Cos(a) * 1.1f, Mathf.Sin(a) * 1.6f);
                shards[i].vel = new Vector2(Mathf.Cos(a) * spd, Mathf.Sin(a) * spd + 4.5f);
                shards[i].angle = (i * 47f) % 360f;
                shards[i].spin = ((i % 2 == 0) ? 1f : -1f) * (240f + (i % 5) * 85f);
                shards[i].life = 0f;
                shards[i].maxLife = 0.85f + (i % 3) * 0.18f;
                shards[i].sr.enabled = true;
            }
        }

        // ------------------------------------------------------------------ IBossVisual

        public void Tick(Boss boss, float dt)
        {
            clock += dt;
            if (turretFlash > 0f) turretFlash = Mathf.Max(0f, turretFlash - dt);

            bool coreOpen = boss.Part("valve")?.Open ?? false;
            float targetShutter = coreOpen ? 1f : 0f;
            shutterOpen = Mathf.MoveTowards(shutterOpen, targetShutter, dt * (coreOpen ? 7.5f : 5.5f));

            // Animate counterweights dropping when chains cut, or rising back when intact
            TickWeight(ref leftWeightY, ref leftWeightVel, leftChainIntact, dt);
            TickWeight(ref rightWeightY, ref rightWeightVel, rightChainIntact, dt);

            // Animate falling sand blocks (P2)
            for (int i = 0; i < fallingBlocks.Length; i++)
            {
                if (!fallingBlocks[i].active) continue;
                fallingBlocks[i].elapsed += dt;
                if (fallingBlocks[i].elapsed >= fallingBlocks[i].duration)
                {
                    fallingBlocks[i].active = false;
                    fallingBlocks[i].sr.enabled = false;
                }
            }

            // Animate glass shatter shards (P3)
            for (int i = 0; i < shards.Length; i++)
            {
                if (!shards[i].active) continue;
                shards[i].life += dt;
                if (shards[i].life >= shards[i].maxLife)
                {
                    shards[i].active = false;
                    shards[i].sr.enabled = false;
                    continue;
                }
                shards[i].vel.y -= 24f * dt;
                shards[i].pos += shards[i].vel * dt;
                shards[i].angle += shards[i].spin * dt;
            }
        }

        static void TickWeight(ref float y, ref float vel, bool intact, float dt)
        {
            const float FloorStop = 6.2f; // weight hangs ~5.5 units below its pivot
            if (intact)
            {
                vel = 0f;
                y = Mathf.MoveTowards(y, Sandglass.ChainY, dt * 14f);
            }
            else
            {
                vel -= 28f * dt;
                y += vel * dt;
                if (y < FloorStop) { y = FloorStop; vel = -vel * 0.25f; }
            }
        }

        public void Sync(Boss boss, bool starkFlash, Color tint)
        {
            bool visible = !boss.Hidden;
            bodySr.enabled = visible;

            // Body transform mirrors Boss's visual transform (which already has position, scale, tilt)
            bodySr.transform.localPosition = Vector3.zero;
            bodySr.transform.localRotation = Quaternion.identity;
            bodySr.transform.localScale = new Vector3(boss.Flip ? -1f : 1f, 1f, 1f);
            bodySr.color = starkFlash ? Color.white : tint;

            bool isScarab = boss.Pose == Sandglass.ScarabPose;
            if (visible)
            {
                if (isScarab) RedrawScarab(starkFlash);
                else RedrawHourglass(boss.Pose == Sandglass.FlippedPose, starkFlash);
            }

            SyncCoreGlow(visible && !starkFlash, isScarab);
            SyncStream(boss, visible && !isScarab);
            SyncChains(boss, visible && !isScarab && showChains);
            SyncFallingBlocks(boss);
            SyncShards(boss);
        }

        // ------------------------------------------------------------------ Hourglass rendering (P1 & P2)

        void RedrawHourglass(bool flipped, bool starkFlash)
        {
            int frame = Mathf.FloorToInt(clock * 12f);
            int shutterQ = Mathf.RoundToInt(shutterOpen * 10f);
            int sandQ = Mathf.RoundToInt(sandFill * 12f);
            int warnQ = !FeelSettings.ReduceFlash && shutterWarn > 0f ? (Mathf.FloorToInt(clock * 12f) & 1) : 0;
            int hash = (flipped ? 1 : 0) | (starkFlash ? 2 : 0) | (shutterQ << 2) | (sandQ << 6)
                     | ((frame & 7) << 11) | (warnQ << 14) | ((turretFlash > 0f ? 1 : 0) << 15)
                     | (((int)action) << 16) | ((FeelSettings.ReduceFlash ? 1 : 0) << 20);
            if (bodyDrawn && hash == lastBodyHash) return;
            lastBodyHash = hash;
            bodyDrawn = true;

            System.Array.Clear(bodyPixels, 0, bodyPixels.Length);

            // 1. Glass bulbs & live sand fill (scaled cleanly to HalfW = 1.95, HalfH = 3.04 — 25% smaller than original)
            // Whenever the core opens (P1 dangling/flipped or P2 flat-locked), dim the flanking bulbs & sand so the blazing core pops!
            bool coreLit = shutterOpen > 0.2f;
            bool isPhase1 = action != SandglassAction.SpinTurning && action != SandglassAction.SpinFlatLock;
            bool openBottom = isPhase1 && shutterOpen > 0.12f;
            bool flatOpen = action == SandglassAction.SpinFlatLock && coreLit;
            Color32 bulbGlass = coreLit ? Palette.Mix(glassCol, Palette.Ink, 0.42f) : glassCol;
            Color32 bulbEdge = coreLit ? Palette.SteelDark : glassEdge;
            Color32 sandCol = coreLit ? Palette.Mix(Palette.Sand, Palette.SandGrain, 0.45f) : Palette.Sand;
            Color32 sandHi = coreLit ? Palette.Sand : Palette.SandGrain;
            const float bulbMaxY = 2.6f;
            int pyMin = Py(-bulbMaxY), pyMax = Py(bulbMaxY);
            float upperTop = 0.36f + sandFill * 2.12f;
            float lowerHeap = -bulbMaxY + (1f - sandFill) * 1.08f;
            for (int py = pyMin; py <= pyMax; py++)
            {
                float y = (py - OriginY) / (float)Ppu;
                if (Mathf.Abs(y) < 0.35f) continue;
                // In Phase 1 open, the entire bottom bulb opens up to expose the whole underside weak point!
                if (openBottom && y < 0f) continue;
                float hw = BulbHalf(y);
                int x0 = Px(-hw), len = Mathf.Max(2, Px(hw) - x0);
                RectPx(x0, py, len, 1, bulbGlass);
                SetPx(x0, py, bulbEdge);
                SetPx(x0 + len - 1, py, bulbEdge);
                // Specular highlight along left side of bulb (hidden when core is open so it doesn't compete)
                if (len > 8 && !coreLit) SetPx(x0 + 3, py, Palette.Cream);

                bool hasSand = flipped
                    ? (y < -0.36f && y > -upperTop) || (y > -lowerHeap)
                    : (y > 0.36f && y < upperTop) || (y < lowerHeap);
                if (hasSand)
                {
                    RectPx(x0 + 1, py, len - 2, 1, sandCol);
                    if (((py + frame) & 3) == 0 && len > 6)
                        SetPx(x0 + 2 + ((py * 7 + frame * 3) % (len - 4)), py, sandHi);
                }
            }

            // Inner pouring sand trickle inside lower/upper bulb (skipped in lower half when wide open)
            int trickleX = OriginX;
            if (!openBottom || flipped)
            {
                int t0 = flipped ? Py(0.34f) : Py(-bulbMaxY);
                int t1 = flipped ? Py(2.4f) : Py(-0.34f);
                for (int py = t0; py <= t1; py++)
                {
                    bool bright = ((py + (flipped ? -frame : frame)) & 3) != 0;
                    SetPx(trickleX - 1, py, bright ? sandCol : Palette.SandGrain);
                    SetPx(trickleX, py, bright ? (coreLit ? Palette.Sand : Palette.Cream) : sandCol);
                    SetPx(trickleX + 1, py, sandCol);
                }
            }

            // 2. Top & bottom brass plates, side posts, 4 corner turrets
            float hwid = Sandglass.HalfW;
            float hhei = Sandglass.HalfH;
            FillU(-hwid, hhei - 0.48f, hwid * 2f, 0.48f, brassDark);
            FillU(-hwid + 0.07f, hhei - 0.34f, hwid * 2f - 0.14f, 0.21f, brass);
            // Bottom plate: solid armoured cap when shut; in Phase 1 open, retracts completely to the outer posts so the ENTIRE bottom is open!
            float maxPlateGap = isPhase1 ? (hwid - 0.28f) : 0.84f;
            float plateGap = Mathf.Lerp(0.28f, maxPlateGap, shutterOpen);
            float stubW = Mathf.Max(0.28f, hwid - plateGap);
            FillU(-hwid, -hhei, stubW, 0.48f, brassDark);
            FillU(hwid - stubW, -hhei, stubW, 0.48f, brassDark);
            FillU(-hwid + 0.07f, -hhei + 0.13f, Mathf.Max(0.1f, stubW - 0.07f), 0.18f, brass);
            FillU(hwid - stubW, -hhei + 0.13f, Mathf.Max(0.1f, stubW - 0.07f), 0.18f, brass);

            if (isPhase1)
            {
                if (openBottom)
                {
                    // Entire bottom cavity is swung wide open between the side posts, revealing one unmistakable blazing weak-point chamber!
                    float openW = Mathf.Lerp(0.55f, hwid - 0.28f, shutterOpen);
                    float pulse = FeelSettings.ReduceFlash ? 1f : 1f + Mathf.Sin(clock * 10f) * 0.06f;
                    // Dark recessed housing framing the exposed bottom interior
                    FillU(-openW, -hhei + 0.12f, openW * 2f, hhei + 0.34f, Palette.Ink);
                    // Blazing crimson -> saffron -> gold -> white-hot open underside core
                    float cx = 0f, cy = -1.18f;
                    int rx = Mathf.Max(6, Mathf.RoundToInt((openW - 0.08f) * pulse * Ppu));
                    int ry = Mathf.Max(8, Mathf.RoundToInt(1.52f * pulse * Ppu));
                    EllipsePx(Px(cx), Py(cy), rx, ry, Palette.Spark);
                    EllipsePx(Px(cx), Py(cy), Mathf.Max(4, rx - 3), Mathf.Max(5, ry - 4), Palette.Saffron);
                    EllipsePx(Px(cx), Py(cy), Mathf.Max(3, rx - 7), Mathf.Max(4, ry - 9), Palette.SparkCore);
                    EllipsePx(Px(cx), Py(cy), Mathf.Max(2, rx - 11), Mathf.Max(3, ry - 14), Palette.Cream);
                    // Crisp white-hot specular glint cross in the exposed core
                    RectPx(Px(cx) - 6, Py(cy), 13, 1, Palette.Cream);
                    RectPx(Px(cx), Py(cy) - 5, 1, 11, Palette.Cream);
                    // Bright exposed bottom rim lip so the open underside reads clearly from below
                    FillU(-openW + 0.18f, -hhei + 0.14f, (openW - 0.18f) * 2f, 0.24f, Palette.Saffron);
                    FillU(-openW + 0.42f, -hhei + 0.16f, (openW - 0.42f) * 2f, 0.16f, Palette.SparkCore);
                }
                else
                {
                    // Closed armoured steel slats across the spout mouth
                    FillU(-0.55f, -hhei + 0.06f, 1.1f, 0.36f, Palette.SteelDark);
                    for (int i = 0; i < 4; i++) FillU(-0.46f + i * 0.28f, -hhei + 0.1f, 0.1f, 0.28f, Palette.Steel);
                    // Subtle sand trickle pouring through the closed spout
                    for (int py = Py(-hhei + 0.1f); py <= Py(-0.52f); py++)
                    {
                        bool bright = ((py + (flipped ? -frame : frame)) & 3) != 0;
                        SetPx(trickleX - 1, py, bright ? sandCol : Palette.SandGrain);
                        SetPx(trickleX, py, bright ? Palette.Sand : Palette.SandGrain);
                        SetPx(trickleX + 1, py, Palette.SandGrain);
                    }
                }
            }

            Color32 muzzleCol = turretFlash > 0f ? Palette.Cream : Palette.Steel;
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side < 0 ? -hwid : hwid - 0.28f;
                FillU(px, -hhei + 0.44f, 0.28f, (hhei - 0.44f) * 2f, brassDark);
                FillU(px + (side < 0 ? 0.05f : 0.15f), -hhei + 0.44f, 0.08f, (hhei - 0.44f) * 2f, brass);
                foreach (float ty in new[] { 1.4f, -1.75f })
                {
                    float bx = side < 0 ? -hwid - 0.3f : hwid;
                    FillU(bx, ty, 0.3f, 0.34f, Palette.SteelDark);
                    FillU(bx, ty + 0.2f, 0.3f, 0.11f, muzzleCol);
                }
            }

            // Brass neck belts (in Phase 1 open, retract completely to the posts so the entire lower half reads as open!)
            float beltEdge = openBottom ? (hwid - 0.28f) : flatOpen ? 1.12f : Mathf.Lerp(0.78f, 0.98f, shutterOpen);
            float beltW = Mathf.Max(0.24f, hwid - beltEdge);
            FillU(-hwid, -0.6f, beltW, 1.1f, brassMid);
            FillU(hwid - beltW, -0.6f, beltW, 1.1f, brassMid);
            FillU(-hwid, 0.34f, beltW, 0.12f, brass);
            FillU(hwid - beltW, 0.34f, beltW, 0.12f, brass);

            // 3. Neck valve core + animated sliding brass/steel shutter doors (Phase 2 & closed state; Phase 1 open already fills the whole lower chamber!)
            float vw = flatOpen ? 2.15f : 1.75f;
            float vh = flatOpen ? 1.28f : 1.06f;
            bool blinking = !FeelSettings.ReduceFlash && shutterWarn > 0f && (Mathf.FloorToInt(clock * 12f) & 1) == 0;
            if (shutterOpen > 0.05f && !openBottom)
            {
                // Dark recessed socket behind the core so the blazing weak-point heart pops with maximum contrast
                FillU(-vw * 0.5f - 0.14f, -vh * 0.5f - 0.12f, vw + 0.28f, vh + 0.24f, Palette.Ink);

                // Blazing high-contrast ember-crimson -> saffron -> gold -> white-hot heart (unmistakable against brown brass & sand)
                float pulse = FeelSettings.ReduceFlash ? 1f : 1f + Mathf.Sin(clock * 10f) * 0.07f;
                int rx = Mathf.Max(4, Mathf.RoundToInt(vw * 0.5f * pulse * Ppu));
                int ry = Mathf.Max(3, Mathf.RoundToInt(vh * 0.5f * pulse * Ppu));
                Color32 outerCol = blinking ? Palette.SteelLight : Palette.Spark;
                Color32 midCol = blinking ? Palette.Cream : Palette.Saffron;
                Color32 innerCol = blinking ? Palette.Spark : Palette.SparkCore;

                EllipsePx(OriginX, OriginY, rx, ry, outerCol);
                EllipsePx(OriginX, OriginY, Mathf.Max(2, rx - 3), Mathf.Max(2, ry - 2), midCol);
                EllipsePx(OriginX, OriginY, Mathf.Max(2, rx - 6), Mathf.Max(2, ry - 4), innerCol);
                EllipsePx(OriginX, OriginY, Mathf.Max(1, rx - 9), Mathf.Max(1, ry - 6), Palette.Cream);
                // Crisp specular glint cross inside the core heart
                RectPx(OriginX - 4, OriginY, 9, 1, Palette.Cream);
                RectPx(OriginX, OriginY - 3, 1, 7, Palette.Cream);

                // In Phase 2 FlatLock (rotated 90° or 270°), extend the blazing open waist right to the side posts
                // so the open middle gap between the two bulbs reads directly on the boss model!
                if (flatOpen)
                {
                    FillU(-hwid - 0.18f, -0.45f, 0.32f, 0.9f, outerCol);
                    FillU(hwid - 0.14f, -0.45f, 0.32f, 0.9f, outerCol);
                    FillU(-hwid - 0.1f, -0.25f, 0.18f, 0.5f, Palette.SparkCore);
                    FillU(hwid - 0.08f, -0.25f, 0.18f, 0.5f, Palette.SparkCore);
                }
            }

            // Sliding shutter doors (close over the valve when shutterOpen -> 0, slide outward into the brass belt when -> 1)
            float slide = shutterOpen * 0.92f;
            float doorW = vw * 0.5f - slide * 0.5f;
            if (doorW > 0.08f && !openBottom)
            {
                // Left door
                FillU(-vw * 0.5f - slide * 0.45f, -vh * 0.5f, doorW, vh, Palette.SteelDark);
                FillU(-vw * 0.5f - slide * 0.45f + 0.08f, -vh * 0.5f + 0.12f, Mathf.Max(0.08f, doorW - 0.16f), vh - 0.24f, Palette.Steel);
                // Right door
                FillU(slide * 0.95f, -vh * 0.5f, doorW, vh, Palette.SteelDark);
                FillU(slide * 0.95f + 0.08f, -vh * 0.5f + 0.12f, Mathf.Max(0.08f, doorW - 0.16f), vh - 0.24f, Palette.Steel);
            }

            ApplyOutlineAndUpload(starkFlash);
        }

        // ------------------------------------------------------------------ Articulated Scarab rendering (P3)

        void RedrawScarab(bool starkFlash)
        {
            int gaitQ = Mathf.FloorToInt(scarabGait * 6f);
            int shutterQ = Mathf.RoundToInt(shutterOpen * 6f);
            int pulseQ = Mathf.FloorToInt(clock * 10f) & 3;
            int hash = (1 << 24) | (starkFlash ? 1 : 0) | ((scarabTucked ? 1 : 0) << 1)
                     | ((gaitQ & 15) << 2) | (shutterQ << 6) | (pulseQ << 10) | (((int)action) << 12);
            if (bodyDrawn && hash == lastBodyHash) return;
            lastBodyHash = hash;
            bodyDrawn = true;

            System.Array.Clear(bodyPixels, 0, bodyPixels.Length);

            int cx = OriginX, cy = OriginY;

            // 1. Six articulated mechanical legs (alternating tripod gait, or tucked tight when airborne/pouncing)
            for (int i = -1; i <= 1; i++)
            {
                float phase = scarabGait + i * 2.1f;
                int legX = cx + i * 9;
                if (scarabTucked)
                {
                    // Tucked streamlined under the shell
                    RectPx(legX - 2, cy - 10, 5, 3, Palette.SteelDark);
                    RectPx(legX - 1, cy - 9, 3, 1, Palette.Steel);
                }
                else
                {
                    int swingX = Mathf.RoundToInt(Mathf.Sin(phase) * 3f);
                    int liftY = Mathf.Max(0, Mathf.RoundToInt(Mathf.Cos(phase) * 2.5f));
                    // Upper leg segment
                    RectPx(legX - 1, cy - 9, 3, 4, Palette.SteelDark);
                    // Lower tibia + foot
                    RectPx(legX + swingX - 1, cy - 12 + liftY, 2, 4, Palette.SteelDark);
                    RectPx(legX + swingX - 2, cy - 12 + liftY, 4, 2, Palette.Steel);
                }
            }

            // 2. Domed brass carapace
            EllipsePx(cx - 1, cy - 1, 15, 9, brassDark);
            EllipsePx(cx - 1, cy, 14, 8, brassMid);

            // 3. Exposed glowing core on the back (visible as wing-cases split open; matches P1/P2 ember-gold weak-point palette)
            if (shutterOpen > 0.08f)
            {
                int cw = Mathf.RoundToInt(20 * Mathf.Clamp01(shutterOpen));
                int ch = 9;
                RectPx(cx - cw / 2 - 2, cy, cw + 2, ch + 2, Palette.Ink);
                RectPx(cx - cw / 2 - 1, cy + 1, cw, ch, Palette.Spark);
                if (cw > 4) RectPx(cx - cw / 2 + 1, cy + 2, cw - 4, ch - 2, Palette.Saffron);
                if (cw > 8) RectPx(cx - cw / 2 + 3, cy + 3, cw - 8, ch - 4, (pulseQ & 1) == 0 ? Palette.Cream : Palette.SparkCore);
            }

            // 4. Split brass wing-cases that slide apart to expose the back core
            int wingShift = Mathf.RoundToInt(shutterOpen * 6f);
            // Left wing-case
            EllipsePx(cx - 6 - wingShift, cy + 2, 7, 5, brass);
            // Right wing-case (toward front)
            EllipsePx(cx + 4 + wingShift / 2, cy + 2, 6, 4, brass);

            if (shutterOpen <= 0.08f)
            {
                // Closed armoured steel hatch over the back
                RectPx(cx - 10, cy + 1, 19, 7, Palette.SteelDark);
                for (int i = 0; i < 6; i++) RectPx(cx - 9 + i * 3, cy + 2, 1, 5, Palette.Steel);
            }

            // 5. Armoured head + snapping mandibles (right side; boss.Flip mirrors when going left)
            bool snap = action == SandglassAction.ScarabTelegraph || action == SandglassAction.ScarabAirborne;
            int jawSpread = snap ? 4 : 2;
            RectPx(cx + 12, cy - 4, 6, 7, brassDark);
            RectPx(cx + 13, cy - 2, 4, 3, accentRing); // sensor visor slit (no eyes)
            RectPx(cx + 17, cy + jawSpread - 1, 4, 2, Palette.Steel);
            RectPx(cx + 17, cy - jawSpread - 1, 4, 2, Palette.Steel);

            ApplyOutlineAndUpload(starkFlash);
        }

        // ------------------------------------------------------------------ Soft Core Halo (P1, P2, P3)

        void SyncCoreGlow(bool allow, bool isScarab)
        {
            bool show = allow && shutterOpen > 0.08f;
            coreGlowSr.enabled = show;
            if (!show) return;

            bool isPhase1 = !isScarab && action != SandglassAction.SpinTurning && action != SandglassAction.SpinFlatLock;
            float pulse = FeelSettings.ReduceFlash ? 0.85f : 0.72f + 0.28f * Mathf.Sin(clock * 10f);
            float baseScale = isScarab ? 0.65f : isPhase1 ? 1.32f : 1.0f;
            float scale = baseScale * Mathf.Lerp(0.55f, 1.08f, shutterOpen) * (0.94f + 0.1f * pulse);
            coreGlowSr.transform.localPosition = isScarab ? new Vector3(0f, 0.28f, 0f)
                : isPhase1 ? new Vector3(0f, -1.18f, 0f) : Vector3.zero;
            coreGlowSr.transform.localRotation = Quaternion.identity;
            coreGlowSr.transform.localScale = new Vector3(scale, scale, 1f);
            float alpha = Mathf.Clamp01(shutterOpen) * (FeelSettings.ReduceFlash ? 0.55f : 0.5f + 0.35f * pulse);
            if (shutterWarn > 0f && !FeelSettings.ReduceFlash && (Mathf.FloorToInt(clock * 12f) & 1) == 0) alpha *= 0.35f;
            coreGlowSr.color = new Color(1f, 0.72f, 0.35f, alpha);
        }

        // ------------------------------------------------------------------ World-space Sand Waterfall (P1)

        void SyncStream(Boss boss, bool allow)
        {
            if (!allow || !pourActive)
            {
                streamSr.enabled = false;
                return;
            }
            streamSr.enabled = true;

            // Compute world position of the bottom spout (accounting for pendulum tilt!)
            float rad = boss.Tilt * Mathf.Deg2Rad;
            Vector2 spoutOffset = Rotate(new Vector2(0f, -Sandglass.HalfH + 0.1f), rad);
            Vector2 spoutWorld = boss.Centre + spoutOffset;

            // Position stream in world space by undoing boss.transform rotation/scale
            var tf = streamSr.transform;
            tf.position = new Vector3(spoutWorld.x, spoutWorld.y, 0f);
            tf.rotation = Quaternion.identity;
            tf.localScale = Vector3.one;
            // Counteract parent non-uniform scale if pop-spring is active
            Vector3 ps = root.localScale;
            if (Mathf.Abs(ps.x) > 0.01f && Mathf.Abs(ps.y) > 0.01f)
                tf.localScale = new Vector3(1f / ps.x, 1f / ps.y, 1f);

            float dropUnits = Mathf.Clamp(spoutWorld.y - duneTopY, 0.5f, StreamH / (float)Ppu);
            int dropPx = Mathf.Clamp(Mathf.RoundToInt(dropUnits * Ppu), 6, StreamH);

            System.Array.Clear(streamPixels, 0, streamPixels.Length);
            int midX = StreamW / 2;
            int scroll = Mathf.FloorToInt(clock * 42f * pourRate);
            bool heavyPour = !pourReverse && pourRate > 1.25f;

            for (int i = 0; i < dropPx; i++)
            {
                int py = StreamH - 1 - i; // top-down from pivot (y = 1)
                int row = py * StreamW;
                int wobble = Mathf.RoundToInt(Mathf.Sin(i * 0.25f - clock * 14f * pourRate) * (heavyPour ? 1.1f : 0.8f));
                int phase = pourReverse ? (i + scroll) : (i - scroll);

                if (pourReverse)
                {
                    // Reverse golden motes streaming UPWARD into the flipped hourglass
                    if ((phase & 3) == 0)
                    {
                        int spread = ((i * 5 + scroll) % 7) - 3;
                        int x = Mathf.Clamp(midX + spread, 1, StreamW - 2);
                        streamPixels[row + x] = Palette.Cream;
                        streamPixels[row + x + 1] = Palette.Sand;
                    }
                }
                else
                {
                    // Thick shimmering sand waterfall pouring down from the spout (wider & faster when dangling!)
                    int baseW = heavyPour ? 3 : 2;
                    int halfW = i > dropPx - 8 ? baseW + 1 : baseW;
                    for (int dx = -halfW; dx <= halfW; dx++)
                    {
                        int x = Mathf.Clamp(midX + wobble + dx, 1, StreamW - 2);
                        bool streak = ((phase + dx * 3) & 3) == 0;
                        Color32 col = (dx == 0 && streak) ? Palette.Cream
                            : (Mathf.Abs(dx) == halfW) ? Palette.SandGrain
                            : Palette.Sand;
                        streamPixels[row + x] = col;
                    }
                    // Outer dark ink edge on the stream for crisp readability against desert sky
                    int lx = Mathf.Clamp(midX + wobble - halfW - 1, 0, StreamW - 1);
                    int rx = Mathf.Clamp(midX + wobble + halfW + 1, 0, StreamW - 1);
                    if (streamPixels[row + lx].a == 0) streamPixels[row + lx] = Palette.Ink;
                    if (streamPixels[row + rx].a == 0) streamPixels[row + rx] = Palette.Ink;
                }
            }

            // Animated splash grains kicking up where the sand hits the dune
            if (!pourReverse && dropPx >= 8)
            {
                int basePy = StreamH - dropPx;
                int grains = heavyPour ? 9 : 6;
                for (int g = 0; g < grains; g++)
                {
                    float t = ((clock * 3.4f * pourRate + g * (1f / grains)) % 1f);
                    float dir = (g % 2 == 0) ? 1f : -1f;
                    int gx = midX + Mathf.RoundToInt(dir * (2f + t * (heavyPour ? 9.5f : 8f)));
                    int gy = basePy + Mathf.RoundToInt(Mathf.Sin(t * Mathf.PI) * (heavyPour ? 9f : 7f));
                    if (gx >= 0 && gx < StreamW && gy >= 0 && gy < StreamH)
                        streamPixels[gy * StreamW + gx] = (g % 2 == 0) ? Palette.Cream : Palette.Sand;
                }
            }

            streamTex.SetPixels32(streamPixels);
            streamTex.Apply(false, false);
        }

        // ------------------------------------------------------------------ World-space Chains & Counterweights (P1)

        void SyncChains(Boss boss, bool allow)
        {
            chainLeftSr.enabled = allow && leftChainIntact;
            chainRightSr.enabled = allow && rightChainIntact;
            weightLeftSr.enabled = allow;
            weightRightSr.enabled = allow;
            if (!allow) return;

            float rad = boss.Tilt * Mathf.Deg2Rad;
            Vector2 topLeft = boss.Centre + Rotate(new Vector2(-Sandglass.HalfW + 0.15f, Sandglass.HalfH - 0.25f), rad);
            Vector2 topRight = boss.Centre + Rotate(new Vector2(Sandglass.HalfW - 0.15f, Sandglass.HalfH - 0.25f), rad);
            Vector2 pulleyLeft = new Vector2(-Sandglass.PulleyX, Sandglass.ChainY);
            Vector2 pulleyRight = new Vector2(Sandglass.PulleyX, Sandglass.ChainY);

            PositionChain(chainLeftSr, topLeft, pulleyLeft, leftChainOpen, !rightChainIntact);
            PositionChain(chainRightSr, topRight, pulleyRight, rightChainOpen, !leftChainIntact);

            PositionWeight(weightLeftSr, -Sandglass.PulleyX, leftWeightY, leftWinchTension);
            PositionWeight(weightRightSr, Sandglass.PulleyX, rightWeightY, rightWinchTension);
        }

        void PositionChain(SpriteRenderer sr, Vector2 a, Vector2 b, bool open, bool urgent)
        {
            if (!sr.enabled) return;
            sr.sprite = open ? chainSprite : chainLockedSprite;
            Vector2 mid = (a + b) * 0.5f;
            Vector2 diff = b - a;
            float dist = diff.magnitude;
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
            var tf = sr.transform;
            tf.position = new Vector3(mid.x, mid.y, 0f);
            tf.rotation = Quaternion.Euler(0f, 0f, angle);
            float baseLen = sr.sprite.bounds.size.x;
            Vector3 ps = root.localScale;
            float sx = baseLen > 0.01f ? dist / baseLen : 1f;
            tf.localScale = new Vector3(sx / Mathf.Max(0.01f, ps.x), 1f / Mathf.Max(0.01f, ps.y), 1f);
            bool pulse = open && (urgent || (Mathf.FloorToInt(clock * 6f) & 1) == 0);
            sr.color = !open ? new Color(0.65f, 0.65f, 0.7f, 1f) : (urgent && (Mathf.FloorToInt(clock * 14f) & 1) == 0) ? Palette.Lemon : pulse ? Color.white : new Color(0.92f, 0.92f, 0.92f, 1f);
        }

        void PositionWeight(SpriteRenderer sr, float x, float y, float winchTension)
        {
            float jitter = winchTension > 0f ? Mathf.Sin(clock * 45f) * 0.12f * winchTension : 0f;
            var tf = sr.transform;
            tf.position = new Vector3(x + jitter, y, 0f);
            tf.rotation = Quaternion.identity;
            Vector3 ps = root.localScale;
            tf.localScale = new Vector3(1f / Mathf.Max(0.01f, ps.x), 1f / Mathf.Max(0.01f, ps.y), 1f);
            bool flash = winchTension > 0.5f && (Mathf.FloorToInt(clock * 16f) & 1) == 0;
            sr.color = flash ? Palette.Cream : Color.white;
        }

        // ------------------------------------------------------------------ Falling Sand Blocks (P2) & Shards (P3)

        void SyncFallingBlocks(Boss boss)
        {
            Vector3 ps = root.localScale;
            float invX = 1f / Mathf.Max(0.01f, ps.x);
            float invY = 1f / Mathf.Max(0.01f, ps.y);
            for (int i = 0; i < fallingBlocks.Length; i++)
            {
                if (!fallingBlocks[i].active) continue;
                float t = Mathf.Clamp01(fallingBlocks[i].elapsed / fallingBlocks[i].duration);
                float ease = t * t; // accelerating fall under gravity
                Vector2 pos = Vector2.Lerp(fallingBlocks[i].from, fallingBlocks[i].to, ease);
                var tf = fallingBlocks[i].sr.transform;
                tf.position = new Vector3(pos.x, pos.y, 0f);
                tf.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 2f) * 4f);
                tf.localScale = new Vector3(invX, invY, 1f);
            }
        }

        void SyncShards(Boss boss)
        {
            Vector3 ps = root.localScale;
            float invX = 1f / Mathf.Max(0.01f, ps.x);
            float invY = 1f / Mathf.Max(0.01f, ps.y);
            for (int i = 0; i < shards.Length; i++)
            {
                if (!shards[i].active) continue;
                float t = Mathf.Clamp01(shards[i].life / shards[i].maxLife);
                var tf = shards[i].sr.transform;
                tf.position = new Vector3(shards[i].pos.x, shards[i].pos.y, 0f);
                tf.rotation = Quaternion.Euler(0f, 0f, shards[i].angle);
                tf.localScale = new Vector3(invX, invY, 1f);
                shards[i].sr.color = new Color(1f, 1f, 1f, 1f - t * t);
            }
        }

        // ------------------------------------------------------------------ pixel helpers

        static float BulbHalf(float y)
        {
            float t = Mathf.Clamp01((Mathf.Abs(y) - 0.35f) / 2.25f);
            return 0.6f + 1.04f * Mathf.Sin(t * Mathf.PI * 0.5f);
        }

        static Vector2 Rotate(Vector2 v, float rad)
        {
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        static int Px(float x) => OriginX + Mathf.RoundToInt(x * Ppu);
        static int Py(float y) => OriginY + Mathf.RoundToInt(y * Ppu);
        static int Len(float v) => Mathf.Max(1, Mathf.RoundToInt(v * Ppu));

        void SetPx(int x, int y, Color32 col)
        {
            if (x < 1 || x >= CanvasW - 1 || y < 1 || y >= CanvasH - 1) return;
            bodyPixels[y * CanvasW + x] = col;
        }

        void RectPx(int x0, int y0, int w, int h, Color32 col)
        {
            int x1 = Mathf.Min(CanvasW - 2, x0 + w - 1);
            int y1 = Mathf.Min(CanvasH - 2, y0 + h - 1);
            x0 = Mathf.Max(1, x0);
            y0 = Mathf.Max(1, y0);
            for (int y = y0; y <= y1; y++)
            {
                int row = y * CanvasW;
                for (int x = x0; x <= x1; x++) bodyPixels[row + x] = col;
            }
        }

        void FillU(float x, float y, float w, float h, Color32 col) => RectPx(Px(x), Py(y), Len(w), Len(h), col);

        void EllipsePx(int cx, int cy, int rx, int ry, Color32 col)
        {
            if (rx <= 0 || ry <= 0) return;
            for (int dy = -ry; dy <= ry; dy++)
            {
                int y = cy + dy;
                if (y < 1 || y >= CanvasH - 1) continue;
                float ny = dy / (float)ry;
                int span = Mathf.FloorToInt(rx * Mathf.Sqrt(Mathf.Max(0f, 1f - ny * ny)));
                int x0 = Mathf.Max(1, cx - span);
                int x1 = Mathf.Min(CanvasW - 2, cx + span);
                int row = y * CanvasW;
                for (int x = x0; x <= x1; x++) bodyPixels[row + x] = col;
            }
        }

        void ApplyOutlineAndUpload(bool starkFlash)
        {
            System.Array.Copy(bodyPixels, bodyCopy, bodyPixels.Length);
            for (int y = 1; y < CanvasH - 1; y++)
            {
                int row = y * CanvasW;
                for (int x = 1; x < CanvasW - 1; x++)
                {
                    if (bodyCopy[row + x].a > 0)
                    {
                        if (starkFlash) bodyPixels[row + x] = Palette.Cream;
                        continue;
                    }
                    if (bodyCopy[row + x - 1].a > 0 || bodyCopy[row + x + 1].a > 0 ||
                        bodyCopy[row - CanvasW + x].a > 0 || bodyCopy[row + CanvasW + x].a > 0)
                        bodyPixels[row + x] = Palette.Ink;
                }
            }
            bodyTex.SetPixels32(bodyPixels);
            bodyTex.Apply(false, false);
        }

        // ------------------------------------------------------------------ sprite builders

        static Texture2D MakeTex(string name, int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            t.SetPixels32(new Color32[w * h]);
            t.Apply(false, false);
            return t;
        }

        static SpriteRenderer MakeRenderer(string name, Transform parent, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            Sorting.Apply(sr, Layer.Bubbles, order);
            Game.ApplySpriteMaterial(sr);
            return sr;
        }

        static Texture2D BuildCoreGlowTex(out Sprite sprite)
        {
            const int S = 48;
            const float Half = S * 0.5f;
            var t = MakeTex("SandglassRig_CoreGlowTex", S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f - Half) / Half;
                    float dy = (y + 0.5f - Half) / Half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d >= 1f) continue;
                    float a = Mathf.Pow(1f - d, 2.1f);
                    Color32 col = d < 0.38f ? Palette.SparkCore : Palette.Mix(Palette.Saffron, Palette.Spark, (d - 0.38f) / 0.62f);
                    col.a = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 210f), 0, 255);
                    px[y * S + x] = col;
                }
            }
            t.SetPixels32(px);
            t.Apply(false, false);
            sprite = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
            sprite.name = "SandglassRig_CoreGlowSprite";
            return t;
        }

        Texture2D BuildChainTex(out Sprite sprite, bool hasWeakEnd)
        {
            float totalSpan = Sandglass.PulleyX - Sandglass.HalfW;
            int len = Mathf.RoundToInt(totalSpan * Ppu);
            // Outer shackle directly over the side platform (ChainStart..ChainEnd) glows brightly when active!
            int weakStart = Mathf.RoundToInt((Sandglass.ChainStart - Sandglass.HalfW) * Ppu);
            var c = new PixelCanvas(len, 10);
            for (int x = 0; x + 5 <= len; x += 6)
            {
                bool weak = hasWeakEnd && x >= weakStart;
                if (weak)
                {
                    c.Rect(x, 1, 5, 8, accentRing);
                    c.Rect(x + 1, 2, 3, 6, Palette.Cream);
                    c.Rect(x + 1, 4, 3, 2, Palette.Lemon);
                }
                else
                {
                    c.Rect(x, 3, 5, 4, Palette.Steel);
                    c.Rect(x + 1, 4, 3, 2, Palette.SteelDark);
                    c.Rect(x, 6, 5, 1, Palette.SteelLight);
                }
            }
            c.Outline(Palette.Ink);
            sprite = c.ToSprite("SandglassRig_Chain_" + (hasWeakEnd ? "Open_" : "Locked_") + theme.name, new Vector2(len * 0.5f, 5f), Ppu);
            return sprite.texture;
        }

        Sprite BuildFallingBlockSprite()
        {
            int w = Ppu * 2, h = Ppu;
            var c = new PixelCanvas(w, h);
            c.Rect(1, 1, w - 2, h - 2, Palette.Sand);
            c.Rect(1, h - 4, w - 2, 3, Palette.Cream);
            c.Rect(1, 1, w - 2, 2, Palette.SandGrain);
            for (int i = 0; i < 6; i++) c.Set(3 + i * 4, 4 + (i % 3) * 2, Palette.SandGrain);
            c.Outline(Palette.Ink);
            return c.ToSprite("SandglassRig_FallBlock_" + theme.name, new Vector2(w * 0.5f, h * 0.5f), Ppu);
        }

        static Sprite BuildShardSprite(Color32 main, Color32 hi, string name)
        {
            var c = new PixelCanvas(10, 10);
            c.Rect(3, 2, 4, 6, main);
            c.Rect(4, 3, 2, 4, hi);
            c.Set(2, 4, main);
            c.Set(7, 5, main);
            c.Outline(Palette.Ink);
            return c.ToSprite(name, new Vector2(5f, 5f), Ppu);
        }

        public void Dispose()
        {
            DestroyAsset(bodySprite);
            DestroyAsset(bodyTex);
            DestroyAsset(coreGlowSprite);
            DestroyAsset(coreGlowTex);
            DestroyAsset(streamSprite);
            DestroyAsset(streamTex);
            DestroyAsset(chainSprite);
            DestroyAsset(chainTex);
            DestroyAsset(chainLockedSprite);
            DestroyAsset(chainLockedTex);
            DestroyAsset(fallingBlockSprite);
            DestroyAsset(shardGlassSprite);
            DestroyAsset(shardBrassSprite);
        }

        static void DestroyAsset(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
