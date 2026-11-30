using NUnit.Framework;
using UnityEngine;

namespace Bubblewright.Tests
{
    /// <summary>
    /// Verifies HUD layout across resolutions and safe areas (no overlapping pills, safe-area inset respected)
    /// and reactive HUD state transitions (odometer count-up, damage shake, heal bounce, weapon pop).
    /// </summary>
    public class HudTests
    {
        static readonly (string label, float w, float h, Rect safeArea, float arenaLeft, float arenaRight)[] Screens =
        {
            ("480x270 reference", 480f, 270f, new Rect(0, 0, 480, 270), 0f, 480f),
            ("1280x720 desktop", 1280f, 720f, new Rect(0, 0, 1280, 720), 0f, 1280f),
            ("1920x1080 desktop", 1920f, 1080f, new Rect(0, 0, 1920, 1080), 0f, 1920f),
            ("2560x1080 ultrawide", 2560f, 1080f, new Rect(0, 0, 2560, 1080), 320f, 2240f),
            ("2340x1080 notched phone", 2340f, 1080f, new Rect(110, 40, 2120, 1020), 210f, 2130f),
        };

        [Test]
        public void TopBarNeverOverlapsAcrossResolutionsAndWorstCaseLoadout([Values(false, true)] bool hasBoss)
        {
            foreach (var (label, w, h, safe, arenaL, arenaR) in Screens)
            {
                int k = DebugPanelLayout.Scale(w, h);
                var frame = HudLayout.ComputeSafeFrame(new Vector2(arenaL, 0f), new Vector2(arenaR, 0f), safe, w, h, k);
                var bar = HudLayout.ComputeTopBar(
                    frame, k,
                    maxHearts: 5, flameWidthPx: 9,
                    hasWeapon: true, hasHead: true,
                    weaponContentWidth: 38f * k, headContentWidth: 38f * k,
                    centerDesiredWidth: 145f * k, scoreContentWidth: 74f * k,
                    hasBoss: hasBoss);

                // Safe-area and arena bounds respected
                Assert.GreaterOrEqual(bar.heartsPill.xMin, frame.left - 0.01f, $"{label}: hearts past left safe edge");
                Assert.LessOrEqual(bar.pauseButton.xMax, frame.right + 0.01f, $"{label}: pause past right safe edge");
                Assert.GreaterOrEqual(bar.timerBar.yMin, frame.top, $"{label}: timer above safe top");

                // Horizontal non-overlap across the entire top row
                Assert.LessOrEqual(bar.heartsPill.xMax, bar.weaponPill.xMin, $"{label}: hearts overlap weapon");
                Assert.LessOrEqual(bar.weaponPill.xMax, bar.headPill.xMin, $"{label}: weapon overlaps head");
                Assert.LessOrEqual(bar.headPill.xMax, bar.centerPill.xMin, $"{label}: head overlaps center");
                Assert.LessOrEqual(bar.centerPill.xMax, bar.scorePill.xMin, $"{label}: center overlaps score");
                Assert.LessOrEqual(bar.scorePill.xMax, bar.pauseButton.xMin, $"{label}: score overlaps pause");

                // Boss bar sits cleanly above row 1 when active
                if (hasBoss)
                {
                    Assert.Greater(bar.bossBar.height, 0f, $"{label}: boss bar missing");
                    Assert.LessOrEqual(bar.bossNameplate.yMax, bar.heartsPill.yMin, $"{label}: boss nameplate overlaps row 1");
                }
            }
        }

        [Test]
        public void SafeFrameClampsInsideNotchAndTopCutout()
        {
            // Screen 2340x1080 with 120px left notch, 60px right cutout, 30px top inset (yMax = 1050 in Unity screen space)
            var safe = new Rect(120f, 0f, 2160f, 1050f);
            int k = DebugPanelLayout.Scale(2340f, 1080f);
            var frame = HudLayout.ComputeSafeFrame(new Vector2(0f, 0f), new Vector2(2340f, 0f), safe, 2340f, 1080f, k);

            Assert.GreaterOrEqual(frame.left, 120f + 5f * k - 0.01f);
            Assert.LessOrEqual(frame.right, 2280f - 5f * k + 0.01f);
            Assert.GreaterOrEqual(frame.top, 30f - 0.01f);
        }

        [Test]
        public void HudStateSnapsOnFirstSyncWithNoSpuriousAnimations()
        {
            var hud = new HudState();
            hud.Sync(score: 500, hearts: 3, maxHearts: 3, weapon: null, weaponAmmo: 0, head: null, headAmmo: 0, dt: 0.016f);

            Assert.AreEqual(500, hud.DisplayedScoreInt);
            Assert.AreEqual(0f, hud.ScorePopTimer);
            Assert.AreEqual(0f, hud.HeartShakeTimer);
            Assert.AreEqual(0f, hud.HeartGainTimer);
            Assert.AreEqual(0f, hud.WeaponPopTimer);
        }

        [Test]
        public void HudStateRollsScoreAndAccumulatesDeltaPop()
        {
            var hud = new HudState();
            hud.Sync(100, 3, 3, null, 0, null, 0, 0.016f);
            hud.Sync(350, 3, 3, null, 0, null, 0, 0.016f);

            Assert.Greater(hud.ScorePopTimer, 0f);
            Assert.AreEqual(250, hud.PendingScoreDelta);
            Assert.Greater(hud.DisplayedScore, 100f);
            Assert.Less(hud.DisplayedScore, 350f);

            // Second rapid pop accumulates into the active delta pop
            hud.Sync(500, 3, 3, null, 0, null, 0, 0.016f);
            Assert.AreEqual(400, hud.PendingScoreDelta);

            // Advances smoothly to exact target over time
            for (int i = 0; i < 60; i++)
                hud.Sync(500, 3, 3, null, 0, null, 0, 0.03f);
            Assert.AreEqual(500, hud.DisplayedScoreInt);
            Assert.AreEqual(0f, hud.ScoreDeltaTimer);
            Assert.AreEqual(0, hud.PendingScoreDelta);
        }

        [Test]
        public void HudStateReactsToHeartLossAndGain()
        {
            var hud = new HudState();
            hud.Sync(0, 3, 3, null, 0, null, 0, 0.016f);

            // Lose 1 heart (index 2 goes dark)
            hud.Sync(0, 2, 3, null, 0, null, 0, 0.016f);
            Assert.Greater(hud.HeartShakeTimer, 0f);
            Assert.AreEqual(2, hud.LostHeartIndex);

            // Heal 1 heart (index 2 lights up again)
            hud.Sync(0, 3, 3, null, 0, null, 0, 0.016f);
            Assert.Greater(hud.HeartGainTimer, 0f);
            Assert.AreEqual(2, hud.GainedHeartIndex);
        }

        [Test]
        public void HudStateReactsToWeaponPickupAndAmmoRefill()
        {
            var hud = new HudState();
            var weapon = WeaponSpec.All[0];
            hud.Sync(0, 3, 3, null, 0, null, 0, 0.016f);

            hud.Sync(0, 3, 3, weapon, 3, null, 0, 0.016f);
            Assert.Greater(hud.WeaponPopTimer, 0f);

            // Decay completely
            hud.Sync(0, 3, 3, weapon, 3, null, 0, 1f);
            Assert.AreEqual(0f, hud.WeaponPopTimer);

            // Top up ammo triggers pop again
            hud.Sync(0, 3, 3, weapon, 5, null, 0, 0.016f);
            Assert.Greater(hud.WeaponPopTimer, 0f);
        }

        [Test]
        public void HudArtBuildsPointFilteredTextures()
        {
            Texture2D[] icons =
            {
                HudArt.EmptyFlame,
                HudArt.Hourglass,
                HudArt.StormBolt,
                HudArt.StarPip,
                HudArt.CrownPip,
                HudArt.WavePipFull,
                HudArt.WavePipEmpty,
                HudArt.FuelBar(0.5f),
            };
            foreach (var tex in icons)
            {
                Assert.IsNotNull(tex);
                Assert.AreEqual(FilterMode.Point, tex.filterMode, tex.name);
                Assert.Greater(tex.width, 0, tex.name);
                Assert.Greater(tex.height, 0, tex.name);
            }
        }
    }
}
