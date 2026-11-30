using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Bubblewright.Tests
{
    /// <summary>
    /// Burrowmaw, the World 2 boss: a breach follows its dust column by 1 s, a thorn nut that lands on the head opens it for
    /// 4 s, the phase 3 floor is a full gap (falling costs a heart, as gaps do), the branches it crawls over break, and the
    /// grove arena validates. The fight runs against a fake stage (no scene), with the real Tells ticking its attacks.
    /// </summary>
    public class BurrowmawTests
    {
        const float Dt = 1f / 60f;

        GameObject root;
        StageMap previousMap;
        StageMap map;
        FakeStage stage;
        float now;

        /// <summary>What a phase asks of the stage, recorded, with the real tell timer so a telegraphed attack fires when it is due.</summary>
        sealed class FakeStage : IBossStage
        {
            public StageMap Map { get; set; }
            public ArenaEvents Arena { get; set; }
            public Rect WickBox { get; set; } = new Rect(-9.5f, 0f, 1f, 1.47f);
            public int BubblesAlive { get; set; }
            public readonly Tells Tells = new Tells(null);
            public readonly List<Launch> Fired = new List<Launch>();
            public readonly List<(TellKind kind, Rect area, float lead, float at)> Told = new List<(TellKind, Rect, float, float)>();
            public Func<float> Clock = () => 0f;
            public int Impacts;

            public void Fire(Launch[] launches) => Fired.AddRange(launches);

            public float Telegraph(TellKind kind, Rect area, float lead, Action attack)
            {
                float used = Tells.Add(kind, area, lead, attack);
                Told.Add((kind, area, used, Clock()));
                return used;
            }

            public void Impact(Vector2 at, float strength) => Impacts++;

            public void Puff(Vector2 at) { }
        }

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("BurrowmawTests");
            previousMap = Game.Map;
            map = StageSpec.ById(Burrowmaw.ArenaName).Build(false).map;
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);
            stage = new FakeStage { Map = map, Arena = new ArenaEvents(map) };
            stage.Clock = () => now;
            now = 0f;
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
            var boss = Boss.Create(root.transform, new Burrowmaw(), Themes.ForWorld(2), hard);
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
                now += Dt;
                if (until()) return true;
            }
            return false;
        }

        /// <summary>Takes the current phase's health, then runs until the next phase has started.</summary>
        void ToPhase(Boss boss, int phase)
        {
            while (boss.PhaseIndex < phase)
            {
                int now0 = boss.PhaseIndex;
                boss.Damage(boss.PhaseHp);
                Assert.IsTrue(Run(boss, 10f, () => boss.PhaseIndex > now0 && !boss.Staggering), "the next phase should start after the stagger");
            }
        }

        static Rect Around(Vector2 p) => new Rect(p.x - 0.1f, p.y - 0.1f, 0.2f, 0.2f);

        BossPart Sac(Boss boss) => boss.Part("sac");
        BossPart Head(Boss boss) => boss.Part("head");

        // ------------------------------------------------------------------ the def

        [Test]
        public void BurrowmawIsTheWorldTwoBossWithThreePhasesOfSevenSevenAndEight()
        {
            var def = BossDef.ForWorld(2);
            Assert.IsInstanceOf<Burrowmaw>(def);
            Assert.AreEqual("BURROWMAW", def.Name.ToUpperInvariant());
            Assert.AreEqual(Burrowmaw.ArenaName, def.ArenaId);
            CollectionAssert.AreEqual(new[] { 7, 7, 8 }, def.CreatePhases(false).Select(p => p.hp).ToArray());
            Assert.AreEqual(Mathf.CeilToInt(7 * Tuning.I.hardBossHpScale), def.CreatePhases(true)[0].hp);
            Assert.AreEqual(240f, def.Clock, 1e-4f);
        }

        // ------------------------------------------------------------------ phase 1: breach

        [Test]
        public void ABreachFollowsItsDustColumnByOneSecond()
        {
            var boss = Make();
            Assert.IsInstanceOf<Burrowmaw.Breach>(boss.Phase);
            Assert.IsTrue(Run(boss, 5f, () => stage.Told.Count > 0), "a dust column shows");
            var tell = stage.Told[0];
            Assert.AreEqual(TellKind.DustColumn, tell.kind);
            Assert.AreEqual(1f, Tuning.I.burrowBreachTell, 1e-4f);
            Assert.AreEqual(Tuning.I.burrowBreachTell, tell.lead, 1e-4f);
            Assert.IsTrue(boss.Hidden, "nothing breaks the floor while the column is showing");
            Assert.IsTrue(Run(boss, 3f, () => !boss.Hidden), "it breaches");
            Assert.AreEqual(tell.lead, now - tell.at, Dt * 2f, "1 s after the dust column");
            Assert.AreEqual(tell.area.center.x, boss.Centre.x, 1e-3f, "it breaches where the column stood");
        }

        [Test]
        public void ABreachNeverLandsInATrunk()
        {
            var boss = Make();
            var phase = (Burrowmaw.Breach)boss.Phase;
            for (int i = 0; i < 6; i++)
            {
                int n = phase.Breaches;
                Assert.IsTrue(Run(boss, 12f, () => phase.Breaches > n && boss.Pose == Burrowmaw.TailOut), "a leap lands");
                Assert.LessOrEqual(Mathf.Abs(boss.Centre.x), Burrowmaw.EdgeX + 1e-3f);
                stage.WickBox = new Rect(UnityEngine.Random.Range(-10f, 10f), 0f, 1f, 1.47f);
            }
        }

        [Test]
        public void TheLeapSpraysAPebbleFanFromTheTopOfItsArc()
        {
            var boss = Make();
            Assert.IsTrue(Run(boss, 8f, () => stage.Fired.Count > 0), "pebbles fly");
            Assert.AreEqual(Tuning.I.burrowPebbles, stage.Fired.Count);
            float apex = Tuning.I.burrowArcPeak + Burrowmaw.HalfWidth;
            Assert.Greater(boss.Centre.y, apex * 0.8f, "from near the top of the arc");
        }

        [Test]
        public void TheSacIsShutDuringTheClimbAndOpenOnceItDivesAndSticksOut()
        {
            var boss = Make();
            int hp = boss.Hp;
            Assert.IsTrue(Run(boss, 8f, () => !boss.Hidden && Sac(boss) != null && !Sac(boss).Open && boss.Pose == Burrowmaw.HorizSac));
            Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Sac(boss).World(boss), 1, Wick), "a shut sac is armour");
            Assert.AreEqual(hp, boss.Hp);
            Assert.IsTrue(Run(boss, 8f, () => boss.Pose == Burrowmaw.TailOut), "the tail comes out last");
            Assert.IsTrue(Sac(boss).Open);
            Assert.IsTrue(Sac(boss).Harmless, "the stuck-out tail is safe to stand beside");
            Assert.IsFalse(boss.ContactWith(Sac(boss).World(boss)), "and does not hurt Wick");
            var bark = boss.Part("stalk");
            Assert.IsNotNull(bark);
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Sac(boss).World(boss), 1, Wick));
            Assert.AreEqual(hp - 1, boss.Hp);
        }

        [Test]
        public void TheSacShutsAgainAfterItsHitsAndTheBossDivesBack()
        {
            var boss = Make();
            Assert.IsTrue(Run(boss, 8f, () => boss.Pose == Burrowmaw.TailOut));
            for (int i = 0; i < Tuning.I.burrowHitsPerOpening; i++)
                BossFight.Hit(boss, Sac(boss).World(boss), 1, Wick);
            Assert.IsTrue(Run(boss, 1f, () => boss.Hidden), "it dives after the last hit");
            Assert.IsFalse(Sac(boss).Open);
            Assert.AreEqual(HitResult.Miss, BossFight.Hit(boss, Around(boss.Centre), 1, Wick), "nothing hits a boss that is under the soil");
        }

        [Test]
        public void TheWholeBodyHurtsWhileItLeaps()
        {
            var boss = Make();
            Assert.IsTrue(Run(boss, 8f, () => !boss.Hidden && boss.Pose == Burrowmaw.HorizSac));
            Assert.IsTrue(boss.ContactWith(boss.Part("bark").World(boss)));
            Assert.IsTrue(boss.ContactWith(Head(boss).World(boss)));
            Assert.IsTrue(boss.ContactWith(Sac(boss).World(boss)));
        }

        [Test]
        public void OnTheHardRoadASecondDustColumnShowsAndOnlyOneBreaches()
        {
            var boss = Make(hard: true);
            var phase = (Burrowmaw.Breach)boss.Phase;
            Assert.IsTrue(Run(boss, 5f, () => stage.Told.Count >= 2));
            Assert.AreEqual(2, stage.Told.Count);
            Assert.AreEqual(Tuning.I.burrowBreachTell, stage.Told[0].lead, 1e-4f);
            Assert.AreEqual(Tuning.I.burrowFakeTell, stage.Told[1].lead, 1e-4f, "the fake one is a little shorter");
            Assert.AreNotEqual(stage.Told[0].area.center.x, stage.Told[1].area.center.x);
            Assert.IsTrue(Run(boss, 3f, () => !boss.Hidden));
            Assert.AreEqual(stage.Told[0].area.center.x, boss.Centre.x, 1e-3f, "it comes out of the real one");
            Assert.AreEqual(1, phase.Breaches);
            Assert.IsFalse(float.IsNaN(phase.FakeX));
        }

        [Test]
        public void ThePhaseBreaksWhenItsSevenHitsAreSpent()
        {
            var boss = Make();
            ToPhase(boss, 1);
            Assert.AreEqual(1, boss.PhaseIndex);
            Assert.IsInstanceOf<Burrowmaw.Strangle>(boss.Phase);
        }

        // ------------------------------------------------------------------ phase 2: strangle

        bool Crawling(Boss boss) => ((Burrowmaw.Strangle)boss.Phase).Crawling;

        [Test]
        public void ABranchItCrawlsOverBreaksAndTheTrunksAndLowBranchesStay()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            for (int c = 8; c <= 14; c++) Assert.AreEqual(TileKind.Solid, map.Get(c, Burrowmaw.HighRow).kind, $"branch {c} stands at first");
            Assert.IsTrue(Run(boss, 20f, () => strangle.Crawling));
            Assert.IsTrue(Run(boss, 30f, () => strangle.Passes >= 1), "it crawls the whole row");
            for (int c = 3; c <= 28; c++)
                Assert.AreEqual(TileKind.Empty, map.Get(c, Burrowmaw.HighRow).kind, $"the high branch tile at column {c} is crushed");
            for (int c = 5; c <= 11; c++) Assert.AreEqual(TileKind.Solid, map.Get(c, 3).kind, $"low branch {c} is not touched");
            for (int c = 20; c <= 26; c++) Assert.AreEqual(TileKind.Solid, map.Get(c, 3).kind);
            for (int r = 0; r <= 11; r++)
            {
                Assert.AreEqual(TileKind.Solid, map.Get(1, r).kind, "the left trunk stands");
                Assert.AreEqual(TileKind.Solid, map.Get(30, r).kind, "and the right");
            }
            Assert.IsTrue(map.Get(14, 3).ladder && map.Get(5, 3).ladder && map.Get(26, 3).ladder, "the ladders stay");
        }

        [Test]
        public void ARedShadowRunsAlongTheBranchesBeforeItCrawls()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            int before = stage.Told.Count;
            Assert.IsTrue(Run(boss, 20f, () => strangle.Crawling));
            var shadow = stage.Told.Skip(before).Where(t => t.kind == TellKind.RedShadow).ToList();
            Assert.IsNotEmpty(shadow, "the crawl is told");
            Assert.GreaterOrEqual(shadow[0].lead, Tuning.I.bossTellMin - 1e-4f);
        }

        [Test]
        public void ANutShotLooseDropsOnTheHeadWhenItCrawlsUnderAndOpensItForFourSeconds()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            Assert.AreEqual(3, strangle.NutsHanging);
            Assert.IsTrue(Run(boss, 20f, () => strangle.Crawling));
            Assert.IsFalse(Head(boss).Open, "the head is armour until a nut lands");

            var nut = strangle.NutAt(2);
            var nutPart = boss.Part("nut2");
            Assert.IsNotNull(nutPart);
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, nutPart.World(boss), 1, nut), "a harpoon shoots the nut loose");
            Run(boss, 2 * Dt, () => false);
            Assert.AreEqual(1, strangle.NutsLoose);
            Assert.AreEqual(2, strangle.NutsHanging);
            Assert.IsFalse(Head(boss).Open, "loose nuts do nothing until the head is under them");

            Assert.IsTrue(Run(boss, 20f, () => strangle.HeadOpen), "the nut lands on the head");
            Assert.AreEqual(1, strangle.NutsLanded);
            Assert.IsTrue(Head(boss).Open);
            float opened = now;
            Assert.IsTrue(Run(boss, 6f, () => !strangle.HeadOpen), "it shuts again");
            Assert.AreEqual(4f, Tuning.I.burrowHeadOpen, 1e-4f);
            Assert.AreEqual(Tuning.I.burrowHeadOpen, now - opened, Dt * 3f, "after 4 s");
            Assert.IsFalse(Head(boss).Open);
        }

        [Test]
        public void ANutThatHangsStillDoesNothingWhenTheHeadPassesUnderIt()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            Assert.IsTrue(Run(boss, 30f, () => strangle.Passes >= 1));
            Assert.AreEqual(0, strangle.NutsLanded);
            Assert.IsFalse(strangle.HeadOpen);
        }

        [Test]
        public void AnOpenHeadTakesDamageAndAShutOneClinks()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            Assert.IsTrue(Run(boss, 20f, () => strangle.Crawling));
            int hp = boss.Hp;
            Assert.AreEqual(HitResult.Clink, BossFight.Hit(boss, Head(boss).World(boss), 1, Wick));
            Assert.AreEqual(hp, boss.Hp);
            BossFight.Hit(boss, boss.Part("nut1").World(boss), 1, Wick);
            BossFight.Hit(boss, boss.Part("nut0").World(boss), 1, Wick);
            Assert.IsTrue(Run(boss, 25f, () => strangle.HeadOpen));
            Assert.AreEqual(HitResult.Damage, BossFight.Hit(boss, Head(boss).World(boss), 1, Wick));
            Assert.AreEqual(hp - 1, boss.Hp);
        }

        [Test]
        public void ASpentNutGrowsBackAfterNineSeconds()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            Assert.IsTrue(Run(boss, 20f, () => strangle.Crawling));
            BossFight.Hit(boss, boss.Part("nut2").World(boss), 1, Wick);
            Assert.IsTrue(Run(boss, 25f, () => strangle.NutsLanded >= 1 || strangle.NutStateOf(2) == Burrowmaw.NutState.Gone));
            Assert.AreEqual(2, strangle.NutsHanging);
            Assert.IsTrue(Run(boss, Tuning.I.burrowNutRegrow + 2f, () => strangle.NutsHanging == 3), "it grows back");
        }

        [Test]
        public void OnTheHardRoadOneNutIsMissingAndPodsComeInPairs()
        {
            var boss = Make(hard: true);
            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            Assert.AreEqual(2, strangle.NutsHanging, "one fewer thorn nut");
            Assert.IsNull(boss.Part("nut1"));
            Assert.IsTrue(Run(boss, 30f, () => strangle.Pods >= 2));
            Assert.IsTrue(Run(boss, 30f, () => strangle.Pods >= 4));
            Assert.AreEqual(0, strangle.Pods % 2, "pods come in pairs");
        }

        [Test]
        public void ASeedPodBurstsIntoARingWithAGapWhereItLands()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            Assert.IsTrue(Run(boss, 30f, () => stage.Fired.Any(l => l.kind == BulletKind.Shell)), "a pod is spat");
            var pod = stage.Fired.First(l => l.kind == BulletKind.Shell);
            Assert.IsNotNull(pod.onLand);
            stage.Fired.Clear();
            pod.onLand(new Vector2(3f, 0.7f));
            int slots = Tuning.I.burrowPodRingSlots;
            Assert.AreEqual(slots - Tuning.I.burrowPodRingGap, stage.Fired.Count, "a full ring with its gap left empty");
        }

        // ------------------------------------------------------------------ phase 3: sinkhole

        [Test]
        public void ThePhaseThreeFloorIsAFullGapAfterARedShadowAndFallingCostsAHeart()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var sink = (Burrowmaw.Sinkhole)boss.Phase;
            for (int c = 0; c < StageMap.Cols; c++) Assert.IsFalse(map.IsGap(c), "the floor is whole until it caves in");
            Assert.IsTrue(Run(boss, 5f, () => sink.Collapsed), "the floor caves in");
            var shadow = stage.Told.Last(t => t.kind == TellKind.RedShadow && t.area.width > 31f);
            Assert.GreaterOrEqual(shadow.lead, Tuning.I.burrowCollapseTell - 1e-4f, "a shadow runs along the floor first");
            Assert.AreEqual(shadow.lead, now - shadow.at, Dt * 2f);
            for (int c = 0; c < StageMap.Cols; c++) Assert.IsTrue(map.IsGap(c), $"ground column {c} is a gap");
            Assert.GreaterOrEqual(Tuning.I.gapDamage, 1, "falling through a gap costs a heart");
            // Only branches and ladders remain: the low branches still hold Wick.
            Assert.AreEqual(4f, map.FloorBelow(-9f, 10f), 1e-3f, "a low branch is footing");
            Assert.IsTrue(map.Get(14, 3).ladder);
        }

        [Test]
        public void ALungeIsToldByDustAndArcsHighOverWickWithBothEndsOpen()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var sink = (Burrowmaw.Sinkhole)boss.Phase;
            stage.WickBox = new Rect(-9.5f, 4f, 1f, 1.47f); // on the left low branch
            Assert.IsTrue(Run(boss, 5f, () => sink.Collapsed));
            int before = stage.Told.Count;
            Assert.IsTrue(Run(boss, 6f, () => stage.Told.Count > before), "dust falls where it will come up");
            var tell = stage.Told[before];
            Assert.AreEqual(TellKind.DustColumn, tell.kind);
            Assert.GreaterOrEqual(tell.lead, Tuning.I.bossTellMin - 1e-4f);
            Assert.Greater(Mathf.Abs(tell.area.center.x - Wick.x), 3f, "it comes up away from Wick, not under him");
            Assert.IsTrue(boss.Hidden, "nothing is there while the dust falls");
            Assert.IsTrue(Run(boss, 3f, () => sink.InAir));
            Assert.AreEqual(tell.lead, now - tell.at, Dt * 2f);
            Assert.IsTrue(Sac(boss).Open && Head(boss).Open, "both ends are open");

            // Over Wick's column it is high above his head, and an open core is what a harpoon from there meets.
            Assert.IsTrue(Run(boss, 3f, () => Mathf.Abs(boss.Centre.x - Wick.x) < 0.3f), "the arc passes over Wick");
            float bottom = boss.Parts.Where(p => p.Name == "sac" || p.Name == "head" || p.Name == "bark").Min(p => p.World(boss).yMin);
            Assert.Greater(bottom, stage.WickBox.yMax + 1f, "it clears Wick on his branch");
            var column = new Rect(Wick.x - 0.1f, stage.WickBox.yMax, 0.2f, 14f - stage.WickBox.yMax);
            var reached = boss.FirstPartTouching(column);
            Assert.IsNotNull(reached);
            Assert.IsTrue(reached.Name == "head" || reached.Name == "sac" || reached.Name == "bark");
            Assert.IsTrue(Run(boss, 3f, () => !sink.InAir), "and drops back into the pit");
            Assert.IsTrue(boss.Hidden);
        }

        [Test]
        public void TheHarpoonCanHitALungeFromABranch()
        {
            var boss = Make();
            ToPhase(boss, 2);
            var sink = (Burrowmaw.Sinkhole)boss.Phase;
            stage.WickBox = new Rect(6.5f, 4f, 1f, 1.47f); // on the right low branch
            Assert.IsTrue(Run(boss, 5f, () => sink.Collapsed));
            int hp = boss.Hp;
            int landed = 0;
            Run(boss, 12f, () =>
            {
                if (!sink.InAir) return false;
                var column = new Rect(Wick.x - 0.1f, stage.WickBox.yMax, 0.2f, 14f - stage.WickBox.yMax);
                if (BossFight.Hit(boss, column, 1, Wick) == HitResult.Damage) landed++;
                return landed >= 2;
            });
            Assert.GreaterOrEqual(landed, 2, "shots from under the arc land");
            Assert.Less(boss.Hp, hp);
        }

        [Test]
        public void ABarkPlateFallsOffAtEveryPhaseBreakSoTheGrubIsShorterEachPhase()
        {
            var boss = Make();
            Assert.AreEqual(3, Burrowmaw.Plates(boss));
            float Length(Boss b2) { SetFlat(b2); var r = boss.Parts.Where(p => p.Name != null && !p.Name.StartsWith("nut")).Select(p => p.World(boss)); return r.Max(x => x.xMax) - r.Min(x => x.xMin); }
            float first = Length(boss);
            Assert.AreEqual(Burrowmaw.HalfLength * 2f, first, 1e-3f);
            ToPhase(boss, 1);
            Assert.AreEqual(2, Burrowmaw.Plates(boss));
            float second = Length(boss);
            ToPhase(boss, 2);
            Assert.AreEqual(1, Burrowmaw.Plates(boss));
            float third = Length(boss);
            Assert.AreEqual(Burrowmaw.PlateLength, first - second, 1e-3f);
            Assert.AreEqual(Burrowmaw.PlateLength, second - third, 1e-3f);
            Assert.AreEqual(Burrowmaw.HorizSac + Burrowmaw.Shapes * 2, boss.Pose, "the art shows one plate");
        }

        static void SetFlat(Boss boss) => Burrowmaw.SetShape(boss, Burrowmaw.HorizSac, 1, true);

        [Test]
        public void OnTheHardRoadALungeShowsAFakeColumnToo()
        {
            var boss = Make(hard: true);
            ToPhase(boss, 2);
            var sink = (Burrowmaw.Sinkhole)boss.Phase;
            Assert.IsTrue(Run(boss, 5f, () => sink.Collapsed));
            int before = stage.Told.Count;
            Assert.IsTrue(Run(boss, 6f, () => stage.Told.Count >= before + 2));
            Assert.AreEqual(Tuning.I.burrowFakeTell, stage.Told[before + 1].lead, 1e-4f);
            Assert.IsFalse(float.IsNaN(sink.FakeX));
        }

        [Test]
        public void TheLastPhaseEndingIsTheEndOfTheFight()
        {
            var boss = Make();
            ToPhase(boss, 2);
            boss.Damage(boss.PhaseHp);
            Run(boss, 2f, () => false);
            Assert.AreEqual(0, boss.Hp);
            Assert.IsFalse(boss.Staggering);
        }

        // ------------------------------------------------------------------ the arena

        [Test]
        public void TheGroveValidatesAndHoldsTwoTrunksBranchesAndLadders()
        {
            var spec = StageSpec.ById(Burrowmaw.ArenaName);
            Assert.IsNotNull(spec);
            Assert.IsTrue(spec.IsBossArena);
            CollectionAssert.IsEmpty(StageValidator.Validate(spec, false), "the validator finds nothing wrong");
            Assert.AreEqual(1, spec.Storeys);
            Assert.AreEqual(12f, map.FloorBelow(-14.5f, 20f), 1e-3f, "the left trunk is 12 tall");
            Assert.AreEqual(12f, map.FloorBelow(14.5f, 20f), 1e-3f, "so is the right");
            Assert.AreEqual(4f, map.FloorBelow(-9f, 6f), 1e-3f, "a low branch");
            Assert.AreEqual(8f, map.FloorBelow(-4f, 20f), 1e-3f, "a high branch");
            Assert.AreEqual(0f, map.FloorBelow(0f, 20f), 1e-3f, "open floor in the middle");
        }

        [Test]
        public void TheGrubStartsOnTheFloorClearOfEveryTile()
        {
            var def = new Burrowmaw();
            var body = new Rect(def.StartSpot.Value - def.Size * 0.5f, def.Size);
            Assert.IsFalse(map.OverlapsSolid(body));
        }

        // ------------------------------------------------------------------ game feel, fall, hitbox & rig

        [Test]
        public void PhaseBreakFromHighBranchesFallsUnderGravityAndHasNoHitboxWhileStaggering()
        {
            var boss = Make();
            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            Assert.IsTrue(Run(boss, 20f, () => strangle.Crawling), "reaches the high branches");
            float startY = boss.Centre.y;
            Assert.Greater(startY, Burrowmaw.HalfWidth + 5f, "high off the ground");

            boss.Damage(boss.PhaseHp);
            Run(boss, Dt, () => false);
            Assert.IsTrue(boss.Staggering, "staggers on phase break");
            Assert.Greater(boss.Centre.y, startY - 1f, "falls from where it was instead of teleporting to the floor");
            Assert.IsTrue(boss.Intangible, "no hitbox while falling");
            Assert.IsFalse(boss.ContactWith(Around(boss.Centre)), "does not hurt Wick while falling");
            Assert.AreEqual(HitResult.Miss, BossFight.Hit(boss, Around(boss.Centre), 1, boss.Centre), "shots pass through while falling");

            var rig = boss.Visual as BurrowmawRig;
            Assert.IsNotNull(rig);
            Assert.IsTrue(rig.PlateShedActive, "a detached bark plate tumbles off");

            Assert.IsTrue(Run(boss, 2f, () => rig.StaggerFallLanded), "lands on the floor during the stagger");
            Assert.AreEqual(Burrowmaw.HalfWidth, boss.Centre.y, 1e-2f, "settles on the floor");
            Assert.IsTrue(boss.Intangible, "still has no hitbox while laying stunned on the floor");
            Assert.IsFalse(boss.ContactWith(Around(boss.Centre)), "safe to walk past while stunned on the floor");
            Assert.AreEqual(HitResult.Miss, BossFight.Hit(boss, Around(boss.Centre), 1, boss.Centre), "harpoons pass through while stunned");

            Assert.IsTrue(Run(boss, 2f, () => !boss.Staggering), "stagger finishes");
            Assert.IsFalse(boss.Intangible, "hitbox returns for the next phase");
        }

        [Test]
        public void BurrowmawRigAnimatesMechanicalWormSegmentsWhileCrawling()
        {
            var boss = Make();
            var rig = boss.Visual as BurrowmawRig;
            Assert.IsNotNull(rig);
            Assert.IsTrue(boss.VisualReplacesBody);

            ToPhase(boss, 1);
            var strangle = (Burrowmaw.Strangle)boss.Phase;
            Assert.IsTrue(Run(boss, 20f, () => strangle.Crawling));
            Assert.AreEqual(Burrowmaw.Plates(boss) + 2, rig.SegmentCount, "sac + remaining plates + head");

            Vector2 first = rig.GetSegmentOffset(1);
            Run(boss, 0.16f, () => false);
            Vector2 later = rig.GetSegmentOffset(1);
            Assert.Greater(Vector2.Distance(first, later), 0.02f, "segments visibly wiggle like a mechanical worm");
        }

        [Test]
        public void GroundBreachTellRendersBurrowHoleAndDirtMotes()
        {
            var tells = new Tells(root.transform, Themes.ForWorld(2));
            tells.Add(TellKind.DustColumn, new Rect(-1.4f, 0f, 2.8f, 3.5f), 1f, () => { });
            var hole = root.transform.Find("Tell BurrowHole");
            Assert.IsNotNull(hole, "burrow hole visual is created for ground breach tells");
            var sr = hole.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr);
            Assert.IsTrue(sr.enabled);
            StringAssert.Contains("Burrowmaw_Hole_", sr.sprite.name);
            Assert.GreaterOrEqual(hole.childCount, 4, "rising dirt motes accompany the hole");
            tells.Clear();
        }
    }
}
