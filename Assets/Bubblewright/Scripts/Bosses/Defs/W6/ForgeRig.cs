using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Draws the Crucible Forge: every part as a steel or basalt plate with a 1 px ink outline, the cores as discs, the
    /// glowing elbows and grills while they are open, the arms' links to the walls, the crucible's vat and the floor's
    /// vents. Strictly visual: it reads the boss's parts and phase and never changes them. It is ticked by Boss.Tick (so
    /// hit-stop and pause freeze it) and draws in world space, not under the boss's own transform.
    /// </summary>
    public sealed class ForgeRig : IBossVisual
    {
        readonly Transform root;
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        readonly Theme theme;
        int used;
        float clock;

        static float Px => 1f / Tuning.I.pixelsPerUnit;

        public ForgeRig(Boss boss)
        {
            theme = boss.Theme;
            var go = new GameObject("ForgeRig");
            root = go.transform;
            root.SetParent(boss.transform.parent, false);
        }

        public void Tick(Boss boss, float dt) => clock += dt;

        public void Dispose()
        {
            if (root != null) Object.Destroy(root.gameObject);
        }

        SpriteRenderer Next(int order)
        {
            SpriteRenderer sr;
            if (used < pool.Count) sr = pool[used];
            else
            {
                var go = new GameObject("Plate");
                go.transform.SetParent(root, false);
                sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = PlaceholderArt.I.Pixel;
                Game.ApplySpriteMaterial(sr);
                pool.Add(sr);
            }
            used++;
            sr.enabled = true;
            sr.flipX = false;
            sr.sprite = PlaceholderArt.I.Pixel;
            Sorting.Apply(sr, Layer.Bubbles, order);
            return sr;
        }

        /// <summary>A filled rectangle in world units with a 1 px ink outline.</summary>
        void Plate(Rect r, Color fill, int order, float angle = 0f)
        {
            var ink = Next(order);
            Place(ink, r.center, r.width + 2f * Px, r.height + 2f * Px, angle, Palette.Ink);
            var body = Next(order + 1);
            Place(body, r.center, r.width, r.height, angle, fill);
        }

        static void Place(SpriteRenderer sr, Vector2 centre, float w, float h, float angle, Color colour)
        {
            float ppu = Tuning.I.pixelsPerUnit;
            sr.transform.position = new Vector3(centre.x, centre.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            sr.transform.localScale = new Vector3(Mathf.Max(0.05f, w) * ppu, Mathf.Max(0.05f, h) * ppu, 1f);
            sr.color = colour;
        }

        /// <summary>A bar from a to b, the arm's link.</summary>
        void Link(Vector2 a, Vector2 b, float thickness, Color fill, int order)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Plate(new Rect(((a + b) * 0.5f) - new Vector2(len * 0.5f, thickness * 0.5f), new Vector2(len, thickness)), fill, order, 0f);
            // Plate() draws unrotated; redraw the last two renderers rotated about the bar's middle.
            var body = pool[used - 1];
            var ink = pool[used - 2];
            Place(ink, (a + b) * 0.5f, len + 2f * Px, thickness + 2f * Px, angle, Palette.Ink);
            Place(body, (a + b) * 0.5f, len, thickness, angle, fill);
        }

        void Core(Rect r, bool open, bool flash, int order)
        {
            var sr = Next(order);
            sr.sprite = ForgeArt.Core(theme, open, flash);
            float side = Mathf.Max(r.width, r.height);
            float k = side / ForgeArt.CoreUnits;
            sr.transform.position = new Vector3(r.center.x, r.center.y, 0f);
            sr.transform.rotation = Quaternion.identity;
            sr.transform.localScale = new Vector3(k, k, 1f);
            sr.color = Color.white;
        }

        public void Sync(Boss boss, bool starkFlash, Color tint)
        {
            used = 0;
            bool visible = boss.BodyVisible && !boss.Hidden;
            if (visible) Draw(boss, starkFlash);
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        Color Basalt => (Color)theme.tileFill;
        Color BasaltDark => (Color)theme.tileShade;
        static Color Iron => (Color)Palette.SteelDark;
        static Color IronLight => (Color)Palette.Steel;

        void Draw(Boss boss, bool flash)
        {
            float glow = 0.5f + 0.5f * Mathf.Sin(clock * 6f);
            var hot = Color.Lerp((Color)Palette.Coral, (Color)Palette.Saffron, glow);
            var phase = boss.Phase;

            // Arms (phase 1): a link from each wall to its elbow, and on to the hammer head.
            if (phase is CrucibleForge.Hammers hammers && !boss.Staggering)
            {
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    var elbow = boss.Part(i == 0 ? "elbowL" : "elbowR");
                    var shoulder = new Vector2(side * 15.6f, 11f);
                    var joint = elbow != null ? elbow.World(boss).center : new Vector2(side * 13.6f, 9f);
                    Link(shoulder, joint, 0.9f, BasaltDark, 40);
                    var head = hammers.HeadAt(i);
                    if (head.HasValue)
                    {
                        Link(joint, head.Value + Vector2.up * CrucibleForge.Hammers.HeadH * 0.5f, 0.5f, Iron, 41);
                    }
                }
            }

            // The vat the pour is steered into (phase 2).
            if (phase is CrucibleForge.Pour pour)
            {
                float vx0 = CrucibleForge.Pour.VatMinX, vx1 = CrucibleForge.Pour.VatMaxX;
                float floor = CrucibleForge.Floor(CrucibleForge.Pour.Storey);
                Plate(new Rect(vx0, floor, vx1 - vx0, 1.2f), Iron, 36);
                Plate(new Rect(vx0 + 0.4f, floor + 0.9f, vx1 - vx0 - 0.8f, 0.3f), Color.Lerp((Color)Palette.Mist, (Color)Palette.Cream, glow), 38);
                if (pour.Pouring)
                {
                    // The crucible tips: its spout glows and a stream falls from it toward the lane.
                    var spout = boss.Centre + new Vector2(2.2f, -0.2f);
                    Link(spout, new Vector2(CrucibleForge.Pour.LaneX[pour.Lane], CrucibleForge.Floor(CrucibleForge.Pour.Storey) + 0.5f), 0.4f, hot, 39);
                }
            }

            // The vents in the floor the bellows blow fire up from (phase 3).
            if (phase is CrucibleForge.Bellows bellows)
            {
                float floor = CrucibleForge.Floor(CrucibleForge.Bellows.Storey);
                for (int i = 0; i < CrucibleForge.Bellows.VentX.Length; i++)
                {
                    bool live = bellows.Telling(i) || bellows.Breathing(i);
                    Plate(new Rect(CrucibleForge.Bellows.VentX[i] - 1f, floor, 2f, 0.25f), live ? hot : BasaltDark, 36);
                }
            }

            foreach (var part in boss.Parts)
            {
                var r = part.World(boss);
                if (part.IsCore)
                {
                    Core(r, part.Open && !part.Broken, flash, 46);
                    continue;
                }
                bool lit = part.HasHealth && part.Open && !part.Broken;
                Color fill;
                if (part.Name.StartsWith("elbow")) fill = lit ? hot : (part.Broken ? BasaltDark : Iron);
                else if (part.Name.StartsWith("bellows")) fill = lit ? Color.Lerp(IronLight, hot, 0.5f) : (part.Broken ? BasaltDark : Iron);
                else if (part.Name.StartsWith("valve")) fill = part.Broken ? IronLight : hot;
                else if (part.Name.StartsWith("head")) fill = Iron;
                else fill = Basalt;
                if (flash && part.HasHealth) fill = Palette.Cream;
                Plate(r, fill, 44);
                if (part.Name.StartsWith("bellows"))
                {
                    // The grill: slits across the nozzle, cream-lit while it is open.
                    for (int s = 0; s < 3; s++)
                        Plate(new Rect(r.xMin + 0.35f + s * (r.width - 0.7f) / 3f, r.yMin + 0.3f, 0.3f, r.height - 0.6f), lit ? (Color)Palette.Cream : BasaltDark, 46);
                }
                else if (part.Name.StartsWith("valve"))
                {
                    Plate(new Rect(r.center.x - 0.15f, r.yMin - 0.4f, 0.3f, r.height + 0.8f), Iron, 46);
                }
            }

            // Heads that are raised or telling have no part yet: they hang where the phase says.
            if (phase is CrucibleForge.Hammers h2 && !boss.Staggering)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (boss.Part(i == 0 ? "headL" : "headR") != null) continue;
                    var at = h2.HeadAt(i);
                    if (at.HasValue)
                        Plate(new Rect(at.Value.x - CrucibleForge.Hammers.HeadW * 0.5f, at.Value.y - CrucibleForge.Hammers.HeadH * 0.5f, CrucibleForge.Hammers.HeadW, CrucibleForge.Hammers.HeadH), Iron, 44);
                }
            }
        }
    }
}
