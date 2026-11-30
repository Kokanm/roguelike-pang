using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Bubblewright.Tests
{
    /// <summary>
    /// The Whiteout, the World 4 boss: a charge crushes the low ledges and not the high ones, the freeze beam leaves ice
    /// blocks that melt after 10 s, three frozen coolant pods open the reactor for 4 s, the phase 3 exhaust blast hurts
    /// directly above the exhaust only, and the gallery arena validates. The fight runs against a fake stage (no scene),
    /// with the real Tells ticking its attacks.
    /// </summary>
    public class WhiteoutTests
    {
        const float Dt = 1f / 60f;

        GameObject root;
        StageMap previousMap;
        StageMap map;
        FakeStage stage;

        /// <summary>What a phase asks of the stage, recorded, with the real tell timer so a telegraphed attack fires when it is due.</summary>
        sealed class FakeStage : IBossStage
        {
            public StageMap Map { get; set; }
            public ArenaEvents Arena { get; set; }
            public Rect WickBox { get; set; } = new Rect(-10f, 0f, 1f, 1.47f);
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
            root = new GameObject("WhiteoutTests");
            previousMap = Game.Map;
            map = StageSpec.ById(Whiteout.ArenaName).Build(false).map;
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
            var boss = Boss.Create(root.transform, new Whiteout(), Themes.ForWorld(4), hard);
            boss.Stage = stage;
            boss.OnPhaseBreak = _ => stage.Tells.Clear(); // what Game does at a phase break
            for (int i = 0; i < 600 && !boss.Entered; i++) boss.Tick(Dt, Vector2.zero, false);
            Assert.IsTrue(boss.Entered);
            return boss;
        }

        Vector2 Wick => stage.WickBox.center;

        /// <summary>Runs the fight for up to seconds, stopping as soon as until says so. Returns whether it did.</summary>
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

        /// <summary>Takes the current phase's health, then runs until the next phase has started.</summary>
        void ToPhase(Boss boss, int phase)
        {
            while (boss.PhaseIndex < phase)
            {
                int now = boss.PhaseIndex;
                boss.Damage(boss.PhaseHp);
                Assert.IsTrue(Run(boss, 10f, () => boss.PhaseIndex > now && !boss.Staggering), "the next phase should start after the stagger");
            }
        }

        static Rect Around(Vector2 p) => new Rect(p.x - 0.1f, p.y - 0.1f, 0.2f, 0.2f);

        BossPart Reactor(Boss boss) => boss.Part("reactor");

        // ------------------------------------------------------------------ the def and the arena

        [Test]
        public void TheWhiteoutIsTheWorldFourBossWithThreePhasesOfEightTenAndTen()
        {
            var def = BossDef.ForWorld(4);
            Assert.IsInstanceOf<Whiteout>(def);
            Assert.AreEqual("THE WHITEOUT", def.Name.ToUpperInvariant());
            Assert.AreEqual(Whiteout.ArenaName, def.ArenaId);
            CollectionAssert.AreEqual(new[] { 8, 10, 10 }, def.CreatePhases(false).Select(p => p.hp).ToArray());
            Assert.AreEqual(Mathf.CeilToInt(8 * Tuning.I.hardBossHpScale), def.CreatePhases(true)[0].hp);
            Assert.AreEqual(240f, def.Clock, 1e-4f);
        }

        [Test]
        public void TheGalleryArenaValidates()
        {
            var errors = StageValidator.Validate(StageSpec.ById(Whiteout.ArenaName), false);
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void TheReactorsRestingSpotsLineUpWithTheWindowsInTheGallery()
        {
            var spots = new Whiteout().CoreSpots;
            Assert.AreEqual(2, spots.Count);
            foreach (var spot in spots)
            {
                // Open air from the reactor up to the ceiling cap: nothing solid on its column from its height up.
                int c = StageMap.Col(spot.x);
                for (int r = StageMap.Row(spot.y); r < StageMap.StoreyRows - 1; r++)
                    Assert.IsFalse(map.IsSolid(c, r), $"the column at x {spot.x} is blocked at row {r}");
            }
        }

        [Test]
        public void OnlyTheReactorTakesDamageAndOnlyWhileItIsOpen()
        {
            var boss = Make();
            int hp = boss.Hp;
            foreach (var part in boss.Parts.Where(p => p.Name != "reactor"))
            {
                var at = part.World(boss).center;
                Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Around(at), 1, at), part.Name + " is armour");
            }
            Assert.AreEqual(hp, boss.Hp);

            var reactor = Reactor(boss);
            var spot = reactor.World(boss).center;
            Assert.IsTrue(reactor.Open, "the reactor is open while it crosses the floor");
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(spot), 1, spot));
            Assert.AreEqual(hp - 1, boss.Hp);
            reactor.Open = false;
            Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Around(spot), 1, spot), "a closed reactor is armour");
        }

        // ------------------------------------------------------------------ Kokan's play-test: the start, the halts, phase 2's reach

        [Test]
        public void WickStartsUpOnTheGalleryWhereTheTankCannotTouchHim()
        {
            var plan = StageSpec.ById(Whiteout.ArenaName).Build(false);
            var start = plan.wickPosition;
            Assert.GreaterOrEqual(start.y, 9f - 1e-4f, "he stands on the gallery");
            Assert.AreEqual(TileKind.Solid, map.Get(StageMap.Col(start.x), 8).kind);
            var wick = new Rect(start.x - 0.5f, start.y, 1f, 1.47f);
            stage.WickBox = wick;
            var boss = Boss.Create(root.transform, new Whiteout(), Themes.ForWorld(4));
            boss.Stage = stage;
            for (int i = 0; i < 600 && !boss.Entered; i++)
            {
                boss.Tick(Dt, wick.center, false);
                Assert.IsFalse(boss.ContactWith(wick), "the entrance never touches him");
            }
            Assert.IsFalse(Run(boss, 12f, () => boss.ContactWith(wick)), "nor does phase 1");
        }

        [Test]
        public void EachCrossingHaltsWithTheReactorUnderAWindow()
        {
            var boss = Make();
            var assault = (Whiteout.Assault)boss.Phase;
            for (int halts = 1; halts <= 2; halts++)
            {
                int want = halts;
                Assert.IsTrue(Run(boss, 25f, () => assault.Halted && assault.Halts == want), "halt " + halts);
                var reactor = Reactor(boss);
                Assert.IsTrue(reactor.Open);
                var r = reactor.World(boss);
                for (int c = StageMap.Col(r.xMin + 0.01f); c <= StageMap.Col(r.xMax - 0.01f); c++)
                    Assert.IsFalse(map.IsSolid(c, 8), $"the gallery is open above the reactor (column {c})");
                Assert.IsTrue(Run(boss, Tuning.I.whiteoutHaltTime + 0.2f, () => !assault.Halted), "then it rolls on");
            }
        }

        [Test]
        public void TheFrostShellsComeUpToTheGalleryWhenWickIsOnIt()
        {
            var boss = Make();
            stage.WickBox = new Rect(-7.5f, 9f, 1f, 1.47f);
            Assert.IsTrue(Run(boss, 10f, () => stage.Told.Any(t => t.kind == TellKind.RedShadow)));
            Assert.IsTrue(stage.Told.Where(t => t.kind == TellKind.RedShadow).All(t => Mathf.Approximately(t.area.yMin, 9f)), "the shadow is on the gallery");
            Assert.IsTrue(Run(boss, 2f, () => stage.Fired.Any(l => l.kind == BulletKind.Shell)));
            var shell = stage.Fired.First(l => l.kind == BulletKind.Shell);
            var f = Bullet.Flight.FromLaunch(shell);
            float top = f.position.y;
            for (int i = 0; i < 300 && !f.done; i++) { f.Step(Dt); top = Mathf.Max(top, f.position.y); }
            Assert.Greater(top, 9.5f, "it arcs over the gallery");
            Assert.AreEqual(9f, f.position.y, 0.6f, "and comes down on it");
        }

        [Test]
        public void InPhaseTwoTheLadderIsClearAndTheReactorIsUnderTheWindowBesideItsTop()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var siege = (Whiteout.Siege)boss.Phase;
            Assert.IsTrue(Run(boss, 10f, () => siege.Anchored));
            Assert.IsTrue(boss.Flip, "it backs in, rear to the room");
            float ladderX = StageMap.CenterX(14);
            Assert.IsTrue(map.Get(14, 0).ladder);
            foreach (var part in boss.Parts)
                Assert.Greater(part.World(boss).xMin, ladderX + 0.5f, part.Name + " leaves the ladder clear");
            var r = Reactor(boss).World(boss);
            for (int c = StageMap.Col(r.xMin + 0.01f); c <= StageMap.Col(r.xMax - 0.01f); c++)
                Assert.IsFalse(map.IsSolid(c, 8), $"the gallery is open above the reactor (column {c})");
            Assert.Less(r.xMin - (ladderX + 0.5f), 4f, "a few steps from the ladder top");
            Assert.Less(Whiteout.BeamOrigin(boss).x, Reactor(boss).World(boss).xMin, "the beam comes out of its rear, toward the pods");
            Assert.IsTrue(siege.Pods.All(p => p.X < ladderX), "the pods stand left of the ladder, in front of the beam");
        }

        // ------------------------------------------------------------------ phase 1: a charge crushes low ledges, not high ones

        [Test]
        public void ACrushBreaksTheLowLedgesAndLeavesTheGalleryAndItsLadder()
        {
            Assert.AreNotEqual(TileKind.Empty, map.Get(28, 1).kind, "the right mound starts solid");
            Assert.AreNotEqual(TileKind.Empty, map.Get(2, 1).kind, "the left mound starts solid");
            int gallery = Enumerable.Range(0, StageMap.Cols).Count(c => map.Get(c, 8).kind != TileKind.Empty);
            Assert.Greater(gallery, 20);

            int broken = Whiteout.Crush(stage.Arena, map, -16f, 16f);

            Assert.Greater(broken, 0);
            for (int c = 0; c < StageMap.Cols; c++)
                for (int r = 0; r < Tuning.I.whiteoutCrushRows; r++)
                    Assert.AreEqual(TileKind.Empty, map.Get(c, r).kind, $"({c},{r}) is in the hull's rows and goes");
            Assert.AreEqual(gallery, Enumerable.Range(0, StageMap.Cols).Count(c => map.Get(c, 8).kind != TileKind.Empty), "the gallery on row 8 stays");
            Assert.IsTrue(map.Get(14, 3).ladder, "a ladder stays when its tile is crushed");
            Assert.IsTrue(map.Get(14, 8).ladder, "the ladder top stays");
        }

        [Test]
        public void ACrushOnlyBreaksTheColumnsUnderTheHull()
        {
            Whiteout.Crush(stage.Arena, map, 8f, 16f);
            Assert.AreEqual(TileKind.Empty, map.Get(28, 1).kind, "the right mound is under the hull");
            Assert.AreNotEqual(TileKind.Empty, map.Get(2, 1).kind, "the left mound is not");
        }

        [Test]
        public void ItsFirstPassCrushesTheLeftMoundAndTheGalleryStays()
        {
            var boss = Make();
            var assault = (Whiteout.Assault)boss.Phase;
            int gallery = Enumerable.Range(0, StageMap.Cols).Count(c => map.Get(c, 8).kind != TileKind.Empty);
            Assert.AreNotEqual(TileKind.Empty, map.Get(2, 1).kind);
            Assert.IsTrue(Run(boss, 20f, () => assault.Charges >= 1), "it crosses the floor and goes off the far side");
            Assert.AreEqual(TileKind.Empty, map.Get(2, 1).kind, "the mound it rolled over is gone");
            Assert.AreEqual(TileKind.Empty, map.Get(7, 0).kind, "and so is the step");
            Assert.AreEqual(gallery, Enumerable.Range(0, StageMap.Cols).Count(c => map.Get(c, 8).kind != TileKind.Empty), "the high ledges are not crushed");
        }

        [Test]
        public void ItComesBackAfterAnEdgeGlowAndTheReactorIsOpenOnlyWhileItCrosses()
        {
            var boss = Make();
            var assault = (Whiteout.Assault)boss.Phase;
            Assert.IsTrue(Run(boss, 20f, () => assault.Charges >= 1));
            Assert.IsFalse(Reactor(boss).Open, "shut while it is out of sight");
            Assert.IsTrue(boss.Hidden);
            Assert.IsTrue(Run(boss, 10f, () => assault.Crossing && !boss.Hidden), "then it charges again");
            Assert.IsTrue(stage.Told.Any(t => t.kind == TellKind.EdgeGlow && t.lead >= Tuning.I.bossTellMin), "an edge glow came first");
            Assert.IsTrue(Reactor(boss).Open);
        }

        [Test]
        public void ItFiresFrostShellsInPairsThatLeaveIceWhereTheyLand()
        {
            var boss = Make();
            Assert.IsTrue(Run(boss, 20f, () => stage.Fired.Count(l => l.kind == BulletKind.Shell) >= 2));
            Assert.GreaterOrEqual(stage.Told.Count(t => t.kind == TellKind.RedShadow && t.lead >= Tuning.I.bossTellMin), 2, "each shell had a red shadow");
            var shell = stage.Fired.First(l => l.kind == BulletKind.Shell);
            Assert.IsNotNull(shell.onLand);
            shell.onLand(new Vector2(-5.5f, 0.3f));
            Assert.AreEqual(1, stage.Arena.TempTileCount, "an ice block where it came down");
            var cell = map.Get(StageMap.Col(-5.5f), 0);
            Assert.AreEqual(Surface.Ice, cell.surface);
        }

        // ------------------------------------------------------------------ phase 2: the freeze beam, ice and the coolant pods

        [Test]
        public void TheFreezeBeamMakesIceBlocksThatMeltAfterTenSeconds()
        {
            Assert.AreEqual(10f, Tuning.I.whiteoutIceLife, 1e-4f);
            var boss = Make();
            ToPhase(boss, 1);
            stage.WickBox = new Rect(-2.7f, 0f, 1f, 1.47f); // in front of the first pod, in the beam's line
            var siege = (Whiteout.Siege)boss.Phase;
            Assert.IsTrue(Run(boss, 30f, () => stage.Arena.TempTileCount > 0), "the beam leaves ice where it ends");
            Assert.IsTrue(siege.BeamOn);

            (int c, int r) ice = default;
            for (int c = 0; c < StageMap.Cols && ice == default; c++)
                for (int r = 0; r < 9; r++)
                {
                    var cell = map.Get(c, r);
                    if (cell.kind == TileKind.Solid && cell.surface == Surface.Ice) { ice = (c, r); break; }
                }
            Assert.AreNotEqual(default((int, int)), ice, "an ice block is in the map");

            for (float t = 0f; t < Tuning.I.whiteoutIceLife - 0.5f; t += Dt) stage.Arena.Tick(Dt);
            Assert.AreEqual(TileKind.Solid, map.Get(ice.c, ice.r).kind, "still there just before ten seconds");
            for (float t = 0f; t < 1f; t += Dt) stage.Arena.Tick(Dt);
            Assert.AreEqual(TileKind.Empty, map.Get(ice.c, ice.r).kind, "melted after ten seconds");
            Assert.AreEqual(0, stage.Arena.TempTileCount);
        }

        [Test]
        public void TheBeamStopsAtTheFirstPodAndOnlyAPodItRestsOnLongEnoughCracks()
        {
            var pods = Whiteout.PodX.Select(x => new Whiteout.Pod { X = x }).ToList();
            float end = Whiteout.TraceBeam(map, -0.9f, -1, 0.74f, 0.9f, pods, out var hit);
            Assert.AreSame(pods[0], hit, "the nearest pod stops it");
            Assert.AreEqual(pods[0].Rect.xMax, end, 1e-4f);
            pods[0].Cracked = true;
            end = Whiteout.TraceBeam(map, -0.9f, -1, 0.74f, 0.9f, pods, out hit);
            Assert.AreSame(pods[1], hit, "a cracked pod no longer stops it");
            float high = Whiteout.TraceBeam(map, -0.9f, -1, 4f, 0.9f, pods, out hit);
            Assert.IsNull(hit, "a beam above the pods passes over them");
            Assert.Less(high, -15f, "and goes on to the wall");
        }

        [Test]
        public void ThreeFrozenPodsOpenTheReactorForSixSeconds()
        {
            Assert.AreEqual(6f, Tuning.I.whiteoutOverheat, 1e-4f); // the spec's 4 s, lengthened after Kokan's play-test: up the ladder in time
            var boss = Make();
            ToPhase(boss, 1);
            var siege = (Whiteout.Siege)boss.Phase;
            stage.WickBox = new Rect(-10f, 0f, 1f, 1.47f); // behind the pods, on the floor: the beam follows his height

            var spot = Reactor(boss).World(boss).center;
            Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Around(spot), 1, spot), "the reactor is shut while the pods are whole");

            bool open = Run(boss, 60f, () => Reactor(boss).Open);
            Assert.IsTrue(open, "all three pods crack and the reactor overheats");
            Assert.IsTrue(siege.Overheating);
            Assert.AreEqual(3, siege.Cracked);

            int hp = boss.Hp;
            spot = Reactor(boss).World(boss).center;
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(spot), 1, spot));
            Assert.AreEqual(hp - 1, boss.Hp);

            float openFor = 0f;
            while (Reactor(boss).Open && openFor < 10f)
            {
                boss.Tick(Dt, Wick, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
                openFor += Dt;
            }
            Assert.AreEqual(Tuning.I.whiteoutOverheat, openFor, 0.15f, "open for the whole overheat (one hit was taken)");
            Assert.IsFalse(Reactor(boss).Open);
            Assert.AreEqual(0, siege.Cracked, "the pods are whole again for the next round");
        }

        [Test]
        public void TheReactorShutsEarlyAfterEnoughHits()
        {
            var boss = Make();
            ToPhase(boss, 1);
            stage.WickBox = new Rect(-10f, 0f, 1f, 1.47f);
            Assert.IsTrue(Run(boss, 60f, () => Reactor(boss).Open));
            for (int i = 0; i < Tuning.I.whiteoutHitsPerOverheat; i++)
            {
                var spot = Reactor(boss).World(boss).center;
                Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Around(spot), 1, spot));
            }
            Assert.IsTrue(Run(boss, 1f, () => !Reactor(boss).Open), "it shuts after its hits");
        }

        [Test]
        public void ItFiresASalvoOfHomingMissilesTwoOnTheCalmRoadAndThreeOnTheHardRoad()
        {
            foreach (bool hard in new[] { false, true })
            {
                TearDown();
                SetUp();
                var boss = Make(hard);
                ToPhase(boss, 1);
                stage.WickBox = new Rect(-2.7f, 0f, 1f, 1.47f);
                stage.Fired.Clear();
                Assert.IsTrue(Run(boss, 30f, () => stage.Fired.Any(l => l.kind == BulletKind.Missile)), "hard " + hard);
                Run(boss, 2f, () => false);
                var missiles = stage.Fired.Where(l => l.kind == BulletKind.Missile).ToList();
                Assert.AreEqual(hard ? Tuning.I.whiteoutMissilesHard : Tuning.I.whiteoutMissiles, missiles.Count, "hard " + hard);
                Assert.IsTrue(missiles.All(m => m.turnRate > 0f), "they home");
                Assert.IsTrue(stage.Told.Any(t => t.kind == TellKind.EdgeGlow && t.lead >= Tuning.I.bossTellMin));
            }
        }

        // ------------------------------------------------------------------ phase 3: overdrive and the exhaust blast

        [Test]
        public void TheExhaustBlastHurtsDirectlyAboveTheExhaustOnly()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var overdrive = (Whiteout.Overdrive)boss.Phase;
            stage.Fired.Clear();
            Assert.IsTrue(Reactor(boss).Open, "the reactor stays open through phase 3");
            Assert.IsTrue(Run(boss, 30f, () => stage.Fired.Any(l => l.kind == BulletKind.Stream)), "it vents at the end of its run");
            Assert.IsTrue(overdrive.Venting);
            Assert.IsTrue(stage.Told.Any(t => t.kind == TellKind.DustColumn && t.lead >= Tuning.I.bossTellMin), "a dust column came first");

            var blast = stage.Fired.First(l => l.kind == BulletKind.Stream);
            var top = Whiteout.ExhaustTop(boss);
            Assert.AreEqual(top.x, blast.position.x, 1e-4f);
            Assert.AreEqual(top.y, blast.position.y, 1e-4f);

            Assert.IsTrue(Whiteout.BlastHurts(top, new Rect(top.x - 0.5f, top.y + 2f, 1f, 1.47f)), "directly above the exhaust it hurts");
            Assert.IsTrue(Whiteout.BlastHurts(top, new Rect(top.x - 0.5f, 11f, 1f, 1.47f)), "all the way up");
            Assert.IsFalse(Whiteout.BlastHurts(top, new Rect(top.x + 1.5f, top.y + 2f, 1f, 1.47f)), "beside the exhaust it does not");
            Assert.IsFalse(Whiteout.BlastHurts(top, new Rect(top.x - 2.5f, top.y + 2f, 1f, 1.47f)), "nor on the other side");
            Assert.IsFalse(Whiteout.BlastHurts(top, new Rect(top.x - 0.5f, top.y - 3f, 1f, 1.47f)), "nor below it");
        }

        [Test]
        public void ItVentsAtTheEndOfEveryRunRunsFasterAndTurnsTheFloorToIce()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var overdrive = (Whiteout.Overdrive)boss.Phase;
            float first = overdrive.Speed;
            Assert.IsTrue(Run(boss, 60f, () => overdrive.Passes >= 2), "it goes end to end");
            Assert.Greater(overdrive.Speed, first, "faster each pass");
            Assert.LessOrEqual(Mathf.Abs(boss.Centre.x), Tuning.I.HalfWidth - Whiteout.HalfLength + 0.01f, "it never leaves the screen");
            Assert.AreEqual(Surface.Ice, map.GetGround(StageMap.Col(0f)), "the floor its treads touched is ice (the grip patch too)");
            Assert.AreEqual(Surface.Ice, map.GetGround(11), "the grip patch under Wick's start is ice now");
            Assert.IsTrue(stage.Fired.Any(l => l.velocity.sqrMagnitude > 0f && l.kind == BulletKind.Aimed), "the turret sprays a spiral");
        }

        [Test]
        public void OnTheHardRoadPhaseThreeAddsFrostShells()
        {
            var boss = Make(hard: true);
            ToPhase(boss, 2);
            stage.Fired.Clear();
            Assert.IsTrue(Run(boss, 30f, () => stage.Fired.Any(l => l.kind == BulletKind.Shell)));
        }

        [Test]
        public void OnTheHardRoadItChargesAgainAtOnceFromTheSideItWentOff()
        {
            var boss = Make(hard: true);
            var assault = (Whiteout.Assault)boss.Phase;
            Assert.IsTrue(Run(boss, 20f, () => assault.Charges >= 1));
            Assert.IsTrue(Run(boss, 3f, () => assault.Crossing && !boss.Hidden), "with no pause but its edge glow");
            Assert.IsTrue(boss.Flip, "it went off the left, so it comes in from the left, heading right");
            Assert.Less(boss.Centre.x, 0f);
        }
    }
}
