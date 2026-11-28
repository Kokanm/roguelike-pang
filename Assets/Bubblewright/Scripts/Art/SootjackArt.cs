using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Sootjack, painted in code from the world's palette plus steel (docs/superpowers/specs/2026-11-27-boss-redesign-design.md,
    /// the Boss Sheet): an iron stove on stilt legs with a pipe, a visor slit, rivets and a belly grate. The grate is the
    /// core: closed it is dark steel like the rest of the belly, open it is a cream disc inside a ring of the world's accent
    /// (Rooftops' accent is cream, so its ring is tileCap). No eyes. 1 px ink outline. Three poses share one canvas whose
    /// pivot is the boss's centre, so the sprite lines up with the parts: 0 walking on stilts, 1 perched with one short
    /// leg and the stove leaning out, 2 charging low.
    /// </summary>
    public static class SootjackArt
    {
        const int Ppu = 15;
        const int W = 120, H = 104;
        const int OriginX = 60, OriginY = 52; // the boss's centre, in canvas pixels

        static readonly Dictionary<string, PlaceholderArt.BossSprites> cache = new Dictionary<string, PlaceholderArt.BossSprites>();
        static readonly Dictionary<string, Sprite> potCache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> lidCache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> lidFlashCache = new Dictionary<string, Sprite>();
        static Sprite visorEmberSprite, grateEmberSprite;

        public static PlaceholderArt.BossSprites For(Theme theme)
        {
            if (cache.TryGetValue(theme.name, out var cached) && cached.body != null && cached.body.texture != null) return cached;
            var walk = Pose(theme, Sootjack.WalkPose);
            walk.poses = new[] { walk, Pose(theme, Sootjack.PerchPose), Pose(theme, Sootjack.ChargePose) };
            cache[theme.name] = walk;
            return walk;
        }

        static PlaceholderArt.BossSprites Pose(Theme theme, int pose)
        {
            var closed = Paint(theme, pose, Shut);
            var opening = Paint(theme, pose, Half);
            var opened = Paint(theme, pose, Wide);
            closed.Outline(Palette.Ink);
            opening.Outline(Palette.Ink);
            opened.Outline(Palette.Ink);
            var pivot = new Vector2(OriginX, OriginY);
            string key = $"Sootjack_{theme.name}_{pose}";
            return new PlaceholderArt.BossSprites
            {
                body = closed.ToSprite(key, pivot, Ppu),
                open = opened.ToSprite(key + "_Open", pivot, Ppu),
                opening = opening.ToSprite(key + "_Opening", pivot, Ppu),
                flash = closed.Silhouette(Palette.Cream).ToSprite(key + "_Flash", pivot, Ppu),
                tell = new PixelCanvas(1, 1).ToSprite(key + "_Tell", Vector2.zero, Ppu),
            };
        }

        // Local units (relative to the boss's centre) to canvas pixels.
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

        // How far the shutter over the grate has slid back: shut, half way (it is tiring), wide open.
        const int Shut = 0, Half = 1, Wide = 2;

        /// <summary>Rust: a warm brown worked into the world's body colour, darker in the middle of a patch.</summary>
        static Color32 Rust(Theme theme) => Palette.Mix(theme.tileFill, Palette.Hex(0x8A4B32), 0.7f);
        static Color32 RustDark(Theme theme) => Palette.Mix(theme.tileShade, Palette.Hex(0x5E2E22), 0.6f);

        /// <summary>A rough patch of rust over pixels that are already painted.</summary>
        static void RustPatch(PixelCanvas c, Theme theme, float x, float y, float rx, float ry)
        {
            c.EllipseOnFilled(Px(x), Py(y), rx * Ppu, ry * Ppu, Rust(theme));
            c.EllipseOnFilled(Px(x) + 1, Py(y), rx * Ppu * 0.5f, ry * Ppu * 0.5f, RustDark(theme));
            c.EllipseOnFilled(Px(x + rx * 0.8f), Py(y - ry * 0.6f), 1.5f, 1.5f, Rust(theme)); // a fleck beside it
        }

        static PixelCanvas Paint(Theme theme, int pose, int shutter)
        {
            var c = new PixelCanvas(W, H);
            float stoveBottom = -0.9f, stoveTop = 2f;
            if (pose == Sootjack.ChargePose)
            {
                float h = Tuning.I.sootChargeHeight;
                stoveBottom = -h * 0.5f;
                stoveTop = h * 0.5f;
                PaintSled(c, theme, stoveBottom, stoveTop, shutter == Wide);
                return c;
            }

            // Articulated spider legs are rendered live by SootjackRig so they step, bend, crouch and grip smoothly;
            // only the iron hip mounting brackets stay on the stove corners here.

            // Belly: the grate in the middle, steel skirts either side.
            Fill(c, -Sootjack.HalfBody, Sootjack.BellyLocalY, Sootjack.HalfBody * 2f, Sootjack.BellyH, Palette.SteelDark);
            PaintGrate(c, theme, shutter);

            // The stove: body, light band across the top, shade band low down, visor slit, rivets.
            float bodyH = stoveTop - (Sootjack.BellyLocalY + Sootjack.BellyH);
            Fill(c, -Sootjack.HalfBody, Sootjack.BellyLocalY + Sootjack.BellyH, Sootjack.HalfBody * 2f, bodyH, theme.tileFill);
            Fill(c, -Sootjack.HalfBody, stoveTop - 0.8f, Sootjack.HalfBody * 2f, 0.8f, theme.tileCap);
            Fill(c, -Sootjack.HalfBody, Sootjack.BellyLocalY + Sootjack.BellyH, Sootjack.HalfBody * 2f, 0.3f, theme.tileShade);
            Fill(c, -2f, 0.35f, 4f, 0.33f, theme.skyTop); // the visor slit, never an eye
            for (int i = -2; i <= 2; i += 2) Fill(c, i * 1.2f - 0.1f, 1.15f, 0.2f, 0.2f, theme.tileShade); // rivets
            for (int i = 0; i < 5; i++) Fill(c, -3.1f + i * 0.2f, 0.0f - 0.05f, 0.08f, 0.5f, theme.tileShade); // vent slats at the side

            // Iron hip sockets on the lower flanks where the articulated spider legs bolt in.
            c.Circle(Px(-2.75f), Py(-0.35f), 4.2f, Palette.SteelDark);
            c.Circle(Px(-2.75f), Py(-0.35f), 2.5f, Palette.Steel);
            c.Circle(Px(2.75f), Py(-0.35f), 4.2f, Palette.SteelDark);
            c.Circle(Px(2.75f), Py(-0.35f), 2.5f, Palette.Steel);

            // Rust: a few patches on the stove and pipe, for character.
            RustPatch(c, theme, -2.7f, 1.45f, 0.6f, 0.2f); // a streak along the top band, kept away from the visor so it never reads as an eye
            RustPatch(c, theme, 1.0f, 1.5f, 0.45f, 0.25f);
            RustPatch(c, theme, 2.6f, -0.1f, 0.35f, 0.4f);

            // The pipe, on the right, with a lighter rim.
            Fill(c, 1.6f, stoveTop, 1f, 1.2f, theme.tileShade);
            Fill(c, 1.5f, stoveTop + 1.0f, 1.2f, 0.2f, theme.tileCap);
            RustPatch(c, theme, 2.1f, stoveTop + 0.4f, 0.25f, 0.2f);
            return c;
        }

        /// <summary>
        /// The grate and its shutter. Shut, a riveted steel plate covers the grate (armour). Half, the plate has slid back
        /// toward the rear and the grate behind glows dimly: it is tiring. Wide, the plate sits over the rear skirt and the
        /// grate is a cream disc inside a ring: shoot it.
        /// </summary>
        static void PaintGrate(PixelCanvas c, Theme theme, int shutter)
        {
            float x = -1.5f, y = Sootjack.BellyLocalY, w = 3f, h = Sootjack.BellyH;
            // The grate itself.
            if (shutter == Wide)
            {
                Fill(c, x, y, w, h, RingColour(theme));
                c.Rect(Px(x) + 1, Py(y) + 1, Len(w) - 2, Len(h) - 2, Palette.Cream);
                for (int i = 0; i < 4; i++) Fill(c, x + 0.45f + i * 0.7f, y + 0.12f, 0.08f, h - 0.24f, Palette.SteelLight);
            }
            else
            {
                Fill(c, x, y, w, h, Palette.SteelDark);
                var glow = shutter == Half ? Palette.Mix(Palette.SteelDark, Palette.Cream, 0.45f) : Palette.Steel;
                for (int i = 0; i < 9; i++) Fill(c, x + 0.15f + i * 0.33f, y + 0.06f, 0.12f, h - 0.12f, glow);
            }
            // The shutter plate, a little deeper than the belly so it reads as a separate piece of metal.
            float slide = shutter == Shut ? 0f : shutter == Half ? 1.5f : 2.6f;
            float px = x - slide, ph = h + 0.15f, py = y - 0.15f;
            Fill(c, px, py, w, ph, Palette.Steel);
            Fill(c, px, py, w, 0.1f, Palette.SteelDark);
            Fill(c, px + w - 0.1f, py, 0.1f, ph, Palette.SteelLight);
            for (int i = 0; i < 3; i++) Fill(c, px + 0.35f + i * 1.1f, py + 0.22f, 0.12f, 0.12f, Palette.SteelDark); // rivets
            RustPatch(c, theme, px + 0.7f, py + 0.2f, 0.3f, 0.15f);
        }

        /// <summary>The low charging body: a flat iron sled with a closed grate on its roof and a stubby pipe.</summary>
        static void PaintSled(PixelCanvas c, Theme theme, float bottom, float top, bool open)
        {
            float h = top - bottom;
            Fill(c, -Sootjack.HalfBody, bottom, Sootjack.HalfBody * 2f, h, theme.tileFill);
            Fill(c, -Sootjack.HalfBody, top - 0.55f, Sootjack.HalfBody * 2f, 0.55f, theme.tileCap);
            Fill(c, -Sootjack.HalfBody, bottom, Sootjack.HalfBody * 2f, 0.3f, Palette.SteelDark); // runners
            Fill(c, -2f, bottom + h * 0.4f, 4f, 0.3f, theme.skyTop);
            for (int i = -2; i <= 2; i += 2) Fill(c, i * 1.2f - 0.1f, bottom + 0.45f, 0.2f, 0.2f, theme.tileShade);
            // The grate lies on the roof, closed: armour while it charges.
            Fill(c, -1.5f, top - Sootjack.BellyH, 3f, Sootjack.BellyH, Palette.SteelDark);
            for (int i = 0; i < 9; i++) Fill(c, -1.35f + i * 0.33f, top - Sootjack.BellyH + 0.06f, 0.12f, Sootjack.BellyH - 0.12f, Palette.Steel);
            Fill(c, 1.9f, top, 0.8f, 0.6f, theme.tileShade);
            Fill(c, 1.8f, top + 0.45f, 1f, 0.15f, theme.tileCap);
        }

        /// <summary>One flue pot: a short iron pot with a dark mouth, standing on the roof; its pivot is the middle of its foot.</summary>
        public static Sprite Pot(Theme theme)
        {
            if (potCache.TryGetValue(theme.name, out var cached) && cached != null && cached.texture != null) return cached;
            var c = new PixelCanvas(26, 16);
            c.Rect(3, 0, 20, 11, theme.tileShade);
            c.Rect(1, 10, 24, 4, theme.tileCap);
            c.Rect(4, 11, 18, 2, theme.skyTop); // the mouth
            c.Rect(3, 0, 2, 10, theme.tileFill);
            c.Outline(Palette.Ink);
            var sprite = c.ToSprite("Sootjack_Pot_" + theme.name, new Vector2(13f, 1f), Ppu);
            potCache[theme.name] = sprite;
            return sprite;
        }

        /// <summary>
        /// Hinged iron damper cap that sits on Sootjack's chimney pipe; pivoted on its left hinge pin so rotating it
        /// lifts the lid open on coughs and chatters it on smoke puffs.
        /// </summary>
        public static Sprite PipeLid(Theme theme, bool flash = false)
        {
            var dict = flash ? lidFlashCache : lidCache;
            if (dict.TryGetValue(theme.name, out var cached) && cached != null && cached.texture != null) return cached;
            var c = new PixelCanvas(22, 8);
            c.Rect(1, 1, 20, 3, Palette.Steel);
            c.Rect(1, 3, 20, 1, Palette.SteelLight);
            c.Rect(1, 1, 20, 1, Palette.SteelDark);
            c.Rect(6, 4, 8, 2, theme.tileShade);  // little damper handle on top
            c.Rect(7, 5, 6, 1, theme.tileCap);
            c.Rect(1, 1, 2, 3, Palette.SteelDark); // hinge knuckle on the left
            c.Outline(Palette.Ink);
            var pivot = new Vector2(2f, 2f);
            var sprite = flash
                ? c.Silhouette(Palette.Cream).ToSprite("Sootjack_PipeLid_Flash_" + theme.name, pivot, Ppu)
                : c.ToSprite("Sootjack_PipeLid_" + theme.name, pivot, Ppu);
            dict[theme.name] = sprite;
            return sprite;
        }

        /// <summary>Inner furnace ember bar for the visor slit (tinted and pulsed live by SootjackRig).</summary>
        public static Sprite VisorEmber()
        {
            if (visorEmberSprite != null && visorEmberSprite.texture != null) return visorEmberSprite;
            var c = new PixelCanvas(56, 3);
            c.Rect(1, 0, 54, 3, Palette.Mix(Palette.Saffron, Palette.Cream, 0.35f));
            c.Rect(4, 1, 48, 1, Palette.Cream);
            visorEmberSprite = c.ToSprite("Sootjack_VisorEmber", new Vector2(28f, 1.5f), Ppu);
            return visorEmberSprite;
        }

        /// <summary>Pulsing coal-glow overlay for the open belly grate.</summary>
        public static Sprite GrateEmber()
        {
            if (grateEmberSprite != null && grateEmberSprite.texture != null) return grateEmberSprite;
            var c = new PixelCanvas(42, 5);
            c.Rect(0, 0, 42, 5, Palette.Saffron);
            c.Rect(2, 1, 38, 3, Palette.Cream);
            grateEmberSprite = c.ToSprite("Sootjack_GrateEmber", new Vector2(21f, 2.5f), Ppu);
            return grateEmberSprite;
        }
    }
}
