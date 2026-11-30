using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Optional animated visual rig attached to a Boss (e.g. articulated spider legs, hinged pipe lid, furnace glow).
    /// Ticked by Boss.Tick so hit-stop, slow-motion and pause freeze it in lockstep; strictly visual and never alters
    /// collision parts or Boss.Centre.
    /// </summary>
    public interface IBossVisual
    {
        void Tick(Boss boss, float dt);
        void Sync(Boss boss, bool starkFlash, Color tint);
        void Dispose();
    }

    /// <summary>
    /// A boss: parts (armour and cores) that move with it, and phases. It slides in from above during the stage
    /// intro, then its current phase runs. Weapons hurt it only through BossFight.Hit, which lets an open core take
    /// the damage and clinks off armour. When a phase's health segment is gone the boss staggers, then the next phase
    /// starts; the last phase ending is the defeat. It has no Update of its own; Game ticks it, so hit-stop, slow
    /// motion and pause freeze it. Everything about one boss is in its BossDef.
    ///
    /// The legacy behaviour below (the slide left and right near the ceiling with aimed, bouncy and balloon attacks
    /// from a BossSpec) is what LegacyBoss runs for a world with no new boss yet. It goes with Task 10.
    /// </summary>
    public class Boss : MonoBehaviour
    {
        const float BobAmplitude = 0.15f;  // 0.3 units from top to bottom
        const float BobPeriod = 2f;
        const float TellTime = 0.5f;       // the lower band blinks this long before each shot
        const float TellBlink = 0.125f;    // one blink phase: on, off, on, off

        public BossDef Def { get; private set; }
        /// <summary>The legacy spec; null for a boss that is not the LegacyBoss.</summary>
        public BossSpec Spec => (Def as LegacyBoss)?.Spec;
        /// <summary>The world's look the boss was made with (painters and markers use it).</summary>
        public Theme Theme { get; private set; }
        public string Name => Def.Name;
        public Vector2 Size => Def.Size;

        /// <summary>Health left over every phase: the current segment plus every later one.</summary>
        public int Hp
        {
            get
            {
                int hp = PhaseHp;
                for (int i = PhaseIndex + 1; i < Phases.Count; i++) hp += SegmentHp(Phases[i]);
                return hp;
            }
        }
        /// <summary>Health of all the segments together (a phase won by parts counts as 1).</summary>
        public int MaxHp { get; private set; }

        public IReadOnlyList<BossPhase> Phases => phases;
        public int PhaseIndex { get; private set; }
        public BossPhase Phase => phases[PhaseIndex];
        /// <summary>Health left in the current phase's segment.</summary>
        public int PhaseHp { get; private set; }
        public bool IsLastPhase => PhaseIndex >= phases.Length - 1;
        /// <summary>True during the pause between phases: nothing moves or fires and nothing hurts it.</summary>
        public bool Staggering { get; private set; }
        public float StaggerLeft { get; private set; }

        public IReadOnlyList<BossPart> Parts => parts;

        /// <summary>What the boss's phases may ask of the stage (patterns, tells, the arena). Game sets it; null in a bare test.</summary>
        public IBossStage Stage { get; set; }
        /// <summary>Optional procedural/animated visual rig (articulated legs, lids, glows). Strictly visual.</summary>
        public IBossVisual Visual { get; set; }
        /// <summary>
        /// True while the boss is out of sight (inside a chimney): it is not drawn, no weapon touches it and it does not
        /// hurt Wick.
        /// </summary>
        public bool Hidden { get; set; }
        /// <summary>
        /// True while the boss is visible but has no hitbox (e.g. falling or laying stunned on the ground between phases):
        /// it does not hurt Wick on contact and harpoons/weapons pass through it.
        /// </summary>
        public bool Intangible { get; set; }
        /// <summary>True when an attached IBossVisual draws the full boss body in place of the static SpriteRenderer.</summary>
        public bool VisualReplacesBody { get; set; }
        /// <summary>Which sprite set is drawn, for a boss with more than one pose (BossSprites.Pose). 0 is the normal one.</summary>
        public int Pose { get; set; }
        /// <summary>Draws the sprite mirrored, for a boss that faces left.</summary>
        public bool Flip { get; set; }
        /// <summary>Degrees the sprite leans (rocking, panting); only the drawing turns, the parts stay upright.</summary>
        public float Tilt { get; set; }
        /// <summary>True while a core is about to open (its shield sliding back): the sprite shows its opening frame.</summary>
        public bool Opening { get; set; }
        /// <summary>Hits an open core has taken since a phase last set this to 0 (a boss that shuts after a few hits counts them).</summary>
        public int CoreHits { get; set; }

        /// <summary>The boss lost a phase and is about to stagger: Game clears bullets, changes the arena and drops a crate. Gets the old phase's index.</summary>
        public System.Action<int> OnPhaseBreak;
        /// <summary>A weapon clinked off armour or a closed core at this point.</summary>
        public System.Action<Vector2> OnClink;
        /// <summary>An open core (or a part with health) took damage: how much, and where.</summary>
        public System.Action<int, Vector2> OnHurt;
        /// <summary>A part with health of its own broke.</summary>
        public System.Action<BossPart> OnPartBroken;
        /// <summary>Discrete visual/audio feel cue from the boss or its current phase (never affects simulation).</summary>
        public System.Action<BossCue, Vector2> OnCue;
        /// <summary>True for the boss of a hard world: more health, a faster walk and faster attacks.</summary>
        public bool Hard { get; private set; }
        /// <summary>Called when the boss fires: where from, and the direction (unit length) of each bullet.</summary>
        public System.Action<Vector2, Vector2> OnShoot;
        /// <summary>Called when the boss drops a bouncy bullet: where from, which way it heads (+1 right, -1 left), and its bounces.</summary>
        public System.Action<Vector2, int, int> OnBouncy;
        /// <summary>Called when the boss releases a balloon: where its centre starts, which way it moves, and its tier.</summary>
        public System.Action<Vector2, int, int> OnBalloon;

        public bool Dying { get; private set; }
        public float DyingTime { get; private set; }
        /// <summary>Which way it moves: +1 right, -1 left.</summary>
        public int Direction { get; private set; } = 1;
        public bool Entered => entrance >= EntranceTime;
        /// <summary>How far through the stage intro the boss is, 0 to 1.</summary>
        public float EntranceProgress => Mathf.Clamp01(entrance / EntranceTime);

        /// <summary>The rectangle Wick's body touches. What a weapon can hurt is decided by the parts.</summary>
        public Rect Body => new Rect(x - Size.x * 0.5f, y - Size.y * 0.5f, Size.x, Size.y);
        public Vector2 Centre => new Vector2(x, y);
        /// <summary>Where bullets leave from: the bottom centre of the body.</summary>
        public Vector2 Muzzle => new Vector2(x, y - Size.y * 0.5f);
        /// <summary>Puts the boss at a place; phases move the boss with this.</summary>
        public void SetPosition(float newX, float newY) { x = newX; y = newY; UpdateVisual(); }

        Tuning T => Tuning.I;
        float EntranceTime => Mathf.Max(0.01f, T.introTime);

        readonly List<BossPart> parts = new List<BossPart>();
        BossPhase[] phases;
        float clinkCooldown;
        PlaceholderArt.BossSprites sprites;
        SpriteRenderer body, tell;
        float x, y;
        readonly Dictionary<string, SpriteRenderer> markers = new Dictionary<string, SpriteRenderer>();
        readonly Dictionary<string, Vector2> markerAt = new Dictionary<string, Vector2>();
        float entrance, bob;
        float aimedTimer, bouncyTimer, balloonTimer; // seconds until each attack next fires
        int burstLeft;                                // aimed shots still to fire in the current burst
        float burstTimer;
        float open;                                   // seconds the visor stays open after releasing a balloon
        float flash;
        Vector2 shakeOffset;
        ScaleSpring visualSpring;
        Vector2 anticipateScale = Vector2.one;
        Vector2 visualOffset;
        float recoilY;
        float staggerSteamClock;
        bool defeatedHidden;

        /// <summary>Current visual-only local scale of the boss sprite (always returns to exact Vector3.one at rest).</summary>
        public Vector3 VisualScale => transform.localScale;
        /// <summary>True while the boss body visual is visible (false when Hidden or after Hide).</summary>
        public bool BodyVisible => !Hidden && !defeatedHidden && (VisualReplacesBody || (body != null && body.enabled));

        /// <summary>Emits a discrete game-feel cue for Game to drive FX, SFX and trauma.</summary>
        public void EmitCue(BossCue cue, Vector2 at) => OnCue?.Invoke(cue, at);

        /// <summary>Triggers an eased visual-only squash/stretch pop (never alters collision parts or Centre).</summary>
        public void PopVisual(Vector2 startScale, float duration = 0.18f)
        {
            visualSpring.Trigger(startScale, duration);
            UpdateVisual();
        }

        /// <summary>Applies a brief upward visual-only recoil jolt (e.g., struck from below in the grate).</summary>
        public void RecoilUp(float units)
        {
            recoilY = Mathf.Max(recoilY, units);
            UpdateVisual();
        }

        /// <summary>Sets visual-only anticipation squash/stretch and offset during wind-up tells.</summary>
        public void SetAnticipate(Vector2 scale, Vector2 offset)
        {
            anticipateScale = scale;
            visualOffset = offset;
        }

        /// <summary>Clears any visual-only anticipation immediately back to neutral.</summary>
        public void ClearAnticipate()
        {
            anticipateScale = Vector2.one;
            visualOffset = Vector2.zero;
        }

        /// <summary>Creates a legacy boss from a spec (today's six bosses); hard is true when the run took the hard road into that world.</summary>
        public static Boss Create(Transform parent, BossSpec spec, int world, Theme theme, bool hard = false) =>
            Create(parent, new LegacyBoss(world, spec), theme, hard);

        /// <summary>Creates the boss of a def: its parts, its phases (the first one entered) and its sprites.</summary>
        public static Boss Create(Transform parent, BossDef def, Theme theme, bool hard = false)
        {
            var go = new GameObject("Boss " + def.Name);
            go.transform.SetParent(parent, false);
            var boss = go.AddComponent<Boss>();
            boss.Def = def;
            boss.Theme = theme;
            boss.Hard = hard;
            boss.phases = def.CreatePhases(hard);
            boss.MaxHp = 0;
            foreach (var p in boss.phases) boss.MaxHp += SegmentHp(p);
            boss.sprites = def.Sprites(theme);

            boss.body = go.AddComponent<SpriteRenderer>();
            boss.body.sprite = boss.sprites.body;
            Sorting.Apply(boss.body, Layer.Bubbles, 50); // over every bubble and bullet
            Game.ApplySpriteMaterial(boss.body);

            var tellGo = new GameObject("Tell");
            tellGo.transform.SetParent(go.transform, false);
            boss.tell = tellGo.AddComponent<SpriteRenderer>();
            boss.tell.sprite = boss.sprites.tell;
            Sorting.Apply(boss.tell, Layer.Bubbles, 51);
            Game.ApplySpriteMaterial(boss.tell);
            boss.tell.enabled = false;

            boss.aimedTimer = BossSpec.AimedStart;
            boss.bouncyTimer = BossSpec.BouncyStart;
            boss.balloonTimer = BossSpec.BalloonStart;
            boss.x = 0f;
            boss.y = boss.StartY;
            boss.Direction = 1;
            def.BuildParts(boss, hard);
            if (hard) def.ApplyHard(boss);
            boss.PhaseIndex = 0;
            boss.PhaseHp = SegmentHp(boss.phases[0]);
            boss.visualSpring.Reset();
            boss.ClearAnticipate();
            boss.phases[0].Enter(boss);
            boss.UpdateVisual();
            return boss;
        }

        static int SegmentHp(BossPhase p) => Mathf.Max(1, p.hp);

        /// <summary>True below half health for a boss that enrages.</summary>
        public bool Enraged => Spec != null && Spec.enrageAtHalf && Hp > 0 && Hp < MaxHp * 0.5f;
        /// <summary>Multiplier on speed and every attack rate: bossEnrageScale while enraged, otherwise 1.</summary>
        public float RageScale => Enraged ? T.bossEnrageScale : 1f;
        /// <summary>Multiplier on the walk from the hard road: hardBossSpeedScale in a hard world, otherwise 1.</summary>
        public float HardSpeedScale => Hard ? T.hardBossSpeedScale : 1f;
        /// <summary>Multiplier on every attack rate from the hard road: hardBossRateScale in a hard world, otherwise 1.</summary>
        public float HardRateScale => Hard ? T.hardBossRateScale : 1f;
        /// <summary>How much faster than its spec every attack timer runs right now: the enrage times the hard road.</summary>
        public float AttackRateScale => RageScale * HardRateScale;
        /// <summary>Walking speed right now, before the storm: the spec's speed times the enrage and the hard road.</summary>
        public float CurrentSpeed => (Spec != null ? Spec.speed : 0f) * RageScale * HardSpeedScale;
        /// <summary>True while the visor is open after releasing a balloon.</summary>
        public bool Open => open > 0f;

        float StartY => T.arenaHeight + Size.y * 0.5f + 0.5f; // fully above the ceiling

        /// <summary>
        /// The current phase's segment takes damage (it never spills into the next one) and the boss shows a cream
        /// silhouette for bossHitFlash seconds. Weapons do not call this: they go through BossFight.Hit.
        /// </summary>
        public void Damage(int amount)
        {
            if (Hp <= 0 || amount <= 0) return;
            PhaseHp = Mathf.Max(0, PhaseHp - amount);
            flash = T.bossHitFlash;
            UpdateVisual();
        }

        /// <summary>Takes the whole of the boss's health: every phase. Used by the debug page.</summary>
        public void Kill()
        {
            PhaseIndex = phases.Length - 1;
            PhaseHp = 0;
            Staggering = false;
            UpdateVisual();
        }

        /// <summary>An open core was hit: damage, then the callback that Game uses for hit-stop, sound and sparks.</summary>
        public void Hurt(int amount, Vector2 at)
        {
            if (Hp <= 0) return;
            CoreHits++;
            Damage(amount);
            OnHurt?.Invoke(amount, at);
        }

        /// <summary>An open part with health was hit: it loses health, and may break.</summary>
        public void HurtPart(BossPart part, int amount, Vector2 at)
        {
            bool broke = part.Damage(amount);
            flash = T.bossHitFlash;
            OnHurt?.Invoke(amount, at);
            if (broke) { part.Open = false; OnPartBroken?.Invoke(part); }
            UpdateVisual();
        }

        /// <summary>A weapon hit armour or a closed core: spark and a short high sound, at most once per bossClinkInterval.</summary>
        public void Clink(Vector2 at)
        {
            if (clinkCooldown > 0f) return;
            clinkCooldown = T.bossClinkInterval;
            OnClink?.Invoke(at);
        }

        /// <summary>True while a hit can land at all: not while the boss staggers, dies or is already dead.</summary>
        public bool CanBeHit => !Dying && !Staggering && Hp > 0;

        // ------------------------------------------------------------------ parts

        public void AddPart(BossPart part) { if (part != null && !parts.Contains(part)) parts.Add(part); }
        public bool RemovePart(BossPart part) => parts.Remove(part);
        public BossPart Part(string name) => parts.Find(p => p.Name == name);

        /// <summary>The first part (in the order they were added) that the area overlaps, or null.</summary>
        public BossPart FirstPartTouching(Rect area)
        {
            if (Hidden || Intangible) return null;
            foreach (var p in parts)
                if (p.World(this).Overlaps(area)) return p;
            return null;
        }

        /// <summary>
        /// True when Wick's box (or anything else that hurts by touching) meets the boss: its parts for a boss that sets
        /// ContactFromParts, otherwise its whole body. Never while it is hidden or intangible.
        /// </summary>
        public bool ContactWith(Rect box)
        {
            if (Hidden || Intangible) return false;
            if (!Def.ContactFromParts) return Body.Overlaps(box);
            foreach (var p in parts)
                if (!p.Harmless && p.World(this).Overlaps(box)) return true;
            return false;
        }

        /// <summary>True when any core is open right now (the sprite shows its open face).</summary>
        public bool AnyCoreOpen
        {
            get
            {
                foreach (var p in parts) if (p.IsCore && p.Open && !p.Broken) return true;
                return false;
            }
        }

        /// <summary>
        /// A loose sprite that belongs to the boss's fight but stands at a world point, not on the boss (the pots Sootjack
        /// comes out of). Created on first use; Visible shows or hides it.
        /// </summary>
        public void SetMarker(string name, Sprite sprite, Vector2 at, bool visible)
        {
            if (!markers.TryGetValue(name, out var sr) || sr == null)
            {
                var go = new GameObject("Marker " + name);
                go.transform.SetParent(transform, false);
                sr = go.AddComponent<SpriteRenderer>();
                Sorting.Apply(sr, Layer.Bubbles, 10); // behind the boss, in front of the stage
                Game.ApplySpriteMaterial(sr);
                markers[name] = sr;
            }
            sr.sprite = sprite;
            markerAt[name] = at;
            sr.transform.position = new Vector3(at.x, at.y, 0f);
            sr.enabled = visible;
        }

        /// <summary>Shows or hides a marker made with SetMarker.</summary>
        public void ShowMarker(string name, bool visible)
        {
            if (markers.TryGetValue(name, out var sr) && sr != null) sr.enabled = visible;
        }

        /// <summary>True when the area touches any part.</summary>
        public bool Touches(Rect area) => FirstPartTouching(area) != null;

        /// <summary>The part nearest to a point (the first one when several are as near); null for a boss with no parts.</summary>
        public BossPart NearestPart(Vector2 p)
        {
            BossPart best = null;
            float bestD = float.MaxValue;
            foreach (var part in parts)
            {
                float d = Vector2.Distance(Closest(part.World(this), p), p);
                if (d < bestD - 1e-5f) { best = part; bestD = d; }
            }
            return best;
        }

        /// <summary>The point on any part that is nearest to p. A boss with no parts uses its body.</summary>
        public Vector2 ClosestPoint(Vector2 p)
        {
            var part = NearestPart(p);
            return Closest(part != null ? part.World(this) : Body, p);
        }

        static Vector2 Closest(Rect r, Vector2 p) => new Vector2(Mathf.Clamp(p.x, r.xMin, r.xMax), Mathf.Clamp(p.y, r.yMin, r.yMax));

        /// <summary>Opens or closes every core and part with health at once (the debug page, and phases that open everything).</summary>
        public void SetCoresOpen(bool open)
        {
            foreach (var p in parts) if ((p.IsCore || p.HasHealth) && !p.Broken) p.Open = open;
        }

        /// <summary>Closes every core (and every part with health): a phase break and the stagger.</summary>
        public void CloseAllParts()
        {
            foreach (var p in parts) if (p.IsCore || p.HasHealth) p.Open = false;
        }

        /// <summary>Hp reached 0: it stops moving and shooting, and shakes and flashes until Hide.</summary>
        public void BeginDefeat()
        {
            if (Dying) return;
            Dying = true;
            DyingTime = 0f;
            ClearAnticipate();
            recoilY = 0f;
            visualSpring.Reset();
            tell.enabled = false;
        }

        public void Hide()
        {
            defeatedHidden = true;
            body.enabled = tell.enabled = false;
            ClearAnticipate();
            visualSpring.Reset();
            shakeOffset = Vector2.zero;
            recoilY = 0f;
            foreach (var m in markers.Values) if (m != null) m.enabled = false;
            Visual?.Sync(this, false, Color.white);
        }

        void OnDestroy() => Visual?.Dispose();

        /// <summary>
        /// Advances the boss. It only slides in until the intro is over, then moves and shoots. target is the centre
        /// of Wick's hitbox; speedScale is above 1 during the storm and speeds up the walk (not the attack rhythm).
        /// bubblesAlive is how many bubbles are in play: no balloon is released while bossMaxBubbles are alive.
        /// </summary>
        public void Tick(float dt, Vector2 target, bool playing, float speedScale = 1f, int bubblesAlive = 0)
        {
            if (flash > 0f) flash = Mathf.Max(0f, flash - dt);
            if (open > 0f) open = Mathf.Max(0f, open - dt);
            if (clinkCooldown > 0f) clinkCooldown = Mathf.Max(0f, clinkCooldown - dt);
            visualSpring.Tick(dt);
            if (recoilY > 0f) recoilY = Mathf.MoveTowards(recoilY, 0f, 3.4f * dt);

            if (Dying)
            {
                DyingTime += dt;
                float px = 1f / T.pixelsPerUnit;
                float ramp = Mathf.Clamp01(DyingTime / Mathf.Max(0.05f, T.bossDeathShake));
                float amp = Mathf.Lerp(1f, 3.2f, ramp) * px;
                shakeOffset = new Vector2(
                    Mathf.Sin(DyingTime * 52f) * 0.7f + Mathf.Sin(DyingTime * 89f) * 0.3f,
                    Mathf.Sin(DyingTime * 61f + 1.1f) * 0.7f + Mathf.Sin(DyingTime * 97f + 0.7f) * 0.3f) * amp;
                Visual?.Tick(this, dt);
                UpdateVisual();
                return;
            }

            if (!Entered)
            {
                bool wasEntered = Entered;
                entrance = Mathf.Min(EntranceTime, entrance + dt);
                float k = Mathf.Clamp01(entrance / EntranceTime);
                float ease = 1f - (1f - k) * (1f - k);
                var own = Def.EntrancePosition(this, ease);
                if (own.HasValue) { x = own.Value.x; y = own.Value.y; }
                else
                {
                    y = Mathf.Lerp(StartY, T.bossY, ease);
                    if (Entered) y = T.bossY;
                }
                if (!wasEntered && Entered)
                {
                    PopVisual(new Vector2(1.20f, 0.82f), 0.22f);
                    EmitCue(BossCue.EntranceLand, new Vector2(x, Mathf.Max(0f, y - Size.y * 0.5f)));
                }
                Visual?.Tick(this, dt);
                UpdateVisual();
                return; // no sideways move and no shots until it has slid in
            }

            if (playing && Hp > 0)
            {
                if (Staggering)
                {
                    StaggerLeft -= dt;
                    TickStaggerVisual(dt);
                    Def.TickStagger(this, dt);
                    if (StaggerLeft <= 0f) EndStagger();
                }
                else
                {
                    shakeOffset = Vector2.zero;
                    Phase.Tick(this, dt, target, speedScale, bubblesAlive);
                    CheckPhase();
                }
            }
            else if (!Staggering)
            {
                shakeOffset = Vector2.zero;
                Phase.Idle(this, dt);
            }
            Visual?.Tick(this, dt);
            UpdateVisual();
        }

        void TickStaggerVisual(float dt)
        {
            float total = Mathf.Max(0.01f, T.bossStaggerTime);
            float p = 1f - Mathf.Clamp01(StaggerLeft / total);
            float decay = 1f - Ease.OutQuad(p);
            float px = 1f / T.pixelsPerUnit;
            float amp = decay * 2.4f * px;
            shakeOffset = new Vector2(Mathf.Sin(p * 42f) * amp, Mathf.Sin(p * 29f + 0.8f) * amp * 0.5f);
            Tilt = Mathf.Lerp(-6f, 0f, Ease.OutQuad(p)) + Mathf.Sin(p * 28f) * 2.5f * decay;
            staggerSteamClock -= dt;
            if (staggerSteamClock <= 0f)
            {
                staggerSteamClock = 0.24f;
                EmitCue(BossCue.StaggerSteam, new Vector2(x, y + Size.y * 0.35f));
            }
        }

        /// <summary>Ends the phase when it is done: the last one is the defeat (health 0), any other starts the stagger.</summary>
        void CheckPhase()
        {
            if (Hp <= 0 || !Phase.Done(this)) return;
            if (IsLastPhase) { PhaseHp = 0; return; }
            Phase.Exit(this);
            ClearAnticipate();
            Staggering = true;
            StaggerLeft = T.bossStaggerTime;
            staggerSteamClock = 0.05f;
            CloseAllParts();
            PopVisual(new Vector2(1.18f, 0.84f), 0.24f);
            OnPhaseBreak?.Invoke(PhaseIndex);
        }

        void EndStagger()
        {
            Staggering = false;
            Intangible = false;
            shakeOffset = Vector2.zero;
            Tilt = 0f;
            ClearAnticipate();
            PopVisual(new Vector2(0.92f, 1.10f), 0.20f);
            PhaseIndex++;
            PhaseHp = SegmentHp(Phase);
            Phase.Enter(this);
        }

        // ------------------------------------------------------------------ legacy behaviour (LegacyBoss runs this)

        /// <summary>
        /// The legacy walk and attacks: slides left and right, bobbing, and fires from its spec's timers.
        /// speedScale is above 1 during the storm and speeds up the walk (not the attack rhythm).
        /// </summary>
        internal void TickLegacy(float dt, Vector2 target, float speedScale, int bubblesAlive)
        {
            bob += dt;
            x += Direction * CurrentSpeed * speedScale * dt;
            float limit = T.HalfWidth - Size.x * 0.5f;
            if (x >= limit) { x = limit; Direction = -1; }
            else if (x <= -limit) { x = -limit; Direction = 1; }

            y = T.bossY + Mathf.Sin(bob / BobPeriod * Mathf.PI * 2f) * BobAmplitude;

            TickAttacks(dt * AttackRateScale, target, bubblesAlive);
        }

        /// <summary>The legacy bob when nothing else moves the boss.</summary>
        internal void IdleLegacy() => y = T.bossY + Mathf.Sin(bob / BobPeriod * Mathf.PI * 2f) * BobAmplitude;

        void TickAttacks(float dt, Vector2 target, int bubblesAlive)
        {
            if (Spec.aimedEvery > 0f)
            {
                aimedTimer -= dt;
                if (aimedTimer <= 0f)
                {
                    aimedTimer += Spec.aimedEvery;
                    FireAimed(target);
                    burstLeft = Mathf.Max(1, Spec.aimedBurst) - 1;
                    burstTimer = BossSpec.BurstGap;
                }
            }
            if (burstLeft > 0)
            {
                burstTimer -= dt;
                if (burstTimer <= 0f)
                {
                    burstTimer += BossSpec.BurstGap;
                    burstLeft--;
                    FireAimed(target);
                }
            }

            if (Spec.bouncyEvery > 0f)
            {
                bouncyTimer -= dt;
                if (bouncyTimer <= 0f)
                {
                    bouncyTimer += Spec.bouncyEvery;
                    FireBouncy(target);
                }
            }

            if (Spec.balloonEvery > 0f)
            {
                balloonTimer -= dt;
                if (balloonTimer <= 0f)
                {
                    balloonTimer += Spec.balloonEvery;
                    if (bubblesAlive < T.bossMaxBubbles) ReleaseBalloon();
                }
            }
        }

        /// <summary>One aimed shot at target (all the bullets of a fan). The debug panel calls it too.</summary>
        public void FireAimed(Vector2 target) => Shoot(target);

        /// <summary>One bouncy bullet from the muzzle, heading toward the side target is on.</summary>
        public void FireBouncy(Vector2 target)
        {
            int dir = target.x >= x ? 1 : -1;
            OnBouncy?.Invoke(Muzzle, dir, Spec.bouncyBounces);
        }

        /// <summary>The visor opens and one Gloop of balloonTier drops from the bottom centre, toward a random side.</summary>
        public void ReleaseBalloon()
        {
            open = 0.4f;
            int tier = Mathf.Clamp(Spec.balloonTier, 0, T.tiers.Length - 1);
            float r = T.tiers[tier].diameter * 0.5f;
            int dir = Random.value < 0.5f ? -1 : 1;
            OnBalloon?.Invoke(Muzzle + Vector2.down * r, dir, tier);
            UpdateVisual();
        }

        void Shoot(Vector2 target)
        {
            var from = Muzzle;
            foreach (var dir in Directions(from, target, Spec.aimedCount, Spec.aimedSpread))
                OnShoot?.Invoke(from, dir);
        }

        /// <summary>Unit directions from from toward target; with count above 1 they fan out evenly across spread degrees.</summary>
        public static Vector2[] Directions(Vector2 from, Vector2 target, int count, float spreadDegrees)
        {
            count = Mathf.Max(1, count);
            var center = Bullet.Aim(from, target, 1f);
            var result = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float offset = count == 1 ? 0f : (i / (float)(count - 1) - 0.5f) * spreadDegrees;
                result[i] = Quaternion.Euler(0f, 0f, offset) * center;
            }
            return result;
        }

        /// <summary>True during the blink that warns of the next shot.</summary>
        public bool TellOn
        {
            get
            {
                if (Dying || !Entered || Spec == null || Spec.aimedEvery <= 0f) return false;
                float remaining = aimedTimer / AttackRateScale;
                if (remaining > TellTime) return false;
                float t = TellTime - remaining;
                return t < TellBlink || (t >= TellBlink * 2f && t < TellBlink * 3f);
            }
        }

        void UpdateVisual()
        {
            float px = 1f / T.pixelsPerUnit;
            var p = new Vector2(
                Mathf.Round((x + shakeOffset.x + visualOffset.x) / px) * px,
                Mathf.Round((y + shakeOffset.y + visualOffset.y + recoilY) / px) * px);
            transform.position = new Vector3(p.x, p.y, 0f);

            // Keep dying flash at <= 3 flashes/s (WCAG 2.3.1), and replace stark white flash with warm tint when ReduceFlash is on.
            bool dyingFlash = Dying && Mathf.FloorToInt(DyingTime * 6f) % 2 == 0;
            bool wantFlash = flash > 0f || dyingFlash;
            bool starkFlash = wantFlash && !FeelSettings.ReduceFlash;
            var set = sprites.Pose(Pose);
            body.sprite = starkFlash ? set.flash : Open || AnyCoreOpen ? set.open : Opening && set.opening != null ? set.opening : set.body;
            if (wantFlash && FeelSettings.ReduceFlash)
                body.color = new Color(1f, 0.78f, 0.68f, 1f);
            else if (Staggering)
                body.color = Color.Lerp(Color.white, new Color(0.88f, 0.85f, 0.94f, 1f), 0.5f);
            else
                body.color = Color.white;

            Vector3 spring = visualSpring.Active ? visualSpring.Current : Vector3.one;
            Vector3 scale = new Vector3(spring.x * anticipateScale.x, spring.y * anticipateScale.y, 1f);
            if (Dying)
            {
                float ramp = Mathf.Clamp01(DyingTime / Mathf.Max(0.05f, T.bossDeathShake));
                float pulse = 1f + ramp * 0.08f + Mathf.Sin(DyingTime * 20f) * 0.03f;
                scale = new Vector3(pulse, pulse, 1f);
            }
            transform.localScale = scale;
            transform.rotation = Quaternion.Euler(0f, 0f, Flip ? -Tilt : Tilt);
            body.flipX = Flip;
            body.enabled = !Hidden && !defeatedHidden && !VisualReplacesBody;
            // Markers are children, so they follow the boss unless they are put back on their own spot.
            // Reset their lossy scale compensation so pot markers never squash when Sootjack squashes.
            Vector3 invScale = new Vector3(
                Mathf.Abs(scale.x) > 1e-4f ? 1f / scale.x : 1f,
                Mathf.Abs(scale.y) > 1e-4f ? 1f / scale.y : 1f,
                1f);
            foreach (var m in markers)
                if (m.Value != null && markerAt.TryGetValue(m.Key, out var at))
                {
                    m.Value.transform.position = new Vector3(at.x, at.y, 0f);
                    m.Value.transform.rotation = Quaternion.identity;
                    m.Value.transform.localScale = invScale;
                }
            tell.sprite = set.tell;
            tell.flipX = Flip;
            tell.enabled = !Hidden && !starkFlash && TellOn;
            Visual?.Sync(this, starkFlash, body.color);
        }
    }
}
