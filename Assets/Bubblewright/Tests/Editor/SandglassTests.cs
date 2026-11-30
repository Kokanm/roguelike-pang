using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Bubblewright.Tests
{
    /// <summary>
    /// The Sandglass, the World 3 boss:
    /// - Phase 1 (Pour): cutting one chain swings the hourglass like a pendulum toward the intact chain; cutting both
    ///   within 3 s (1.5 s hard) flips it, opens the valve, drains the dune and adds 20 s to the storm clock; one chain
    ///   alone ties back up; spirals are telegraphed with 4 arms (6 on hard).
    /// - Phase 2 (Spin): ratchets between upright and flat, locking flat with brass shutters open and visibly dropping
    ///   telegraphed sand blocks every quarter turn that crumble after 5 s.
    /// - Phase 3 (Scarab): shatters into an articulated scarab that moves unpredictably in multiple directions (skitters,
    ///   feints, floor hops, diagonal pounces, wall dashes), is vulnerable on BOTH the floor and the ceiling, drops glass
    ///   shards from the ceiling and cracks platforms it touches.
    /// </summary>
    public class SandglassTests
    {
        const float Dt = 1f / 60f;

        GameObject root;
        StageMap previousMap;
        StageMap map;
        FakeStage stage;

        sealed class FakeStage : IBossStage
        {
            public StageMap Map { get; set; }
            public ArenaEvents Arena { get; set; }
            public Rect WickBox { get; set; } = new Rect(-9.5f, 0f, 1f, 1.47f);
            public int BubblesAlive { get; set; }
            public readonly Tells Tells = new Tells(null);
            public readonly List<Launch> Fired = new List<Launch>();
            public float TimeAdded;
            public int Impacts;

            public void Fire(Launch[] launches) => Fired.AddRange(launches);

            public float Telegraph(TellKind kind, Rect area, float lead, Action attack) => Tells.Add(kind, area, lead, attack);

            public void Impact(Vector2 at, float strength) => Impacts++;

            public void Puff(Vector2 at) { }

            public void AddTime(float seconds) => TimeAdded += seconds;
        }

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("SandglassTests");
            previousMap = Game.Map;
            map = StageSpec.ById(Sandglass.ArenaName).Build(false).map;
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);
            stage = new FakeStage { Map = map, Arena = new ArenaEvents(map) };
            UnityEngine.Random.InitState(7);
        }

        [TearDown]
        public void TearDown()
        {
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, previousMap);
            UnityEngine.Object.DestroyImmediate(root);
        }

        Boss Make(bool hard = false)
        {
            var boss = Boss.Create(root.transform, new Sandglass(), Themes.ForWorld(3), hard);
            boss.Stage = stage;
            boss.OnPhaseBreak = _ => stage.Tells.Clear();
            for (int i = 0; i < 600 && !boss.Entered; i++) boss.Tick(Dt, Vector2.zero, false);
            Assert.IsTrue(boss.Entered);
            return boss;
        }

        Vector2 Wick => stage.WickBox.center;

        /// <summary>Runs the fight for up to seconds, stopping as soon as until says so. Returns whether it did.</summary>
        bool Run(Boss boss, float seconds, Func<bool> until = null)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                boss.Tick(Dt, Wick, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
                if (until != null && until()) return true;
            }
            return false;
        }

        void ToPhase(Boss boss, int phase)
        {
            while (boss.PhaseIndex < phase)
            {
                int now = boss.PhaseIndex;
                boss.Damage(boss.PhaseHp);
                Assert.IsTrue(Run(boss, 10f, () => boss.PhaseIndex > now && !boss.Staggering), "the next phase should start after the stagger");
            }
        }

        static void Cut(Boss boss, string chain)
        {
            var part = boss.Part(chain);
            Assert.IsNotNull(part, chain + " should be there to cut");
            Assert.AreEqual(HitResult.Damage, BossFight.HitPart(boss, part, 1, part.World(boss).center));
        }

        static bool Flipped(Boss boss) => ((Sandglass.Pour)boss.Phase).Flipped;

        // ------------------------------------------------------------------ the def & rig

        [Test]
        public void TheSandglassIsTheWorldThreeBossWithThreePhasesAndAnAnimatedRig()
        {
            var def = BossDef.ForWorld(3);
            Assert.IsInstanceOf<Sandglass>(def);
            Assert.AreEqual(Sandglass.ArenaName, def.ArenaId);
            CollectionAssert.AreEqual(new[] { 3, 8, 10 }, def.CreatePhases(false).Select(p => p.hp).ToArray());
            Assert.AreEqual(Mathf.CeilToInt(3 * Tuning.I.hardBossHpScale), def.CreatePhases(true)[0].hp);
            Assert.AreEqual(240f, def.Clock, 1e-4f);

            var boss = Make();
            Assert.IsInstanceOf<SandglassRig>(boss.Visual);
            Assert.IsTrue(boss.VisualReplacesBody);
        }

        [Test]
        public void TheHallValidatesAndIsAuthoredLeftToRight()
        {
            var spec = StageSpec.ById(Sandglass.ArenaName);
            Assert.IsNotNull(spec);
            Assert.IsTrue(spec.IsBossArena);
            Assert.AreEqual(3, spec.World);
            Assert.AreEqual(1, spec.Storeys);
            Assert.IsFalse(spec.CanMirror);
            CollectionAssert.IsEmpty(StageValidator.Validate(spec, false), "the validator finds nothing wrong");
        }

        [Test]
        public void TheSpoutIsOpenSoTheHarpoonReachesTheValveButNotTheLowerBulb()
        {
            var boss = Make();
            var column = new Rect(-0.1f, 0f, 0.2f, 14f);
            var touched = boss.Parts.Where(p => p.World(boss).Overlaps(column)).Select(p => p.Name).ToList();
            CollectionAssert.Contains(touched, "valve");
            CollectionAssert.DoesNotContain(touched, "lower left");
            CollectionAssert.DoesNotContain(touched, "lower right");
            var side = new Rect(1.3f, 0f, 0.2f, 14f);
            var sideTouched = boss.Parts.Where(p => p.World(boss).Overlaps(side)).Select(p => p.Name).ToList();
            CollectionAssert.Contains(sideTouched, "lower right", "off the spout the harpoon meets the glass");
            CollectionAssert.DoesNotContain(sideTouched, "valve");
            Assert.IsFalse(boss.Part("lower right").Vulnerable, "and the glass is armour");
        }

        // ------------------------------------------------------------------ phase 1: pour

        static void HitValve(Boss boss)
        {
            var valve = boss.Part("valve");
            Assert.IsTrue(valve.Open, "valve should be open");
            Assert.AreEqual(HitResult.Damage, BossFight.HitPart(boss, valve, 1, valve.World(boss).center));
        }

        void AdvanceToBeat2(Boss boss)
        {
            // Beat 0: cut left chain, hit valve once (1/3 HP)
            Cut(boss, "chain left");
            Run(boss, 0.1f);
            HitValve(boss);
            Run(boss, 0.1f);
            // Beat 1: cut right chain, hit valve once (2/3 HP)
            Cut(boss, "chain right");
            Run(boss, 0.1f);
            HitValve(boss);
            Run(boss, 0.1f);
            Assert.AreEqual(2, ((Sandglass.Pour)boss.Phase).Step);
        }

        [Test]
        public void OnlyTheOuterPlatformEndsOfTheChainsAreHittable()
        {
            var boss = Make();
            var innerLeft = new Rect(-6f, 0f, 0.2f, 14f);
            var outerLeft = new Rect(-12f, 6f, 0.2f, 8f);
            Assert.IsFalse(boss.Part("chain left").World(boss).Overlaps(innerLeft), "inner chain run is not cuttable from the floor");
            Assert.IsTrue(boss.Part("chain left").World(boss).Overlaps(outerLeft), "outer shackle over the platform is cuttable");
            var innerRight = new Rect(6f, 0f, 0.2f, 14f);
            var outerRight = new Rect(12f, 6f, 0.2f, 8f);
            Assert.IsFalse(boss.Part("chain right").World(boss).Overlaps(innerRight));
            Assert.IsTrue(boss.Part("chain right").World(boss).Overlaps(outerRight));
        }

        [Test]
        public void Phase1RunsThreeEscalatingBeatsFirstChainSecondChainThenBoth()
        {
            var boss = Make();
            var pour = (Sandglass.Pour)boss.Phase;
            var valve = boss.Part("valve");
            Assert.IsFalse(valve.Open);
            Assert.AreEqual(HitResult.Clink, BossFight.HitPart(boss, valve, 1, valve.World(boss).center));
            Assert.AreEqual(0, pour.Step);

            // Beat 0: cut left chain -> opens valve -> 1 hit takes 1/3 HP and locks left chain
            Cut(boss, "chain left");
            Run(boss, 0.1f);
            Assert.IsTrue(pour.Flipped);
            HitValve(boss);
            Run(boss, 0.1f);
            Assert.AreEqual(1, pour.Step);
            Assert.AreEqual(2, boss.PhaseHp, "1/3 of Phase 1 HP gone");
            Assert.IsFalse(boss.Part("chain left").Open, "first chain is locked on beat 1");
            Assert.IsTrue(boss.Part("chain right").Open, "opposite chain is open on beat 1");

            // Beat 1: cut right chain -> opens valve -> 1 hit takes 2/3 HP and unlocks both chains
            Cut(boss, "chain right");
            Run(boss, 0.1f);
            Assert.IsTrue(pour.Flipped);
            HitValve(boss);
            Run(boss, 0.1f);
            Assert.AreEqual(2, pour.Step);
            Assert.AreEqual(1, boss.PhaseHp, "2/3 of Phase 1 HP gone");
            Assert.IsTrue(boss.Part("chain left").Open && boss.Part("chain right").Open, "both chains open on beat 2");

            // Beat 2: cutting both chains within 6 s flips it -> final hit breaks Phase 1
            Cut(boss, "chain left");
            Run(boss, 0.5f);
            Assert.IsFalse(pour.Flipped, "beat 2 requires BOTH chains");
            Cut(boss, "chain right");
            Run(boss, 0.1f);
            Assert.IsTrue(pour.Flipped);
            HitValve(boss);
            Run(boss, 0.1f);
            Assert.IsTrue(boss.Staggering, "3rd hit breaks Phase 1");
        }

        [Test]
        public void CuttingOneChainOnBeat2SwingsTheHourglassLikeAPendulumTowardTheRemainingChain()
        {
            var boss = Make();
            AdvanceToBeat2(boss);
            var pour = (Sandglass.Pour)boss.Phase;
            var rig = (SandglassRig)boss.Visual;
            Assert.AreEqual(0, pour.SwingSide);

            Cut(boss, "chain left");
            Run(boss, 0.6f);
            Assert.AreEqual(1, pour.SwingSide, "cutting the left chain swings it to the right");
            Assert.Greater(boss.Centre.x, Sandglass.Hang.x + 1.0f, "the hourglass physically shifts right");
            Assert.Greater(boss.Tilt, 10f, "and tilts like a pendulum");
            Assert.AreEqual(SandglassAction.PourSwinging, rig.Action);
        }

        [Test]
        public void CuttingBothChainsWithinSixSecondsOnBeat2FlipsItAndAddsTwentySecondsToTheClock()
        {
            var boss = Make();
            AdvanceToBeat2(boss);
            stage.TimeAdded = 0f;
            Cut(boss, "chain left");
            Assert.IsFalse(Run(boss, Tuning.I.glassChainWindow - 0.3f, () => Flipped(boss)), "one chain alone does not flip beat 2");
            Cut(boss, "chain right");
            Assert.IsTrue(Run(boss, 0.5f, () => Flipped(boss)), "the second cut inside the 6 s window flips it");
            Assert.AreEqual(20f, stage.TimeAdded, 1e-4f);
            Assert.AreEqual(Sandglass.FlippedPose, boss.Pose);
            Assert.IsNull(boss.Part("chain left"), "the cut chains are gone while it lies stunned");
        }

        [Test]
        public void OneChainAloneOnBeat2NeverFlipsItAndIsTiedUpAgain()
        {
            var boss = Make();
            AdvanceToBeat2(boss);
            stage.TimeAdded = 0f;
            Cut(boss, "chain left");
            Assert.IsFalse(Run(boss, Tuning.I.glassChainWindow + 2f, () => Flipped(boss)));
            Assert.AreEqual(0f, stage.TimeAdded);
            var left = boss.Part("chain left");
            Assert.IsFalse(left.Broken, "the loose chain is tied up again");
            Assert.IsTrue(left.Open);
        }

        [Test]
        public void TwoCutsFurtherApartThanTheWindowOnBeat2DoNotFlipIt()
        {
            var boss = Make();
            AdvanceToBeat2(boss);
            stage.TimeAdded = 0f;
            Cut(boss, "chain left");
            Run(boss, Tuning.I.glassChainWindow + 0.3f);
            Cut(boss, "chain right");
            Assert.IsFalse(Run(boss, 1f, () => Flipped(boss)));
            Assert.AreEqual(0f, stage.TimeAdded);
        }

        [Test]
        public void OnTheHardRoadTheBeat2WindowIsTighter()
        {
            var boss = Make(hard: true);
            AdvanceToBeat2(boss);
            stage.TimeAdded = 0f;
            Cut(boss, "chain left");
            Run(boss, Tuning.I.glassChainWindowHard - 0.5f);
            Cut(boss, "chain right");
            Assert.IsTrue(Run(boss, 0.5f, () => Flipped(boss)), "inside the hard window flips it");

            stage.Arena = new ArenaEvents(map);
            var slow = Make(hard: true);
            AdvanceToBeat2(slow);
            stage.TimeAdded = 0f;
            Cut(slow, "chain left");
            Run(slow, Tuning.I.glassChainWindowHard + 0.3f);
            Cut(slow, "chain right");
            Assert.IsFalse(Run(slow, 0.5f, () => Flipped(slow)), "outside the hard window does not flip it");
            Assert.AreEqual(0f, stage.TimeAdded);
        }

        [Test]
        public void MissingTheStunWindowRecoversWithoutAdvancingTheBeat()
        {
            var boss = Make();
            var pour = (Sandglass.Pour)boss.Phase;
            Cut(boss, "chain left");
            Run(boss, 0.1f);
            Assert.IsTrue(Flipped(boss));
            Assert.IsFalse(Run(boss, 4.6f, () => !Flipped(boss)), "still stunned inside the five seconds");
            Assert.IsTrue(boss.Part("valve").Open);
            Assert.IsTrue(Run(boss, 1f, () => !Flipped(boss)), "the stun ends");
            Assert.IsFalse(boss.Part("valve").Open);
            Assert.AreEqual(Sandglass.UprightPose, boss.Pose);
            Assert.AreEqual(0, pour.Step, "missing the hit keeps you on beat 0");
            Assert.IsFalse(boss.Part("chain left").Broken);
            Assert.IsFalse(boss.Part("chain right").Broken);
        }

        [Test]
        public void TheDuneGrowsInTheMiddleOfTheFloorAndPoursBackInWhenItFlips()
        {
            var boss = Make();
            var pour = (Sandglass.Pour)boss.Phase;
            Assert.AreEqual(TileKind.Empty, map.Get(15, 0).kind);
            Assert.IsTrue(Run(boss, 30f, () => pour.DuneRows >= 1), "the dune starts to grow");
            Assert.AreEqual(TileKind.Solid, map.Get(15, 0).kind);
            Assert.AreEqual(Surface.Sand, map.Get(15, 0).surface);
            Assert.IsTrue(Run(boss, 30f, () => pour.DuneRows >= 2), "it grows another row");
            Assert.AreEqual(TileKind.Solid, map.Get(15, 1).kind);
            Assert.IsFalse(Run(boss, 30f, () => pour.DuneRows >= 3), "it stops at its tallest");

            // Single chain on beat 0 dangles and keeps spilling sand (dune stays)
            Cut(boss, "chain left");
            Run(boss, 0.5f);
            Assert.IsTrue(pour.Dangling, "cutting one chain on beat 0 keeps it dangling");
            Assert.Greater(boss.Tilt, 10f, "dangling hourglass tilts toward the intact chain");
            Assert.AreEqual(2, pour.DuneRows, "sand keeps spilling while dangling");

            // Advance to beat 2 and cut both chains for the full flip -> dune drains back in
            HitValve(boss);
            Run(boss, 0.1f);
            Cut(boss, "chain right");
            Run(boss, 0.1f);
            HitValve(boss);
            Run(boss, 0.1f);
            Cut(boss, "chain left");
            Cut(boss, "chain right");
            Run(boss, 2f);
            Assert.AreEqual(0, pour.DuneRows);
            Assert.AreEqual(TileKind.Empty, map.Get(15, 0).kind, "the dune has poured back in on full flip");
            Assert.AreEqual(TileKind.Empty, map.Get(15, 1).kind);
        }

        [Test]
        public void TheSpiralHasFourArmsAndSixOnTheHardRoad()
        {
            foreach (bool hard in new[] { false, true })
            {
                stage.Fired.Clear();
                stage.Tells.Clear();
                var boss = Make(hard);
                Assert.IsTrue(Run(boss, 10f, () => stage.Fired.Count > 0), "it fires a spiral");
                int arms = hard ? Tuning.I.glassSpiralArmsHard : Tuning.I.glassSpiralArms;
                Assert.AreEqual(arms, stage.Fired.Count(l => l.delay == 0f), "the first ring has one bullet per arm");
                Assert.AreEqual(arms * Tuning.I.glassVolleyWaves, stage.Fired.Count);
                Assert.AreEqual(hard ? 6 : 4, arms);
            }
        }

        [Test]
        public void EverySpiralIsToldBeforeItFires()
        {
            var boss = Make();
            float toldAt = -1f, firedAt = -1f;
            float t = 0f;
            for (; t < 10f && firedAt < 0f; t += Dt)
            {
                boss.Tick(Dt, Wick, true);
                if (toldAt < 0f && stage.Tells.Active > 0) toldAt = t;
                stage.Tells.Tick(Dt);
                if (stage.Fired.Count > 0) firedAt = t;
            }
            Assert.GreaterOrEqual(toldAt, 0f);
            Assert.GreaterOrEqual(firedAt - toldAt, Tuning.I.bossTellMin - 0.05f);
        }

        // ------------------------------------------------------------------ phase 2: spin

        [Test]
        public void Phase2RatchetsAndLocksFlatWithTheValveOpenAndShuttersWide()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var spin = (Sandglass.Spin)boss.Phase;
            var rig = (SandglassRig)boss.Visual;
            bool sawFlatOpen = false, sawTurnShut = false;
            Assert.IsFalse(Run(boss, Tuning.I.glassSpinPeriod + Tuning.I.glassFlatPause * 2.5f, () =>
            {
                var valve = boss.Part("valve");
                if (valve.Open != spin.FlatLocked) return true;
                if (spin.FlatLocked) sawFlatOpen = true; else sawTurnShut = true;
                return false;
            }), "the valve is open exactly while ratcheted flat");
            Assert.IsTrue(sawFlatOpen && sawTurnShut);

            // Confirm the rig opens the shutters while locked flat
            Assert.IsTrue(Run(boss, 10f, () => spin.FlatLocked && rig.ShutterOpen > 0.8f), "shutters swing open during flat lock");
        }

        [Test]
        public void EveryQuarterTurnItVisiblyDropsATelegraphedSandBlockThatCrumblesAfterFiveSeconds()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var rig = (SandglassRig)boss.Visual;
            int before = stage.Arena.TempTileCount;
            bool sawFalling = false;
            float placedAt = -1f, goneAt = -1f, clock = 0f;
            stage.Arena.OnTempExpire = (c, r) => { if (goneAt < 0f) goneAt = clock; };
            for (; clock < 20f && goneAt < 0f; clock += Dt)
            {
                boss.Tick(Dt, Wick, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
                if (rig.ActiveFallingBlocks > 0) sawFalling = true;
                if (placedAt < 0f && stage.Arena.TempTileCount > before) placedAt = clock;
            }
            Assert.IsTrue(sawFalling, "a visible falling sand block spawns before landing");
            Assert.GreaterOrEqual(placedAt, 0f, "the block lands and becomes solid tiles");
            Assert.Greater(goneAt, 0f, "and it crumbles");
            Assert.AreEqual(Tuning.I.glassBlockLife, goneAt - placedAt, 0.25f);
            Assert.AreEqual(5f, Tuning.I.glassBlockLife, 1e-4f);
        }

        [Test]
        public void TheSpinFiresSpiralArmsThatTurnWithIt()
        {
            var boss = Make();
            ToPhase(boss, 1);
            stage.Fired.Clear();
            Assert.IsTrue(Run(boss, 10f, () => stage.Fired.Count > 0));
            Assert.AreEqual(Tuning.I.glassSpiralArms, stage.Fired.Count(l => l.delay == 0f));
        }

        // ------------------------------------------------------------------ phase 3: scarab

        [Test]
        public void Phase3ShattersTheGlassAndIsVulnerableOnBothFloorAndCeiling()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var scarab = (Sandglass.Scarab)boss.Phase;
            var rig = (SandglassRig)boss.Visual;
            Assert.IsTrue(rig.ShatterActive, "entering phase 3 bursts glass shards");

            bool sawFloorOpen = false, sawCeilingOpen = false, sawDashOpen = false;
            Run(boss, 60f, () =>
            {
                var valve = boss.Part("valve");
                if (scarab.Surface == Sandglass.ScarabSurface.Floor && valve.Open) sawFloorOpen = true;
                if (scarab.Surface == Sandglass.ScarabSurface.Ceiling && valve.Open) sawCeilingOpen = true;
                if (scarab.FlyingAcross && valve.Open) sawDashOpen = true;
                return sawFloorOpen && sawCeilingOpen && sawDashOpen;
            });
            Assert.IsTrue(sawFloorOpen, "the scarab is vulnerable while on the floor");
            Assert.IsTrue(sawCeilingOpen, "and while on the ceiling");
            if (scarab.WallDashes > 0) Assert.IsTrue(sawDashOpen, "and while flying horizontally wall-to-wall");
        }

        [Test]
        public void TheScarabMovesUnpredictablyInMultipleDirectionsInsteadOfOneCircle()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var scarab = (Sandglass.Scarab)boss.Phase;
            bool sawPosDir = false, sawNegDir = false;
            Run(boss, 45f, () =>
            {
                if (scarab.TravelDir > 0) sawPosDir = true;
                if (scarab.TravelDir < 0) sawNegDir = true;
                return false;
            });
            Assert.IsTrue(sawPosDir && sawNegDir, "it travels in both directions");
            int specialMoves = scarab.Pounces + scarab.WallDashes + scarab.Hops + scarab.TurnBacks;
            Assert.GreaterOrEqual(specialMoves, 4, "it mixes pounces, hops, dashes and feints");
            Assert.GreaterOrEqual(scarab.Pounces + scarab.WallDashes, 1, "it crosses the arena rather than only hugging walls");
        }

        [Test]
        public void TheScarabDropsGlassShardsFromTheCeiling()
        {
            var boss = Make();
            ToPhase(boss, 2);
            stage.Fired.Clear();
            Assert.IsTrue(Run(boss, 50f, () => stage.Fired.Count > 0), "shards fall from the ceiling");
            foreach (var shard in stage.Fired)
            {
                Assert.GreaterOrEqual(shard.position.y, 12.5f, "every shard leaves from the ceiling");
                Assert.Less(shard.velocity.y, 0f);
            }
        }

        [Test]
        public void PlatformsTheScarabTouchesCrackAndAreGone()
        {
            var boss = Make();
            ToPhase(boss, 2);
            Assert.AreEqual(TileKind.Solid, map.Get(3, 5).kind, "the platform is there at first");
            Assert.AreEqual(TileKind.Solid, map.Get(28, 5).kind);
            Assert.IsTrue(Run(boss, 60f, () =>
                map.Get(3, 5).kind == TileKind.Empty || map.Get(28, 5).kind == TileKind.Empty),
                "a platform cracked and crumbled after the scarab touched it");
        }
    }
}
