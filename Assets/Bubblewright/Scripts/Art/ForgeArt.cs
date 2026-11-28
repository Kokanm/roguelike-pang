using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// The Crucible Forge, painted in code from the Lava world's palette plus steel (design spec, World 6, and the Boss
    /// Sheet): basalt and iron with a glowing seam, no eyes, a 1 px ink outline. The boss is not one sprite: it is the
    /// rectangles of its parts (ForgeRig draws them), so what you see is exactly what a weapon can touch. The boss's own
    /// body sprite is a clear pixel. The cores are a cream disc inside a 1 px ring of the world's accent; closed they are
    /// dark steel like the armour.
    /// </summary>
    public static class ForgeArt
    {
        const int Ppu = 15;
        const int CoreSizePx = 36;

        static readonly Dictionary<string, PlaceholderArt.BossSprites> cache = new Dictionary<string, PlaceholderArt.BossSprites>();
        static readonly Dictionary<string, Sprite> cores = new Dictionary<string, Sprite>();

        public static PlaceholderArt.BossSprites For(Theme theme)
        {
            if (cache.TryGetValue(theme.name, out var cached) && cached.body != null && cached.body.texture != null) return cached;
            Sprite Clear(string key) => new PixelCanvas(1, 1).ToSprite("Forge_" + key, Vector2.zero, Ppu);
            var sprites = new PlaceholderArt.BossSprites
            {
                body = Clear("Body"),
                open = Clear("Open"),
                flash = Clear("Flash"),
                tell = Clear("Tell"),
            };
            cache[theme.name] = sprites;
            return sprites;
        }

        static Color32 RingColour(Theme theme)
        {
            var a = theme.accent;
            bool cream = a.r == Palette.Cream.r && a.g == Palette.Cream.g && a.b == Palette.Cream.b;
            return cream ? theme.tileCap : a;
        }

        /// <summary>A core disc: open it is a cream disc in a ring of the accent, shut it is dark steel; white when it flashes.</summary>
        public static Sprite Core(Theme theme, bool open, bool flash = false)
        {
            string key = $"ForgeCore_{theme.name}_{(flash ? "F" : open ? "O" : "S")}";
            if (cores.TryGetValue(key, out var cached) && cached != null && cached.texture != null) return cached;
            var c = new PixelCanvas(CoreSizePx, CoreSizePx);
            float m = (CoreSizePx - 1) * 0.5f;
            c.Circle(m, m, CoreSizePx * 0.5f, Palette.Ink);
            if (flash)
            {
                c.Circle(m, m, CoreSizePx * 0.5f - 1f, Palette.Cream);
            }
            else if (open)
            {
                c.Circle(m, m, CoreSizePx * 0.5f - 1f, RingColour(theme));
                c.Circle(m, m, CoreSizePx * 0.5f - 3f, Palette.Cream);
                c.Circle(m, m, CoreSizePx * 0.25f, Palette.Lemon);
            }
            else
            {
                c.Circle(m, m, CoreSizePx * 0.5f - 1f, Palette.SteelDark);
                c.Circle(m, m, CoreSizePx * 0.5f - 4f, Palette.Steel);
                c.Circle(m, m, CoreSizePx * 0.2f, Palette.SteelDark);
            }
            var sprite = c.ToSprite(key, new Vector2(m + 0.5f, m + 0.5f), Ppu);
            cores[key] = sprite;
            return sprite;
        }

        /// <summary>The world units one core sprite covers across.</summary>
        public static float CoreUnits => CoreSizePx / (float)Ppu;
    }
}
