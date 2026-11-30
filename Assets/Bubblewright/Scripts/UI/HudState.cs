using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Reactive animation state for the HUD. Tracks changes in score, hearts and held weapons so the HUD
    /// responds with smooth count-ups, damage shakes, heal bounces and pickup pops instead of snapping statically.
    /// Pure logic so it can be unit-tested in EditMode without a running scene.
    /// </summary>
    public sealed class HudState
    {
        public const float ScorePopDuration = 0.28f;
        public const float ScoreDeltaDuration = 0.95f;
        public const float HeartShakeDuration = 0.38f;
        public const float HeartGainDuration = 0.42f;
        public const float SlotPopDuration = 0.34f;

        bool initialized;
        int lastScore;
        int lastHearts;
        int lastMaxHearts;
        WeaponSpec lastWeapon;
        int lastWeaponAmmo;
        WeaponSpec lastHead;
        int lastHeadAmmo;

        /// <summary>Smoothly rolling score value displayed by the HUD odometer.</summary>
        public float DisplayedScore { get; private set; }
        /// <summary>Remaining seconds for the score highlight pop (0..ScorePopDuration).</summary>
        public float ScorePopTimer { get; private set; }
        /// <summary>Most recent positive score gain (accumulates during rapid pops).</summary>
        public int PendingScoreDelta { get; private set; }
        /// <summary>Remaining seconds for the floating "+200" score delta under the score pill.</summary>
        public float ScoreDeltaTimer { get; private set; }

        /// <summary>Remaining seconds for the damaged-heart shake and coral flash.</summary>
        public float HeartShakeTimer { get; private set; }
        /// <summary>Index of the heart slot that was just lost (-1 if none).</summary>
        public int LostHeartIndex { get; private set; } = -1;

        /// <summary>Remaining seconds for the healed-heart bounce and mint glow.</summary>
        public float HeartGainTimer { get; private set; }
        /// <summary>Index of the heart slot that was just lit (-1 if none).</summary>
        public int GainedHeartIndex { get; private set; } = -1;

        /// <summary>Remaining seconds for the weapon slot pickup/refill pop.</summary>
        public float WeaponPopTimer { get; private set; }
        /// <summary>Remaining seconds for the harpoon head slot pickup/refill pop.</summary>
        public float HeadPopTimer { get; private set; }

        /// <summary>Unscaled HUD clock for subtle idle flame bob and low-health pulse.</summary>
        public float Clock { get; private set; }

        public void Reset()
        {
            initialized = false;
            DisplayedScore = 0f;
            ScorePopTimer = 0f;
            PendingScoreDelta = 0;
            ScoreDeltaTimer = 0f;
            HeartShakeTimer = 0f;
            LostHeartIndex = -1;
            HeartGainTimer = 0f;
            GainedHeartIndex = -1;
            WeaponPopTimer = 0f;
            HeadPopTimer = 0f;
            lastWeapon = null;
            lastHead = null;
            lastWeaponAmmo = 0;
            lastHeadAmmo = 0;
        }

        /// <summary>
        /// Observes current gameplay values and advances reactive HUD timers by <paramref name="dt"/> (unscaled).
        /// First call snaps cleanly to initial values with no spurious pop or shake.
        /// </summary>
        public void Sync(int score, int hearts, int maxHearts, WeaponSpec weapon, int weaponAmmo, WeaponSpec head, int headAmmo, float dt)
        {
            dt = Mathf.Max(0f, dt);
            Clock += dt;

            if (!initialized)
            {
                initialized = true;
                lastScore = score;
                DisplayedScore = score;
                lastHearts = hearts;
                lastMaxHearts = maxHearts;
                lastWeapon = weapon;
                lastWeaponAmmo = weaponAmmo;
                lastHead = head;
                lastHeadAmmo = headAmmo;
                return;
            }

            // Score change detection + smooth odometer roll
            if (score != lastScore)
            {
                int delta = score - lastScore;
                if (delta > 0)
                {
                    ScorePopTimer = ScorePopDuration;
                    PendingScoreDelta = ScoreDeltaTimer > 0f ? PendingScoreDelta + delta : delta;
                    ScoreDeltaTimer = ScoreDeltaDuration;
                }
                else
                {
                    // Run reset or debug drop: snap downward cleanly.
                    DisplayedScore = score;
                    PendingScoreDelta = 0;
                    ScoreDeltaTimer = 0f;
                }
                lastScore = score;
            }

            if (DisplayedScore < score)
            {
                float diff = score - DisplayedScore;
                float speed = Mathf.Max(180f, diff * 10f);
                DisplayedScore = Mathf.Min(score, DisplayedScore + speed * dt);
            }
            else if (DisplayedScore > score)
            {
                DisplayedScore = score;
            }

            // Heart loss / gain detection
            if (hearts < lastHearts)
            {
                LostHeartIndex = hearts; // first slot that just went dark
                HeartShakeTimer = HeartShakeDuration;
            }
            else if (hearts > lastHearts || maxHearts > lastMaxHearts)
            {
                GainedHeartIndex = Mathf.Max(0, hearts - 1);
                HeartGainTimer = HeartGainDuration;
            }
            lastHearts = hearts;
            lastMaxHearts = maxHearts;

            // Weapon & harpoon head pickup / ammo top-up detection
            if (weapon != null && (weapon != lastWeapon || weaponAmmo > lastWeaponAmmo))
                WeaponPopTimer = SlotPopDuration;
            if (head != null && (head != lastHead || headAmmo > lastHeadAmmo))
                HeadPopTimer = SlotPopDuration;
            lastWeapon = weapon;
            lastWeaponAmmo = weaponAmmo;
            lastHead = head;
            lastHeadAmmo = headAmmo;

            // Decay timers
            if (ScorePopTimer > 0f) ScorePopTimer = Mathf.Max(0f, ScorePopTimer - dt);
            if (ScoreDeltaTimer > 0f)
            {
                ScoreDeltaTimer = Mathf.Max(0f, ScoreDeltaTimer - dt);
                if (ScoreDeltaTimer <= 0f) PendingScoreDelta = 0;
            }
            if (HeartShakeTimer > 0f)
            {
                HeartShakeTimer = Mathf.Max(0f, HeartShakeTimer - dt);
                if (HeartShakeTimer <= 0f) LostHeartIndex = -1;
            }
            if (HeartGainTimer > 0f)
            {
                HeartGainTimer = Mathf.Max(0f, HeartGainTimer - dt);
                if (HeartGainTimer <= 0f) GainedHeartIndex = -1;
            }
            if (WeaponPopTimer > 0f) WeaponPopTimer = Mathf.Max(0f, WeaponPopTimer - dt);
            if (HeadPopTimer > 0f) HeadPopTimer = Mathf.Max(0f, HeadPopTimer - dt);
        }

        public int DisplayedScoreInt => Mathf.RoundToInt(DisplayedScore);
    }
}
