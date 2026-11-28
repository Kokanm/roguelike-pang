using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// The Deep Bell, painted in code from the catacombs palette plus steel: an upturned bronze-grey bell with a riveted lip,
    /// bands and a bowl; the clapper is the core (closed it is dark steel, open a cream disc inside a ring of the world's
    /// accent). No eyes. 1 px ink outline. Pose 0 is mouth up, pose 1 the same bell mouth down. The canvas pivot is the
    /// boss's centre, so the sprite lines up with its parts.
    /// </summary>
    public static class DeepBellArt
    {
        const int Ppu = 15;
        const int W = 128, H = 104;
        const int OriginX = 64, OriginY = 52;

        static readonly Dictionary<string, PlaceholderArt.BossSprites> cache = new Dictionary<string, PlaceholderArt.BossSprites>();
        static readonly Dictionary<string, Sprite> lampCache = new Dictionary<string, Sprite>();
        static Sprite solid;

        public static PlaceholderArt.BossSprites For(Theme theme)
        {
            if (cache.TryGetValue(theme.name, out var cached) && cached.body != null && cached.body.texture != null) return cached;
            var up = Pose(theme, false);
            up.poses = new[] { up, Pose(theme, true) };
            cache[theme.name] = up;
            return up;
        }

        static PlaceholderArt.BossSprites Pose(Theme theme, bool down)
        {
            var closed = Paint(theme, false, down);
            var opened = Paint(theme, true, down);
            closed.Outline(Palette.Ink);
            opened.Outline(Palette.Ink);
            var pivot = new Vector2(OriginX, OriginY);
            string key = $"DeepBell_{theme.name}_{(down ? 1 : 0)}";
            return new PlaceholderArt.BossSprites
            {
                body = closed.ToSprite(key, pivot, Ppu),
                open = opened.ToSprite(key + "_Open", pivot, Ppu),
                flash = closed.Silhouette(Palette.Cream).ToSprite(key + "_Flash", pivot, Ppu),
                tell = new PixelCanvas(1, 1).ToSprite(key + "_Tell", Vector2.zero, Ppu),
            };
        }

        static int Px(float x) => OriginX + Mathf.RoundToInt(x * Ppu);
        static int Py(float y) => OriginY + Mathf.RoundToInt(y * Ppu);

        static Color32 RingColour(Theme theme) => theme.accent;

        /// <summary>Half the width of the outer shell at height y (mouth-up local units): a round dome flaring to the lip.</summary>
        static float OuterHalf(float y)
        {
            float t = Mathf.Clamp01((y + DeepBell.HalfH) / (DeepBell.HalfH * 2f));
            return Mathf.Lerp(2.7f, DeepBell.HalfW, Mathf.Pow(t, 0.55f));
        }

        static PixelCanvas Paint(Theme theme, bool coreOpen, bool down)
        {
            var c = new PixelCanvas(W, H);
            var body = Palette.Mix(Palette.Steel, theme.tileFill, 0.35f);
            var shade = Palette.SteelDark;
            var inside = theme.tileShade;
            for (int py = 0; py < H; py++)
            {
                float y = (py - OriginY) / (float)Ppu;
                if (y < -DeepBell.HalfH || y > DeepBell.HalfH) continue;
                int outer = Mathf.RoundToInt(OuterHalf(y) * Ppu);
                c.Rect(OriginX - outer, py, outer * 2, 1, body);
                c.Rect(OriginX - outer, py, 3, 1, shade);                 // shaded left edge
                c.Rect(OriginX + outer - 3, py, 3, 1, Palette.SteelLight); // lit right edge
                if (y > -DeepBell.HalfH + 1.4f)
                {
                    int inner = Mathf.RoundToInt(Mathf.Min(OuterHalf(y) - 1.2f, 2.8f) * Ppu);
                    c.Rect(OriginX - inner, py, inner * 2, 1, inside);     // the bowl
                }
            }
            // The lip and two bands.
            c.Rect(Px(-DeepBell.HalfW), Py(DeepBell.HalfH - 0.45f), Mathf.RoundToInt(DeepBell.HalfW * 2f * Ppu), Mathf.RoundToInt(0.45f * Ppu), theme.tileCap);
            c.RectOnFilled(Px(-DeepBell.HalfW), Py(DeepBell.HalfH - 1.3f), Mathf.RoundToInt(DeepBell.HalfW * 2f * Ppu), 3, shade);
            c.RectOnFilled(Px(-DeepBell.HalfW), Py(-DeepBell.HalfH + 0.6f), Mathf.RoundToInt(DeepBell.HalfW * 2f * Ppu), 3, shade);
            for (int i = -3; i <= 3; i++) c.Rect(Px(i * 1.1f) - 1, Py(DeepBell.HalfH - 0.3f), 2, 2, theme.tileShade); // rivets
            // The clapper: a stem from the dome and a ball.
            c.Rect(Px(-0.25f), Py(-1.7f), Mathf.RoundToInt(0.5f * Ppu), Mathf.RoundToInt(1.2f * Ppu), shade);
            if (coreOpen)
            {
                c.Circle(Px(0f), Py(-0.5f), 1.1f * Ppu, RingColour(theme));
                c.Circle(Px(0f), Py(-0.5f), 1.1f * Ppu - 2f, Palette.Cream);
            }
            else
            {
                c.Circle(Px(0f), Py(-0.5f), 1.1f * Ppu, shade);
                c.Circle(Px(0f), Py(-0.5f), 1.1f * Ppu - 2f, Palette.Steel);
            }
            if (down) Flip(c);
            return c;
        }

        static void Flip(PixelCanvas c)
        {
            for (int y = 0; y < H / 2; y++)
                for (int x = 0; x < W; x++)
                {
                    int ym = H - 1 - y;
                    var a = c.Get(x, y);
                    var b = c.Get(x, ym);
                    c.Set(x, y, b);
                    c.Set(x, ym, a);
                }
        }

        /// <summary>A plain 1 x 1 unit square (2 px at 2 per unit) in a colour, for chains, the lift and the dark.</summary>
        public static Sprite Solid()
        {
            if (solid != null && solid.texture != null) return solid;
            var c = new PixelCanvas(2, 2);
            c.Rect(0, 0, 2, 2, new Color32(255, 255, 255, 255));
            solid = c.ToSprite("DeepBell_Solid", new Vector2(1f, 1f), 2);
            return solid;
        }

        /// <summary>A wall lamp: a bracket and a glass, dark when it is out and a warm glow when lit.</summary>
        public static Sprite Lamp(Theme theme, bool lit)
        {
            string key = theme.name + (lit ? "_lit" : "_out");
            if (lampCache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            var c = new PixelCanvas(20, 20);
            c.Rect(7, 2, 6, 4, Palette.SteelDark);
            c.Rect(6, 6, 8, 10, lit ? Palette.Cream : Palette.Steel);
            if (lit) c.Circle(10, 11, 8, Palette.Mix(Palette.Lemon, Palette.Clear, 0.5f));
            if (lit) c.Rect(6, 6, 8, 10, Palette.Cream);
            c.Rect(6, 15, 8, 2, Palette.SteelDark);
            c.Outline(Palette.Ink);
            s = c.ToSprite("DeepBell_Lamp_" + key, new Vector2(10, 10), Ppu);
            lampCache[key] = s;
            return s;
        }
    }
}
