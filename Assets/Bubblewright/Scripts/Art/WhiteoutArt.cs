using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// The Whiteout, painted in code from the winter palette plus steel (design spec, World 4, and the Boss Sheet): a huge
    /// frost siege tank facing left, 15.8 x 7.2 units. Armoured skirts over its treads, ice ram spikes on the front, a twin
    /// cryo cannon, a missile pod on the turret roof and the reactor at the back of the turret with its exhaust behind.
    /// The reactor is the core: closed it is a dark steel plate like the rest of the armour, open it is a cream disc inside a
    /// ring of the world's accent. No eyes. 1 px ink outline. Flip mirrors it to face right. The canvas pivot is the boss's
    /// centre, so the sprite lines up with the parts. Also the coolant pods it drops (whole and cracked) and the segments of
    /// its freeze beam.
    /// </summary>
    public static class WhiteoutArt
    {
        const int Ppu = 15;
        const int W = 256, H = 128;
        const int OriginX = 128, OriginY = 64; // the boss's centre, in canvas pixels

        static readonly Color32 IceCap = new Color32(0x9F, 0xDC, 0xFF, 255);
        static readonly Color32 IceUnder = new Color32(0x5F, 0xA8, 0xE0, 255);
        static readonly Color32 IceGlint = new Color32(0xF2, 0xFB, 0xFF, 255);

        static readonly Dictionary<string, PlaceholderArt.BossSprites> cache = new Dictionary<string, PlaceholderArt.BossSprites>();
        static readonly Dictionary<string, Sprite> podCache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> beamCache = new Dictionary<string, Sprite>();

        public static PlaceholderArt.BossSprites For(Theme theme)
        {
            if (cache.TryGetValue(theme.name, out var cached) && cached.body != null && cached.body.texture != null) return cached;
            var closed = Paint(theme, false);
            var opened = Paint(theme, true);
            closed.Outline(Palette.Ink);
            opened.Outline(Palette.Ink);
            var pivot = new Vector2(OriginX, OriginY);
            string key = "Whiteout_" + theme.name;
            var sprites = new PlaceholderArt.BossSprites
            {
                body = closed.ToSprite(key, pivot, Ppu),
                open = opened.ToSprite(key + "_Open", pivot, Ppu),
                flash = closed.Silhouette(Palette.Cream).ToSprite(key + "_Flash", pivot, Ppu),
                tell = new PixelCanvas(1, 1).ToSprite(key + "_Tell", Vector2.zero, Ppu),
            };
            cache[theme.name] = sprites;
            return sprites;
        }

        // Local units (relative to the boss's centre) to canvas pixels.
        static int Px(float x) => OriginX + Mathf.RoundToInt(x * Ppu);
        static int Py(float y) => OriginY + Mathf.RoundToInt(y * Ppu);
        static int Len(float v) => Mathf.Max(1, Mathf.RoundToInt(v * Ppu));

        static void Fill(PixelCanvas c, float x, float y, float w, float h, Color32 col) => c.Rect(Px(x), Py(y), Len(w), Len(h), col);

        /// <summary>A triangle pointing left (a ram spike): base at x1 from y0 to y1, tip at x0, y centre.</summary>
        static void SpikeLeft(PixelCanvas c, float x0, float x1, float y0, float y1, Color32 col, Color32 glint)
        {
            int ax = Px(x0), bx = Px(x1), mid = Py((y0 + y1) * 0.5f);
            int halfH = Mathf.Max(1, Len(y1 - y0) / 2);
            for (int x = ax; x <= bx; x++)
            {
                float t = (x - ax) / (float)Mathf.Max(1, bx - ax);
                int h = Mathf.Max(1, Mathf.RoundToInt(halfH * t));
                c.Rect(x, mid - h, 1, h * 2, col);
                c.Rect(x, mid + h - 1, 1, 1, glint);
            }
        }

        static Color32 RingColour(Theme theme)
        {
            var a = theme.accent;
            bool cream = a.r == Palette.Cream.r && a.g == Palette.Cream.g && a.b == Palette.Cream.b;
            return cream ? theme.tileCap : a;
        }

        static PixelCanvas Paint(Theme theme, bool reactorOpen)
        {
            var c = new PixelCanvas(W, H);
            var hull = theme.tileShade;
            var plate = theme.tileFill;

            // Treads under armour skirts: dark steel with wheels, a plate with a glowing seam over them.
            Fill(c, -Whiteout.HalfLength, -Whiteout.HalfHeight, Whiteout.HalfLength * 2f, 1.6f, Palette.SteelDark);
            for (int i = 0; i < 9; i++)
            {
                float wx = -7.0f + i * 1.75f;
                c.Circle(Px(wx), Py(-3.0f), 7f, Palette.Steel);
                c.Circle(Px(wx), Py(-3.0f), 3.4f, Palette.SteelDark);
            }
            Fill(c, -7.0f, -2.75f, 14.6f, 1.05f, plate);
            Fill(c, -7.0f, -2.75f, 14.6f, 0.12f, theme.tileLine);
            Fill(c, -6.8f, -1.95f, 14.2f, 0.1f, IceCap);
            for (int i = 0; i < 5; i++) Fill(c, -5.2f + i * 2.2f, -2.7f, 0.07f, 0.95f, hull);

            // Rear fins and the hull wedge, a glacis sloping at the front.
            Fill(c, 5.9f, -2.0f, 2.0f, 4.2f, hull);
            Fill(c, 6.2f, -1.8f, 1.4f, 3.6f, plate);
            Fill(c, -7.4f, -2.0f, 15.0f, 2.6f, hull);
            for (int i = 0; i < 12; i++)
            {
                float k = i / 12f;
                Fill(c, -7.4f, -2.0f + k * 2.6f, 1.4f * (1f - k) + 0.1f, 2.6f / 12f + 0.02f, plate); // the slope catches the light
            }
            Fill(c, -5.4f, 0.45f, 11.0f, 0.2f, plate);
            Fill(c, -5.4f, 0.55f, 11.0f, 0.08f, Palette.Mix(plate, Palette.Cream, 0.3f));

            // Ice ram spikes on the front.
            for (int i = 0; i < 3; i++)
            {
                float y = -1.7f + i * 0.85f;
                SpikeLeft(c, -7.9f, -6.5f, y, y + 0.7f, IceCap, IceGlint);
            }

            // The turret, low and sharp, with the twin cryo cannon.
            Fill(c, -1.6f, 0.6f, 6.3f, 2.0f, plate);
            Fill(c, -1.6f, 2.45f, 6.3f, 0.2f, theme.tileCap);
            Fill(c, -1.2f, 1.5f, 5.2f, 0.18f, IceCap);
            Fill(c, -7.9f, 1.75f, 6.4f, 0.55f, Palette.SteelDark);
            Fill(c, -7.9f, 1.1f, 6.4f, 0.55f, Palette.SteelDark);
            Fill(c, -7.9f, 2.22f, 6.4f, 0.08f, Palette.SteelLight);
            Fill(c, -7.9f, 1.57f, 6.4f, 0.08f, Palette.SteelLight);
            Fill(c, -7.9f, 1.15f, 0.3f, 0.45f, IceCap);
            Fill(c, -7.9f, 1.8f, 0.3f, 0.45f, IceCap);
            Fill(c, -1.8f, 0.9f, 0.7f, 1.6f, hull);

            // The missile pod on the roof: four launch tubes.
            Fill(c, 2.2f, 2.6f, 2.6f, 0.8f, hull);
            for (int i = 0; i < 4; i++) Fill(c, 2.4f + i * 0.58f, 2.8f, 0.34f, 0.4f, theme.skyTop);

            // The reactor at the back of the turret, with the exhaust behind it. Closed it is a steel plate.
            float rx = Whiteout.ReactorLocal.x - Whiteout.ReactorSize.x * 0.5f, ry = Whiteout.ReactorLocal.y - Whiteout.ReactorSize.y * 0.5f;
            Fill(c, rx - 0.12f, ry - 0.12f, Whiteout.ReactorSize.x + 0.24f, Whiteout.ReactorSize.y + 0.24f, hull);
            if (reactorOpen)
            {
                Fill(c, rx, ry, Whiteout.ReactorSize.x, Whiteout.ReactorSize.y, RingColour(theme));
                c.Rect(Px(rx) + 1, Py(ry) + 1, Len(Whiteout.ReactorSize.x) - 2, Len(Whiteout.ReactorSize.y) - 2, Palette.Cream);
                c.Rect(Px(rx) + 3, Py(ry) + Len(Whiteout.ReactorSize.y) - 4, 2, 2, Color.white);
            }
            else
            {
                Fill(c, rx, ry, Whiteout.ReactorSize.x, Whiteout.ReactorSize.y, Palette.SteelDark);
                for (int i = 0; i < 4; i++) Fill(c, rx + 0.1f + i * 0.28f, ry + 0.1f, 0.12f, Whiteout.ReactorSize.y - 0.2f, Palette.Steel);
            }
            Fill(c, Whiteout.ExhaustLocal.x - 0.4f, Whiteout.ExhaustLocal.y - 0.75f, 0.8f, 0.75f, Palette.SteelDark);
            Fill(c, Whiteout.ExhaustLocal.x - 0.3f, Whiteout.ExhaustLocal.y - 0.12f, 0.6f, 0.12f, IceUnder);

            // A short antenna with an ice-blue tip.
            for (int i = 0; i < 10; i++) c.Rect(Px(6.6f) + i / 2, Py(2.4f) + i, 1, 1, Palette.SteelLight);
            c.Rect(Px(6.6f) + 5, Py(2.4f) + 10, 2, 2, IceCap);
            return c;
        }

        /// <summary>A coolant pod standing in the arena; its pivot is the middle of its foot. Cracked, it is frosted white with a dark fault line.</summary>
        public static Sprite Pod(Theme theme, bool cracked)
        {
            string key = "Whiteout_Pod_" + theme.name + (cracked ? "_Cracked" : "");
            if (podCache.TryGetValue(key, out var cached) && cached != null && cached.texture != null) return cached;
            const int w = 22, h = 17;
            var c = new PixelCanvas(w, h);
            var shell = cracked ? IceGlint : Palette.Steel;
            c.Rect(1, 0, w - 2, h - 1, Palette.SteelDark);
            c.Rect(2, 1, w - 4, h - 3, shell);
            c.Rect(2, h - 3, w - 4, 2, cracked ? IceCap : Palette.SteelLight);
            c.Rect(4, 4, w - 8, h - 9, cracked ? IceCap : IceUnder);
            c.Rect(5, 5, w - 10, 2, cracked ? IceGlint : IceCap);
            c.Rect(w / 2 - 1, 1, 2, h - 3, Palette.SteelDark);
            if (cracked)
            {
                c.Rect(7, 3, 1, 4, Palette.Ink);
                c.Rect(8, 6, 1, 3, Palette.Ink);
                c.Rect(9, 8, 2, 1, Palette.Ink);
                c.Rect(12, 5, 1, 3, Palette.Ink);
                c.Rect(13, 8, 1, 3, Palette.Ink);
            }
            c.Outline(Palette.Ink);
            var sprite = c.ToSprite(key, new Vector2(w * 0.5f + 1f, 1f), Ppu);
            podCache[key] = sprite;
            return sprite;
        }

        /// <summary>One unit of the freeze beam (15 px wide); dim is the pale lane shown while it is told. Pivot in the middle.</summary>
        public static Sprite BeamSegment(bool dim)
        {
            string key = dim ? "Whiteout_BeamDim" : "Whiteout_Beam";
            if (beamCache.TryGetValue(key, out var cached) && cached != null && cached.texture != null) return cached;
            const int w = 15, h = 14;
            var c = new PixelCanvas(w, h);
            if (dim)
            {
                var pale = new Color32(IceCap.r, IceCap.g, IceCap.b, 90);
                c.Rect(0, 3, w, h - 6, pale);
                c.Rect(0, h / 2, w, 1, new Color32(IceGlint.r, IceGlint.g, IceGlint.b, 160));
            }
            else
            {
                c.Rect(0, 0, w, h, IceUnder);
                c.Rect(0, 2, w, h - 4, IceCap);
                c.Rect(0, 5, w, h - 10, IceGlint);
                c.Rect(3, 1, 2, 1, IceGlint);
                c.Rect(10, h - 2, 2, 1, IceGlint);
            }
            var sprite = c.ToSprite(key, new Vector2(w * 0.5f, h * 0.5f), Ppu);
            beamCache[key] = sprite;
            return sprite;
        }
    }
}
