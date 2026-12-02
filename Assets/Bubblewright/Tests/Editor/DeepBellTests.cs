using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Bubblewright.Tests
{
    /// <summary>
    /// The Deep Bell, the World 5 boss: a toll lifts it (a tile, two on the hard road) and a core hit sinks it half a tile; at
    /// the ceiling it crushes and drops back; it can only be hit inside lamp light; its swing smashes the platforms at the
    /// ends of the arc; each phase opens the hatch to the next storey; and the crypt validates. The fight runs against a fake
    /// stage (no scene), with the real Tells ticking its attacks.
    /// </summary>
    public class DeepBellTests
    {
        const float Dt = 1f / 60f;

        GameObject root;
        StageMap previousMap, map;
        FakeStage stage;

        sealed class FakeStage : IBossStage
        {
            public StageMap Map { get; set; }
            public ArenaEvents Arena { get; set; }
            public Rect WickBox { get; set; } = new Rect(-9.5f, 0f, 1f, 1.47f);
            public int BubblesAlive { get; set; }
            public readonly Tells Tells = new Tells(null);
            public readonly List<Launch> Fired = new List<Launch>();
            public readonly List<(TellKind kind, float lead)> Told = new List<(TellKind, float)>();
            public int Impacts;

            public void Fire(Launch[] launches) => Fired.AddRange(launches);

            public float Telegraph(TellKind kind, Rect area, float lead, Action attack)
            {
                float used = Tells.Add(kind, area, lead, attack);
                Told.Add((kind, used));
                return used;
            }

            public void Impact(Vector2 at, float strength) => Impacts++;
            public void Puff(Vector2 at) { }
        }

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("DeepBellTests");
            previousMap = Game.Map;
            map = StageSpec.ById(DeepBell.ArenaName).Build(false).map;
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
            var boss = Boss.Create(root.transform, new DeepBell(), Themes.ForWorld(5), hard);
            boss.Stage = stage;
            boss.OnPhaseBreak = _ => stage.Tells.Clear();
            for (int i = 0; i < 600 && !boss.Entered; i++) boss.Tick(Dt, Vector2.zero, false);
            Assert.IsTrue(boss.Entered);
            return boss;
        }

        void WickAt(float x, int storey) =>
            stage.WickBox = new Rect(x - 0.5f, DeepBell.FloorTop(storey), 1f, 1.47f);

        Vector2 Wick => stage.WickBox.center;

        bool Run(Boss boss, float seconds, Func<bool> until)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                boss.Tick(Dt, Wick, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
                if (until()) return true;
            }
            return false;
        }

        /// <summary>Takes the phase's health and runs to the next phase, then puts Wick on that storey.</summary>
        void ToPhase(Boss boss, int phase)
        {
            while (boss.PhaseIndex < phase)
            {
                int now = boss.PhaseIndex;
                boss.Damage(boss.PhaseHp);
                Assert.IsTrue(Run(boss, 10f, () => boss.PhaseIndex > now && !boss.Staggering), "the next phase should start");
                WickAt(-9.5f, boss.PhaseIndex);
            }
        }

        static Rect Around(Vector2 p) => new Rect(p.x - 0.1f, p.y - 0.1f, 0.2f, 0.2f);
        BossPart Clapper(Boss boss) => boss.Part("clapper");

        // ------------------------------------------------------------------ the def

        [Test]
        public void TheDeepBellIsTheWorldFiveBossWithThreeStoreysAndPhasesOfTenTenAndTwelve()
        {
            var def = BossDef.ForWorld(5);
            Assert.IsInstanceOf<DeepBell>(def);
            Assert.AreEqual(DeepBell.ArenaName, def.ArenaId);
            var phases = def.CreatePhases(false);
            CollectionAssert.AreEqual(new[] { 10, 10, 12 }, phases.Select(p => p.hp).ToArray());
            Assert.AreEqual(3, StageSpec.ById(DeepBell.ArenaName).Storeys);
            Assert.AreEqual(240f, def.Clock, 1e-4f);
        }

        [Test]
        public void EachPhaseOpensTheHatchToTheNextStoreyAndTheLastOpensNone()
        {
            var phases = new DeepBell().CreatePhases(false);
            CollectionAssert.AreEqual(new[] { 0, 1, -1 }, phases.Select(p => p.opensHatch).ToArray());
            var arena = new ArenaEvents(map);
            Assert.IsFalse(arena.HatchUnlocked(0));
            Assert.IsFalse(arena.HatchUnlocked(1));
            arena.OpenHatchOf(phases[0]);
            Assert.IsTrue(arena.HatchUnlocked(0));
            Assert.IsFalse(arena.HatchUnlocked(1), "the second hatch waits for phase 2");
            arena.OpenHatchOf(phases[1]);
            Assert.IsTrue(arena.HatchUnlocked(1));
            arena.OpenHatchOf(phases[2]);
            Assert.IsFalse(arena.HatchUnlocked(2));
        }

        [Test]
        public void TheCryptValidatesAsABossArena()
        {
            var errors = StageValidator.Validate(StageSpec.ById(DeepBell.ArenaName), false);
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        // ------------------------------------------------------------------ phase 1: rising

        [Test]
        public void ATollLiftsTheBellOneTileAndTwoOnTheHardRoad()
        {
            foreach (bool hard in new[] { false, true })
            {
                stage = new FakeStage { Map = map, Arena = new ArenaEvents(map) };
                var boss = Make(hard);
                var rising = (DeepBell.Rising)boss.Phase;
                Assert.AreEqual(Tuning.I.bellStartLevel, rising.Target, 1e-4f);
                Assert.IsTrue(Run(boss, 30f, () => rising.Tolls == 1));
                float lift = hard ? 2f : 1f;
                Assert.AreEqual(Tuning.I.bellStartLevel + lift, rising.Target, 1e-4f, hard ? "hard: two tiles" : "one tile");
                Assert.IsTrue(stage.Fired.Count > 0, "a toll fires a ring");
                Assert.IsTrue(stage.Told.Any(t => t.kind == TellKind.EdgeGlow && t.lead >= Tuning.I.bossTellMin), "the rim glowed first");
                UnityEngine.Object.DestroyImmediate(boss.gameObject);
            }
        }

        [Test]
        public void ATollRingLeavesAGapThatTurnsEachToll()
        {
            var boss = Make();
            var rising = (DeepBell.Rising)boss.Phase;
            Assert.IsTrue(Run(boss, 30f, () => rising.Tolls == 2));
            int ring = Tuning.I.bellRingBullets - Tuning.I.bellRingGap;
            Assert.AreEqual(ring * 2, stage.Fired.Count);
            var first = stage.Fired.Take(ring).Select(l => Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(l.velocity.y, l.velocity.x) * Mathf.Rad2Deg, 360f))).ToHashSet();
            var second = stage.Fired.Skip(ring).Select(l => Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(l.velocity.y, l.velocity.x) * Mathf.Rad2Deg, 360f))).ToHashSet();
            Assert.IsFalse(first.SetEquals(second), "the gap turned");
        }

        [Test]
        public void ACoreHitSinksTheBellHalfATileButNotBelowTheFloor()
        {
            var boss = Make();
            var rising = (DeepBell.Rising)boss.Phase;
            Assert.IsTrue(Run(boss, 30f, () => rising.Tolls == 1));
            float before = rising.Target;
            var at = Clapper(boss).World(boss).center;
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(at), 1, at));
            Run(boss, Dt, () => false);
            Assert.AreEqual(before - Tuning.I.bellCoreSink, rising.Target, 1e-4f);
            Assert.AreEqual(0.5f, Tuning.I.bellCoreSink, 1e-4f, "half a tile");

            for (int i = 0; i < 8; i++)
            {
                at = Clapper(boss).World(boss).center;
                BossFight.Hit(boss, Around(at), 0, at);
                boss.Hurt(0, at);
                Run(boss, Dt, () => false);
            }
            Assert.GreaterOrEqual(rising.Target, Tuning.I.bellMinLevel - 1e-4f);
        }

        [Test]
        public void TheClapperIsOpenToAShotFromAboveTheMouthAndArmourClinks()
        {
            var boss = Make();
            var wall = boss.Part("wall left").World(boss);
            Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Around(wall.center), 1, wall.center), "the bell's wall is armour");
            var at = Clapper(boss).World(boss).center;
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(at), 1, at));
        }

        [Test]
        public void ReachingTheCeilingCrushesWhoeverIsAboveTheMouthThenDropsTheBell()
        {
            var boss = Make();
            var rising = (DeepBell.Rising)boss.Phase;
            Assert.IsTrue(Run(boss, 120f, () => rising.Slamming), "with nobody shooting it reaches the ceiling");
            Assert.AreEqual(1, rising.Slams);
            Assert.GreaterOrEqual(rising.Level, Tuning.I.bellCeilingLevel - 0.05f);
            var above = new Rect(boss.Centre.x - 0.5f, boss.Centre.y + DeepBell.HalfH - 0.5f, 1f, 1.47f);
            Assert.IsTrue(boss.ContactWith(above), "the crush zone hurts above the mouth");
            var safe = new Rect(boss.Centre.x + 6f, 0f, 1f, 1.47f);
            Assert.IsFalse(boss.ContactWith(safe), "Wick beside it is fine");
            Assert.IsTrue(Run(boss, 5f, () => !rising.Slamming));
            Assert.IsFalse(boss.ContactWith(above), "the crush ends");
            Assert.IsTrue(Run(boss, 5f, () => rising.Level <= Tuning.I.bellCeilingLevel - Tuning.I.bellSlamDrop + 0.05f), "it drops back");
        }

        [Test]
        public void InPhaseOneWickCanJumpOverTheLipAndIntoTheMouthWithoutBeingHurt()
        {
            var boss = Make();
            boss.SetPosition(0f, 5.3f);
            Assert.IsFalse(boss.ContactWith(new Rect(-0.5f, 4f, 1f, 1.47f)), "inside the bowl");
            Assert.IsFalse(boss.ContactWith(new Rect(-4.3f, 7.5f, 1f, 1.47f)), "crossing the lip");
            Assert.IsFalse(boss.ContactWith(new Rect(-4.3f, 4f, 1f, 1.47f)), "against the wall");
        }

        [Test]
        public void InLaterPhasesTheBellsWallsHurt()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var wall = boss.Part("wall left").World(boss);
            Assert.IsTrue(boss.ContactWith(new Rect(wall.center.x - 0.5f, wall.center.y - 0.7f, 1f, 1.47f)));
            var bowl = boss.Part("base").World(boss);
            Assert.IsFalse(boss.ContactWith(new Rect(bowl.center.x - 0.5f, bowl.yMax, 1f, 1.47f)), "the bowl stays harmless");
        }

        // ------------------------------------------------------------------ phase 2: lights out

        [Test]
        public void InTheDarkTheBellCannotBeHurtAndALitLampLetsYouHitIt()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var dark = (DeepBell.LightsOut)boss.Phase;
            WickAt(-12f, 1);
            Assert.IsTrue(Run(boss, 10f, () => dark.Arrived));
            int hp = boss.Hp;
            Run(boss, 1f, () => false);
            var core = Clapper(boss);
            Assert.IsFalse(core.Open, "no lamp is lit: the core is shut");
            var at = core.World(boss).center;
            Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Around(at), 1, at));
            Assert.AreEqual(hp, boss.Hp);

            // Shoot the lower left lamp; the bell hunts Wick, who stands by it.
            var lamp = boss.Part("lamp0");
            Assert.IsNotNull(lamp, "an unlit lamp is a target");
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(lamp.World(boss).center), 1, lamp.World(boss).center));
            Assert.IsTrue(Run(boss, 1f, () => dark.Lit(0)), "the lamp lights");
            Assert.IsNull(boss.Part("lamp0"), "a lit lamp is not a target");
            Assert.AreEqual(hp, boss.Hp, "a lamp is not the boss's health");
            WickAt(-11.5f, 1);
            Assert.IsTrue(Run(boss, 20f, () => Clapper(boss).Open), "the clapper opens once the bell is in the light");
            at = Clapper(boss).World(boss).center;
            Assert.Less(Vector2.Distance(at, DeepBell.LampPos[0]), Tuning.I.bellLampRadius);
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(at), 1, at));
            Assert.AreEqual(hp - 1, boss.Hp);
        }

        [Test]
        public void ALampGoesOutAgainAndBecomesATargetAndTheBellIsDarkOnTheHardRoadSooner()
        {
            var boss = Make(hard: true);
            ToPhase(boss, 1);
            var dark = (DeepBell.LightsOut)boss.Phase;
            WickAt(-12f, 1);
            Assert.IsTrue(Run(boss, 10f, () => dark.Arrived));
            var lamp = boss.Part("lamp0");
            BossFight.Hit(boss, Around(lamp.World(boss).center), 1, lamp.World(boss).center);
            Assert.IsTrue(Run(boss, 2f, () => dark.Lit(0)));
            float lit = 0f;
            Run(boss, 20f, () => { lit += Dt; return !dark.Lit(0); });
            Assert.AreEqual(Tuning.I.bellLampTimeHard, lit, 0.3f, "hard: lamps last 5 s");
            Assert.Less(Tuning.I.bellLampTimeHard, Tuning.I.bellLampTime);
            Assert.IsNotNull(boss.Part("lamp0"), "it can be shot again");
        }

        [Test]
        public void TheBellStillTollsRingsInTheDark()
        {
            var boss = Make();
            ToPhase(boss, 1);
            WickAt(-12f, 1);
            stage.Fired.Clear();
            Assert.IsTrue(Run(boss, 30f, () => stage.Fired.Count > 0));
            Assert.IsTrue(stage.Told.Any(t => t.lead >= Tuning.I.bossTellMin));
        }

        // ------------------------------------------------------------------ phase 3: belfry

        [Test]
        public void TheSwingSmashesTheInnerPlatformTilesAtBothEndsAndLeavesTheOuterOnes()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var belfry = (DeepBell.Belfry)boss.Phase;
            WickAt(0f, 2);
            Assert.IsTrue(Run(boss, 10f, () => belfry.Swinging));
            Assert.IsTrue(Clapper(boss).Open);
            Assert.AreNotEqual(TileKind.Empty, map.Get(23, 35).kind);
            Assert.IsTrue(Run(boss, 30f, () => belfry.Swings >= 2));
            Assert.AreEqual(TileKind.Empty, map.Get(23, 35).kind, "the right platform's inner tile is gone");
            Assert.AreEqual(TileKind.Empty, map.Get(8, 35).kind, "the left platform's inner tile is gone");
            Assert.AreNotEqual(TileKind.Empty, map.Get(28, 35).kind, "the outer stub stays");
            Assert.AreNotEqual(TileKind.Empty, map.Get(3, 35).kind);
            for (int c = 0; c < StageMap.Cols; c++) Assert.AreNotEqual(TileKind.Empty, map.Get(c, 28).kind, "the floor is never touched");
            Assert.IsTrue(stage.Told.Any(t => t.kind == TellKind.RedShadow && t.lead >= Tuning.I.bossTellMin));
        }

        [Test]
        public void EverySwingFiresARingAndTwoOnTheHardRoad()
        {
            int calm = 0, hard = 0;
            foreach (bool isHard in new[] { false, true })
            {
                stage = new FakeStage { Map = StageSpec.ById(DeepBell.ArenaName).Build(false).map };
                stage.Arena = new ArenaEvents(stage.Map);
                typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, stage.Map);
                var boss = Make(isHard);
                ToPhase(boss, 2);
                var belfry = (DeepBell.Belfry)boss.Phase;
                WickAt(0f, 2);
                Assert.IsTrue(Run(boss, 30f, () => belfry.Swings >= 1));
                int ring = Tuning.I.bellRingBullets - Tuning.I.bellRingGap;
                if (isHard) hard = stage.Fired.Count / ring; else calm = stage.Fired.Count / ring;
                UnityEngine.Object.DestroyImmediate(boss.gameObject);
            }
            Assert.AreEqual(1, calm);
            Assert.AreEqual(2, hard);
        }

        [Test]
        public void TheBellHangsStillUntilWickIsOnTheTopStorey()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var belfry = (DeepBell.Belfry)boss.Phase;
            WickAt(-12f, 1);
            Run(boss, 4f, () => false);
            Assert.IsFalse(belfry.Swinging);
            Assert.IsFalse(Clapper(boss).Open);
        }

        [Test]
        public void TheClapperIsAtTheBottomOfTheSwingWhereWickCanShootItFromTheFloor()
        {
            var bottom = DeepBell.Belfry.CentreAt(0f);
            Assert.AreEqual(0f, bottom.x, 1e-4f);
            float mouth = bottom.y - DeepBell.HalfH;
            Assert.Greater(mouth, DeepBell.FloorTop(2) + 1.47f, "Wick stands under the bell without touching it");
        }
    }
}
