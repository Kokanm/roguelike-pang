using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Bubblewright.Tests
{
    /// <summary>
    /// The Crucible Forge, the World 6 boss: five storeys and five phases, a lava line that rises and stops at the bottom
    /// of storey 5, a slam that breaks the platform and raises a spike strip, a pour steered into the vat that opens the
    /// core for 4 s, a clock of 300 s, and the rest of each phase. The fight runs against a fake stage (no scene), with
    /// the real Tells and the real ArenaEvents ticking.
    /// </summary>
    public class CrucibleForgeTests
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
            public Rect WickBox { get; set; } = new Rect(-10.5f, 4f, 1f, 1.47f);
            public int BubblesAlive { get; set; }
            public readonly Tells Tells = new Tells(null);
            public readonly List<Launch> Fired = new List<Launch>();
            public readonly List<(TellKind kind, Rect area, float lead)> Told = new List<(TellKind, Rect, float)>();
            public int Impacts;

            public void Fire(Launch[] launches) => Fired.AddRange(launches);

            public float Telegraph(TellKind kind, Rect area, float lead, Action attack)
            {
                float used = Tells.Add(kind, area, lead, attack);
                Told.Add((kind, area, used));
                return used;
            }

            public void Impact(Vector2 at, float strength) => Impacts++;
            public void Puff(Vector2 at) { }
        }

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("CrucibleForgeTests");
            previousMap = Game.Map;
            map = StageSpec.ById(CrucibleForge.ArenaName).Build(false).map;
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);
            stage = new FakeStage { Map = map, Arena = new ArenaEvents(map) };
            UnityEngine.Random.InitState(11);
        }

        /// <summary>A fresh stage and map, for a test that runs two fights (calm and hard).</summary>
        void Reset()
        {
            UnityEngine.Object.DestroyImmediate(root);
            root = new GameObject("CrucibleForgeTests");
            map = StageSpec.ById(CrucibleForge.ArenaName).Build(false).map;
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);
            stage = new FakeStage { Map = map, Arena = new ArenaEvents(map) };
        }

        [TearDown]
        public void TearDown()
        {
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, previousMap);
            UnityEngine.Object.DestroyImmediate(root);
        }

        Boss Make(bool hard = false)
        {
            var boss = Boss.Create(root.transform, new CrucibleForge(), Themes.ForWorld(6), hard);
            boss.Stage = stage;
            boss.OnPhaseBreak = _ => stage.Tells.Clear();
            for (int i = 0; i < 600 && !boss.Entered; i++) boss.Tick(Dt, Vector2.zero, false);
            Assert.IsTrue(boss.Entered);
            return boss;
        }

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

        /// <summary>Wick stands on a storey's floor, mid-way across: the phase of that storey starts.</summary>
        void WickOnStorey(int storey, float x = 0f)
        {
            stage.WickBox = new Rect(x - 0.5f, CrucibleForge.Floor(storey), 1f, 1.47f);
        }

        void HurtPartsOf(Boss boss, params string[] names)
        {
            foreach (var n in names)
            {
                var p = boss.Part(n);
                Assert.IsNotNull(p, n);
                while (!p.Broken) boss.HurtPart(p, 1, p.World(boss).center);
            }
        }

        /// <summary>Takes the current phase (by breaking its parts or its segment) and runs until the next has started.</summary>
        void ToPhase(Boss boss, int phase)
        {
            while (boss.PhaseIndex < phase)
            {
                int now = boss.PhaseIndex;
                switch (now)
                {
                    case 0: HurtPartsOf(boss, "elbowL", "elbowR"); break;
                    case 2: HurtPartsOf(boss, "bellows0", "bellows1", "bellows2"); break;
                    default: boss.Damage(boss.PhaseHp); break;
                }
                Assert.IsTrue(Run(boss, 10f, () => boss.PhaseIndex > now && !boss.Staggering), "the next phase should start after the stagger");
                WickOnStorey(boss.PhaseIndex);
            }
        }

        static Rect Around(Vector2 p) => new Rect(p.x - 0.1f, p.y - 0.1f, 0.2f, 0.2f);

        // ------------------------------------------------------------------ the def

        [Test]
        public void TheForgeIsTheWorldSixBossWithFivePhasesOnFiveStoreysAndATripleHundredSecondClock()
        {
            var def = BossDef.ForWorld(6);
            Assert.IsInstanceOf<CrucibleForge>(def);
            Assert.AreEqual("THE CRUCIBLE FORGE", def.Name.ToUpperInvariant());
            Assert.AreEqual(CrucibleForge.ArenaName, def.ArenaId);
            var phases = def.CreatePhases(false);
            Assert.AreEqual(5, phases.Length, "five phases");
            CollectionAssert.AreEqual(new[] { 0, 12, 0, 14, 18 }, phases.Select(p => p.hp).ToArray(), "parts win phases 1 and 3, core health 12 + 14 + 18 the rest");
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, -1 }, phases.Select(p => p.opensHatch).ToArray(), "each phase opens the hatch out of its storey, the last none");
            Assert.AreEqual(300f, def.Clock, 1e-4f);
            Assert.AreEqual(300f * Tuning.I.hardTimeScale, def.ClockFor(true), 1e-3f);
            Assert.AreEqual(300f, StagePicker.BossTime(6), 1e-4f, "the stage clock is the boss's own");
        }

        [Test]
        public void TheArenaHasFiveStoreysAndValidates()
        {
            var spec = StageSpec.ById(CrucibleForge.ArenaName);
            Assert.IsNotNull(spec);
            Assert.IsTrue(spec.IsBossArena);
            Assert.AreEqual(5, spec.Storeys);
            Assert.AreEqual(5, map.Storeys);
            CollectionAssert.IsEmpty(StageValidator.Validate(spec, false), "the validator finds nothing wrong");
            Assert.AreEqual(CrucibleForge.Floor(4), map.FloorBelow(-14f, 66f), 1e-3f, "storey 5 starts with a floor to burn away");
        }

        [Test]
        public void EveryPhaseWaitsForWickToClimbToItsStoreyAndTheBossHurtsOnlyByItsParts()
        {
            var boss = Make();
            Assert.IsTrue(boss.Def.ContactFromParts);
            Assert.IsFalse(boss.ContactWith(new Rect(-0.5f, 9.5f, 1f, 1f)), "its middle is empty air: Wick is hurt by the arms, not the box");
            HurtPartsOf(boss, "elbowL", "elbowR");
            Run(boss, 10f, () => boss.PhaseIndex == 1 && !boss.Staggering);
            var pour = (CrucibleForge.Pour)boss.Phase;
            stage.Fired.Clear();
            stage.Told.Clear();
            Run(boss, 5f, () => false); // Wick is still on the ground storey
            Assert.AreEqual(0, stage.Told.Count, "the pour does not start while Wick is a storey below");
            WickOnStorey(1);
            Assert.IsTrue(Run(boss, 5f, () => pour.Passes > 0 || stage.Told.Count > 0), "it starts once he is up");
        }

        // ------------------------------------------------------------------ the lava

        [Test]
        public void TheLavaRisesFromUnderTheGroundAndStopsAtTheBottomOfStoreyFive()
        {
            var boss = Make();
            Assert.IsFalse(stage.Arena.HazardActive, "it has not woken yet");
            boss.Tick(Dt, Wick, true);
            Assert.IsTrue(stage.Arena.HazardActive, "the back wall wakes up and the lava starts");
            Assert.AreEqual(Tuning.I.forgeLavaStart, stage.Arena.HazardY, 0.05f, "from under the ground");
            Assert.Less(stage.Arena.HazardY, 0f, "storey 1 is dry at first");
            float last = stage.Arena.HazardY;
            bool rising = false;
            for (int i = 0; i < 4000 && !stage.Arena.HazardStopped; i++)
            {
                stage.Arena.Tick(1f);
                Assert.GreaterOrEqual(stage.Arena.HazardY, last, "the lava never drops");
                if (stage.Arena.HazardY > last) rising = true;
                last = stage.Arena.HazardY;
            }
            Assert.IsTrue(rising);
            Assert.IsTrue(stage.Arena.HazardStopped, "it stops");
            Assert.AreEqual(4f * StageMap.StoreyRows, stage.Arena.HazardY, 1e-3f, "at the bottom of storey 5");
            Assert.AreEqual(CrucibleForge.LavaStop, stage.Arena.HazardY, 1e-3f);
            stage.Arena.Tick(100f);
            Assert.AreEqual(CrucibleForge.LavaStop, stage.Arena.HazardY, 1e-3f, "and stays there");
            Assert.IsTrue(stage.Arena.HazardHurts(new Rect(0f, 55f, 1f, 1.47f)), "storey 4's floor is lava");
            Assert.IsFalse(stage.Arena.HazardHurts(new Rect(0f, 57f, 1f, 1.47f)), "storey 5's floor surface is not");
        }

        [Test]
        public void TheLavaRisesSlowEnoughThatTheFightFitsItsClock()
        {
            float seconds = (CrucibleForge.LavaStop - Tuning.I.forgeLavaStart) / Tuning.I.forgeLavaSpeed;
            Assert.Less(seconds, Tuning.I.forgeClock, "the lava reaches its stop before the storm clock ends");
            Assert.Greater(-Tuning.I.forgeLavaStart / Tuning.I.forgeLavaSpeed, 45f, "Wick has at least 45 s of dry ground in storey 1");
        }

        // ------------------------------------------------------------------ phase 1: hammers

        [Test]
        public void TheElbowsAreClosedUntilASlamAndEachHasItsOwnHealth()
        {
            var boss = Make();
            var elbow = boss.Part("elbowL");
            Assert.IsTrue(elbow.HasHealth);
            Assert.AreEqual(Tuning.I.forgeElbowHp, elbow.MaxHp);
            Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Around(elbow.World(boss).center), 1, elbow.World(boss).center), "a closed elbow is armour");
            Assert.AreEqual(Tuning.I.forgeElbowHp, elbow.Hp);
            Assert.AreEqual(2f * Tuning.I.forgeElbowHp / (float)(2 * Tuning.I.forgeElbowHp), boss.Phase.Fill(boss), 1e-4f);
        }

        [Test]
        public void ASlamBreaksThePlatformUnderWickAndRaisesASpikeStripAndTheElbowGlowsForTwoSeconds()
        {
            var boss = Make();
            var hammers = (CrucibleForge.Hammers)boss.Phase;
            stage.WickBox = new Rect(-10.5f, 4f, 1f, 1.47f); // on the left platform, surface 4
            int platformCol = StageMap.Col(-10f);
            Assert.AreNotEqual(TileKind.Empty, map.Get(platformCol, 3).kind, "a platform stands under him");
            Assert.AreEqual(0, map.spikes.Count);

            Assert.IsTrue(Run(boss, 10f, () => hammers.Slams > 0), "a slam lands");
            var shadow = stage.Told.First(t => t.kind == TellKind.RedShadow);
            Assert.GreaterOrEqual(shadow.lead, Tuning.I.bossTellMin, "its red shadow shows first");
            Assert.IsTrue(shadow.area.Contains(new Vector2(-10f, shadow.area.center.y)) || Mathf.Abs(shadow.area.center.x + 10f) < 1f, "the shadow is where he stood");
            for (int dc = -1; dc <= 1; dc++)
                Assert.AreEqual(TileKind.Empty, map.Get(platformCol + dc, 3).kind, "the slam broke the platform under it");
            Assert.AreNotEqual(TileKind.Empty, map.Get(platformCol - 2, 3).kind, "but not the rest of it");
            Assert.Greater(map.spikes.Count, 0, "a spike strip rises");
            Assert.AreEqual(-1, map.spikes[0].row, "on the floor under the broken platform");
            Assert.IsTrue(stage.Fired.Any(l => l.kind == BulletKind.Wave && l.velocity.x < 0f), "a ground wave goes left");
            Assert.IsTrue(stage.Fired.Any(l => l.kind == BulletKind.Wave && l.velocity.x > 0f), "and right");
            Assert.IsTrue(stage.Fired.Any(l => l.kind == BulletKind.Aimed && l.velocity.y > 0f), "and a fan of sparks goes up");

            var arm = boss.Part("headL") != null ? "elbowL" : "elbowR";
            var elbow = boss.Part(arm);
            Assert.IsTrue(elbow.Open, "the elbow glows after the slam");
            var at = elbow.World(boss).center;
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(at), 1, at), "and takes a shot");
            Assert.AreEqual(Tuning.I.forgeElbowHp - 1, elbow.Hp);
            float open = 0f;
            Run(boss, 4f, () => { if (elbow.Open) open += Dt; return !elbow.Open; });
            Assert.AreEqual(Tuning.I.forgeSlamRest, open, 0.15f, "it glows for 2 s");
        }

        [Test]
        public void ASlamOnTheFloorRaisesTheStripThereAndLeavesTheFloor()
        {
            var boss = Make();
            var hammers = (CrucibleForge.Hammers)boss.Phase;
            stage.WickBox = new Rect(-6.5f, 0f, 1f, 1.47f); // open floor, no platform over him
            Assert.IsTrue(Run(boss, 10f, () => hammers.Slams > 0));
            Assert.Greater(map.spikes.Count, 0);
            Assert.AreEqual(-1, map.spikes[0].row);
            Assert.IsFalse(map.IsGap(StageMap.Col(-6.5f)), "the floor is never broken");
        }

        [Test]
        public void BreakingBothElbowsWinsThePhaseAndOpensTheFirstHatch()
        {
            var boss = Make();
            Assert.IsFalse(boss.Phase.Done(boss));
            HurtPartsOf(boss, "elbowL");
            Assert.IsFalse(boss.Phase.Done(boss), "one elbow is not enough");
            Assert.AreEqual(0.5f, boss.Phase.Fill(boss), 1e-4f);
            HurtPartsOf(boss, "elbowR");
            Assert.IsTrue(boss.Phase.Done(boss));
            Assert.AreEqual(0, boss.Phase.opensHatch);
            Assert.IsTrue(Run(boss, 10f, () => boss.PhaseIndex == 1 && !boss.Staggering), "the pour starts after the stagger");
            boss.Phase.OnBreak(boss);
        }

        [Test]
        public void OnTheHardRoadBothHammersComeDownTogether()
        {
            var boss = Make(hard: true);
            var hammers = (CrucibleForge.Hammers)boss.Phase;
            stage.WickBox = new Rect(-6.5f, 0f, 1f, 1.47f);
            Assert.IsTrue(Run(boss, 10f, () => stage.Told.Count(t => t.kind == TellKind.RedShadow) >= 2), "two shadows are lit at once");
            Run(boss, 3f, () => hammers.Slams >= 2);
            Assert.GreaterOrEqual(hammers.Slams, 2);
            Assert.AreEqual(Mathf.CeilToInt(Tuning.I.forgeElbowHp * Tuning.I.hardBossHpScale), boss.Part("elbowL").MaxHp, "the elbows are tougher");
        }

        // ------------------------------------------------------------------ phase 2: pour

        [Test]
        public void TheCoreIsClosedUntilThePourIsSteeredIntoTheVatThenOpensForFourSeconds()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var pour = (CrucibleForge.Pour)boss.Phase;
            var core = boss.Part("core");
            Assert.IsFalse(core.Open);
            var at = core.World(boss).center;
            Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Around(at), 1, at), "a closed core clinks");
            Assert.AreEqual(12, boss.PhaseHp);

            Assert.IsTrue(Run(boss, 20f, () => pour.Passes >= 2), "it pours");
            Assert.AreEqual(0, pour.Lane, "with no valve turned the pour runs along the first lane");
            Assert.IsFalse(core.Open, "and the core stays shut");

            // Turn the valves one by one (each hit once), and the pour moves one lane over each time.
            for (int i = 0; i < 3; i++)
            {
                var valve = boss.Part("valve" + i);
                var v = valve.World(boss).center;
                Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(v), 1, v), "a valve turns when it is shot");
                Assert.IsTrue(valve.Broken);
                Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Around(v), 1, v), "and clinks once it is turned");
                Assert.AreEqual(i + 1, pour.Turned(boss));
                if (i < 2)
                {
                    int passes = pour.Passes;
                    Assert.IsTrue(Run(boss, 30f, () => pour.Passes > passes + 1), "it pours again (a pass that began after the valve turned)");
                    Assert.AreEqual(i + 1, pour.Lane, "one lane over for each valve turned");
                    Assert.IsFalse(core.Open, "short of the vat the core stays shut");
                }
            }

            Assert.IsTrue(Run(boss, 20f, () => core.Open), "all three turned: the pour runs into the vat and the crucible cracks open");
            Assert.AreEqual(CrucibleForge.Pour.VatLane, pour.Lane);
            Assert.IsTrue(pour.Cracked);
            float open = 0f;
            int hp = boss.PhaseHp;
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(at), 1, at), "the open core takes a shot");
            Assert.AreEqual(hp - 1, boss.PhaseHp);
            Run(boss, 8f, () => { if (core.Open) open += Dt; return !core.Open; });
            Assert.AreEqual(Tuning.I.forgeCoreOpen, open + Dt, 0.15f, "for 4 s");
            Assert.AreEqual(4f, Tuning.I.forgeCoreOpen, 1e-4f);
            Assert.IsFalse(core.Open, "then it shuts");
            Assert.AreEqual(0, pour.Turned(boss), "and the valves swing back");
            Assert.IsTrue(boss.Part("valve0").Vulnerable);
        }

        [Test]
        public void TwoValvesTurnedNeverReachTheVat()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var pour = (CrucibleForge.Pour)boss.Phase;
            foreach (int i in new[] { 0, 1 })
            {
                var v = boss.Part("valve" + i).World(boss).center;
                BossFight.Hit(boss, Around(v), 1, v);
            }
            Assert.IsFalse(Run(boss, 25f, () => boss.Part("core").Open), "two of three is a lane short of the vat");
            Assert.AreEqual(2, pour.Lane);
            Assert.AreEqual(0, pour.Cracks);
        }

        [Test]
        public void ThePourThrowsDropsAtWickAndDropsAGloopFromTheTopMiddlePipe()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var pour = (CrucibleForge.Pour)boss.Phase;
            stage.Fired.Clear();
            stage.Told.Clear();
            int pipes = 0;
            stage.Arena.OnPipe = _ => pipes++;
            Assert.IsTrue(Run(boss, 12f, () => pour.Passes >= 2 && pipes >= 1 && stage.Fired.Any(l => l.kind == BulletKind.Aimed)));
            Assert.IsTrue(stage.Fired.Any(l => l.kind == BulletKind.Stream), "a stream sweeps");
            Assert.IsTrue(stage.Told.Any(t => t.kind == TellKind.RedShadow && t.lead >= Tuning.I.bossTellMin), "every pass is told first");
        }

        [Test]
        public void ThePourOnTheHardRoadThrowsOneMoreDrop()
        {
            var normal = Make();
            ToPhase(normal, 1);
            int calm = CountDropsInOneVolley(normal);
            Reset();
            var hard = Make(hard: true);
            ToPhase(hard, 1);
            Assert.AreEqual(calm + 1, CountDropsInOneVolley(hard));
        }

        int CountDropsInOneVolley(Boss boss)
        {
            stage.Fired.Clear();
            Run(boss, 6f, () => stage.Fired.Any(l => l.kind == BulletKind.Aimed));
            Run(boss, 1f, () => false);
            return stage.Fired.Count(l => l.kind == BulletKind.Aimed);
        }

        // ------------------------------------------------------------------ phase 3: bellows

        [Test]
        public void EachBellowsHasItsGrillOpenBetweenBreathsAndShutDuringOne()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var bellows = (CrucibleForge.Bellows)boss.Phase;
            var part = boss.Part("bellows1");
            Assert.AreEqual(Tuning.I.forgeBellowsHp, part.MaxHp);
            Assert.IsTrue(part.Open, "its grill starts open");
            bool sawShut = false, sawBreath = false;
            Run(boss, 20f, () =>
            {
                if (bellows.Breathing(1))
                {
                    sawBreath = true;
                    Assert.IsFalse(part.Open, "the grill is shut during a breath");
                    var at = part.World(boss).center;
                    Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Around(at), 1, at));
                }
                else if (!part.Open) sawShut = true;
                return sawBreath;
            });
            Assert.IsTrue(sawShut, "the grill shuts for the tell");
            Assert.IsTrue(sawBreath);
            Assert.IsTrue(stage.Fired.Any(l => l.kind == BulletKind.Stream), "a fire column rises");
            Assert.IsTrue(stage.Told.Any(t => t.kind == TellKind.DustColumn && t.lead >= Tuning.I.bossTellMin), "told by dust first");
            Assert.IsTrue(Run(boss, 10f, () => part.Open), "and opens again after the breath");
        }

        [Test]
        public void TheFireColumnRisesFromTheVentNearestWick()
        {
            var boss = Make();
            ToPhase(boss, 2);
            stage.WickBox = new Rect(8f, CrucibleForge.Floor(2), 1f, 1.47f);
            stage.Fired.Clear();
            Assert.IsTrue(Run(boss, 12f, () => stage.Fired.Any(l => l.kind == BulletKind.Stream)));
            var column = stage.Fired.First(l => l.kind == BulletKind.Stream);
            Assert.AreEqual(9f, column.position.x, 0.5f, "the vent at x = 9 is nearest to him");
            Assert.AreEqual(CrucibleForge.Floor(2), column.position.y, 1e-3f);
            Assert.AreEqual(-9f, CrucibleForge.Bellows.NearestVent(-12f), 1e-4f);
            Assert.AreEqual(0f, CrucibleForge.Bellows.NearestVent(1f), 1e-4f);
        }

        [Test]
        public void ThePhaseEndsWhenAllThreeBellowsAreSilentAndOnTheHardRoadTheyBreatheFaster()
        {
            var boss = Make();
            ToPhase(boss, 2);
            Assert.IsFalse(boss.Phase.Done(boss));
            HurtPartsOf(boss, "bellows0", "bellows1");
            Assert.IsFalse(boss.Phase.Done(boss), "two silent is not enough");
            Assert.AreEqual(1f / 3f, boss.Phase.Fill(boss), 0.02f);
            HurtPartsOf(boss, "bellows2");
            Assert.IsTrue(boss.Phase.Done(boss));
            Assert.AreEqual(2, boss.Phase.opensHatch);
            Assert.Less(Tuning.I.forgeBellowsSilentHard, Tuning.I.forgeBellowsSilent, "faster on the hard road");
        }

        // ------------------------------------------------------------------ phase 4: quench

        [Test]
        public void TheCoreFliesShutAndOpensForThreeSecondsAfterEachLanding()
        {
            var boss = Make();
            ToPhase(boss, 3);
            var quench = (CrucibleForge.Quench)boss.Phase;
            var core = boss.Part("core");
            Assert.AreEqual(14, boss.PhaseHp);
            Assert.IsFalse(core.Open);
            bool flewShut = true;
            Assert.IsTrue(Run(boss, 20f, () =>
            {
                if (quench.Flying && core.Open) flewShut = false;
                return quench.Landed;
            }), "it lands");
            Assert.IsTrue(flewShut, "it is armour in flight");
            Assert.IsTrue(core.Open, "and open after the landing");
            Assert.AreEqual(1, quench.Landings);
            var spot = CrucibleForge.Quench.Spots[quench.SpotIndex];
            Assert.AreEqual(spot.Centre.x, boss.Centre.x, 1e-3f, "on a platform's edge");
            Assert.AreEqual(spot.Centre.y, boss.Centre.y, 1e-3f);
            var at = core.World(boss).center;
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(at), 1, at));
            float open = 0f;
            Run(boss, 6f, () => { if (core.Open) open += Dt; return !core.Open; });
            Assert.AreEqual(3f, Tuning.I.forgeLandOpen, 1e-4f);
            Assert.AreEqual(Tuning.I.forgeLandOpen, open + Dt, 0.15f, "for 3 s");
            Assert.IsFalse(core.Open);
            int landed = quench.Landings;
            Assert.IsTrue(Run(boss, 20f, () => quench.Landings > landed), "then it flies to the next");
            Assert.AreNotEqual(spot.Name, CrucibleForge.Quench.Spots[quench.SpotIndex].Name, "a different edge");
        }

        [Test]
        public void ASpiralTurnsBetweenLandingsAndGloopsDropFromTheCornerPipes()
        {
            var boss = Make();
            ToPhase(boss, 3);
            stage.Fired.Clear();
            var spots = new List<PipeSpot>();
            stage.Arena.OnPipe = p => spots.Add(p.spot);
            Run(boss, 12f, () => spots.Count >= 2);
            Assert.GreaterOrEqual(stage.Fired.Count(l => l.kind == BulletKind.Aimed), Tuning.I.forgeSpiralArms, "a spiral");
            CollectionAssert.Contains(spots, PipeSpot.TopLeft);
            CollectionAssert.Contains(spots, PipeSpot.TopRight);
        }

        [Test]
        public void EveryLandingIsOverOpenAirWithAFloorToShootFromAndTheFloorBurnsAwayWhenThePhaseEnds()
        {
            foreach (var spot in CrucibleForge.Quench.Spots)
            {
                var c = spot.Centre;
                int col = StageMap.Col(spot.EdgeX + spot.Dir * 0.9f); // under the overhang
                Assert.AreEqual(CrucibleForge.Floor(3), map.FloorBelow(spot.EdgeX + spot.Dir * 0.9f, c.y - 1f), 1e-3f, spot.Name + ": nothing between the overhang and the floor");
                Assert.AreNotEqual(TileKind.Empty, map.Get(StageMap.Col(spot.EdgeX - spot.Dir * 0.5f), Mathf.RoundToInt(spot.Surface) - 1).kind, spot.Name + ": the platform is under its edge");
                Assert.IsTrue(col >= 0 && col < StageMap.Cols);
            }
            var boss = Make();
            ToPhase(boss, 3);
            int row = 4 * StageMap.StoreyRows;
            Assert.AreNotEqual(TileKind.Empty, map.Get(5, row).kind, "storey 5's floor is there before");
            boss.Phase.OnBreak(boss);
            Assert.AreEqual(TileKind.Empty, map.Get(5, row).kind, "burned away");
            Assert.AreEqual(TileKind.Empty, map.Get(CrucibleForge.Heart.IslandFrom - 1, row).kind);
            Assert.AreNotEqual(TileKind.Empty, map.Get(CrucibleForge.Heart.IslandFrom, row).kind, "except the arrival island");
            Assert.IsTrue(map.Get(29, row).ladder, "with the ladder's tile");
            Assert.AreEqual(3, boss.Phase.opensHatch);
        }

        // ------------------------------------------------------------------ phase 5: heart

        [Test]
        public void TheHeartIsAllCoreAlwaysOpenWithEighteenHealthAndIsTheLastPhase()
        {
            var boss = Make();
            ToPhase(boss, 4);
            Assert.IsTrue(boss.IsLastPhase);
            Assert.AreEqual(18, boss.PhaseHp);
            var core = boss.Part("core");
            Assert.IsTrue(core.IsCore && core.Open);
            Run(boss, 5f, () => false);
            Assert.IsTrue(core.Open, "it never shuts");
            var at = core.World(boss).center;
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(at), 1, at));
            Assert.AreEqual(17, boss.PhaseHp);
            Assert.AreEqual(-1, boss.Phase.opensHatch);
            boss.Damage(boss.PhaseHp);
            Run(boss, 1f, () => false);
            Assert.LessOrEqual(boss.Hp, 0, "the last phase ending is the defeat");
        }

        [Test]
        public void TheHeartFiresASpiralBurstsAndRingsAndComesFasterAsItsHealthFalls()
        {
            var boss = Make();
            ToPhase(boss, 4);
            var heart = (CrucibleForge.Heart)boss.Phase;
            Assert.AreEqual(1f, heart.Rate(boss), 1e-4f);
            Assert.IsTrue(Run(boss, 20f, () => heart.SpiralVolleys >= 3 && heart.Bursts >= 1 && heart.RingCount >= 1), "a spiral, an aimed burst and a ring");
            boss.Damage(boss.PhaseHp - 1);
            Assert.AreEqual(1f + Tuning.I.forgeHeartRamp * (17f / 18f), heart.Rate(boss), 1e-3f, "almost twice as fast on its last health");
        }

        [Test]
        public void TheHardRoadAddsASecondSpiralTurningTheOtherWay()
        {
            var calm = Make();
            ToPhase(calm, 4);
            var h = (CrucibleForge.Heart)calm.Phase;
            Run(calm, 4f, () => false);
            int calmVolleys = h.SpiralVolleys;
            Reset();
            var hard = Make(hard: true);
            ToPhase(hard, 4);
            var hh = (CrucibleForge.Heart)hard.Phase;
            Run(hard, 4f, () => false);
            Assert.Greater(hh.SpiralVolleys, calmVolleys * 3 / 2, "twice the spirals on the hard road (and a faster rate)");
        }

        // ------------------------------------------------------------------ the whole fight

        [Test]
        public void ThePhasesRunInOrderOnFiveStoreysAndEachStartsInItsOwn()
        {
            var boss = Make();
            var storeyOf = new List<int>();
            for (int p = 0; p < 5; p++)
            {
                ToPhase(boss, p);
                WickOnStorey(p);
                Run(boss, 0.5f, () => false);
                storeyOf.Add(map.StoreyOf(boss.Centre.y));
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, storeyOf, "the boss moves up a storey each phase");
            Assert.AreEqual(5, boss.Phases.Count);
        }
    }
}
