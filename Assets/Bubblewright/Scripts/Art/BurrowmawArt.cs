using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Burrowmaw, painted in code from the forest's palette plus steel (docs/superpowers/specs/2026-11-27-boss-redesign-design.md,
    /// the Boss Sheet): a giant root grub, segmented bark plates with a pale back band and short thorns, a head with a visor
    /// slit (never an eye) and a glowing sap sac on its tail. A core is a cream disc inside a 1 px ring of the world's accent
    /// when open; closed it is dark steel (the sac) or a bark plate (the head), like the rest of the armour. 1 px ink outline.
    /// Six shapes share one canvas whose pivot is the boss's centre, so each lines up with the parts:
    /// 0 flat, sac lit; 1 upright, sac lit; 2 a tail sticking out of a hole, sac lit; 3 flat, head lit; 4 upright, head lit;
    /// 5 upright, both lit; 6 flat, both lit. Each is painted with 3, 2 and 1 bark plates, since one falls off at every phase break.
    /// </summary>
    public static class BurrowmawArt
    {
        const int Ppu = 15;
        const int W = 120, H = 120;
        const int OriginX = 60, OriginY = 60; // the boss's centre, in canvas pixels

        static readonly Dictionary<string, PlaceholderArt.BossSprites> cache = new Dictionary<string, PlaceholderArt.BossSprites>();
        static readonly Dictionary<string, Sprite> nutCache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> holeCache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> moteCache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> plateCache = new Dictionary<string, Sprite>();

        public static PlaceholderArt.BossSprites For(Theme theme)
        {
            if (cache.TryGetValue(theme.name, out var cached) && cached.body != null && cached.body.texture != null) return cached;
            // One set of six shapes for each plate count, three plates first (Boss.Pose = shape + 6 x plates lost).
            var set = new PlaceholderArt.BossSprites[Burrowmaw.Shapes * Burrowmaw.MaxPlates];
            for (int lost = 0; lost < Burrowmaw.MaxPlates; lost++)
            {
                int plates = Burrowmaw.MaxPlates - lost, o = lost * Burrowmaw.Shapes;
                set[o + Burrowmaw.HorizSac] = Pose(theme, Burrowmaw.HorizSac, plates, false, true, false);
                set[o + Burrowmaw.VertSac] = Pose(theme, Burrowmaw.VertSac, plates, true, true, false);
                set[o + Burrowmaw.TailOut] = Pose(theme, Burrowmaw.TailOut, plates, false, true, false);
                set[o + Burrowmaw.HorizHead] = Pose(theme, Burrowmaw.HorizHead, plates, false, false, true);
                set[o + Burrowmaw.VertHead] = Pose(theme, Burrowmaw.VertHead, plates, true, false, true);
                set[o + Burrowmaw.VertBoth] = Pose(theme, Burrowmaw.VertBoth, plates, true, true, true);
                set[o + Burrowmaw.HorizBoth] = Pose(theme, Burrowmaw.HorizBoth, plates, false, true, true);
            }
            var first = set[0];
            first.poses = set;
            cache[theme.name] = first;
            return first;
        }

        static PlaceholderArt.BossSprites Pose(Theme theme, int pose, int plates, bool vertical, bool sacLit, bool headLit)
        {
            var closed = Paint(theme, pose, plates, vertical, false, false);
            var opened = Paint(theme, pose, plates, vertical, sacLit, headLit);
            closed.Outline(Palette.Ink);
            opened.Outline(Palette.Ink);
            var pivot = new Vector2(OriginX, OriginY);
            string key = $"Burrowmaw_{theme.name}_{pose}_{plates}";
            return new PlaceholderArt.BossSprites
            {
                body = closed.ToSprite(key, pivot, Ppu),
                open = opened.ToSprite(key + "_Open", pivot, Ppu),
                flash = closed.Silhouette(Palette.Cream).ToSprite(key + "_Flash", pivot, Ppu),
                tell = new PixelCanvas(1, 1).ToSprite(key + "_Tell", Vector2.zero, Ppu),
            };
        }

        static Color32 RingColour(Theme theme)
        {
            var a = theme.accent;
            bool cream = a.r == Palette.Cream.r && a.g == Palette.Cream.g && a.b == Palette.Cream.b;
            return cream ? theme.tileCap : a;
        }

        /// <summary>
        /// A brush that paints a flat design (head toward +x) either flat or turned upright (head toward +y), in units
        /// from the boss's centre.
        /// </summary>
        readonly struct Brush
        {
            readonly PixelCanvas c;
            readonly bool vertical;

            public Brush(PixelCanvas c, bool vertical) { this.c = c; this.vertical = vertical; }

            static int Px(float v) => OriginX + Mathf.RoundToInt(v * Ppu);
            static int Py(float v) => OriginY + Mathf.RoundToInt(v * Ppu);
            static int Len(float v) => Mathf.Max(1, Mathf.RoundToInt(v * Ppu));

            public void Fill(float x, float y, float w, float h, Color32 col)
            {
                if (vertical) { var t = x; x = y; y = t; t = w; w = h; h = t; }
                c.Rect(Px(x), Py(y), Len(w), Len(h), col);
            }

            public void Disc(float x, float y, float r, Color32 col)
            {
                if (vertical) { var t = x; x = y; y = t; }
                c.Circle(Px(x), Py(y), r * Ppu, col);
            }

            public void Oval(float x, float y, float rx, float ry, Color32 col)
            {
                if (vertical) { var t = x; x = y; y = t; t = rx; rx = ry; ry = t; }
                c.Ellipse(Px(x), Py(y), rx * Ppu, ry * Ppu, col);
            }
        }

        static void Sac(Brush b, Theme theme, float x, float y, float rx, float ry, bool lit)
        {
            if (lit)
            {
                b.Oval(x, y, rx, ry, RingColour(theme));
                b.Oval(x, y, rx - 0.12f, ry - 0.12f, Palette.Cream);
                b.Disc(x - rx * 0.2f, y + ry * 0.25f, 0.12f, Palette.SteelLight); // a glint
            }
            else
            {
                b.Oval(x, y, rx, ry, Palette.SteelDark);
                b.Oval(x, y, rx - 0.2f, ry - 0.2f, Palette.Steel);
                b.Disc(x - rx * 0.25f, y + ry * 0.3f, 0.1f, Palette.SteelLight); // a rivet
            }
        }

        static PixelCanvas Paint(Theme theme, int pose, int plates, bool vertical, bool sacLit, bool headLit)
        {
            var c = new PixelCanvas(W, H);
            var b = new Brush(c, vertical);
            if (pose == Burrowmaw.TailOut)
            {
                PaintTail(b, theme, sacLit);
                return c;
            }

            // Tail, back to front: the sac, then the bark plates with pale back bands and dark seams, then the head.
            float half = Burrowmaw.PlateLength * plates * 0.5f;
            float end = Burrowmaw.EndLength, hw = Burrowmaw.HalfWidth;
            Sac(b, theme, -half - end * 0.5f, 0f, end * 0.5f, 0.9f, sacLit);
            b.Fill(-half - 0.1f, -1.0f, 0.3f, 2.0f, theme.tileShade);
            b.Fill(-half, -hw, half * 2f, hw * 2f, theme.tileFill);
            b.Fill(-half, 0.6f, half * 2f, 0.6f, theme.tileCap);
            b.Fill(-half, -hw, half * 2f, 0.4f, theme.tileShade);
            for (int i = 1; i < plates; i++) b.Fill(-half + i * Burrowmaw.PlateLength - 0.06f, -hw, 0.12f, hw * 2f, theme.tileShade);
            for (int i = 0; i < plates; i++)
            {
                float px = -half + i * Burrowmaw.PlateLength;
                b.Fill(px + 0.4f, hw, 0.45f, 0.18f, theme.tileShade); // a short thorn on each plate's back
                b.Disc(px + 0.7f, -0.1f, 0.16f, theme.tileShade);      // a knot in the bark
            }

            // The head: a bark plate with a visor slit while the core is shut, a disc in a ring when it is open.
            b.Fill(half, -1.1f, end, 2.2f, theme.tileFill);
            b.Fill(half, 0.5f, end, 0.6f, theme.tileCap);
            b.Fill(half, -1.1f, end, 0.35f, theme.tileShade);
            float hx = half + end * 0.53f;
            if (headLit)
            {
                b.Disc(hx, -0.1f, 0.62f, RingColour(theme));
                b.Disc(hx, -0.1f, 0.5f, Palette.Cream);
            }
            else
            {
                b.Fill(half + 0.3f, -0.15f, 1.0f, 0.3f, theme.skyTop);
                b.Fill(half + end - 0.3f, -0.85f, 0.35f, 0.55f, theme.tileShade); // mandibles
                b.Fill(half + end - 0.3f, 0.3f, 0.35f, 0.55f, theme.tileShade);
            }
            return c;
        }

        /// <summary>The tail sticking out of a hole: a short bark stalk with the sac on top of it, and a ring of loose earth.</summary>
        static void PaintTail(Brush b, Theme theme, bool lit)
        {
            b.Fill(-0.4f, -1.4f, 0.8f, 1.3f, theme.tileFill);
            b.Fill(-0.4f, -1.4f, 0.25f, 1.3f, theme.tileShade);
            b.Fill(-0.4f, -0.6f, 0.8f, 0.12f, theme.tileShade);
            b.Fill(-0.4f, -1.0f, 0.8f, 0.12f, theme.tileShade);
            b.Fill(-1.2f, -1.4f, 0.8f, 0.3f, theme.tileCap); // earth thrown up around the hole
            b.Fill(0.4f, -1.4f, 0.8f, 0.3f, theme.tileCap);
            Sac(b, theme, 0f, 0.6f, 1.4f, 0.8f, lit);
        }

        /// <summary>A thorn nut hanging from the canopy: a dark husk with pale thorns; its pivot is its middle.</summary>
        public static Sprite Nut(Theme theme)
        {
            if (nutCache.TryGetValue(theme.name, out var cached) && cached != null && cached.texture != null) return cached;
            var c = new PixelCanvas(16, 16);
            c.Circle(8f, 8f, 5f, theme.tileShade);
            c.Circle(8f, 8f, 3.4f, theme.tileFill);
            c.Rect(7, 12, 2, 3, theme.tileCap); // thorns
            c.Rect(7, 1, 2, 3, theme.tileCap);
            c.Rect(1, 7, 3, 2, theme.tileCap);
            c.Rect(12, 7, 3, 2, theme.tileCap);
            c.Rect(7, 7, 2, 2, theme.tileCap);
            c.Outline(Palette.Ink);
            var sprite = c.ToSprite("Burrowmaw_Nut_" + theme.name, new Vector2(8f, 8f), Ppu);
            nutCache[theme.name] = sprite;
            return sprite;
        }

        /// <summary>
        /// A burrow hole in the ground with upturned soil lips and loose earth clods: pivot sits on the floor line (y = 0)
        /// so scaling it opens a hole right out of the soil instead of a floating rectangle.
        /// </summary>
        public static Sprite BurrowHole(Theme theme)
        {
            string key = theme != null ? theme.name : "default";
            if (holeCache.TryGetValue(key, out var cached) && cached != null && cached.texture != null) return cached;
            var fill = theme != null ? theme.tileFill : Palette.SteelDark;
            var cap = theme != null ? theme.tileCap : Palette.Steel;
            var shade = theme != null ? theme.tileShade : Palette.Deep;

            const int w = 48, h = 18;
            var c = new PixelCanvas(w, h);
            // Back soil rim (upturned mound behind the pit).
            c.Ellipse(24f, 6.5f, 18f, 4.5f, shade);
            c.Ellipse(24f, 7.2f, 15.5f, 3.6f, fill);
            // Dark burrow opening in the centre.
            c.Ellipse(24f, 5.2f, 12.5f, 3.2f, Palette.Ink);
            c.Ellipse(24f, 4.8f, 10.0f, 2.2f, Palette.Deep);
            // Loose upturned earth clods along the left and right lips.
            c.Circle(10f, 7.5f, 3.0f, fill);
            c.Circle(10f, 8.2f, 1.8f, cap);
            c.Circle(38f, 7.5f, 3.0f, fill);
            c.Circle(38f, 8.2f, 1.8f, cap);
            c.Circle(16f, 9.2f, 2.1f, fill);
            c.Circle(16f, 9.7f, 1.2f, cap);
            c.Circle(32f, 9.2f, 2.1f, fill);
            c.Circle(32f, 9.7f, 1.2f, cap);
            // Front lip shadow so the hole reads recessed into the ground.
            c.Ellipse(24f, 3.0f, 14f, 1.4f, shade);
            c.Rect(14, 2, 20, 1, fill);
            c.Outline(Palette.Ink);

            var sprite = c.ToSprite("Burrowmaw_Hole_" + key, new Vector2(w * 0.5f, 3f), Ppu);
            holeCache[key] = sprite;
            return sprite;
        }

        /// <summary>Small pixel dirt/dust mote rising out of a burrow hole tell.</summary>
        public static Sprite DirtMote(Theme theme)
        {
            string key = theme != null ? theme.name : "default";
            if (moteCache.TryGetValue(key, out var cached) && cached != null && cached.texture != null) return cached;
            var cap = theme != null ? theme.tileCap : Palette.Cream;
            var fill = theme != null ? theme.tileFill : Palette.Steel;

            var c = new PixelCanvas(6, 6);
            c.Rect(2, 2, 2, 2, cap);
            c.Set(1, 2, fill);
            c.Set(4, 3, fill);
            c.Set(2, 1, fill);
            c.Outline(Palette.Ink);

            var sprite = c.ToSprite("Burrowmaw_Mote_" + key, new Vector2(3f, 3f), Ppu);
            moteCache[key] = sprite;
            return sprite;
        }

        /// <summary>One detached bark-and-steel armour plate that tumbles off Burrowmaw at a phase break.</summary>
        public static Sprite LoosePlate(Theme theme)
        {
            string key = theme != null ? theme.name : "default";
            if (plateCache.TryGetValue(key, out var cached) && cached != null && cached.texture != null) return cached;
            var fill = theme != null ? theme.tileFill : Palette.SteelDark;
            var cap = theme != null ? theme.tileCap : Palette.Steel;
            var shade = theme != null ? theme.tileShade : Palette.Deep;

            const int w = 26, h = 42;
            var c = new PixelCanvas(w, h);
            c.Rect(4, 5, 18, 30, fill);
            c.Rect(4, 27, 18, 8, cap);
            c.Rect(4, 5, 18, 6, shade);
            // Steel band + rivet down the plate middle.
            c.Rect(11, 6, 4, 28, Palette.SteelDark);
            c.Rect(12, 7, 2, 26, Palette.Steel);
            c.Circle(13f, 20f, 2f, Palette.SteelLight);
            // Dorsal thorn on top.
            c.Rect(10, 35, 6, 4, shade);
            c.Rect(11, 36, 4, 2, cap);
            c.Outline(Palette.Ink);

            var sprite = c.ToSprite("Burrowmaw_LoosePlate_" + key, new Vector2(w * 0.5f, h * 0.5f), Ppu);
            plateCache[key] = sprite;
            return sprite;
        }
    }
}
