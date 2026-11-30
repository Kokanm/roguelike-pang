using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Pixel-framed, reactive gameplay HUD: safe-area clamped 3-zone top bar (vitals &amp; loadout, stage/timer/waves,
    /// score &amp; pause), framed boss bar, sub-badges, and a visual desktop build tray in the ground strip.
    /// Layout math lives in HudLayout and reactive animation timers live in HudState.
    /// </summary>
    public partial class Game
    {
        readonly HudState hudState = new HudState();
        GUIStyle hudSmallStyle;

        void TickHud(float realDt)
        {
            if (run == null || state == State.Title || state == State.Select) return;
            int hearts = wick != null ? wick.Hearts : run.Hearts;
            hudState.Sync(run.Score, hearts, run.MaxHearts, run.Weapon, run.WeaponAmmo, run.Head, run.HeadAmmo, realDt);
        }

        void ResetHudState() => hudState.Reset();

        void EnsureHudStyles(int k)
        {
            if (hudSmallStyle == null)
            {
                hudSmallStyle = new GUIStyle(textStyle)
                {
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = false,
                };
            }
            hudSmallStyle.fontSize = Mathf.Max(6, 7 * k);
        }

        /// <summary>Draws the full gameplay HUD: top bar, boss bar, sub-badges, and desktop build tray.</summary>
        void DrawHud(Vector2 topLeft, Vector2 topRight, int k, bool touchUi)
        {
            EnsureHudStyles(k);

            var frame = HudLayout.ComputeSafeFrame(topLeft, topRight, UnityEngine.Device.Screen.safeArea, Screen.width, Screen.height, k);
            var flameTex = PlaceholderArt.I.Flame.texture;

            bool hasWeapon = run.Weapon != null && run.Weapon.IconTexture != null;
            bool hasHead = run.Head != null && run.Head.IconTexture != null;
            float weaponGauge = weaponBehaviour?.Gauge ?? -1f;
            float headGauge = headBehaviour?.Gauge ?? -1f;
            bool weaponDimmed = weaponBehaviour != null && weaponBehaviour.Dimmed;
            bool headDimmed = headBehaviour != null && headBehaviour.Dimmed;

            float weaponW = hasWeapon ? MeasureSlotPillWidth(run.Weapon, run.WeaponAmmo, weaponGauge, k) : 0f;
            float headW = hasHead ? MeasureSlotPillWidth(run.Head, run.HeadAmmo, headGauge, k) : 0f;

            bool showTimer = state != State.Path;
            bool showBoss = boss != null && state != State.Path && state != State.Pick;
            string stageText = CompactStageLabel();
            string timerText = showTimer ? FormatStormTime(out _, out _) : null;
            int waveCount = showTimer && waves != null ? waves.Total : 0;
            float centerW = MeasureCenterPillWidth(stageText, timerText, waveCount, k);

            string scoreText = $"{hudState.DisplayedScoreInt:000000}";
            float scoreW = MeasureScorePillWidth(scoreText, run.IsHard, newBest, k);

            var layout = HudLayout.ComputeTopBar(
                frame, k, run.MaxHearts, flameTex.width,
                hasWeapon, hasHead, weaponW, headW, centerW, scoreW, showBoss);

            // Row 0: Full-width storm timer strip
            if (showTimer) DrawStormTimerBar(layout.timerBar, k);

            // Boss bar + framed nameplate when fighting a boss
            if (showBoss) DrawBossHud(layout.bossBar, layout.bossNameplate, k);

            // Row 1 Left: Vitals & Loadout
            DrawHeartsPill(layout.heartsPill, flameTex, k);
            if (hasWeapon)
                DrawWeaponSlotPill(layout.weaponPill, run.Weapon, run.WeaponAmmo, weaponGauge, weaponDimmed, hudState.WeaponPopTimer, Palette.Mint, k);
            if (hasHead)
                DrawWeaponSlotPill(layout.headPill, run.Head, run.HeadAmmo, headGauge, headDimmed, hudState.HeadPopTimer, Palette.Saffron, k);

            // Row 1 Center: Stage + Timer + Waves
            DrawCenterPill(layout.centerPill, stageText, showTimer, k);

            // Row 1 Right: Score + Pause
            DrawScorePill(layout.scorePill, scoreText, k);
            pauseButtonRect = layout.pauseButton;
            DrawPausePillButton(pauseButtonRect, k);

            // Row 2: Hard road / Debug badges (left) & floating score delta pop (right)
            DrawSubBadges(frame.left, layout.subBadgeY, k);
            DrawScoreDeltaPop(layout.scorePill, k);

            // Bottom ground strip: visual build tray + desktop controls, or mobile button labels
            if (!paused)
            {
                if (!touchUi)
                    DrawDesktopGroundStrip(frame, k);
                else if (touchView != null && touchView.Visible)
                    DrawMobileControlLabels(k);
            }
        }

        // ------------------------------------------------------------------ framed pill primitive

        /// <summary>Pixel-art framed HUD pill: soft drop shadow, 1k border, dark ink fill, and subtle top inner highlight.</summary>
        void DrawHudPill(Rect r, Color borderColor, int k, Color? fillOverride = null)
        {
            // Grounding drop shadow
            FillRect(new Rect(r.x + k, r.y + k, r.width, r.height), WithAlpha(Palette.Ink, 0.35f));
            // Outer pixel border
            FillRect(r, borderColor);
            // Dark semi-opaque interior
            var inner = Grow(r, -k);
            FillRect(inner, fillOverride ?? WithAlpha(Palette.Ink, UiText.HudPanelAlpha));
            // Crisp 1k top inner bevel highlight
            if (inner.height > 2 * k)
                FillRect(new Rect(inner.x, inner.y, inner.width, k), WithAlpha(Palette.Cream, 0.08f));
        }

        // ------------------------------------------------------------------ hearts

        void DrawHeartsPill(Rect r, Texture2D flameTex, int k)
        {
            bool lowHealth = wick.Hearts == 1 && state == State.Play;
            bool shaking = hudState.HeartShakeTimer > 0f;
            bool gaining = hudState.HeartGainTimer > 0f;
            bool reduceFlash = FeelSettings.ReduceFlash;

            float shakeX = 0f;
            if (shaking && !reduceFlash)
            {
                float t = hudState.HeartShakeTimer / HudState.HeartShakeDuration;
                shakeX = Mathf.Round(Mathf.Sin(t * Mathf.PI * 5f) * 1.5f * k);
            }
            var drawRect = new Rect(r.x + shakeX, r.y, r.width, r.height);

            Color border = Palette.Mist;
            if (shaking) border = Palette.Coral;
            else if (gaining) border = Palette.Mint;
            else if (lowHealth)
            {
                float pulse = reduceFlash ? 1f : 0.65f + 0.35f * Mathf.Sin(hudState.Clock * 8f);
                border = Color.Lerp(Palette.Mist, Palette.Coral, pulse);
            }

            DrawHudPill(drawRect, border, k);

            float startX = drawRect.x + 4f * k;
            float baseY = drawRect.y + Mathf.Floor((drawRect.height - flameTex.height * k) * 0.5f);
            float step = (flameTex.width + 2f) * k;
            var emptyTex = HudArt.EmptyFlame;

            for (int i = 0; i < run.MaxHearts; i++)
            {
                bool lit = i < wick.Hearts;
                float x = Mathf.Round(startX + i * step);
                float y = baseY;

                if (lit)
                {
                    // Gentle pixel bob on lit flames (disabled under ReduceFlash)
                    if (!reduceFlash && !paused)
                    {
                        float phase = hudState.Clock * (lowHealth ? 10f : 4.2f) + i * 1.3f;
                        y += Mathf.Round(Mathf.Sin(phase) * 0.55f) * k;
                    }
                    // Pop upward briefly when newly healed
                    if (gaining && i == hudState.GainedHeartIndex)
                    {
                        float p = hudState.HeartGainTimer / HudState.HeartGainDuration;
                        y -= Mathf.Round(Mathf.Sin(p * Mathf.PI) * 2.5f * k);
                    }
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(x, y, flameTex.width * k, flameTex.height * k), flameTex);
                }
                else
                {
                    // Distinct unlit wick socket silhouette (shape + color), with brief coral flash on the just-lost slot
                    if (shaking && i == hudState.LostHeartIndex && !reduceFlash)
                    {
                        float p = hudState.HeartShakeTimer / HudState.HeartShakeDuration;
                        GUI.color = Color.Lerp(Color.white, Palette.Coral, p);
                    }
                    else
                    {
                        GUI.color = Color.white;
                    }
                    GUI.DrawTexture(new Rect(x, y, emptyTex.width * k, emptyTex.height * k), emptyTex);
                }
            }
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ weapon & head slots

        float MeasureSlotPillWidth(WeaponSpec spec, int ammo, float gauge, int k)
        {
            var tex = spec.IconTexture;
            float iconW = tex != null ? tex.width * k : 11f * k;
            float valueW = gauge >= 0f
                ? 17f * k
                : MeasureTextWidth(hudSmallStyle, $"x{ammo}");
            return 4f * k + iconW + 2f * k + valueW + 4f * k;
        }

        void DrawWeaponSlotPill(Rect r, WeaponSpec spec, int ammo, float gauge, bool dimmed, float popTimer, Color accentBorder, int k)
        {
            var tex = spec.IconTexture;
            if (tex == null) return;

            float liftY = 0f;
            Color border = dimmed ? Palette.Mist : accentBorder;
            if (popTimer > 0f)
            {
                float p = popTimer / HudState.SlotPopDuration;
                liftY = Mathf.Round(Mathf.Sin(p * Mathf.PI) * 2f * k);
                if (!FeelSettings.ReduceFlash) border = Color.Lerp(accentBorder, Palette.Cream, p);
            }

            var drawRect = new Rect(r.x, r.y - liftY, r.width, r.height);
            DrawHudPill(drawRect, border, k);

            float x = drawRect.x + 4f * k;
            float iconW = tex.width * k, iconH = tex.height * k;
            float iconY = drawRect.y + Mathf.Floor((drawRect.height - iconH) * 0.5f);
            GUI.color = dimmed ? new Color(0.65f, 0.65f, 0.72f, 1f) : Color.white;
            GUI.DrawTexture(new Rect(x, iconY, iconW, iconH), tex);
            GUI.color = Color.white;

            x += iconW + 2f * k;
            if (gauge >= 0f)
            {
                var barTex = HudArt.FuelBar(gauge);
                float barY = drawRect.y + Mathf.Floor((drawRect.height - barTex.height * k) * 0.5f);
                GUI.DrawTexture(new Rect(x, barY, barTex.width * k, barTex.height * k), barTex);
            }
            else
            {
                Color numColor = dimmed ? UiText.Secondary : ammo <= 1 ? UiText.Warning : UiText.Primary;
                DrawMiddleLabel(hudSmallStyle, $"x{ammo}", new Rect(x, drawRect.y, drawRect.xMax - x - 2f * k, drawRect.height), numColor, TextAnchor.MiddleLeft);
            }
        }

        // ------------------------------------------------------------------ storm timer bar & center pill

        string FormatStormTime(out bool warn, out float fraction)
        {
            float limit = Mathf.Max(1f, StageTimeLimit);
            float left = Mathf.Max(0f, limit - stormClock);
            fraction = storm ? 1f : Mathf.Clamp01(left / limit);
            warn = !storm && left <= T.stormWarning;
            return storm ? "STORM" : $"{Mathf.FloorToInt(Mathf.Ceil(left) / 60f)}:{Mathf.CeilToInt(left) % 60:00}";
        }

        void DrawStormTimerBar(Rect track, int k)
        {
            FormatStormTime(out bool warn, out float fraction);
            bool reduceFlash = FeelSettings.ReduceFlash;

            FillRect(track, WithAlpha(Palette.Ink, UiText.TimerTrackAlpha));

            Color fill = storm ? Palette.Coral : warn ? Palette.Lemon : Palette.Mint;
            if (storm && !reduceFlash)
                fill.a = 0.75f + 0.25f * Mathf.Sin(hudState.Clock * 10f);
            else if (warn && !reduceFlash)
                fill.a = 0.65f + 0.35f * Mathf.Sin(hudState.Clock * 12f);

            float w = Mathf.Round(track.width * fraction);
            if (w > 0f)
            {
                FillRect(new Rect(track.x, track.y, w, track.height), fill);
                // Crisp cream leading edge glint
                if (!storm && w >= 2f * k)
                    FillRect(new Rect(track.x + w - k, track.y, k, track.height), Palette.Cream);
            }
        }

        string CompactStageLabel()
        {
            string label = run.IsBossStage
                ? $"W{run.World} BOSS"
                : $"{run.World}-{run.StageInWorld} {run.WorldName.ToUpperInvariant()}";
            if (Map != null && Map.Storeys > 1) label += $" F{activeStorey + 1}/{Map.Storeys}";
            return label;
        }

        float MeasureCenterPillWidth(string stageText, string timerText, int waveCount, int k)
        {
            float w = 5f * k + MeasureTextWidth(hudSmallStyle, stageText) + 5f * k;
            if (!string.IsNullOrEmpty(timerText))
            {
                w += 6f * k + 7f * k + 2f * k + MeasureTextWidth(hudSmallStyle, timerText);
            }
            if (waveCount > 0)
            {
                w += 6f * k + waveCount * 6f * k;
            }
            return w + 2f * k;
        }

        void DrawCenterPill(Rect r, string stageText, bool showTimer, int k)
        {
            if (r.width <= 10f * k) return;

            bool warn = false;
            string timerText = showTimer ? FormatStormTime(out warn, out _) : null;
            bool reduceFlash = FeelSettings.ReduceFlash;

            Color border = Palette.Mist;
            if (showTimer && storm) border = Palette.Coral;
            else if (showTimer && warn)
            {
                float pulse = reduceFlash ? 1f : 0.6f + 0.4f * Mathf.Sin(hudState.Clock * 8f);
                border = Color.Lerp(Palette.Mist, Palette.Lemon, pulse);
            }
            else if (run.IsBossStage) border = Palette.Mint;

            DrawHudPill(r, border, k);

            float x = r.x + 5f * k;
            float stageW = MeasureTextWidth(hudSmallStyle, stageText);
            float maxStageW = Mathf.Max(0f, r.xMax - x - 4f * k);
            DrawMiddleLabel(hudSmallStyle, stageText, new Rect(x, r.y, Mathf.Min(stageW + 2f * k, maxStageW), r.height),
                run.IsBossStage ? UiText.Accent : UiText.Primary, TextAnchor.MiddleLeft);
            x += stageW;

            if (showTimer && x + 22f * k < r.xMax)
            {
                // Subtle vertical divider
                x += 3f * k;
                FillRect(new Rect(x, r.y + 4f * k, k, r.height - 8f * k), WithAlpha(Palette.Mist, 0.35f));
                x += 3f * k;

                // Hourglass / storm bolt icon
                var icon = storm ? HudArt.StormBolt : HudArt.Hourglass;
                float iconY = r.y + Mathf.Floor((r.height - icon.height * k) * 0.5f);
                GUI.DrawTexture(new Rect(x, iconY, icon.width * k, icon.height * k), icon);
                x += icon.width * k + 2f * k;

                float timeW = MeasureTextWidth(hudSmallStyle, timerText);
                Color timeColor = storm || warn ? UiText.Warning : UiText.Primary;
                DrawMiddleLabel(hudSmallStyle, timerText, new Rect(x, r.y, Mathf.Min(timeW + 2f * k, r.xMax - x - 2f * k), r.height),
                    timeColor, TextAnchor.MiddleLeft);
                x += timeW;
            }

            // Wave pips neatly embedded on the right side of the center pill
            if (showTimer && waves != null && waves.Total > 0 && x + 6f * k + waves.Total * 6f * k <= r.xMax - 2f * k)
            {
                x += 3f * k;
                FillRect(new Rect(x, r.y + 4f * k, k, r.height - 8f * k), WithAlpha(Palette.Mist, 0.35f));
                x += 3f * k;

                float pipSize = 5f * k;
                float pipY = r.y + Mathf.Floor((r.height - pipSize) * 0.5f);
                for (int i = 0; i < waves.Total; i++)
                {
                    bool coming = i >= waves.Total - waves.WavesLeft;
                    GUI.DrawTexture(new Rect(Mathf.Round(x + i * 6f * k), pipY, pipSize, pipSize),
                        coming ? HudArt.WavePipFull : HudArt.WavePipEmpty);
                }
            }
        }

        // ------------------------------------------------------------------ score & pause

        float MeasureScorePillWidth(string scoreText, bool isHard, bool isBest, int k)
        {
            float iconW = (isBest ? HudArt.CrownPip.width : HudArt.StarPip.width) * k;
            float hardW = isHard ? MeasureTextWidth(hudSmallStyle, "2X") + 4f * k : 0f;
            float scoreW = MeasureTextWidth(textStyle, scoreText);
            return 4f * k + hardW + iconW + 3f * k + scoreW + 5f * k;
        }

        void DrawScorePill(Rect r, string scoreText, int k)
        {
            bool popping = hudState.ScorePopTimer > 0f;
            float popFrac = popping ? hudState.ScorePopTimer / HudState.ScorePopDuration : 0f;

            Color border = popping && !FeelSettings.ReduceFlash
                ? Color.Lerp(Palette.Mist, Palette.Mint, popFrac)
                : newBest ? Palette.Lemon : Palette.Mist;

            DrawHudPill(r, border, k);

            float x = r.x + 4f * k;
            if (run.IsHard)
            {
                float badgeW = MeasureTextWidth(hudSmallStyle, "2X") + 2f * k;
                var badgeRect = new Rect(x, r.y + 3f * k, badgeW, r.height - 6f * k);
                FillRect(badgeRect, WithAlpha(Palette.Lemon, 0.18f));
                DrawMiddleLabel(hudSmallStyle, "2X", badgeRect, UiText.Warning, TextAnchor.MiddleCenter);
                x += badgeW + 2f * k;
            }

            var icon = newBest ? HudArt.CrownPip : HudArt.StarPip;
            float iconY = r.y + Mathf.Floor((r.height - icon.height * k) * 0.5f);
            GUI.DrawTexture(new Rect(x, iconY, icon.width * k, icon.height * k), icon);
            x += icon.width * k + 3f * k;

            Color scoreColor = popping ? UiText.Accent : UiText.Primary;
            DrawMiddleLabel(textStyle, scoreText, new Rect(x, r.y, r.xMax - x - 4f * k, r.height), scoreColor, TextAnchor.MiddleRight);
        }

        void DrawScoreDeltaPop(Rect scorePill, int k)
        {
            if (hudState.ScoreDeltaTimer <= 0f || hudState.PendingScoreDelta <= 0) return;
            float t = 1f - hudState.ScoreDeltaTimer / HudState.ScoreDeltaDuration; // 0..1
            float alpha = t < 0.65f ? 1f : Mathf.Clamp01((1f - t) / 0.35f);
            float driftY = FeelSettings.ReduceFlash ? 0f : -Mathf.Round(t * 6f * k);
            string text = $"+{hudState.PendingScoreDelta}";
            float w = MeasureTextWidth(hudSmallStyle, text) + 6f * k;
            var r = new Rect(scorePill.xMax - w, scorePill.yMax + 2f * k + driftY, w, 10f * k);

            Color c = UiText.Accent;
            c.a = alpha;
            DrawMiddleLabel(hudSmallStyle, text, r, c, TextAnchor.MiddleRight);
        }

        void DrawPausePillButton(Rect r, int k)
        {
            bool hovered = !TouchControlsView.IsMobile && !paused && r.Contains(Event.current.mousePosition);
            DrawHudPill(r, hovered ? Palette.Mint : Palette.Mist, k, hovered ? UiText.CardFillHover : (Color?)null);

            float barW = 2f * k;
            float barH = r.height - 8f * k;
            float barY = r.y + 4f * k;
            Color iconColor = hovered ? UiText.Accent : UiText.Primary;
            FillRect(new Rect(Mathf.Round(r.center.x - 3f * k), barY, barW, barH), iconColor);
            FillRect(new Rect(Mathf.Round(r.center.x + k), barY, barW, barH), iconColor);
        }

        // ------------------------------------------------------------------ boss HUD

        void DrawBossHud(Rect barRect, Rect nameplateRect, int k)
        {
            // Segmented boss health bar with crisp 1k ink border
            var segs = BossFight.BarSegments(boss, barRect.width, 2f * k);
            for (int i = 0; i < segs.Count; i++)
            {
                var seg = segs[i];
                float sx = Mathf.Round(barRect.x + seg.x), sw = Mathf.Round(seg.width);
                var segRect = new Rect(sx, barRect.y, sw, barRect.height);
                FillRect(segRect, WithAlpha(Palette.Ink, 0.85f));
                var inner = Grow(segRect, -k);
                if (inner.width <= 0f || inner.height <= 0f) continue;
                FillRect(inner, WithAlpha(Palette.Ink, UiText.TimerTrackAlpha));

                if (bossBarTrail != null && i < bossBarTrail.Length && bossBarTrail[i] > seg.fill + 0.005f)
                {
                    float tw = Mathf.Round(inner.width * bossBarTrail[i]);
                    FillRect(new Rect(inner.x, inner.y, tw, inner.height), Palette.Coral);
                }
                float w = Mathf.Round(inner.width * seg.fill);
                if (w <= 0f) continue;
                bool activeFlash = i == boss.PhaseIndex && bossBarFlash > 0f && !FeelSettings.ReduceFlash;
                Color fill = activeFlash ? Color.Lerp(CurrentTheme.tileCap, Palette.Cream, bossBarFlash / 0.14f) : (Color)CurrentTheme.tileCap;
                FillRect(new Rect(inner.x, inner.y, w, inner.height), fill);
                FillRect(new Rect(inner.x + Mathf.Max(0f, w - k), inner.y, Mathf.Min(k, w), inner.height), Palette.Cream);
            }

            DrawBossPartBars(k);

            // Framed nameplate bar under the boss health bar
            FillRect(nameplateRect, WithAlpha(Palette.Ink, UiText.HudPanelAlpha));
            FillRect(new Rect(nameplateRect.x, nameplateRect.yMax - k, nameplateRect.width, k), WithAlpha(Palette.Mist, 0.35f));
            DrawMiddleLabel(hudSmallStyle, boss.Name,
                new Rect(nameplateRect.x + 4f * k, nameplateRect.y, nameplateRect.width * 0.65f, nameplateRect.height),
                UiText.Primary, TextAnchor.MiddleLeft);
            DrawMiddleLabel(hudSmallStyle, $"{boss.Hp}/{boss.MaxHp}",
                new Rect(nameplateRect.x + nameplateRect.width * 0.5f, nameplateRect.y, nameplateRect.width * 0.5f - 4f * k, nameplateRect.height),
                UiText.Accent, TextAnchor.MiddleRight);
        }

        // ------------------------------------------------------------------ sub-badges (hard road / debug)

        void DrawSubBadges(float leftX, float y, int k)
        {
            float x = leftX;
            float badgeH = 12f * k;
            var hardDebuff = run.CurrentDebuff;
            if (hardDebuff != null)
            {
                string text = $"HARD: {hardDebuff.Name.ToUpperInvariant()}";
                float w = MeasureTextWidth(hudSmallStyle, text) + 8f * k;
                var r = new Rect(x, y, w, badgeH);
                DrawHudPill(r, Palette.Lemon, k);
                DrawMiddleLabel(hudSmallStyle, text, r, UiText.Warning, TextAnchor.MiddleCenter);
                x += w + 3f * k;
            }

            string cheats = DebugSummary();
            if (cheats != null)
            {
                float w = MeasureTextWidth(hudSmallStyle, cheats) + 8f * k;
                var r = new Rect(x, y, w, badgeH);
                DrawHudPill(r, Palette.Coral, k);
                DrawMiddleLabel(hudSmallStyle, cheats, r, UiText.Warning, TextAnchor.MiddleCenter);
            }
        }

        // ------------------------------------------------------------------ desktop ground strip (visual build tray)

        void DrawDesktopGroundStrip(HudLayout.SafeFrame frame, int k)
        {
            Vector2 stripMid = WorldToGui(new Vector2(-T.HalfWidth, camPanY - T.groundStrip * 0.5f));
            float trayH = 22f * k;
            float trayY = Mathf.Round(stripMid.y - trayH * 0.5f);

            // Right side: concise contextual controls pill
            string controlsText = run.Weapon != null
                ? "I: WEAPON   ESC: PAUSE"
                : "ESC: PAUSE";
            float ctrlW = MeasureTextWidth(hudSmallStyle, controlsText) + 10f * k;
            var ctrlRect = new Rect(frame.right - ctrlW, trayY + 2f * k, ctrlW, trayH - 4f * k);
            DrawHudPill(ctrlRect, WithAlpha(Palette.Mist, 0.7f), k);
            DrawMiddleLabel(hudSmallStyle, controlsText, ctrlRect, UiText.Secondary, TextAnchor.MiddleCenter);

            // Left side: visual upgrade icons tray (or concise movement hint before first upgrade)
            var items = run.BuildItems();
            float maxLeftW = Mathf.Max(0f, ctrlRect.x - 4f * k - frame.left);
            if (items.Count == 0)
            {
                string hint = "A/D: MOVE   SHIFT: JUMP   SPACE: FIRE";
                float hintW = Mathf.Min(maxLeftW, MeasureTextWidth(hudSmallStyle, hint) + 10f * k);
                var hintRect = new Rect(frame.left, trayY + 2f * k, hintW, trayH - 4f * k);
                DrawHudPill(hintRect, WithAlpha(Palette.Mist, 0.7f), k);
                DrawMiddleLabel(hudSmallStyle, hint, hintRect, UiText.Secondary, TextAnchor.MiddleCenter);
                return;
            }

            // Show upgrade icons in compact framed slots with stack count tags
            float iconSize = 14f * k;
            float slotGap = 3f * k;
            float labelW = MeasureTextWidth(hudSmallStyle, "BUILD") + 6f * k;
            float x = frame.left;

            // Compute how many items fit cleanly
            int shown = 0;
            float usedW = labelW + 4f * k;
            for (int i = 0; i < items.Count; i++)
            {
                float slotW = iconSize + (items[i].count > 1 ? 10f * k : 4f * k);
                if (usedW + slotW + slotGap > maxLeftW) break;
                usedW += slotW + slotGap;
                shown++;
            }

            var trayRect = new Rect(x, trayY, Mathf.Min(maxLeftW, usedW + 2f * k), trayH);
            DrawHudPill(trayRect, WithAlpha(Palette.Mist, 0.75f), k);

            DrawMiddleLabel(hudSmallStyle, "BUILD", new Rect(trayRect.x + 4f * k, trayRect.y, labelW, trayRect.height),
                UiText.Secondary, TextAnchor.MiddleLeft);

            float cx = trayRect.x + labelW + 2f * k;
            for (int i = 0; i < shown; i++)
            {
                var (upgrade, count) = items[i];
                var icon = PlaceholderArt.I.UpgradeIcon(upgrade.Name);
                float iconY = trayRect.y + Mathf.Floor((trayRect.height - iconSize) * 0.5f);
                var box = new Rect(cx, iconY - k, iconSize + 2f * k, iconSize + 2f * k);
                FillRect(box, Palette.Deep);
                if (icon != null)
                    GUI.DrawTexture(new Rect(cx + k, iconY, iconSize, iconSize), icon);
                cx += box.width + k;

                if (count > 1)
                {
                    DrawMiddleLabel(hudSmallStyle, $"x{count}", new Rect(cx, trayRect.y, 12f * k, trayRect.height),
                        UiText.Accent, TextAnchor.MiddleLeft);
                    cx += 10f * k;
                }
                cx += slotGap;
            }
        }

        // ------------------------------------------------------------------ mobile ground strip labels

        void DrawMobileControlLabels(int k)
        {
            float labelY = WorldToGui(new Vector2(0f, touchView.LabelY)).y;
            float h = 10f * k;
            if (!touchView.PadActive)
            {
                string moveText = touchView.NearLadder ? "MOVE / CLIMB" : "DRAG TO MOVE";
                DrawTouchLabel(touchView.MoveHintPosition.x, labelY, h, moveText, 84f * k);
            }
            DrawTouchLabel(touchView.FireButtonPosition.x, labelY, h, "FIRE", 44f * k);
            DrawTouchLabel(touchView.JumpButtonPosition.x, labelY, h, "JUMP", 44f * k);
            if (touchView.WeaponVisible)
                DrawTouchLabel(touchView.WeaponButtonPosition.x, labelY, h, "WEAPON", 48f * k);
        }

        void DrawTouchLabel(float worldX, float guiY, float height, string text, float width)
        {
            float cx = WorldToGui(new Vector2(worldX, 0f)).x;
            var r = new Rect(Mathf.Round(cx - width * 0.5f), Mathf.Round(guiY), width, height);
            DrawMiddleLabel(hudSmallStyle, text, r, UiText.Secondary, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ text helpers

        static float MeasureTextWidth(GUIStyle style, string text) =>
            string.IsNullOrEmpty(text) ? 0f : style.CalcSize(new GUIContent(text)).x;

        void DrawMiddleLabel(GUIStyle style, string text, Rect r, Color color, TextAnchor anchor)
        {
            var prevAlign = style.alignment;
            style.alignment = anchor;
            SetTextColor(style, Palette.Ink);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            SetTextColor(style, color);
            GUI.Label(r, text, style);
            style.alignment = prevAlign;
        }
    }
}
