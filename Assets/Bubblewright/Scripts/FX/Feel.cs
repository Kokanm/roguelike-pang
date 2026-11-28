using UnityEngine;

namespace Bubblewright
{
    /// <summary>Proportional feedback tiers (small / medium / large) so every event in the game stays balanced.</summary>
    public enum FeedbackTier { Small, Medium, Large }

    /// <summary>Discrete boss feel events emitted by bosses/phases so Game can fire matching FX, SFX and trauma.</summary>
    public enum BossCue
    {
        EntranceLand,
        Step,
        Cough,
        Tiring,
        CoreOpen,
        CoreShut,
        HopLaunch,
        CurtainDrop,
        PotPuff,
        Emerge,
        Dive,
        ChargeWarn,
        ChargeStart,
        ChargeSpark,
        StaggerSteam,
    }

    /// <summary>Easing curves shared across procedural animation, particles, tells and camera feel.</summary>
    public static class Ease
    {
        public static float OutQuad(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u;
        }

        public static float InQuad(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t;
        }

        public static float OutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        /// <summary>Overshoots ~10% past 1 and settles back cleanly (0 -> 1).</summary>
        public static float OutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float m = t - 1f;
            return 1f + c3 * m * m * m + c1 * m * m;
        }
    }

    /// <summary>
    /// Player accessibility toggles for game feel: shake strength (0..100%) and reduce-flashing mode
    /// (replaces stark white/cream full-body flashes with softer warm tints and removes strobe).
    /// </summary>
    public static class FeelSettings
    {
        const string ShakeKey = "Bubblewright.ShakeStrength";
        const string FlashKey = "Bubblewright.ReduceFlash";
        static readonly float[] ShakeSteps = { 0f, 0.4f, 0.8f, 1f };

        static bool loaded;
        static float shakeStrength = 0.8f;
        static bool reduceFlash;

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (PlayerPrefs.HasKey(ShakeKey))
                    shakeStrength = Mathf.Clamp01(PlayerPrefs.GetFloat(ShakeKey, 0.8f));
                if (PlayerPrefs.HasKey(FlashKey))
                    reduceFlash = PlayerPrefs.GetInt(FlashKey, 0) != 0;
            }
            catch { }
        }

        public static float ShakeStrength
        {
            get { EnsureLoaded(); return shakeStrength; }
            set
            {
                EnsureLoaded();
                shakeStrength = Mathf.Clamp01(value);
                try { PlayerPrefs.SetFloat(ShakeKey, shakeStrength); PlayerPrefs.Save(); } catch { }
            }
        }

        public static bool ReduceFlash
        {
            get { EnsureLoaded(); return reduceFlash; }
            set
            {
                EnsureLoaded();
                reduceFlash = value;
                try { PlayerPrefs.SetInt(FlashKey, reduceFlash ? 1 : 0); PlayerPrefs.Save(); } catch { }
            }
        }

        /// <summary>Cycles shake strength: 0% -> 40% -> 80% -> 100% -> 0%.</summary>
        public static void StepShakeStrength()
        {
            float current = ShakeStrength;
            for (int i = 0; i < ShakeSteps.Length; i++)
            {
                if (current < ShakeSteps[i] - 0.05f)
                {
                    ShakeStrength = ShakeSteps[i];
                    return;
                }
            }
            ShakeStrength = ShakeSteps[0];
        }

        public static string ShakeLabel()
        {
            int pct = Mathf.RoundToInt(ShakeStrength * 100f);
            return pct <= 0 ? "SHAKE: OFF" : $"SHAKE: {pct}%";
        }

        public static string FlashLabel() => ReduceFlash ? "FLASH: REDUCED" : "FLASH: FULL";

        /// <summary>For unit tests: sets in-memory values without touching PlayerPrefs.</summary>
        public static void OverrideForTests(float shake, bool reduce)
        {
            loaded = true;
            shakeStrength = Mathf.Clamp01(shake);
            reduceFlash = reduce;
        }
    }

    /// <summary>
    /// Decaying trauma camera shake using layered incommensurate sines (never per-frame random static).
    /// Ticks in real time so shake keeps decaying smoothly during hit-stop, and snaps cleanly to zero at rest.
    /// </summary>
    public struct TraumaShake
    {
        public float Trauma { get; private set; }
        public Vector2 Offset { get; private set; }

        float clock;

        /// <summary>Events add trauma instead of overwriting, clamped to [0, 1].</summary>
        public void Add(float amount)
        {
            if (amount <= 0f) return;
            Trauma = Mathf.Clamp01(Trauma + amount);
        }

        public void Reset()
        {
            Trauma = 0f;
            Offset = Vector2.zero;
            clock = 0f;
        }

        /// <summary>
        /// Advances trauma in real time and computes the pixel-snapped visual offset in world units.
        /// Shake output scales with trauma^2 * strength so light hits nudge softly and heavy impacts punch.
        /// </summary>
        public Vector2 Tick(float realDt, float decay, float maxPixels, float pixelsPerUnit, float strength)
        {
            if (Trauma <= 0f)
            {
                Offset = Vector2.zero;
                return Vector2.zero;
            }
            float dt = Mathf.Max(0f, realDt);
            Trauma = Mathf.Max(0f, Trauma - Mathf.Max(0.01f, decay) * dt);
            if (Trauma <= 0f)
            {
                Offset = Vector2.zero;
                return Vector2.zero;
            }

            float shake = Trauma * Trauma * Mathf.Clamp01(strength);
            if (shake <= 0f || maxPixels <= 0f || pixelsPerUnit <= 0f)
            {
                Offset = Vector2.zero;
                return Vector2.zero;
            }

            clock += dt * 34f;
            // Layered sines at unrelated rates: smooth punchy motion, never a random per-frame buzz.
            float nx = 0.6f * Mathf.Sin(clock * 1.13f) + 0.4f * Mathf.Sin(clock * 2.41f);
            float ny = 0.6f * Mathf.Sin(clock * 1.67f + 1.3f) + 0.4f * Mathf.Sin(clock * 2.89f + 2.1f);
            float ox = Mathf.Round(nx * maxPixels * shake) / pixelsPerUnit;
            float oy = Mathf.Round(ny * maxPixels * shake) / pixelsPerUnit;
            Offset = new Vector2(ox, oy);
            return Offset;
        }
    }

    /// <summary>
    /// Visual-only squash/stretch pop with Ease.OutBack overshoot that always snaps to exact Vector3.one at rest.
    /// Retriggering cleanly replaces the active pop so overlapping events never fight or drift scale.
    /// </summary>
    public struct ScaleSpring
    {
        Vector2 start;
        float elapsed, duration;
        bool active;

        public bool Active => active;
        public Vector3 Current { get; private set; }

        public void Reset()
        {
            active = false;
            elapsed = duration = 0f;
            Current = Vector3.one;
        }

        public void Trigger(Vector2 startScale, float dur)
        {
            start = startScale;
            duration = Mathf.Max(0.01f, dur);
            elapsed = 0f;
            active = true;
            Current = new Vector3(start.x, start.y, 1f);
        }

        public Vector3 Tick(float dt)
        {
            if (!active)
            {
                Current = Vector3.one;
                return Vector3.one;
            }
            elapsed += Mathf.Max(0f, dt);
            if (elapsed >= duration)
            {
                active = false;
                Current = Vector3.one;
                return Vector3.one;
            }
            float k = Ease.OutBack(elapsed / duration);
            float x = Mathf.LerpUnclamped(start.x, 1f, k);
            float y = Mathf.LerpUnclamped(start.y, 1f, k);
            Current = new Vector3(x, y, 1f);
            return Current;
        }
    }

    /// <summary>
    /// Tracks hit-stop freeze frames safely across overlapping hits and buffers one-frame inputs
    /// (Jump, Fire, Weapon) so pressing a button during a freeze is never dropped.
    /// </summary>
    public struct HitStopTracker
    {
        public float Remaining { get; private set; }
        public bool Active => Remaining > 0f;
        public bool BufferedJump { get; private set; }
        public bool BufferedFire { get; private set; }
        public bool BufferedWeapon { get; private set; }

        /// <summary>Extends hit-stop to at least duration; a shorter overlapping hit never cuts a longer stop short.</summary>
        public void Trigger(float duration)
        {
            if (duration <= 0f) return;
            if (duration > Remaining) Remaining = duration;
        }

        public void Reset()
        {
            Remaining = 0f;
            ClearBuffers();
        }

        public void ClearBuffers()
        {
            BufferedJump = BufferedFire = BufferedWeapon = false;
        }

        public void BufferInput(bool jump, bool fire, bool weapon)
        {
            if (jump) BufferedJump = true;
            if (fire) BufferedFire = true;
            if (weapon) BufferedWeapon = true;
        }

        /// <summary>Advances the freeze timer by realDt. Returns true if still frozen this frame.</summary>
        public bool Step(float realDt)
        {
            if (Remaining <= 0f) return false;
            Remaining = Mathf.Max(0f, Remaining - Mathf.Max(0f, realDt));
            return true;
        }

        /// <summary>Merges any inputs buffered during the freeze into this frame's inputs and clears the buffers.</summary>
        public void ConsumeBuffers(ref bool jump, ref bool fire, ref bool weapon)
        {
            jump |= BufferedJump;
            fire |= BufferedFire;
            weapon |= BufferedWeapon;
            ClearBuffers();
        }
    }
}
