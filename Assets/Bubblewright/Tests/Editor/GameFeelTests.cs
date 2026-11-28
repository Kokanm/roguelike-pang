using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Bubblewright.Tests
{
    /// <summary>
    /// Headless verification of the game-feel layer: decaying trauma shake, overlapping hit-stops with input
    /// buffering, eased scale springs settling to exact Vector3.one, accessibility settings, and Sootjack's
    /// discrete boss cues and visual-only recoil/squash invariance.
    /// </summary>
    public class GameFeelTests
    {
        const float Dt = 1f / 60f;

        GameObject root;
        StageMap previousMap;
        float savedShake;
        bool savedReduceFlash;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("GameFeelTests");
            previousMap = Game.Map;
            savedShake = FeelSettings.ShakeStrength;
            savedReduceFlash = FeelSettings.ReduceFlash;
            FeelSettings.OverrideForTests(0.8f, false);
        }

        [TearDown]
        public void TearDown()
        {
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, previousMap);
            FeelSettings.OverrideForTests(savedShake, savedReduceFlash);
            UnityEngine.Object.DestroyImmediate(root);
        }

        // ------------------------------------------------------------------ trauma shake

        [Test]
        public void TraumaShake_AddsAndDecaysToZeroWithinOneOverDecay()
        {
            var shake = new TraumaShake();
            shake.Add(0.35f);
            shake.Add(0.45f);
            Assert.AreEqual(0.8f, shake.Trauma, 1e-4f, "overlapping hits add trauma instead of resetting");
            shake.Add(0.5f);
            Assert.AreEqual(1f, shake.Trauma, 1e-4f, "trauma clamps at 1");

            const float decay = 1.8f;
            float maxOffset = 0f;
            float elapsed = 0f;
            float budget = 1f / decay + 0.05f;
            while (elapsed < budget)
            {
                var off = shake.Tick(Dt, decay, 6f, 15f, 1f);
                maxOffset = Mathf.Max(maxOffset, off.magnitude);
                elapsed += Dt;
            }
            Assert.Greater(maxOffset, 0f, "produced visible offset while trauma was active");
            Assert.AreEqual(0f, shake.Trauma, 1e-5f, "trauma reached zero within 1 / decay seconds");
            Assert.AreEqual(Vector2.zero, shake.Offset, "camera snaps back to exact zero offset at rest");
        }

        [Test]
        public void TraumaShake_ZeroStrengthAccessibilitySettingProducesZeroOffset()
        {
            var shake = new TraumaShake();
            shake.Add(1f);
            for (int i = 0; i < 30; i++)
            {
                var off = shake.Tick(Dt, 1.8f, 6f, 15f, 0f);
                Assert.AreEqual(Vector2.zero, off);
            }
        }

        // ------------------------------------------------------------------ hit-stop & input buffering

        [Test]
        public void HitStop_OverlappingStops30msApartFinishAfterTheLongerStop()
        {
            var stop = new HitStopTracker();
            stop.Trigger(0.08f);
            Assert.IsTrue(stop.Active);

            // Advance 30 ms (still inside the first stop), then land a second 0.10 s stop.
            stop.Step(0.03f);
            Assert.IsTrue(stop.Active);
            stop.Trigger(0.10f);
            Assert.AreEqual(0.10f, stop.Remaining, 1e-4f);

            // 60 ms later the first stop would have ended, but the second still owns the freeze.
            stop.Step(0.06f);
            Assert.IsTrue(stop.Active, "the first stop must not prematurely restore during the second freeze");

            // Triggering a shorter stop must never cut the active stop short.
            stop.Trigger(0.01f);
            Assert.AreEqual(0.04f, stop.Remaining, 1e-4f);

            // Finish the remaining time.
            stop.Step(0.05f);
            Assert.IsFalse(stop.Active, "freeze ends cleanly after the longer stop");
            Assert.AreEqual(0f, stop.Remaining, 1e-5f);
        }

        [Test]
        public void HitStop_BuffersJumpFireAndWeaponDuringFreezeAndConsumesOnce()
        {
            var stop = new HitStopTracker();
            stop.Trigger(0.06f);
            stop.BufferInput(jump: true, fire: false, weapon: false);
            stop.Step(0.02f);
            stop.BufferInput(jump: false, fire: true, weapon: true);
            stop.Step(0.05f);
            Assert.IsFalse(stop.Active);

            bool jump = false, fire = false, weapon = false;
            stop.ConsumeBuffers(ref jump, ref fire, ref weapon);
            Assert.IsTrue(jump, "jump buffered across freeze");
            Assert.IsTrue(fire, "fire buffered across freeze");
            Assert.IsTrue(weapon, "weapon buffered across freeze");

            jump = fire = weapon = false;
            stop.ConsumeBuffers(ref jump, ref fire, ref weapon);
            Assert.IsFalse(jump || fire || weapon, "buffers cleared after consuming");
        }

        // ------------------------------------------------------------------ scale spring

        [Test]
        public void ScaleSpring_OvershootsAndSettlesToExactVectorOneEvenWhenRetriggered()
        {
            var spring = new ScaleSpring();
            spring.Trigger(new Vector2(1.25f, 0.78f), 0.18f);

            bool overshotY = false;
            for (int i = 0; i < 6; i++)
            {
                var s = spring.Tick(Dt);
                if (s.y > 1f) overshotY = true;
            }
            // Retrigger mid-spring to ensure overlapping triggers never fight or drift scale.
            spring.Trigger(new Vector2(0.84f, 1.22f), 0.18f);
            bool overshotX = false;
            for (int i = 0; i < 30; i++)
            {
                var s = spring.Tick(Dt);
                if (s.x > 1f) overshotX = true;
            }
            Assert.IsTrue(overshotX || overshotY, "Ease.OutBack overshoots past 1 before settling");
            Assert.IsFalse(spring.Active);
            Assert.AreEqual(Vector3.one, spring.Current, "scale always snaps to exact rest Vector3.one");
        }

        // ------------------------------------------------------------------ accessibility settings

        [Test]
        public void FeelSettings_CyclesShakeStrengthStepsCleanly()
        {
            FeelSettings.OverrideForTests(0f, false);
            Assert.AreEqual("SHAKE: OFF", FeelSettings.ShakeLabel());
            Assert.AreEqual("FLASH: FULL", FeelSettings.FlashLabel());

            FeelSettings.OverrideForTests(0.8f, true);
            Assert.AreEqual("SHAKE: 80%", FeelSettings.ShakeLabel());
            Assert.AreEqual("FLASH: REDUCED", FeelSettings.FlashLabel());
        }

        // ------------------------------------------------------------------ Sootjack feel & invariants

        sealed class FakeStage : IBossStage
        {
            public StageMap Map { get; set; }
            public ArenaEvents Arena { get; set; }
            public Rect WickBox { get; set; } = new Rect(-9.5f, 0f, 1f, 1.47f);
            public int BubblesAlive { get; set; }
            public readonly Tells Tells = new Tells(null);

            public void Fire(Launch[] launches) { }
            public float Telegraph(TellKind kind, Rect area, float lead, Action attack) => Tells.Add(kind, area, lead, attack);
            public void Impact(Vector2 at, float strength) { }
            public void Puff(Vector2 at) { }
        }

        [Test]
        public void Sootjack_EmitsFeelCuesAcrossAllThreePhasesAndStagger()
        {
            var map = StageSpec.ById(Sootjack.ArenaName).Build(false).map;
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);
            var stage = new FakeStage { Map = map, Arena = new ArenaEvents(map) };
            UnityEngine.Random.InitState(7);

            var cues = new HashSet<BossCue>();
            var boss = Boss.Create(root.transform, new Sootjack(), Themes.ForWorld(1), hard: false);
            boss.Stage = stage;
            boss.OnPhaseBreak = _ => stage.Tells.Clear();
            boss.OnCue = (cue, _) => cues.Add(cue);

            // Entrance landing
            for (int i = 0; i < 600 && !boss.Entered; i++) boss.Tick(Dt, Vector2.zero, false);
            Assert.IsTrue(cues.Contains(BossCue.EntranceLand), "entrance landing emits EntranceLand");

            // Phase 1: walk, stomp, cough, tire, open, close
            for (float t = 0f; t < 35f; t += Dt)
            {
                boss.Tick(Dt, stage.WickBox.center, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
            }
            Assert.IsTrue(cues.Contains(BossCue.Step), "phase 1 footsteps");
            Assert.IsTrue(cues.Contains(BossCue.Cough), "phase 1 coughs");
            Assert.IsTrue(cues.Contains(BossCue.Tiring), "phase 1 tiring");
            Assert.IsTrue(cues.Contains(BossCue.CoreOpen), "phase 1 grate opens");
            Assert.IsTrue(cues.Contains(BossCue.CoreShut), "phase 1 grate shuts");

            // Phase break -> stagger -> Phase 2
            boss.Damage(boss.PhaseHp);
            for (float t = 0f; t < 25f; t += Dt)
            {
                boss.Tick(Dt, stage.WickBox.center, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
            }
            Assert.IsTrue(cues.Contains(BossCue.StaggerSteam), "stagger vents steam");
            Assert.IsTrue(cues.Contains(BossCue.HopLaunch), "phase 2 hop launch");
            Assert.IsTrue(cues.Contains(BossCue.CurtainDrop), "phase 2 curtain drop");

            // Phase break -> stagger -> Phase 3
            boss.Damage(boss.PhaseHp);
            for (float t = 0f; t < 35f; t += Dt)
            {
                boss.Tick(Dt, stage.WickBox.center, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
            }
            Assert.IsTrue(cues.Contains(BossCue.PotPuff), "phase 3 pot puffing");
            Assert.IsTrue(cues.Contains(BossCue.Emerge), "phase 3 emergence");
            Assert.IsTrue(cues.Contains(BossCue.Dive), "phase 3 dive");
            Assert.IsTrue(cues.Contains(BossCue.ChargeWarn), "phase 3 charge warning");
            Assert.IsTrue(cues.Contains(BossCue.ChargeStart), "phase 3 charge start");
            Assert.IsTrue(cues.Contains(BossCue.ChargeSpark), "phase 3 runner sparks");
        }

        [Test]
        public void Sootjack_VisualJuiceNeverMovesCollisionPartsAndSettlesToUnitScale()
        {
            var map = StageSpec.ById(Sootjack.ArenaName).Build(false).map;
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);
            var boss = Boss.Create(root.transform, new Sootjack(), Themes.ForWorld(1), hard: false);
            for (int i = 0; i < 600 && !boss.Entered; i++) boss.Tick(Dt, Vector2.zero, false);

            Vector2 centreBefore = boss.Centre;
            Rect bodyBefore = boss.Body;
            Rect grateBefore = boss.Part("grate").World(boss);

            boss.PopVisual(new Vector2(1.22f, 0.80f), 0.20f);
            boss.RecoilUp(0.25f);
            boss.SetAnticipate(new Vector2(0.92f, 1.08f), new Vector2(0f, 0.3f));
            boss.Tick(Dt, Vector2.zero, false);

            Assert.AreEqual(centreBefore, boss.Centre, "visual juice must never move logical Centre");
            Assert.AreEqual(bodyBefore, boss.Body, "visual juice must never move logical Body");
            Assert.AreEqual(grateBefore, boss.Part("grate").World(boss), "visual juice must never move collision parts");

            boss.ClearAnticipate();
            for (int i = 0; i < 60; i++) boss.Tick(Dt, Vector2.zero, false);
            Assert.AreEqual(Vector3.one, boss.VisualScale, "boss visual scale settles cleanly back to Vector3.one");
        }

        // ------------------------------------------------------------------ Sootjack spider-leg rig & animations

        [Test]
        public void SootjackRig_SpiderLegsMaintainExactTwoBoneIKAndArchOutward()
        {
            var map = StageSpec.ById(Sootjack.ArenaName).Build(false).map;
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);
            var boss = Boss.Create(root.transform, new Sootjack(), Themes.ForWorld(1), hard: false);
            for (int i = 0; i < 600 && !boss.Entered; i++) boss.Tick(Dt, Vector2.zero, false);
            boss.Tick(Dt, Vector2.zero, false);

            var rig = boss.Visual as SootjackRig;
            Assert.IsNotNull(rig, "Sootjack attaches a SootjackRig visual");
            Assert.AreEqual(4, rig.LegCount);

            for (int i = 0; i < rig.LegCount; i++)
            {
                var (hip, knee, foot, l1, l2) = rig.GetLegJoints(i);
                Assert.AreEqual(l1, Vector2.Distance(hip, knee), 0.03f, $"leg {i} femur preserves exact IK length");
                Assert.AreEqual(l2, Vector2.Distance(knee, foot), 0.03f, $"leg {i} tibia preserves exact IK length");
                Assert.GreaterOrEqual(Mathf.Abs(foot.x - boss.Centre.x), 2.6f, $"leg {i} keeps under-belly tunnel clear for Wick");

                // Left legs (0, 2) arch left; right legs (1, 3) arch right — never rigid vertical sticks.
                if (i == 0 || i == 2)
                    Assert.Less(knee.x, hip.x - 0.8f, $"left spider leg {i} knee bends outward left");
                else
                    Assert.Greater(knee.x, hip.x + 0.8f, $"right spider leg {i} knee bends outward right");
            }
        }

        [Test]
        public void SootjackRig_StompRearsFrontLegsCoughFlipsLidAndWalkTakesAlternatingSteps()
        {
            var map = StageSpec.ById(Sootjack.ArenaName).Build(false).map;
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);
            var stage = new FakeStage { Map = map, Arena = new ArenaEvents(map) };
            UnityEngine.Random.InitState(7);

            var boss = Boss.Create(root.transform, new Sootjack(), Themes.ForWorld(1), hard: false);
            boss.Stage = stage;
            boss.OnPhaseBreak = _ => stage.Tells.Clear();
            for (int i = 0; i < 600 && !boss.Entered; i++) boss.Tick(Dt, Vector2.zero, false);

            var rig = boss.Visual as SootjackRig;
            Assert.IsNotNull(rig);

            float maxFrontLiftDuringStompTell = 0f;
            float maxBackLiftDuringStompTell = 0f;
            float maxLidAngle = 0f;
            for (float t = 0f; t < 12f; t += Dt)
            {
                boss.Tick(Dt, stage.WickBox.center, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);

                if (rig.Action == SootjackAction.StompTell)
                {
                    maxFrontLiftDuringStompTell = Mathf.Max(maxFrontLiftDuringStompTell, rig.GetLegJoints(2).foot.y, rig.GetLegJoints(3).foot.y);
                    maxBackLiftDuringStompTell = Mathf.Max(maxBackLiftDuringStompTell, rig.GetLegJoints(0).foot.y, rig.GetLegJoints(1).foot.y);
                }
                maxLidAngle = Mathf.Max(maxLidAngle, rig.LidAngle);
            }

            Assert.Greater(maxFrontLiftDuringStompTell, 0.55f, "front spider legs rear up off the roof during stomp wind-up");
            Assert.Less(maxBackLiftDuringStompTell, 0.2f, "back spider legs stay planted bracing the stove");
            Assert.Greater(maxLidAngle, 18f, "hinged chimney damper lid flips open on cough");
            Assert.GreaterOrEqual(rig.StepsTaken, 4, "spider legs take alternating steps while walking");
        }

        [Test]
        public void SootjackRig_PerchHoverAndChargeAnimateLegsCleanly()
        {
            var map = StageSpec.ById(Sootjack.ArenaName).Build(false).map;
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);
            var stage = new FakeStage { Map = map, Arena = new ArenaEvents(map) };
            UnityEngine.Random.InitState(7);

            var boss = Boss.Create(root.transform, new Sootjack(), Themes.ForWorld(1), hard: false);
            boss.Stage = stage;
            boss.OnPhaseBreak = _ => stage.Tells.Clear();
            for (int i = 0; i < 600 && !boss.Entered; i++) boss.Tick(Dt, Vector2.zero, false);
            var rig = boss.Visual as SootjackRig;

            // Phase 2: perch gripping
            boss.Damage(boss.PhaseHp);
            bool sawPerch = false;
            for (float t = 0f; t < 15f; t += Dt)
            {
                boss.Tick(Dt, stage.WickBox.center, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
                if (boss.PhaseIndex == 1 && !boss.Staggering && rig.Action == SootjackAction.Perch)
                {
                    float surface = boss.Centre.y + Sootjack.BellyLocalY - Sootjack.LegH;
                    Assert.AreEqual(surface, rig.GetLegJoints(0).foot.y, 0.25f, "rear back leg grips the perch surface");
                    Assert.AreEqual(surface, rig.GetLegJoints(2).foot.y, 0.25f, "rear front leg grips the perch surface");
                    sawPerch = true;
                    break;
                }
            }
            Assert.IsTrue(sawPerch, "reached a perch in phase 2");

            // Phase 3: hover kicking & charge tucking
            boss.Damage(boss.PhaseHp);
            float hoverMinY = float.MaxValue, hoverMaxY = float.MinValue;
            bool sawCharge = false;
            for (float t = 0f; t < 35f; t += Dt)
            {
                boss.Tick(Dt, stage.WickBox.center, true);
                stage.Tells.Tick(Dt);
                stage.Arena.Tick(Dt);
                if (boss.PhaseIndex == 2 && !boss.Staggering && !boss.Hidden)
                {
                    if (rig.Action == SootjackAction.Hover)
                    {
                        float fy = rig.GetLegJoints(2).foot.y;
                        hoverMinY = Mathf.Min(hoverMinY, fy);
                        hoverMaxY = Mathf.Max(hoverMaxY, fy);
                    }
                    else if (boss.Pose == Sootjack.ChargePose)
                    {
                        sawCharge = true;
                        for (int i = 0; i < 4; i++)
                        {
                            var (_, knee, foot, _, _) = rig.GetLegJoints(i);
                            Assert.LessOrEqual(knee.y, Tuning.I.sootChargeHeight + 0.05f, $"charge leg {i} knee stays inside sled height");
                            Assert.LessOrEqual(foot.y, Tuning.I.sootChargeHeight + 0.05f, $"charge leg {i} foot stays inside sled height");
                        }
                    }
                }
            }
            Assert.Greater(hoverMaxY - hoverMinY, 0.25f, "spider legs dangle and kick while hovering over the flue pot");
            Assert.IsTrue(sawCharge, "verified folded spider legs during phase 3 sled charge");
        }
    }
}
