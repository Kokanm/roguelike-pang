using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Bubblewright.Tests
{
    /// <summary>
    /// The Sandglass, the World 3 boss: cutting both chains within 3 s (1.5 s on the hard road) flips it and adds 20 s to
    /// the storm clock, one chain alone does not; the dune grows and pours back in; its sand blocks crumble after 5 s; the
    /// valve faces the floor only when it lies flat; the scarab's lap visits floor, wall, ceiling, wall, drops shards
    /// only on the ceiling and cracks the platforms it runs over; the hard road halves the chain window, adds spiral arms
    /// and turns the scarab back once a lap. The fight runs against a fake stage (no scene) with the real Tells ticking.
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
            boss.OnPhaseBreak = _ => stage.Tells.Clear(); // what Game does at a phase break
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

        // ------------------------------------------------------------------ the def

        [Test]
        public void TheSandglassIsTheWorldThreeBossWithThreePhasesOfEightEightAndTen()
        {
            var def = BossDef.ForWorld(3);
            Assert.IsInstanceOf<Sandglass>(def);
            Assert.AreEqual(Sandglass.ArenaName, def.ArenaId);
            CollectionAssert.AreEqual(new[] { 8, 8, 10 }, def.CreatePhases(false).Select(p => p.hp).ToArray());
            Assert.AreEqual(Mathf.CeilToInt(8 * Tuning.I.hardBossHpScale), def.CreatePhases(true)[0].hp);
            Assert.AreEqual(240f, def.Clock, 1e-4f);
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
            var side = new Rect(1.8f, 0f, 0.2f, 14f);
            var sideTouched = boss.Parts.Where(p => p.World(boss).Overlaps(side)).Select(p => p.Name).ToList();
            CollectionAssert.Contains(sideTouched, "lower right", "off the spout the harpoon meets the glass");
            CollectionAssert.DoesNotContain(sideTouched, "valve");
            Assert.IsFalse(boss.Part("lower right").Vulnerable, "and the glass is armour");
        }

        // ------------------------------------------------------------------ phase 1: pour

        [Test]
        public void TheValveIsShutAndClinksUntilTheGlassIsFlipped()
        {
            var boss = Make();
            var valve = boss.Part("valve");
            Assert.IsFalse(valve.Open);
            int hp = boss.Hp;
            Assert.AreEqual(HitResult.Clink, BossFight.HitPart(boss, valve, 1, valve.World(boss).center));
            Assert.AreEqual(hp, boss.Hp);

            Cut(boss, "chain left");
            Cut(boss, "chain right");
            Run(boss, 0.1f);
            Assert.IsTrue(valve.Open);
            Assert.AreEqual(HitResult.Damage, BossFight.HitPart(boss, valve, 1, valve.World(boss).center));
            Assert.AreEqual(hp - 1, boss.Hp);
        }

        [Test]
        public void CuttingBothChainsWithinThreeSecondsFlipsItAndAddsTwentySecondsToTheClock()
        {
            var boss = Make();
            Run(boss, 0.5f);
            Cut(boss, "chain left");
            Assert.IsFalse(Run(boss, 2.9f, () => Flipped(boss)), "one chain alone does not flip it");
            Cut(boss, "chain right");
            Assert.IsTrue(Run(boss, 0.5f, () => Flipped(boss)), "the second cut inside the window flips it");
            Assert.AreEqual(20f, stage.TimeAdded, 1e-4f);
            Assert.AreEqual(Sandglass.FlippedPose, boss.Pose);
            Assert.IsNull(boss.Part("chain left"), "the cut chains are gone while it lies stunned");
        }

        [Test]
        public void OneChainAloneNeverFlipsItAndIsTiedUpAgain()
        {
            var boss = Make();
            Cut(boss, "chain left");
            Assert.IsFalse(Run(boss, 6f, () => Flipped(boss)));
            Assert.AreEqual(0f, stage.TimeAdded);
            var left = boss.Part("chain left");
            Assert.IsFalse(left.Broken, "the loose chain is tied up again");
            Assert.IsTrue(left.Open);
        }

        [Test]
        public void TwoCutsFurtherApartThanTheWindowDoNotFlipIt()
        {
            var boss = Make();
            Cut(boss, "chain left");
            Run(boss, 3.3f);
            Cut(boss, "chain right");
            Assert.IsFalse(Run(boss, 1f, () => Flipped(boss)));
            Assert.AreEqual(0f, stage.TimeAdded);
        }

        [Test]
        public void OnTheHardRoadTheWindowIsOneAndAHalfSeconds()
        {
            var boss = Make(hard: true);
            Cut(boss, "chain left");
            Run(boss, 1.0f);
            Cut(boss, "chain right");
            Assert.IsTrue(Run(boss, 0.5f, () => Flipped(boss)), "1.0 s apart is inside the hard window");

            stage.Arena = new ArenaEvents(map);
            stage.TimeAdded = 0f;
            var slow = Make(hard: true);
            Cut(slow, "chain left");
            Run(slow, 1.8f);
            Cut(slow, "chain right");
            Assert.IsFalse(Run(slow, 0.5f, () => Flipped(slow)), "1.8 s apart is outside the hard window");
            Assert.AreEqual(0f, stage.TimeAdded);
        }

        [Test]
        public void TheFlipStunsItForFiveSecondsThenItHangsAgainWithBothChains()
        {
            var boss = Make();
            Cut(boss, "chain left");
            Cut(boss, "chain right");
            Run(boss, 0.1f);
            Assert.IsTrue(Flipped(boss));
            Assert.IsFalse(Run(boss, 4.6f, () => !Flipped(boss)), "still stunned inside the five seconds");
            Assert.IsTrue(boss.Part("valve").Open);
            Assert.IsTrue(Run(boss, 1f, () => !Flipped(boss)), "the stun ends");
            Assert.IsFalse(boss.Part("valve").Open);
            Assert.AreEqual(Sandglass.UprightPose, boss.Pose);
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

            Cut(boss, "chain left");
            Cut(boss, "chain right");
            Run(boss, 2f);
            Assert.AreEqual(0, pour.DuneRows);
            Assert.AreEqual(TileKind.Empty, map.Get(15, 0).kind, "the dune has poured back in");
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
        public void ItSpinsAndTheValveFacesTheFloorOnlyWhenItLiesFlat()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var spin = (Sandglass.Spin)boss.Phase;
            bool sawOpen = false, sawShut = false;
            float window = Mathf.Cos(Tuning.I.glassFlatWindow * Mathf.Deg2Rad);
            Assert.IsFalse(Run(boss, Tuning.I.glassSpinPeriod * 1.2f, () =>
            {
                bool flat = Mathf.Abs(Mathf.Sin(spin.Angle * Mathf.Deg2Rad)) >= window;
                var valve = boss.Part("valve");
                if (valve.Open != flat) return true;
                if (valve.Open) sawOpen = true; else sawShut = true;
                return false;
            }), "the valve is open exactly while it lies flat");
            Assert.IsTrue(sawOpen && sawShut);
        }

        [Test]
        public void EveryQuarterTurnItDropsASandBlockThatCrumblesAfterFiveSeconds()
        {
            var boss = Make();
            ToPhase(boss, 1);
            int before = stage.Arena.TempTileCount;
            float placedAt = -1f, goneAt = -1f, clock = 0f;
            stage.Arena.OnTempExpire = (c, r) => { if (goneAt < 0f) goneAt = clock; };
            for (; clock < 20f && goneAt < 0f; clock += Dt)
            {
                boss.Tick(Dt, Wick, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
                if (placedAt < 0f && stage.Arena.TempTileCount > before) placedAt = clock;
            }
            Assert.GreaterOrEqual(placedAt, 0f, "a block drops");
            Assert.Greater(goneAt, 0f, "and it crumbles");
            Assert.AreEqual(Tuning.I.glassBlockLife, goneAt - placedAt, 0.2f);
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
        public void TheScarabsLapVisitsFloorWallCeilingWall()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var scarab = (Sandglass.Scarab)boss.Phase;
            var seen = new List<Sandglass.ScarabSurface>();
            Assert.IsTrue(Run(boss, 60f, () =>
            {
                if (seen.Count == 0 || seen[seen.Count - 1] != scarab.Surface) seen.Add(scarab.Surface);
                return seen.Count >= 5;
            }), "it runs a whole lap");
            CollectionAssert.AreEqual(new[]
            {
                Sandglass.ScarabSurface.Floor, Sandglass.ScarabSurface.RightWall, Sandglass.ScarabSurface.Ceiling,
                Sandglass.ScarabSurface.LeftWall, Sandglass.ScarabSurface.Floor,
            }, seen);
        }

        [Test]
        public void TheScarabsCoreIsOpenOnlyOnTheCeilingWhereItIsAboveYou()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var scarab = (Sandglass.Scarab)boss.Phase;
            bool sawCeiling = false;
            Assert.IsFalse(Run(boss, 25f, () =>
            {
                bool onCeiling = scarab.Surface == Sandglass.ScarabSurface.Ceiling;
                sawCeiling |= onCeiling;
                return boss.Part("valve").Open != onCeiling;
            }));
            Assert.IsTrue(sawCeiling);
        }

        [Test]
        public void TheScarabDropsGlassShardsOnlyFromTheCeiling()
        {
            var boss = Make();
            ToPhase(boss, 2);
            stage.Fired.Clear();
            var scarab = (Sandglass.Scarab)boss.Phase;
            Assert.IsTrue(Run(boss, 60f, () => scarab.Laps >= 1));
            Assert.Greater(stage.Fired.Count, 0, "shards fall");
            foreach (var shard in stage.Fired)
            {
                Assert.GreaterOrEqual(shard.position.y, 12.5f, "every shard leaves from the ceiling");
                Assert.Less(shard.velocity.y, 0f);
            }
        }

        [Test]
        public void PlatformsTheScarabRunsOverCrackAndAreGone()
        {
            var boss = Make();
            ToPhase(boss, 2);
            Assert.AreEqual(TileKind.Solid, map.Get(3, 5).kind, "the platform is there at first");
            Assert.AreEqual(TileKind.Solid, map.Get(28, 5).kind);
            var scarab = (Sandglass.Scarab)boss.Phase;
            Assert.IsTrue(Run(boss, 60f, () => scarab.Laps >= 1));
            Run(boss, Tuning.I.glassCrack + 0.2f);
            Assert.AreEqual(TileKind.Empty, map.Get(3, 5).kind, "the whole platform cracked, not only the tile it touched");
            Assert.AreEqual(TileKind.Empty, map.Get(28, 5).kind);
        }

        [Test]
        public void TheScarabNeverTurnsBackOnTheCalmRoadAndOnceALapOnTheHardRoad()
        {
            var calm = Make();
            ToPhase(calm, 2);
            var calmScarab = (Sandglass.Scarab)calm.Phase;
            Assert.IsTrue(Run(calm, 60f, () => calmScarab.Laps >= 1));
            Assert.AreEqual(0, calmScarab.TurnBacks);

            stage.Arena = new ArenaEvents(map);
            var hard = Make(hard: true);
            ToPhase(hard, 2);
            var hardScarab = (Sandglass.Scarab)hard.Phase;
            Assert.IsTrue(Run(hard, 90f, () => hardScarab.Laps >= 2), "it still finishes its laps");
            Assert.AreEqual(hardScarab.Laps, hardScarab.TurnBacks, "it turns back once per lap");
        }
    }
}
