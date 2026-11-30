using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Code-painted pixel-art icons for the HUD (zero external image files, crisp FilterMode.Point).
    /// Built lazily and cached so OnGUI allocates nothing per frame.
    /// </summary>
    public static class HudArt
    {
        static Texture2D emptyFlame;
        static Texture2D hourglass;
        static Texture2D stormBolt;
        static Texture2D starPip;
        static Texture2D crownPip;
        static Texture2D wavePipFull;
        static Texture2D wavePipEmpty;
        static readonly Texture2D[] fuelBars = new Texture2D[16];

        /// <summary>9x12 empty wick socket silhouette matching PlaceholderArt.Flame's size for clear lit vs empty shape.</summary>
        public static Texture2D EmptyFlame => emptyFlame != null ? emptyFlame : emptyFlame = BuildEmptyFlame();

        /// <summary>7x9 pixel hourglass for the storm countdown timer (shape + color).</summary>
        public static Texture2D Hourglass => hourglass != null ? hourglass : hourglass = BuildHourglass();

        /// <summary>7x9 pixel lightning bolt when the storm is active.</summary>
        public static Texture2D StormBolt => stormBolt != null ? stormBolt : stormBolt = BuildStormBolt();

        /// <summary>7x7 pixel star/spark beside the score counter.</summary>
        public static Texture2D StarPip => starPip != null ? starPip : starPip = BuildStarPip();

        /// <summary>9x7 pixel crown shown beside the score when beating the best score.</summary>
        public static Texture2D CrownPip => crownPip != null ? crownPip : crownPip = BuildCrownPip();

        /// <summary>5x5 filled diamond for an upcoming wave.</summary>
        public static Texture2D WavePipFull => wavePipFull != null ? wavePipFull : wavePipFull = BuildWavePip(true);

        /// <summary>5x5 hollow diamond for a wave already called.</summary>
        public static Texture2D WavePipEmpty => wavePipEmpty != null ? wavePipEmpty : wavePipEmpty = BuildWavePip(false);

        /// <summary>17x5 framed fuel gauge bar for continuous-fuel weapons (e.g. Lamplighter Torch).</summary>
        public static Texture2D FuelBar(float fraction)
        {
            const int width = 15;
            int filled = Mathf.Clamp(Mathf.CeilToInt(fraction * width - 0.001f), 0, width);
            if (fuelBars[filled] != null) return fuelBars[filled];
            var c = new PixelCanvas(width + 2, 5);
            c.Rect(0, 0, width + 2, 5, Palette.Ink);
            c.Rect(1, 1, width, 3, Palette.Deep);
            if (filled > 0)
            {
                Color32 fill = filled <= 3 ? Palette.Coral : filled <= 6 ? Palette.Lemon : Palette.Mint;
                c.Rect(1, 1, filled, 3, fill);
            }
            return fuelBars[filled] = c.ToTexture("HudFuel_" + filled);
        }

        static Texture2D BuildEmptyFlame()
        {
            var c = new PixelCanvas(9, 12);
            // Outer silhouette matching the flame's teardrop, filled with deep ink + subtle mist rim so it reads as an empty socket.
            c.Ellipse(4.5f, 4f, 3f, 3.2f, Palette.Deep);
            c.Ellipse(4.5f, 7f, 1.8f, 3f, Palette.Deep);
            c.Outline(Palette.Dusk);
            // Tiny unlit wick stub at the base
            c.Rect(4, 2, 1, 3, Palette.Mist);
            return c.ToTexture("HudEmptyFlame");
        }

        static Texture2D BuildHourglass()
        {
            var c = new PixelCanvas(7, 9);
            // Top & bottom caps
            c.Rect(1, 8, 5, 1, Palette.Cream);
            c.Rect(1, 0, 5, 1, Palette.Cream);
            // Glass bulbs
            c.Rect(1, 7, 5, 1, Palette.Mist);
            c.Rect(2, 6, 3, 1, Palette.Mint);
            c.Rect(3, 5, 1, 1, Palette.Mint);
            c.Rect(3, 4, 1, 1, Palette.Cream);
            c.Rect(3, 3, 1, 1, Palette.Mist);
            c.Rect(2, 2, 3, 1, Palette.Mist);
            c.Rect(1, 1, 5, 1, Palette.Mint);
            return c.ToTexture("HudHourglass");
        }

        static Texture2D BuildStormBolt()
        {
            var c = new PixelCanvas(7, 9);
            // Jagged lightning bolt (top y=8 to bottom y=0)
            c.Rect(3, 8, 3, 1, Palette.Lemon);
            c.Rect(2, 7, 3, 1, Palette.Lemon);
            c.Rect(1, 6, 3, 1, Palette.Lemon);
            c.Rect(1, 5, 5, 1, Palette.Cream);
            c.Rect(3, 4, 3, 1, Palette.Lemon);
            c.Rect(2, 3, 3, 1, Palette.Lemon);
            c.Rect(2, 2, 2, 1, Palette.Coral);
            c.Rect(1, 1, 2, 1, Palette.Coral);
            c.Rect(1, 0, 1, 1, Palette.Coral);
            return c.ToTexture("HudStormBolt");
        }

        static Texture2D BuildStarPip()
        {
            var c = new PixelCanvas(7, 7);
            c.Rect(3, 0, 1, 7, Palette.Lemon);
            c.Rect(0, 3, 7, 1, Palette.Lemon);
            c.Rect(2, 2, 3, 3, Palette.Saffron);
            c.Rect(3, 3, 1, 1, Palette.Cream);
            return c.ToTexture("HudStarPip");
        }

        static Texture2D BuildCrownPip()
        {
            var c = new PixelCanvas(9, 7);
            c.Rect(1, 1, 7, 2, Palette.Lemon);
            c.Rect(1, 3, 1, 3, Palette.Lemon);
            c.Rect(4, 3, 1, 3, Palette.Lemon);
            c.Rect(7, 3, 1, 3, Palette.Lemon);
            c.Rect(2, 3, 5, 1, Palette.Saffron);
            c.Rect(1, 6, 1, 1, Palette.Cream);
            c.Rect(4, 6, 1, 1, Palette.Cream);
            c.Rect(7, 6, 1, 1, Palette.Cream);
            return c.ToTexture("HudCrownPip");
        }

        static Texture2D BuildWavePip(bool full)
        {
            var c = new PixelCanvas(5, 5);
            // 5x5 diamond
            c.Set(2, 4, Palette.Cream);
            c.Set(1, 3, Palette.Cream); c.Set(3, 3, Palette.Cream);
            c.Set(0, 2, Palette.Cream); c.Set(4, 2, Palette.Cream);
            c.Set(1, 1, Palette.Cream); c.Set(3, 1, Palette.Cream);
            c.Set(2, 0, Palette.Cream);
            if (full)
            {
                c.Set(2, 3, Palette.Mint);
                c.Rect(1, 2, 3, 1, Palette.Mint);
                c.Set(2, 1, Palette.Mint);
                c.Set(2, 2, Palette.Cream);
            }
            return c.ToTexture(full ? "HudWavePipFull" : "HudWavePipEmpty");
        }
    }
}
