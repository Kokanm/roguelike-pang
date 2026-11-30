using System;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Every number from the design sheet that the prototype uses, in one place.
    /// Lives at Assets/Bubblewright/Resources/Tuning.asset (created by Bubblewright > Run Project Setup).
    /// Edit it in the Inspector, even while playing: changes apply on the next frame.
    /// </summary>
    [CreateAssetMenu(menuName = "Bubblewright/Tuning", fileName = "Tuning")]
    public partial class Tuning : ScriptableObject
    {
        [Header("Screen and arena (units, 15 px per unit)")]
        public int pixelsPerUnit = 15;
        public Vector2Int referenceResolution = new Vector2Int(480, 270);
        [Tooltip("Play area width. Walls sit at -width/2 and +width/2.")]
        public float arenaWidth = 32f;
        [Tooltip("Floor is y = 0, ceiling is y = arenaHeight.")]
        public float arenaHeight = 14f;
        [Tooltip("Strip under the floor that holds the thumb controls.")]
        public float groundStrip = 4f;

        [Header("Storeys")]
        [Tooltip("How fast the camera pans up to the next storey, in units per second. 56 is about a quarter of a second per storey.")]
        public float storeyPanSpeed = 56f;

        [Header("Wick")]
        [Tooltip("Top speed in units per second.")]
        public float runSpeed = 9f;
        [Tooltip("Seconds to reach top speed from standing.")]
        public float accelTime = 0.08f;
        [Tooltip("Seconds to stop from top speed (also used when reversing).")]
        public float stopTime = 0.04f;
        [Tooltip("Hitbox in units. 15 x 22 px. Bottom sits at his feet.")]
        public Vector2 hitbox = new Vector2(15f / 15f, 22f / 15f);
        [Tooltip("Launcher tip relative to Wick's feet, in units. Shots start here. Sheet says +0.35 u, which is 5 px.")]
        public Vector2 launcherTip = new Vector2(5f / 15f, 25f / 15f);
        public int hearts = 3;
        public float hurtFreeze = 0.12f;
        public float invulnerableTime = 1.5f;
        [Tooltip("Units Wick is knocked away from the bubble that hit him.")]
        public float knockback = 1f;
        public float knockbackTime = 0.15f;

        [Header("Climbing and falling")]
        [Tooltip("Vertical speed on ladders, in units per second.")]
        public float climbSpeed = 5f;
        [Tooltip("Downward speed on ladders, in units per second: he slides down the rails instead of climbing, so this is faster than climbSpeed.")]
        public float ladderSlideSpeed = 8f;
        [Tooltip("Downward acceleration while falling, in units per second squared.")]
        public float fallGravity = 45f;
        [Tooltip("Maximum downward speed while falling, in units per second.")]
        public float maxFallSpeed = 20f;
        [Tooltip("How wide Wick's footing is in units, checked at both edges for floor support.")]
        public float feetWidth = 0.6f;
        [Tooltip("How far in units from a ladder's centre line Wick can grab it.")]
        public float ladderGrabWidth = 0.6f;

        [Header("Harpoon")]
        public float harpoonSpeed = 20f;
        [Tooltip("Hold fire to shoot again as soon as the last shot is gone.")]
        public bool holdToRefire = true;

        [Header("Breakable blocks")]
        [Tooltip("Harpoon hits required to destroy a breakable tile.")]
        public int breakableHp = 2;
        [Tooltip("Chance that a destroyed breakable tile drops a heart pickup.")]
        [Range(0f, 1f)] public float breakableHeartChance = 0.03f;
        [Tooltip("Seconds before an uncollected heart pickup disappears.")]
        public float heartPickupLife = 8f;

        [Header("Bubbles")]
        [Tooltip("Horizontal speed of an XL bubble. Each tier multiplies it by its own speedScale, so smaller bubbles run faster.")]
        public float bubbleSpeedX = 4f;
        [Tooltip("XL, L, M, S. Peak height is the TOP of the bubble above the floor.")]
        public TierSpec[] tiers =
        {
            new TierSpec { name = "XL", diameter = 3.5f, peakHeight = 13f,  bounceTime = 3.0f, speedScale = 1f,     score = 50 },
            new TierSpec { name = "L",  diameter = 2.5f, peakHeight = 11f,  bounceTime = 2.6f, speedScale = 1.125f, score = 100 },
            new TierSpec { name = "M",  diameter = 1.6f, peakHeight = 7.5f, bounceTime = 2.0f, speedScale = 1.25f,  score = 150 },
            new TierSpec { name = "S",  diameter = 0.9f, peakHeight = 4.5f, bounceTime = 1.55f, speedScale = 1.5f,  score = 200 },
        };
        public KindSpec[] kinds =
        {
            new KindSpec { kind = BubbleKind.Gloop,    color = Palette.Coral, children = 2, peakScale = 1f,   speedScale = 1f,   bounceTimeScale = 1f, largestTier = 0 },
            new KindSpec { kind = BubbleKind.Trigloop, color = Palette.Azure, children = 3, peakScale = 1f,   speedScale = 1f,   bounceTimeScale = 1f, largestTier = 0 },
            new KindSpec { kind = BubbleKind.Lead,     color = Palette.Plum,  children = 2, peakScale = 0.7f, speedScale = 1.4f, bounceTimeScale = 0.6f, largestTier = 0 },
            new KindSpec { kind = BubbleKind.Lucky,    color = Palette.Lemon,   children = 2, peakScale = 1f, speedScale = 1f, bounceTimeScale = 1f, largestTier = 0 },
            new KindSpec { kind = BubbleKind.Clinger,  color = Palette.Clinger, children = 2, peakScale = 1f, speedScale = 1f, bounceTimeScale = 1f, largestTier = 0 },
            new KindSpec { kind = BubbleKind.Sinker,   color = Palette.Sinker,  children = 2, peakScale = 1f, speedScale = 1f, bounceTimeScale = 1f, largestTier = 1 },
            new KindSpec { kind = BubbleKind.Frost,    color = Palette.Frost,   children = 2, peakScale = 1f, speedScale = 1f, bounceTimeScale = 1f, largestTier = 0 },
            new KindSpec { kind = BubbleKind.Ghost,    color = Palette.Ghost,   children = 2, peakScale = 1f, speedScale = 1f, bounceTimeScale = 1f, largestTier = 0 },
            new KindSpec { kind = BubbleKind.Scorch,   color = Palette.Scorch,  children = 2, peakScale = 1f, speedScale = 1f, bounceTimeScale = 1f, largestTier = 0 },
            new KindSpec { kind = BubbleKind.Drifter,  color = Palette.Drifter, children = 2, peakScale = 1f, speedScale = 1f, bounceTimeScale = 1f, largestTier = 1 },
        };
        [Tooltip("How high (units) children are kicked up and out when their parent pops.")]
        public float childKickHeight = 2f;
        [Tooltip("Extra kick for the middle child of a Trigloop, so the three separate.")]
        public float trigloopMiddleKick = 1.6f;
        [Tooltip("How far a round bubble or rolling balloon is drawn below its collision circle, as a fraction of its diameter (at least 1 px), so it visibly touches the floor. Picture only.")]
        public float bubbleSinkFraction = 0.05f;
        public float childStartScale = 0.7f;
        public float childGrowTime = 0.25f;

        [Header("Feel (starting values from the sheet's animation table)")]
        [Tooltip("Game freezes this long when a bubble is hit; the bubble swells meanwhile.")]
        public float popHitStop = 0.04f;
        [Tooltip("A hit bubble swells to this scale before it pops.")]
        public float popSwell = 1.15f;
        public float shakeTime = 0.15f;
        public int shakePixels = 3;
        [Tooltip("Trauma lost per real second on camera shake (shake output = trauma^2 * maxShakePixels).")]
        public float shakeDecay = 1.8f;
        [Tooltip("Maximum camera shake offset in art pixels at full trauma (1.0).")]
        public float maxShakePixels = 6f;
        [Tooltip("Trauma added by small, medium and large feedback tiers.")]
        public float smallTrauma = 0.16f;
        public float mediumTrauma = 0.42f;
        public float largeTrauma = 0.78f;
        [Tooltip("Hit-stop seconds when a boss phase breaks or the boss takes the final blow.")]
        public float bossPhaseBreakHitStop = 0.10f;
        public float bossDefeatHitStop = 0.12f;
        [Tooltip("Camera trauma added for boss feedback events.")]
        public float bossHitTrauma = 0.36f;
        public float bossClinkTrauma = 0.12f;
        public float bossPhaseTrauma = 0.75f;
        public float bossDeathTrauma = 0.95f;
        [Tooltip("Seconds the boss HP bar damage trail holds before easing down, and how fast (segments/s) it drains.")]
        public float bossBarTrailDelay = 0.18f;
        public float bossBarTrailSpeed = 1.4f;
        public float lastPopSlowMo = 0.4f;
        public float introTime = 0.9f;
        public float turnTime = 0.2f;
        [Tooltip("The turn also stretches him a little taller at its thinnest point.")]
        public float turnStretchY = 1.06f;

        [Header("Wick animation")]
        [Tooltip("Run start: stretch (x, y) that eases back to round over runStartTime.")]
        public Vector2 runStartStretch = new Vector2(0.9f, 1.1f);
        public float runStartTime = 0.06f;
        [Tooltip("Degrees he leans into the run.")]
        public float runLean = 8f;
        [Tooltip("Stop or reverse from at least this fraction of top speed to skid.")]
        public float skidMinSpeed = 0.5f;
        public float skidTime = 0.08f;
        [Tooltip("Degrees he leans back while skidding.")]
        public float skidLean = 6f;
        [Tooltip("Settle squash (x, y) at the end of a skid.")]
        public Vector2 skidSettle = new Vector2(1.05f, 0.95f);
        public Vector2 fireSquash = new Vector2(1.1f, 0.9f);
        public float fireTime = 0.07f;
        [Tooltip("Pixels the launcher kicks down when firing.")]
        public int fireKickPixels = 2;
        [Tooltip("Hurt: he shows as a cream silhouette for the freeze plus this long.")]
        public float hurtFlashTime = 0.06f;
        public float celebrateTime = 0.9f;
        [Tooltip("Units high for each celebration hop.")]
        public float celebrateHop = 0.8f;
        public float celebrateFlameScale = 1.3f;
        [Tooltip("Seconds the stage-clear banner takes to drop in.")]
        public float bannerDropTime = 0.4f;

        [Header("Sound (placeholder, generated in code)")]
        [Range(0f, 1f)] public float volume = 0.7f;
        public bool mute;

        [Header("Worlds")]
        [Tooltip("A run is this many worlds, each with stagesPerWorld stages. The last stage of a world is its boss stage.")]
        public int worlds = 6;
        public int stagesPerWorld = 6;
        public string[] worldNames = { "Rooftops", "Forest", "Desert", "Winter", "Catacombs", "Lava" };

        [Header("Run (roguelike loop)")]
        [Tooltip("Bubble budget = budgetBase + budgetPerWorld * (world - 1) + budgetPerStage * (stage in world - 1). The sheet's costs: XL 8, L 4, M 2, S 1.")]
        public float budgetBase = 8f;
        public float budgetPerWorld = 6f;
        public float budgetPerStage = 2f;
        [Tooltip("Budget cost per tier: XL, L, M, S.")]
        public float[] tierCost = { 8f, 4f, 2f, 1f };
        [Tooltip("Cost multiplier per kind, in BubbleKind order: Gloop 1, Trigloop 2, Lead 1.25, Lucky 1, Clinger 1, Sinker 1.25, Frost 1.25, Ghost 1.5, Scorch 1.5, Drifter 1.25.")]
        public float[] kindCostScale = { 1f, 2f, 1.25f, 1f, 1f, 1.25f, 1.25f, 1.5f, 1.5f, 1.25f };
        [Tooltip("Most bubbles at the start of a stage = startBubblesBase + (world + 1) / 2 (whole-number division); leftover budget is dropped.")]
        public int startBubblesBase = 3;
        [Tooltip("Trigloops can appear from this stage of the run on.")]
        public int trigloopFromStage = 3;
        [Tooltip("Leads can appear from this world on.")]
        public int leadFromWorld = 2;
        [Tooltip("Chance per stage (from stage 2) of a free Lucky bubble on top of the budget.")]
        [Range(0f, 1f)] public float luckyChance = 0.25f;
        [Tooltip("With more than one cable, the gap between shots while fire is held.")]
        public float multiShotGap = 0.15f;

        [Header("Hard worlds")]
        [Tooltip("A hard world has this share of the normal clock.")]
        public float hardTimeScale = 0.75f;
        [Tooltip("Everything scored in a hard world counts this many times.")]
        public float hardScoreScale = 2f;
        [Tooltip("Chance that a card slot is drawn from the rare upgrades.")]
        [Range(0f, 1f)] public float rareChance = 0.15f;
        [Tooltip("Cards offered after the boss of a hard world, and how many of them can be taken.")]
        public int hardRewardCards = 4;
        public int hardRewardPicks = 2;

        [Header("Doors (exit door and road choice)")]
        [Tooltip("The two road doors on a boss stage stand this far left and right of the middle (units).")]
        public float pathDoorX = 7f;
        [Tooltip("Seconds after the doors take input before Wick can go through one, so a tap meant for the upgrade pick cannot pick a door.")]
        public float pathInputDelay = 0.35f;
        [Tooltip("Seconds the screen takes to fade to the ground strip colour once Wick goes through a door.")]
        public float pathFadeTime = 0.3f;
        [Tooltip("Seconds the leaves of a door take to creak open once it has faded in. Wick cannot use the door before it is open.")]
        public float doorOpenTime = 2.4f;
        [Tooltip("Seconds a door takes to fade in from its dim fight look once the stage is clear, before it starts to open.")]
        public float doorFadeInTime = 1.2f;
        [Tooltip("Opacity of the road doors while the boss fight runs (1 = solid). They stand behind platforms, so they are dimmed.")]
        [Range(0f, 1f)] public float doorFightAlpha = 0.35f;
        [Tooltip("Brightness of the road doors while the boss fight runs (1 = unchanged).")]
        [Range(0f, 1f)] public float doorFightShade = 0.6f;
        [Tooltip("Wick must hold UP at a door to go through it (units of Input.Climb; the stick or key counts above this).")]
        [Range(0.1f, 1f)] public float doorEnterClimb = 0.5f;
        [Tooltip("Wick goes through a door when his hitbox overlaps this much of the door's middle, each side of its centre (units).")]
        public float doorEnterHalfWidth = 0.4f;

        [Header("Storm timer")]
        [Tooltip("Seconds on the clock = timeBase + timePerWorld * (world - 1) + timePerStage * (stage in world - 1). The clock runs only while playing, not in the intro.")]
        public float timeBase = 60f;
        public float timePerWorld = 8f;
        public float timePerStage = 4f;
        [Tooltip("When the clock runs out, every bubble moves this much faster.")]
        public float stormSpeed = 1.6f;
        [Tooltip("Hearts a bubble takes during the storm.")]
        public int stormDamage = 2;
        [Tooltip("The bar turns lemon and blinks for the last seconds.")]
        public float stormWarning = 10f;

        [Header("Surfaces")]
        [Tooltip("Ice: seconds to reach top speed from standing still (normal floor: Accel Time).")]
        public float iceAccelTime = 0.40f;
        [Tooltip("Ice: seconds to brake from baseline Run Speed to zero when pressing the opposite direction (higher top speeds slide proportionally longer).")]
        public float iceTurnTime = 0.35f;
        [Tooltip("Ice: seconds to slide from baseline Run Speed to a stop when letting go of movement (higher top speeds coast proportionally longer).")]
        public float iceStopTime = 0.9f;
        [Tooltip("Sand: top speed is the normal run speed times this.")]
        public float sandSpeedScale = 0.7f;
        [Tooltip("Sand: seconds to reach top speed from standing still.")]
        public float sandAccelTime = 0.12f;
        [Tooltip("Desert stages get this much more time on the storm clock, because everything takes longer.")]
        public float desertTimeScale = 1.15f;
        [Tooltip("While walking on sand, a dust puff at his feet every this many seconds.")]
        public float sandDustInterval = 0.25f;

        [Header("Spikes")]
        [Tooltip("Seconds a strip stays down, showing only the holes in the floor.")]
        public float spikeDownTime = 2.6f;
        [Tooltip("Seconds the tips poke up and wobble before the spikes rise.")]
        public float spikeWarnTime = 0.5f;
        [Tooltip("Seconds the spikes stay raised. They hurt Wick only while raised, and always for one heart.")]
        public float spikeUpTime = 1.8f;
        [Tooltip("Each later strip starts this many seconds further into the cycle than the one before it, so they do not all rise together.")]
        public float spikePhaseStep = 0.8f;
        [Tooltip("How tall a raised spike's hurt box is, in pixels, measured up from the surface it sits on.")]
        public int spikeHeightPixels = 7;

        [Header("Bosses")]
        [Tooltip("Health of the first boss. Each later world's boss has bossHpPerWorld more.")]
        public int bossBaseHp = 12;
        public int bossHpPerWorld = 4;
        [Tooltip("Seconds on the storm clock of a boss stage. A hard world still scales it. A boss can override it (the Crucible Forge has its own).")]
        public float bossTime = 240f;
        [Tooltip("Seconds on the storm clock for the six legacy bosses, until each is replaced by a new boss.")]
        public float legacyBossTime = 120f;
        [Tooltip("Seconds a boss staggers when a phase ends: nothing moves or fires and nothing hurts it.")]
        public float bossStaggerTime = 1.5f;
        [Tooltip("Freeze when a shot or harpoon clinks off boss armour or a closed core, in frames at 60 per second.")]
        public int bossClinkStopFrames = 1;
        [Tooltip("A boss sparks and sounds at most this often (seconds) when weapons clink off it, so a stream of shots is not a buzz.")]
        public float bossClinkInterval = 0.08f;
        [Tooltip("Height of the boss's centre, in units above the floor.")]
        public float bossY = 11f;
        [Tooltip("Seconds the boss shows a cream silhouette after a hit.")]
        public float bossHitFlash = 0.08f;
        [Tooltip("Hearts Wick loses when he touches the boss's body.")]
        public int bossContactDamage = 1;
        [Tooltip("Speed of aimed bullets, in units per second.")]
        public float bulletSpeed = 7f;
        [Tooltip("Radius of a bullet's hit circle, in pixels.")]
        public int bulletRadiusPixels = 3;
        [Tooltip("Every boss attack is shown by a tell (edge glow, dust column, lit lane, red shadow) at least this many seconds before it lands.")]
        public float bossTellMin = 0.5f;
        [Tooltip("A curtain with a lane shows its lit lane this many seconds before it falls (never less than bossTellMin).")]
        public float bossCurtainTell = 0.6f;
        [Tooltip("Speed of a ground wave along its surface, in units per second.")]
        public float bossWaveSpeed = 6f;
        [Tooltip("Radius of a ground wave's hit circle, in pixels (the wave is 4 px tall at its crest).")]
        public int bossWaveRadiusPixels = 2;
        [Tooltip("Speed of the bullets of a curtain, in units per second, falling.")]
        public float bossCurtainSpeed = 5f;
        [Tooltip("Gravity on an arcing shell, in units per second squared.")]
        public float bossShellGravity = 22f;
        [Tooltip("An arcing shell flies at least this many seconds, and covers about this many units per second sideways.")]
        public float bossShellMinTime = 0.7f;
        public float bossShellSpeedX = 7f;
        [Tooltip("Radius of an arcing shell's hit circle, in pixels (the sprite is a 9 px shell).")]
        public int bossShellRadiusPixels = 4;
        [Tooltip("Speed of a homing missile, in units per second. Slow enough to outrun.")]
        public float bossMissileSpeed = 4f;
        [Tooltip("Radius of a homing missile's hit circle, in pixels.")]
        public int bossMissileRadiusPixels = 3;
        [Tooltip("Half width of a sweep stream's column, in pixels.")]
        public int bossStreamHalfWidthPixels = 4;
        [Tooltip("During the storm the boss and its bullets move this much faster.")]
        public float bossStormScale = 1.4f;
        [Tooltip("Freeze when a harpoon hits the boss, in frames at 60 per second.")]
        public int bossHitStopFrames = 2;
        [Tooltip("Seconds the boss shakes and sheds debris after its last health is gone, before it bursts.")]
        public float bossDeathShake = 0.6f;
        [Tooltip("Gravity on bouncy bullets, in units per second squared.")]
        public float bouncyGravity = 22f;
        [Tooltip("Height above the floor that the top of a bouncy bullet reaches on each hop. Low enough that Wick must jump it or outrun it rather than walk under it.")]
        public float bouncyPeak = 2.6f;
        [Tooltip("Constant sideways speed of a bouncy bullet, in units per second. It heads toward the side Wick was on when it was fired.")]
        public float bouncySpeedX = 3.5f;
        [Tooltip("Radius of a bouncy bullet's hit circle, in pixels (the sprite is a 9 px disc).")]
        public int bouncyRadiusPixels = 4;
        [Tooltip("A boss does not release a balloon while this many bubbles are alive.")]
        public int bossMaxBubbles = 6;
        [Tooltip("A boss that enrages at half health multiplies its speed and every attack rate by this below half health.")]
        public float bossEnrageScale = 1.3f;
        [Tooltip("On the hard road the world's boss has this much more health (rounded up). Stands in for the old extra bubble budget.")]
        public float hardBossHpScale = 1.5f;
        [Tooltip("On the hard road the world's boss walks this much faster. Stacks with the enrage and the storm.")]
        public float hardBossSpeedScale = 1.2f;
        [Tooltip("On the hard road the world's boss fires every attack this many times as often. Stacks with the enrage.")]
        public float hardBossRateScale = 1.25f;

        [Header("Jump")]
        [Tooltip("Height of a jump from standing, in units. Platforms are 5 units up, so one jump (or a jump and a double jump) never reaches one; wall jumps can.")]
        public float jumpHeight = 1.9f;
        [Tooltip("Seconds from take-off to the top of the jump. Jump gravity is 2 x height / time squared.")]
        public float jumpTimeToApex = 0.28f;
        [Tooltip("Seconds after walking off an edge in which a jump still works.")]
        public float coyoteTime = 0.08f;
        [Tooltip("A jump pressed this many seconds before landing still jumps on landing.")]
        public float jumpBuffer = 0.1f;
        [Tooltip("How far below the floor, in units, his feet go into a gap before he loses a heart and comes back.")]
        public float gapFallDepth = 1.5f;
        [Tooltip("Hearts lost by falling into a gap in the ground. Ignores the safe time after a hit.")]
        public int gapDamage = 1;
        [Tooltip("Rig scale (x, y) at take-off, easing back to 1 x 1 at the top of the jump.")]
        public Vector2 jumpStretch = new Vector2(0.9f, 1.12f);
        [Tooltip("Rig scale (x, y) when he lands from a jump, easing back to 1 x 1.")]
        public Vector2 jumpLandSquash = new Vector2(1.15f, 0.85f);
        [Tooltip("Seconds the landing squash lasts.")]
        public float jumpLandTime = 0.08f;
        [Tooltip("Pushing into a wall while falling caps his fall speed at this, in units per second (the wall slide).")]
        public float wallSlideSpeed = 4f;
        [Tooltip("A wall counts as touched when it is this many units or less from the side of his hitbox.")]
        public float wallGrabDistance = 2f / 15f;
        [Tooltip("A wall jump pushes him away at this fraction of his run speed.")]
        public float wallJumpPush = 1f;
        [Tooltip("Seconds after a wall jump during which he keeps moving away from the wall whatever the stick says.")]
        public float wallJumpLockTime = 0.14f;
        [Tooltip("Seconds the wall pose (hand and boot on the wall) holds as he pushes off in a wall jump.")]
        public float wallKickPoseTime = 0.08f;
        [Tooltip("Height of a double jump (the Updraft upgrade) from where he presses it, in units.")]
        public float airJumpHeight = 1.9f;
        [Tooltip("Crouching (Down on the ground, no ladder below): his hitbox keeps this fraction of its height.")]
        [Range(0.3f, 1f)] public float crouchHeightScale = 0.6f;
        [Tooltip("Crouching: he shuffles at this fraction of his run speed.")]
        [Range(0f, 1f)] public float crouchSpeedScale = 0.35f;
        [Tooltip("Rig scale (x, y) while crouched. The launcher tip drops with the y scale.")]
        public Vector2 crouchSquash = new Vector2(1.12f, 0.62f);
        [Tooltip("Seconds to go down into the crouch and back up.")]
        public float crouchTime = 0.05f;
        [Tooltip("From world 2 on, the chance that a normal stage uses a layout with gaps in the ground.")]
        [Range(0f, 1f)] public float gapLayoutChance = 0.33f;
        [Tooltip("He must stand on solid ground this long before that spot counts as safe to come back to after a gap.")]
        public float gapSafeStandTime = 0.2f;
        [Tooltip("After a gap he reappears this many units further from the gap edge than his last safe spot.")]
        public float gapRespawnInset = 0.5f;

        [Header("Rolling balloons")]
        [Tooltip("Diameter in units of a big and a small rolling balloon (18 px and 12 px). A jump (Jump Height) must clear the big one.")]
        public float[] rollerDiameters = { 1.2f, 0.8f };
        [Tooltip("Rolling speed in units per second: big, small.")]
        public float[] rollerSpeeds = { 3.5f, 4.5f };
        [Tooltip("Score for popping a rolling balloon: big, small.")]
        public int[] rollerScores = { 150, 200 };
        [Tooltip("Bubble budget a big rolling balloon costs. It is taken from the stage budget before bubbles are picked.")]
        public float rollerCost = 3f;
        [Tooltip("Rolling balloons can appear on normal stages from this world on (never on boss stages).")]
        public int rollerFromWorld = 2;
        [Tooltip("Most big rolling balloons a stage starts with.")]
        public int rollerMaxPerStage = 2;
        [Tooltip("Chance per stage, from Roller From World on, that the stage gets rolling balloons.")]
        [Range(0f, 1f)] public float rollerChance = 0.5f;
        [Tooltip("From this world on a stage with rolling balloons gets two instead of one (still capped by Roller Max Per Stage).")]
        public int rollerTwoFromWorld = 4;
        [Tooltip("Colour of rolling balloons, used for their pop effect.")]
        public Color rollerColor = Palette.Pearl;

        [Header("Steel and ceramic")]
        [Tooltip("Steel rolling balls (indestructible, not needed to clear the stage) can appear on normal stages from this world on.")]
        public int steelFromWorld = 3;
        [Tooltip("Chance per stage, from Steel From World on, that the stage gets steel rolling balls. They cost no budget.")]
        [Range(0f, 1f)] public float steelChance = 0.35f;
        [Tooltip("Most steel rolling balls a stage starts with.")]
        public int steelMaxPerStage = 1;
        [Tooltip("Ceramic bubbles and ceramic rolling balls can appear on normal stages from this world on.")]
        public int ceramicFromWorld = 3;
        [Tooltip("Chance that a generated bubble is ceramic (only tiers up to Ceramic Max Tier).")]
        [Range(0f, 1f)] public float ceramicChance = 0.2f;
        [Tooltip("Largest tier that can be ceramic: 0 XL, 1 L, 2 M, 3 S.")]
        public int ceramicMaxTier = 2;
        [Tooltip("Chance that a generated big rolling ball is ceramic.")]
        [Range(0f, 1f)] public float ceramicRollerChance = 0.3f;
        [Tooltip("Harpoon hits a ceramic bubble or rolling ball takes before it breaks. The pieces it leaves are ordinary.")]
        public int ceramicHits = 2;
        [Tooltip("A ceramic bubble or rolling ball costs this many times the budget of an ordinary one.")]
        public float ceramicCostScale = 1.5f;

        [Header("Frost bubble")]
        [Tooltip("Seconds a floor tile a Frost bubble landed on stays ice before it goes back to what it was.")]
        public float frostIceTime = 4f;
        [Tooltip("For this many seconds at the start of a stage a Frost bubble cannot freeze the ground next to where Wick starts.")]
        public float frostSafeTime = 2f;
        [Tooltip("How many ground columns each side of Wick's start are kept safe at first.")]
        public int frostSafeHalfWidth = 2;

        [Header("Boss arenas")]
        [Tooltip("Seconds a balloon pipe flashes before its Gloop comes out.")]
        public float pipeFlashTime = 0.5f;
        [Tooltip("Distance from the middle to the top-left and top-right pipes, in units.")]
        public float pipeOffsetX = 10f;
        [Tooltip("Units under the storey's ceiling where a pipe's Gloop appears.")]
        public float pipeDropY = 1.8f;
        [Tooltip("Height in units Wick is thrown up when a rising hazard (lava) touches him.")]
        public float hazardThrowHeight = 6f;
        [Tooltip("Seconds a temporary tile blinks (crumbles) before it is gone.")]
        public float tempTileWarn = 0.6f;

        [Header("Boss: Sootjack")]
        [Tooltip("Units per second Sootjack walks on its stilts in phase 1, before the hard road and the storm.")]
        public float sootWalkSpeed = 2.6f;
        [Tooltip("Furthest its centre goes from the middle while it walks (the stilts stay clear of the chimney stacks).")]
        public float sootWalkLimit = 7f;
        [Tooltip("Seconds it walks between one stop and the next.")]
        public float sootWalkTime = 2f;
        [Tooltip("Dust column on the floor this long before each stomp (never under bossTellMin).")]
        public float sootStompTell = 0.6f;
        [Tooltip("Its pipe glows this long before each cough.")]
        public float sootCoughTell = 0.6f;
        [Tooltip("Soot bullets in one cough, and the degrees between them.")]
        public int sootCoughBullets = 3;
        public float sootCoughSpread = 24f;
        [Tooltip("Coughs before it tires and its shutter slides back from the grate (phase 1). The hard road needs one fewer.")]
        public int sootCoughsToOpen = 4;
        public int sootCoughsToOpenHard = 3;
        [Tooltip("Seconds it stands panting with the grate open once it has tired (phase 1).")]
        public float sootGrateGlow = 2.5f;
        [Tooltip("Seconds the shutter takes to slide back before the grate opens: it sags and pants first.")]
        public float sootTiredTime = 0.7f;
        [Tooltip("Hits the grate takes in one opening before the shutter slams shut again, so holding fire cannot finish it in one go.")]
        public int sootHitsPerOpening = 3;
        [Tooltip("Seconds between puffs of smoke from its pipe, for life.")]
        public float sootSmokeEvery = 0.7f;
        [Tooltip("On the hard road a stomp sends a second pair of waves this many seconds after the first.")]
        public float sootStompEcho = 0.5f;
        [Tooltip("Seconds a hop between perches takes, and how high above the straight line it arcs (phase 2).")]
        public float sootHopTime = 0.9f;
        public float sootHopPeak = 3f;
        [Tooltip("Red shadow on the perch it will land on, this long before each hop.")]
        public float sootHopTell = 0.6f;
        [Tooltip("Seconds after landing before the lane is lit for the curtain.")]
        public float sootPerchSettle = 0.4f;
        [Tooltip("Seconds the grate faces down and is open once the curtain has fallen, and the pause after it closes before the next hop.")]
        public float sootPerchOpen = 3f;
        public float sootPerchRest = 0.6f;
        [Tooltip("Width in columns of the clear lane in the curtain, centred under its grate.")]
        public int sootLaneCols = 5;
        [Tooltip("Speed of its curtain's bullets (slower than other bosses' curtains), and a gap left in every this many columns besides the lane.")]
        public float sootCurtainSpeed = 3.2f;
        public int sootCurtainGapEvery = 3;
        [Tooltip("Perches it needs before it tires and opens the grate (phase 2); the others are curtain only.")]
        public int sootPerchesToTire = 2;
        [Tooltip("Seconds a chimney's top tile blinks and crumbles after Sootjack jumps off it (the last tempTileWarn of it blinks).")]
        public float sootChimneyCrumble = 1f;
        [Tooltip("Tier of the Gloop its pipe at the top middle drops each perch (0 XL to 3 S).")]
        public int sootPipeTier = 2;
        [Tooltip("The pot that will have it burst out puffs this long before it does; on the hard road the fake puffs a little shorter.")]
        public float sootPotPuff = 1.2f;
        public float sootFakePuff = 0.9f;
        [Tooltip("Seconds it hangs over its pot with the grate open, and how high its feet are off the floor.")]
        public float sootHover = 2.2f;
        public float sootHoverFeet = 1.5f;
        [Tooltip("Slots in the ring it fires bursting out of a pot, and how many of them are the gap (centred straight down).")]
        public int sootRingSlots = 24;
        public int sootRingGap = 3;
        [Tooltip("Seconds it is out of sight between pops and charges.")]
        public float sootUnderground = 0.8f;
        [Tooltip("Edge glow this long before a charge; speed and height of the low charging body (Wick needs a double jump, or a chimney).")]
        public float sootChargeTell = 0.8f;
        public float sootChargeSpeed = 11f;
        public float sootChargeHeight = 2f;

        [Header("Boss: Whiteout")]
        [Tooltip("Rows from the floor up that its hull sweeps clear: every tile below this row count is crushed when it passes (ledges above it are safe).")]
        public int whiteoutCrushRows = 7;
        [Tooltip("Phase 1: speed of a charge across the floor (units per second) and the edge glow before it; seconds it waits out of sight between charges (none on the hard road, which charges again at once from the other side).")]
        public float whiteoutChargeSpeed = 8f;
        public float whiteoutChargeTell = 0.8f;
        public float whiteoutChargePause = 1f;
        [Tooltip("Once per crossing it brakes for this many seconds with the reactor this far from the middle (units), right under a window of the gallery.")]
        public float whiteoutHaltTime = 2.2f;
        public float whiteoutHaltReactorX = 3f;
        [Tooltip("Frost shells in pairs: seconds between pairs while it is on screen, the red shadow before each, and how far apart (units) the pair lands either side of Wick.")]
        public float whiteoutShellEvery = 1.8f;
        public float whiteoutShellTell = 0.7f;
        public float whiteoutShellSpread = 1.7f;
        [Tooltip("Seconds an ice block made by a frost shell or the freeze beam lasts before it melts.")]
        public float whiteoutIceLife = 10f;
        [Tooltip("Phase 2: where its centre anchors, backed into the right wall (units from the middle), and the speed it backs in.")]
        public float whiteoutAnchorX = 8.1f;
        public float whiteoutDriveSpeed = 12f;
        [Tooltip("Freeze beam: edge shadow before it, how long it sweeps, the rest after it, its thickness, how fast it follows Wick's height (units per second) and the lowest and highest it goes.")]
        public float whiteoutBeamTell = 0.8f;
        public float whiteoutBeamTime = 2.6f;
        public float whiteoutBeamRest = 1.6f;
        public float whiteoutBeamHeight = 0.9f;
        public float whiteoutBeamTrack = 3f;
        public float whiteoutBeamYMin = 0.7f;
        public float whiteoutBeamYMax = 5.5f;
        [Tooltip("Seconds the beam must rest on a coolant pod before it freezes and cracks.")]
        public float whiteoutPodFreeze = 1f;
        [Tooltip("Seconds the reactor stays open once all three pods are cracked, and the hits it takes before it shuts early.")]
        public float whiteoutOverheat = 6f;
        public int whiteoutHitsPerOverheat = 4;
        [Tooltip("Homing ice missiles per salvo (calm road, hard road), edge glow before it, seconds between missiles, turn rate (degrees per second) and life (seconds).")]
        public int whiteoutMissiles = 2;
        public int whiteoutMissilesHard = 3;
        public float whiteoutMissileTell = 0.6f;
        public float whiteoutMissileGap = 0.4f;
        public float whiteoutMissileTurn = 40f;
        public float whiteoutMissileLife = 4f;
        [Tooltip("Phase 3: first run speed, how much faster each pass (units per second), and the top speed.")]
        public float whiteoutDriveStart = 6f;
        public float whiteoutDriveStep = 1f;
        public float whiteoutDriveMax = 13f;
        [Tooltip("Exhaust blast at the end of each run: its dust column before it, how long the column of heat stands, and the rest before it turns.")]
        public float whiteoutVentTell = 0.7f;
        public float whiteoutVentTime = 0.8f;
        public float whiteoutVentRest = 0.5f;
        [Tooltip("Turret spiral: seconds between volleys, arms, how many degrees it turns each volley and the bullet speed.")]
        public float whiteoutSpiralEvery = 0.5f;
        public int whiteoutSpiralArms = 3;
        public float whiteoutSpiralTurn = 37f;
        public float whiteoutSpiralSpeed = 3.5f;

        [Header("Boss: Sandglass")]
        [Tooltip("Phase 1 beat 3: cutting both platform chains within this many seconds flips the Sandglass; one chain alone is tied up again when the time runs out.")]
        public float glassChainWindow = 7f;
        [Tooltip("The same window on the hard road.")]
        public float glassChainWindowHard = 5f;
        [Tooltip("Seconds the Sandglass lies stunned with its neck valve open after a flip, and the seconds a flip adds to the storm clock.")]
        public float glassFlipStun = 5f;
        public float glassFlipBonus = 20f;
        [Tooltip("Phase 1: seconds between one more row of the dune (it grows at most glassDuneRows rows high), and how long it takes to pour back in when the glass flips.")]
        public float glassDuneGrowTime = 5f;
        public int glassDuneRows = 2;
        public float glassDuneDrain = 0.9f;
        [Tooltip("Phase 1: pendulum tilt (degrees) and horizontal swing (units) when one counterweight chain is cut.")]
        public float glassSwingAngle = 28f;
        public float glassSwingShift = 2.2f;
        [Tooltip("Its spiral: edge glow this long, then glassVolleyWaves rings of arms (4, 6 on the hard road) turned glassVolleyStep degrees apart, glassVolleyGap seconds apart; then a rest.")]
        public float glassVolleyTell = 0.6f;
        public int glassVolleyWaves = 3;
        public float glassVolleyGap = 0.28f;
        public float glassVolleyStep = 17f;
        public float glassVolleyRest = 0.9f;
        public int glassSpiralArms = 4;
        public int glassSpiralArmsHard = 6;
        public float glassSpiralSpeed = 3.2f;
        [Tooltip("Phase 2: seconds for one full turn (excluding flat pauses), seconds it ratchets & locks flat with shutters open, and the valve window.")]
        public float glassSpinPeriod = 9f;
        public float glassFlatPause = 2.6f;
        public float glassFlatPauseHard = 2.0f;
        public float glassFlatWindow = 30f;
        [Tooltip("Phase 2: how far it drifts from the middle, how long a drift takes there and back, its middle height and its bob.")]
        public float glassDriftX = 8f;
        public float glassDriftPeriod = 9f;
        public float glassDriftY = 9.2f;
        public float glassDriftBob = 0.6f;
        [Tooltip("Phase 2: every quarter turn it telegraphs and drops a sand block this many tiles wide that sticks and crumbles after this many seconds.")]
        public int glassBlockWidth = 2;
        public float glassBlockLife = 5f;
        public float glassBlockTell = 0.55f;
        [Tooltip("Phase 3: the scarab's speed along the floor and walls, along the ceiling, its rest and the glow before each move.")]
        public float glassScarabSpeed = 9f;
        public float glassScarabCeilingSpeed = 6.5f;
        public float glassScarabRest = 0.75f;
        public float glassScarabTell = 0.6f;
        [Tooltip("Phase 3: diagonal pounce and wall-to-wall dash speed, telegraph lead, recovery pause, and erratic floor hop height and tell.")]
        public float glassPounceSpeed = 14.5f;
        public float glassPounceTell = 0.6f;
        public float glassPounceRecover = 0.55f;
        public float glassHopHeight = 2.6f;
        public float glassHopTell = 0.5f;
        [Tooltip("Phase 3: a glass shard drops this often while it is on the ceiling, this fast; a platform it runs over cracks and is gone after glassCrack seconds.")]
        public float glassShardEvery = 0.5f;
        public float glassShardSpeed = 4.5f;
        public float glassCrack = 1.2f;
        [Tooltip("Phase 3: pause before reversing direction on a feint, and how far it darts back.")]
        public float glassTurnBackPause = 0.55f;
        public float glassTurnBackDist = 6.5f;

        [Header("Boss: Burrowmaw")]
        [Tooltip("Dust column on the floor this long before it breaches (never under bossTellMin). A fake column on the hard road shows a little shorter.")]
        public float burrowBreachTell = 1f;
        public float burrowFakeTell = 0.8f;
        [Tooltip("Phase 1: seconds one leap takes, and how high above the floor it peaks (units).")]
        public float burrowArcTime = 1.5f;
        public float burrowArcPeak = 6.5f;
        [Tooltip("Phase 1: how far along the floor one leap carries it (units).")]
        public float burrowArcSpan = 11f;
        [Tooltip("Pebbles in the fan sprayed from the top of the arc, and its spread in degrees.")]
        public int burrowPebbles = 5;
        public float burrowPebbleSpread = 44f;
        [Tooltip("Seconds the sap sac stays out of the hole after a dive, with the core open.")]
        public float burrowSacTime = 2f;
        [Tooltip("Hits an open core takes before it shuts for this opening.")]
        public int burrowHitsPerOpening = 3;
        [Tooltip("Seconds it waits underground between leaps and lunges.")]
        public float burrowUnder = 0.8f;
        [Tooltip("Phase 2: units per second it climbs a trunk and crawls the branches, before the hard road and the storm.")]
        public float burrowClimbSpeed = 6f;
        public float burrowCrawlSpeed = 4.2f;
        [Tooltip("Red shadow along the branch row this long before it starts to crawl.")]
        public float burrowCrawlTell = 0.9f;
        [Tooltip("Seconds between seed pods while it crawls; a pod bursts into a ring with a gap where it lands.")]
        public float burrowPodEvery = 2.6f;
        public float burrowPodTell = 0.7f;
        public int burrowPodRingSlots = 16;
        public int burrowPodRingGap = 3;
        [Tooltip("Thorn nuts on the canopy: units per second a loose one falls, seconds the head stays open when one lands on it, seconds until a spent nut grows back.")]
        public float burrowNutFall = 9f;
        public float burrowHeadOpen = 4f;
        public float burrowNutRegrow = 9f;
        [Tooltip("Phase 3: seconds the floor shakes before it caves in, seconds a lunge takes pit to pit, how high its centre peaks (over the low branches, so a harpoon from a branch reaches it), how far along it carries, and the dust column lead.")]
        public float burrowCollapseTell = 1.5f;
        public float burrowLungeTime = 2f;
        public float burrowLungePeak = 10f;
        public float burrowLungeSpan = 12f;
        public float burrowLungeTell = 1f;

        [Header("Clinger")]
        [Tooltip("A stuck Clinger starts to wobble when Wick crosses the lane straight out from the surface it holds, this close to its centre line (units). Under a ceiling, Wick's centre x; on a floor, Wick's centre x; on a wall, the gap between its centre and Wick's box vertically.")]
        public float clingerTriggerX = 1.5f;
        [Tooltip("How long a Clinger wobbles before it lets go (seconds).")]
        public float clingerWobbleTime = 0.4f;
        [Tooltip("After letting go, a Clinger ignores surfaces for this long so it leaves the one it held (seconds).")]
        public float clingerRestickDelay = 0.2f;
        [Tooltip("A Clinger lets go by itself after it has held a surface this long, even if Wick never crossed its lane (seconds). Keeps a big one on the floor from blocking Wick for good.")]
        public float clingerMaxStickTime = 4f;
        [Tooltip("When a Clinger lets go it moves sideways this many times faster than a Gloop, until it sticks again.")]
        public float clingerLetGoSpeedScale = 1.75f;
        [Tooltip("A Clinger letting go of a ceiling starts falling at this speed instead of from rest (units per second).")]
        public float clingerDropSpeed = 4f;
        [Tooltip("A Clinger only sticks under a platform when its bottom stays at least this high above the floor below, so Wick can walk under it.")]
        public float clingerMinClearance = 2f;

        [Header("Sinker")]
        [Tooltip("On sand, each landing keeps this share of the last bounce's height.")]
        [Range(0.1f, 1f)] public float sinkerKeepSand = 0.75f;
        [Tooltip("On any other surface, each landing keeps this share of the last bounce's height.")]
        [Range(0.1f, 1f)] public float sinkerKeep = 0.9f;
        [Tooltip("When the next bounce would rise less than this many units, the Sinker stops bouncing and rolls.")]
        public float sinkerRollBelow = 0.3f;

        [Header("Ghost")]
        [Tooltip("Seconds a Ghost stays solid before it fades.")]
        public float ghostSolidTime = 2.5f;
        [Tooltip("Seconds a Ghost stays faded: the harpoon passes through it and it cannot hurt Wick.")]
        public float ghostFadedTime = 1.5f;
        [Tooltip("Seconds at the end of the fade in which the Ghost flickers as a warning that it is about to turn solid.")]
        public float ghostFlickerTime = 0.3f;

        [Header("Scorch")]
        [Tooltip("Seconds a flame burns where a Scorch landed.")]
        public float flameLife = 1.5f;
        [Tooltip("Most flames burning at once. A new one puts the oldest out.")]
        public int flameMax = 6;
        [Tooltip("Height of a flame's hurt box above the surface, in units.")]
        public float flameHurtHeight = 0.5f;
        [Tooltip("The hurt box is a tile wide minus this on each side, in units.")]
        public float flameHurtInset = 0.15f;

        [Header("Drifter")]
        [Tooltip("Constant flight speed of a Drifter along its diagonal, in units per second.")]
        public float drifterSpeed = 5f;
        [Tooltip("A Drifter placed in a stage may not pass closer than this (plus its radius) to Wick's start in its first Drifter Safe Time.")]
        public float drifterSafeDistance = 3f;
        [Tooltip("Seconds of straight flight checked for the Drifter fair-start rule.")]
        public float drifterSafeTime = 1f;

        [Header("Pogo (triangle that bounces in place)")]
        [Tooltip("Plain Pogos (Gloop, Trigloop, Lead) can appear from this stage of the run on.")]
        public int pogoFromStage = 3;
        [Tooltip("Chance that an eligible Gloop, Trigloop or Lead is a Pogo.")]
        [Range(0f, 1f)] public float pogoChance = 0.2f;
        [Tooltip("Chance that an eligible Clinger, Sinker, Frost, Ghost, Scorch or Drifter is a Pogo. Never on an Introduction stage or the Drifter's first visit.")]
        [Range(0f, 1f)] public float pogoSpecialChance = 0.25f;
        [Tooltip("No two Pogos start closer than this sideways (units).")]
        public float pogoMinSpacing = 2f;
        [Tooltip("When a Pogo pops, each child hops sideways about this many of its own widths, then bounces in place.")]
        public float pogoHopWidths = 1.5f;
        [Tooltip("Shapes painted between pointing up (on the floor) and pointing down (at the top of the bounce).")]
        public int pogoFrames = 9;
        [Tooltip("A Sinker Pogo that has run out of bounce rests this long before it springs back up (seconds).")]
        public float pogoSinkerRest = 1.2f;
        [Tooltip("The last part of that rest is a wobble, as a warning (seconds).")]
        public float pogoSinkerWobble = 0.4f;
        [Tooltip("A steel Pogo (unbreakable, not needed to clear) can appear from this world on.")]
        public int pogoSteelFromWorld = 3;
        [Tooltip("Chance per normal stage, from Pogo Steel From World on, of one steel Pogo. It costs no budget.")]
        [Range(0f, 1f)] public float pogoSteelChance = 0.25f;
        [Tooltip("Size of a steel Pogo: 0 XL, 1 L, 2 M, 3 S.")]
        public int pogoSteelTier = 2;

        [Header("Reinforcements")]
        [Tooltip("A wave is called when this many enemies or fewer are left on screen.")]
        public int waveEnemiesLeft = 2;
        [Tooltip("Seconds after the previous group arrived before the next wave is called anyway.")]
        public float waveMaxWait = 20f;
        [Tooltip("Seconds a warning marker blinks at the ceiling before its bubble drops in.")]
        public float waveWarningTime = 1.2f;
        [Tooltip("A marker never appears closer than this many units, sideways, to Wick.")]
        public float waveSafeDistance = 4f;

        [Header("Balance")]
        [Tooltip("Every bubble budget is multiplied by this, because jumping makes dodging easier.")]
        public float jumpBudgetBonus = 1.1f;

        /// <summary>Gravity during a jump, from jumpHeight and jumpTimeToApex.</summary>
        public float JumpGravity => 2f * jumpHeight / Mathf.Max(0.001f, jumpTimeToApex * jumpTimeToApex);
        /// <summary>Upward speed at take-off.</summary>
        public float JumpSpeed => JumpGravity * jumpTimeToApex;
        /// <summary>Take-off speed of a double jump, from airJumpHeight under jump gravity.</summary>
        public float AirJumpSpeed => Mathf.Sqrt(2f * JumpGravity * Mathf.Max(0f, airJumpHeight));

        public int RunLength => worlds * stagesPerWorld;
        public float HalfWidth => arenaWidth * 0.5f;
        public float Pixel => 1f / pixelsPerUnit;
        /// <summary>Furthest Wick's feet go from the middle: his drawn body (11.5 px each side) stays inside the walls.</summary>
        public float WickWallX => HalfWidth - WickBodyHalfPixels * Pixel;
        public const float WickBodyHalfPixels = 11.5f;

        /// <summary>Sideways speed of a bubble of this kind and tier: the base speed times the tier's and the kind's scale.</summary>
        public float BubbleSpeedX(BubbleKind kind, int tier)
        {
            float tierScale = tier >= 0 && tier < tiers.Length && tiers[tier].speedScale > 0f ? tiers[tier].speedScale : 1f;
            return bubbleSpeedX * tierScale * Kind(kind).speedScale;
        }

        public KindSpec Kind(BubbleKind k)
        {
            foreach (var s in kinds) if (s.kind == k) return s;
            return kinds[0];
        }

        /// <summary>Gravity for a bubble so it always peaks at its tier's height.</summary>
        public float Gravity(BubbleKind kind, int tier)
        {
            var t = tiers[tier];
            var k = Kind(kind);
            float rise = Mathf.Max(0.1f, t.peakHeight * k.peakScale - t.diameter);
            float period = Mathf.Max(0.1f, t.bounceTime * k.bounceTimeScale);
            return 8f * rise / (period * period);
        }

        /// <summary>Upward speed when leaving the floor, so the top of the bubble reaches peakHeight.</summary>
        public float BounceSpeed(BubbleKind kind, int tier)
        {
            var t = tiers[tier];
            var k = Kind(kind);
            float rise = Mathf.Max(0.1f, t.peakHeight * k.peakScale - t.diameter);
            return Mathf.Sqrt(2f * Gravity(kind, tier) * rise);
        }

        static Tuning instance;
        public static Tuning I
        {
            get
            {
                if (instance == null)
                {
                    instance = Resources.Load<Tuning>("Tuning");
                    if (instance == null)
                    {
                        instance = CreateInstance<Tuning>();
                        instance.name = "Tuning (defaults)";
                    }
                }
                return instance;
            }
        }
    }

    /// <summary>The surface a placed Clinger starts stuck to.</summary>
    public enum ClingerMount { Ceiling = 0, Floor = 1, LeftWall = 2, RightWall = 3 }

    public enum BubbleKind { Gloop, Trigloop, Lead, Lucky, Clinger, Sinker, Frost, Ghost, Scorch, Drifter }

    [Serializable]
    public struct TierSpec
    {
        public string name;
        public float diameter;
        public float peakHeight;
        [Tooltip("Seconds from leaving the floor to landing again. Sets this tier's gravity.")]
        public float bounceTime;
        [Tooltip("Multiplies Bubble Speed X for this tier. Smaller tiers run faster.")]
        public float speedScale;
        public int score;
    }

    [Serializable]
    public struct KindSpec
    {
        public BubbleKind kind;
        public Color color;
        public int children;
        public float peakScale;
        public float speedScale;
        public float bounceTimeScale;
        [Tooltip("Largest tier this kind comes in: 0 XL, 1 L.")]
        public int largestTier;
    }

    [Serializable]
    public struct SpawnSpec
    {
        public BubbleKind kind;
        [Range(0, 3)] public int tier;
        public Vector2 position;
        [Tooltip("-1 left, +1 right")] public int direction;
        [Tooltip("Takes Tuning.ceramicHits hits to break.")] public bool ceramic;
        [Tooltip("A triangle that bounces in place and never moves sideways.")] public bool pogo;
        [Tooltip("A steel Pogo: unbreakable and not needed to clear the stage. Only with pogo.")] public bool steel;
        [Tooltip("Clinger only: the surface it starts stuck to. Ceiling is the first surface above its position.")] public ClingerMount mount;
        [Tooltip("Clinger only: it ignores clingerMaxStickTime on its first surface and waits for Wick, its tile breaking or the storm.")] public bool patient;
    }
}
