using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// The Sandglass, painted in code from the world's palette plus steel (design spec, World 3; the Boss Sheet): a brass
    /// hourglass engine with two glass bulbs, sand, posts with a turret at each corner and a valve in the neck. The valve
    /// is the core: shut it is a steel plate (armour); open it is a cream disc inside a ring of the world's accent. The
    /// lower bulb is two walls with the spout open between them. Three poses: 0 hanging with the sand in the top,
    /// 1 flipped (the sand has run to the bottom), 2 the brass scarab (a small canvas). Each pivots on the boss's centre,
    /// so the sprite lines up with the parts. Phase 2 turns the whole sprite with Boss.Tilt. No eyes. 1 px ink outline.
    /// </summary>
    public static class SandglassArt
    {
        const int Ppu = 15;
        const int W = 84, H = 130;
        const int OriginX = 42, OriginY = 65;
        const int SW = 40, SH = 40;

        static readonly Dictionary<string, PlaceholderArt.BossSprites> cache = new Dictionary<string, PlaceholderArt.BossSprites>();
        static readonly Dictionary<string, Sprite> chainCache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> weightCache = new Dictionary<string, Sprite>();

        public static PlaceholderArt.BossSprites For(Theme theme)
        {
            if (cache.TryGetValue(theme.name, out var cached) && cached.body != null && cached.body.texture != null) return cached;
            var upright = Glass(theme, false);
            upright.poses = new[] { upright, Glass(theme, true), Scarab(theme) };
            cache[theme.name] = upright;
            return upright;
        }

        static PlaceholderArt.BossSprites Glass(Theme theme, bool flipped)
        {
            var closed = PaintGlass(theme, flipped, false);
            var opened = PaintGlass(theme, flipped, true);
            closed.Outline(Palette.Ink);
            opened.Outline(Palette.Ink);
            var pivot = new Vector2(OriginX, OriginY);
            string key = $"Sandglass_{theme.name}_{(flipped ? "Flipped" : "Upright")}";
            return new PlaceholderArt.BossSprites
            {
                body = closed.ToSprite(key, pivot, Ppu),
                open = opened.ToSprite(key + "_Open", pivot, Ppu),
                flash = closed.Silhouette(Palette.Cream).ToSprite(key + "_Flash", pivot, Ppu),
                tell = new PixelCanvas(1, 1).ToSprite(key + "_Tell", Vector2.zero, Ppu),
            };
        }

        static PlaceholderArt.BossSprites Scarab(Theme theme)
        {
            var closed = PaintScarab(theme, false);
            var opened = PaintScarab(theme, true);
            closed.Outline(Palette.Ink);
            opened.Outline(Palette.Ink);
            var pivot = new Vector2(SW * 0.5f, SH * 0.5f);
            string key = $"Sandglass_{theme.name}_Scarab";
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
        static int Len(float v) => Mathf.Max(1, Mathf.RoundToInt(v * Ppu));
        static void Fill(PixelCanvas c, float x, float y, float w, float h, Color32 col) => c.Rect(Px(x), Py(y), Len(w), Len(h), col);

        static Color32 RingColour(Theme theme)
        {
            var a = theme.accent;
            bool cream = a.r == Palette.Cream.r && a.g == Palette.Cream.g && a.b == Palette.Cream.b;
            return cream ? theme.tileCap : a;
        }

        /// <summary>Half the glass's width at height y (units from the centre; 0.4 to 3.55 above the neck, mirrored below): round bulbs that meet at the neck.</summary>
        static float BulbHalf(float y)
        {
            float t = Mathf.Clamp01((Mathf.Abs(y) - 0.4f) / 3.15f);
            return 0.8f + 1.4f * Mathf.Sin(t * Mathf.PI * 0.5f);
        }

        /// <summary>Hanging, the sand fills the top of the upper bulb and heaps at the bottom of the lower one; flipped, the other way round.</summary>
        static bool IsSand(float y, bool flipped) =>
            flipped ? (y < -0.4f && y > -2.2f) || y > 2.7f : (y > 0.4f && y < 2.2f) || y < -2.7f;

        static PixelCanvas PaintGlass(Theme theme, bool flipped, bool open)
        {
            var c = new PixelCanvas(W, H);
            var brass = theme.tileCap;
            var brassMid = theme.tileFill;
            var brassDark = theme.tileShade;
            var glass = Palette.Mix(theme.skyBottom, Palette.SteelLight, 0.3f);
            var edge = Palette.Mix(theme.skyBottom, Palette.SteelLight, 0.6f);

            // The two bulbs, one pixel row at a time, with their sand.
            for (int py = Py(-3.55f); py <= Py(3.55f); py++)
            {
                float y = (py - OriginY) / (float)Ppu;
                if (Mathf.Abs(y) < 0.4f) continue;
                float hw = BulbHalf(y);
                int x0 = Px(-hw), len = Mathf.Max(2, Px(hw) - x0);
                c.Rect(x0, py, len, 1, glass);
                c.Set(x0, py, edge);
                c.Set(x0 + len - 1, py, edge);
                if (IsSand(y, flipped)) c.Rect(x0 + 1, py, len - 2, 1, Palette.Sand);
            }
            // The falling stream through the neck and the spout, and grains on the sand.
            Fill(c, -0.07f, flipped ? 0.4f : -3.4f, 0.14f, flipped ? 2.4f : 3.8f, Palette.Sand);
            for (int i = 0; i < 9; i++)
            {
                float gx = -1.5f + i * 0.37f;
                float gy = (flipped ? -2.1f : 2.0f) - (i % 3) * 0.2f;
                c.Set(Px(gx), Py(gy), Palette.SandGrain);
            }

            // Top and bottom plates (the bottom one has the spout between its halves), posts and brass belts at the neck.
            float hwid = Sandglass.HalfW;
            Fill(c, -hwid, 3.45f, hwid * 2f, 0.6f, brassDark);
            Fill(c, -hwid + 0.07f, 3.62f, hwid * 2f - 0.14f, 0.3f, brass);
            Fill(c, -hwid, -4.05f, hwid - 0.7f, 0.6f, brassDark);
            Fill(c, 0.7f, -4.05f, hwid - 0.7f, 0.6f, brassDark);
            Fill(c, -hwid + 0.07f, -3.9f, hwid - 0.77f, 0.2f, brass);
            Fill(c, 0.77f, -3.9f, hwid - 0.77f, 0.2f, brass);
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side < 0 ? -hwid : hwid - 0.35f;
                Fill(c, px, -3.5f, 0.35f, 7f, brassDark);
                Fill(c, px + (side < 0 ? 0.05f : 0.2f), -3.5f, 0.1f, 7f, brass);
                // A turret above and below the neck on each post: a short steel barrel pointing out.
                foreach (float ty in new[] { 1.9f, -2.3f })
                {
                    float bx = side < 0 ? -hwid - 0.35f : hwid;
                    Fill(c, bx, ty, 0.35f, 0.4f, Palette.SteelDark);
                    Fill(c, bx, ty + 0.25f, 0.35f, 0.12f, Palette.Steel);
                }
            }
            Fill(c, -hwid, -0.75f, hwid - 0.8f, 1.15f, brassMid);
            Fill(c, 0.8f, -0.75f, hwid - 0.8f, 1.15f, brassMid);
            Fill(c, -hwid, 0.25f, hwid - 0.8f, 0.15f, brass);
            Fill(c, 0.8f, 0.25f, hwid - 0.8f, 0.15f, brass);
            for (int i = -1; i <= 1; i += 2)
            {
                Fill(c, i * 1.2f - 0.05f, 3.7f, 0.1f, 0.1f, brassMid);
                Fill(c, i * 1.7f - 0.05f, -3.85f, 0.1f, 0.1f, brassMid);
            }

            // The valve in the neck: steel slats when shut, the cream core inside its ring when open.
            const float vw = 1.6f, vh = 0.8f;
            if (open)
            {
                Fill(c, -vw * 0.5f, -vh * 0.5f, vw, vh, RingColour(theme));
                c.Rect(Px(-vw * 0.5f) + 1, Py(-vh * 0.5f) + 1, Len(vw) - 2, Len(vh) - 2, Palette.Cream);
                for (int i = 0; i < 3; i++) Fill(c, -0.55f + i * 0.55f, -0.3f, 0.07f, 0.6f, Palette.SteelLight);
            }
            else
            {
                Fill(c, -vw * 0.5f, -vh * 0.5f, vw, vh, Palette.SteelDark);
                for (int i = 0; i < 6; i++) Fill(c, -0.7f + i * 0.28f, -0.3f, 0.1f, 0.6f, Palette.Steel);
            }
            return c;
        }

        /// <summary>The brass scarab, back up, head to the right: a domed shell with the core on its back, six short legs under it.</summary>
        static PixelCanvas PaintScarab(Theme theme, bool open)
        {
            var c = new PixelCanvas(SW, SH);
            int cx = SW / 2, cy = SH / 2;
            for (int i = -1; i <= 1; i++)
            {
                c.Rect(cx + i * 8 - 1, cy - 9, 2, 4, Palette.SteelDark);
                c.Rect(cx + i * 8 - 2, cy - 9, 3, 1, Palette.Steel);
            }
            c.Ellipse(cx - 1, cy - 1, 13, 8, theme.tileShade);
            c.Ellipse(cx - 1, cy, 12, 7, theme.tileFill);
            c.EllipseOnFilled(cx - 1, cy + 3, 11, 4, theme.tileCap);
            c.Rect(cx - 1, cy - 7, 1, 14, theme.tileShade); // the seam down the back
            // The head: a small dark plate with two horns.
            c.Rect(cx + 11, cy - 3, 5, 6, theme.tileShade);
            c.Rect(cx + 15, cy + 1, 3, 2, Palette.Steel);
            c.Rect(cx + 15, cy - 3, 3, 2, Palette.Steel);
            // The core on its back: a steel plate when shut, a cream disc inside a ring when open.
            if (open)
            {
                c.Rect(cx - 9, cy + 1, 18, 7, RingColour(theme));
                c.Rect(cx - 8, cy + 2, 16, 5, Palette.Cream);
            }
            else
            {
                c.Rect(cx - 9, cy + 1, 18, 7, Palette.SteelDark);
                for (int i = 0; i < 6; i++) c.Rect(cx - 8 + i * 3, cy + 2, 1, 5, Palette.Steel);
            }
            return c;
        }

        /// <summary>One chain run: a row of steel links as long as the run from the glass to the pulley.</summary>
        public static Sprite Chain(Theme theme)
        {
            if (chainCache.TryGetValue(theme.name, out var cached) && cached != null && cached.texture != null) return cached;
            int len = Mathf.RoundToInt((Sandglass.ChainEnd - Sandglass.HalfW) * Ppu);
            var c = new PixelCanvas(len, 6);
            for (int x = 0; x + 5 <= len; x += 6)
            {
                c.Rect(x, 1, 5, 4, Palette.Steel);
                c.Rect(x + 1, 2, 3, 2, Palette.SteelDark);
                c.Rect(x, 4, 5, 1, Palette.SteelLight);
            }
            c.Outline(Palette.Ink);
            var sprite = c.ToSprite("Sandglass_Chain_" + theme.name, new Vector2(len * 0.5f, 3f), Ppu);
            chainCache[theme.name] = sprite;
            return sprite;
        }

        /// <summary>A pulley wheel, the chain hanging from it and the counterweight at its end; its pivot is the wheel's centre.</summary>
        public static Sprite Weight(Theme theme)
        {
            if (weightCache.TryGetValue(theme.name, out var cached) && cached != null && cached.texture != null) return cached;
            int h = 92;
            var c = new PixelCanvas(28, h);
            int top = h - 9;
            c.Circle(14, top, 7, Palette.SteelDark);
            c.Circle(14, top, 5, theme.tileShade);
            c.Circle(14, top, 2, Palette.Steel);
            for (int y = 17; y < top - 6; y += 3) c.Rect(13, y, 2, 2, Palette.Steel);
            c.Rect(5, 2, 18, 15, theme.tileShade);
            c.Rect(6, 3, 16, 4, theme.tileCap);
            c.Rect(8, 10, 12, 1, theme.tileFill);
            c.Outline(Palette.Ink);
            var sprite = c.ToSprite("Sandglass_Weight_" + theme.name, new Vector2(14f, top), Ppu);
            weightCache[theme.name] = sprite;
            return sprite;
        }
    }
}
