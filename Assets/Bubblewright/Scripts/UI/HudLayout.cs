using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Computes non-overlapping, safe-area-clamped rects for the gameplay HUD.
    /// Pure math (no GUI/Camera dependency) so EditMode tests can verify every resolution and aspect ratio:
    /// 480x270 reference, 16:9 desktop, ultrawide 21:9, and notched mobile safe areas.
    /// </summary>
    public static class HudLayout
    {
        public struct SafeFrame
        {
            public float left;
            public float right;
            public float top;
            public float width => Mathf.Max(0f, right - left);
        }

        public struct TopBar
        {
            public Rect timerBar;
            public Rect bossBar;
            public Rect bossNameplate;
            public Rect heartsPill;
            public Rect weaponPill;
            public Rect headPill;
            public Rect centerPill;
            public Rect scorePill;
            public Rect pauseButton;
            public float subBadgeY;
        }

        /// <summary>
        /// Clamps the arena's top-left and top-right GUI coordinates inside <paramref name="safeArea"/>
        /// (Unity screen space: y=0 at bottom) so notches, rounded corners and TV overscan never clip the HUD.
        /// </summary>
        public static SafeFrame ComputeSafeFrame(
            Vector2 arenaTopLeftGui,
            Vector2 arenaTopRightGui,
            Rect safeArea,
            float screenWidth,
            float screenHeight,
            int k)
        {
            float pad = 5f * k;
            float safeLeftGui = safeArea.xMin;
            float safeRightGui = safeArea.xMax > 0f ? safeArea.xMax : screenWidth;
            float safeTopGui = screenHeight - (safeArea.yMax > 0f ? safeArea.yMax : screenHeight);

            float left = Mathf.Max(arenaTopLeftGui.x, safeLeftGui) + pad;
            float right = Mathf.Min(arenaTopRightGui.x, safeRightGui) - pad;
            float top = Mathf.Max(arenaTopLeftGui.y, safeTopGui);

            if (right < left)
            {
                float mid = (left + right) * 0.5f;
                left = mid;
                right = mid;
            }

            return new SafeFrame { left = left, right = right, top = top };
        }

        public static float PillHeight(int k) => 17f * k;

        /// <summary>
        /// Computes all rects for the 3-zone top HUD bar (Left: vitals &amp; loadout, Center: stage/timer/waves,
        /// Right: score &amp; pause). Guarantees no horizontal overlap between zones even at 480x270 with 5 hearts
        /// and 2 held weapons.
        /// </summary>
        public static TopBar ComputeTopBar(
            SafeFrame frame,
            int k,
            int maxHearts,
            int flameWidthPx,
            bool hasWeapon,
            bool hasHead,
            float weaponContentWidth,
            float headContentWidth,
            float centerDesiredWidth,
            float scoreContentWidth,
            bool hasBoss)
        {
            var bar = new TopBar();
            float gap = 3f * k;
            float pillH = PillHeight(k);

            // Row 0: Storm timer strip across the full safe HUD width
            float timerH = (hasBoss ? 2f : 3f) * k;
            bar.timerBar = new Rect(frame.left, frame.top + 2f * k, frame.width, timerH);

            float row1Y;
            if (hasBoss)
            {
                float bossBarY = bar.timerBar.yMax + k;
                float bossBarH = 5f * k;
                bar.bossBar = new Rect(frame.left, bossBarY, frame.width, bossBarH);

                // Compact nameplate bar directly under the boss health bar
                float plateH = 11f * k;
                bar.bossNameplate = new Rect(frame.left, bar.bossBar.yMax + k, frame.width, plateH);
                row1Y = bar.bossNameplate.yMax + 2f * k;
            }
            else
            {
                row1Y = bar.timerBar.yMax + 3f * k;
            }

            // Left Zone: Hearts pill + optional Weapon pill + optional Head pill
            int hearts = Mathf.Max(1, maxHearts);
            float heartsInnerW = hearts * flameWidthPx * k + Mathf.Max(0, hearts - 1) * 2f * k;
            float heartsW = heartsInnerW + 8f * k;
            bar.heartsPill = new Rect(frame.left, row1Y, heartsW, pillH);

            float leftEdge = bar.heartsPill.xMax;
            if (hasWeapon)
            {
                float w = Mathf.Max(28f * k, weaponContentWidth);
                bar.weaponPill = new Rect(leftEdge + gap, row1Y, w, pillH);
                leftEdge = bar.weaponPill.xMax;
            }
            if (hasHead)
            {
                float w = Mathf.Max(28f * k, headContentWidth);
                bar.headPill = new Rect(leftEdge + gap, row1Y, w, pillH);
                leftEdge = bar.headPill.xMax;
            }

            // Right Zone: Pause button + Score pill
            float pauseSize = pillH;
            bar.pauseButton = new Rect(frame.right - pauseSize, row1Y, pauseSize, pauseSize);

            float scoreW = Mathf.Max(52f * k, scoreContentWidth);
            bar.scorePill = new Rect(bar.pauseButton.x - gap - scoreW, row1Y, scoreW, pillH);
            float rightEdge = bar.scorePill.x;

            // Center Zone: Stage + Timer + Waves pill, centered if room allows, clamped cleanly between left & right
            float minCenterX = leftEdge + gap;
            float maxCenterX = rightEdge - gap;
            float availCenterW = Mathf.Max(0f, maxCenterX - minCenterX);
            float centerW = Mathf.Min(Mathf.Max(64f * k, centerDesiredWidth), availCenterW);
            float idealX = (frame.left + frame.right - centerW) * 0.5f;
            float clampedX = Mathf.Clamp(idealX, minCenterX, Mathf.Max(minCenterX, maxCenterX - centerW));
            bar.centerPill = new Rect(clampedX, row1Y, centerW, pillH);

            bar.subBadgeY = row1Y + pillH + 3f * k;
            return bar;
        }
    }
}
