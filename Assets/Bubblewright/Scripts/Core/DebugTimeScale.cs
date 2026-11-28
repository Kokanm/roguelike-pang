using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Debug slow motion: the speeds the debug panel cycles through. Game.Update multiplies its frame delta by
    /// <see cref="Scale"/>, so every tick (bubbles, Wick, harpoon, effects) slows together.
    /// </summary>
    public static class DebugTimeScale
    {
        public static readonly float[] Steps = { 1f, 0.5f, 0.25f, 0.1f };

        public static float Scale(int step) => Steps[Mathf.Clamp(step, 0, Steps.Length - 1)];

        public static int Next(int step) => (Mathf.Clamp(step, 0, Steps.Length - 1) + 1) % Steps.Length;

        public static string Label(int step) => Scale(step).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "X";
    }
}
