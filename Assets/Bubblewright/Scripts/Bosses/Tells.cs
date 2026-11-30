using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    public enum TellKind { EdgeGlow, DustColumn, LitLane, RedShadow }

    /// <summary>
    /// Every boss attack is shown before it lands: an edge glows, dust falls in a column, a lane is lit on the ceiling,
    /// a red shadow grows where a shell will come down. A tell starts the moment it is added and the attack fires when
    /// it ends, never sooner than bossTellMin seconds later. Ticked from Game.Update (so hit-stop, slow motion and
    /// pause freeze it). Also runs delayed actions (the shots of a burst). Pass a parent to draw the tells; null for none.
    /// </summary>
    public class Tells
    {
        class Entry
        {
            public TellKind kind;
            public Rect area;
            public float total, left;
            public Action fire;
            public bool isTell;
            public bool burrowHole;
            public bool inPit;
            public SpriteRenderer view;
            public SpriteRenderer edgeA, edgeB; // framing lines / inner core accents
            public SpriteRenderer[] motes;      // rising dirt/dust motes for ground burrow tells
        }

        readonly List<Entry> entries = new List<Entry>();
        readonly Transform parent;
        readonly Theme theme;

        public Tells(Transform parent, Theme theme = null)
        {
            this.parent = parent;
            this.theme = theme;
        }

        /// <summary>Tells showing right now.</summary>
        public int Active
        {
            get
            {
                int n = 0;
                foreach (var e in entries) if (e.isTell) n++;
                return n;
            }
        }

        /// <summary>The time a tell shows for when a pattern asks for requested seconds: never under bossTellMin.</summary>
        public static float Lead(float requested) => Mathf.Max(requested, Tuning.I.bossTellMin);

        /// <summary>Shows a tell over area and runs fire when it ends. Returns the lead actually used.</summary>
        public float Add(TellKind kind, Rect area, float requestedLead, Action fire)
        {
            float lead = Lead(requestedLead);
            var e = new Entry { kind = kind, area = area, total = lead, left = lead, fire = fire, isTell = true };
            if (parent != null) BuildView(e);
            entries.Add(e);
            return lead;
        }

        /// <summary>Runs fire after delay seconds, with no tell (the later shots of a burst).</summary>
        public void After(float delay, Action fire) =>
            entries.Add(new Entry { total = delay, left = delay, fire = fire });

        public void Tick(float dt)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                e.left -= dt;
                if (e.view != null) Pulse(e);
            }
            // Fire in the order they were due, then drop them (an attack may add more entries while it runs).
            var due = new List<Entry>();
            foreach (var e in entries) if (e.left <= 0f) due.Add(e);
            due.Sort((a, b) => a.left.CompareTo(b.left));
            foreach (var e in due)
            {
                entries.Remove(e);
                if (e.view) DestroyView(e.view.gameObject);
                e.fire?.Invoke();
            }
        }

        /// <summary>Drops every tell and pending attack (phase break, boss defeat, new stage).</summary>
        public void Clear()
        {
            foreach (var e in entries) if (e.view) DestroyView(e.view.gameObject);
            entries.Clear();
        }

        static void DestroyView(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(go);
            else UnityEngine.Object.DestroyImmediate(go);
        }

        void BuildView(Entry e)
        {
            if (e.kind == TellKind.DustColumn && e.area.yMin <= 0.05f && e.area.height >= 2f)
            {
                BuildBurrowView(e);
                Pulse(e);
                return;
            }
            e.view = MakeRectSprite("Tell " + e.kind, parent, Colour(e.kind), 5);
            if (e.kind == TellKind.LitLane)
            {
                // Crisp side borders so the safe lane reads immediately as a framed corridor.
                e.edgeA = MakeRectSprite("Edge L", e.view.transform, Palette.Cream, 6);
                e.edgeB = MakeRectSprite("Edge R", e.view.transform, Palette.Cream, 6);
            }
            else if (e.kind == TellKind.EdgeGlow || e.kind == TellKind.RedShadow)
            {
                e.edgeA = MakeRectSprite("Core", e.view.transform, Palette.Cream, 6);
            }
            Pulse(e);
        }

        void BuildBurrowView(Entry e)
        {
            e.burrowHole = true;
            e.inPit = Game.Map != null && Game.Map.IsGap(StageMap.Col(e.area.center.x));

            var go = new GameObject("Tell BurrowHole");
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = BurrowmawArt.BurrowHole(theme);
            Sorting.Apply(sr, Layer.FX, 5);
            Game.ApplySpriteMaterial(sr);
            sr.enabled = !e.inPit;
            e.view = sr;

            var moteSprite = BurrowmawArt.DirtMote(theme);
            e.motes = new SpriteRenderer[5];
            for (int i = 0; i < e.motes.Length; i++)
            {
                var mgo = new GameObject("DirtMote " + i);
                mgo.transform.SetParent(go.transform, false);
                var msr = mgo.AddComponent<SpriteRenderer>();
                msr.sprite = moteSprite;
                Sorting.Apply(msr, Layer.FX, 6);
                Game.ApplySpriteMaterial(msr);
                e.motes[i] = msr;
            }
        }

        static SpriteRenderer MakeRectSprite(string name, Transform parent, Color colour, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderArt.I.Pixel;
            sr.color = colour;
            Sorting.Apply(sr, Layer.FX, order);
            Game.ApplySpriteMaterial(sr);
            return sr;
        }

        static Color Colour(TellKind kind)
        {
            switch (kind)
            {
                case TellKind.EdgeGlow: return Palette.Lemon;
                case TellKind.DustColumn: return Palette.Cream;
                case TellKind.LitLane: return Palette.Mint;
                default: return Palette.Coral;
            }
        }

        /// <summary>Distinct eased motion per tell kind, with WCAG-safe pulse (and steady ramp under ReduceFlash).</summary>
        static void Pulse(Entry e)
        {
            float progress = 1f - Mathf.Clamp01(e.left / Mathf.Max(0.01f, e.total));
            if (e.burrowHole)
            {
                PulseBurrow(e, progress);
                return;
            }
            float eased = Ease.OutQuad(progress);
            float pulse = FeelSettings.ReduceFlash
                ? 1f
                : Mathf.Lerp(0.72f, 1f, 0.5f + 0.5f * Mathf.Sin(progress * 18f));
            float ppu = Tuning.I.pixelsPerUnit;
            var area = e.area;

            Vector2 center = area.center;
            float w = area.width;
            float h = area.height;
            float alpha = Mathf.Lerp(0.18f, 0.52f, eased) * pulse;

            switch (e.kind)
            {
                case TellKind.RedShadow:
                    // Grows smoothly from a small spot into the full landing footprint.
                    float grow = Mathf.Lerp(0.35f, 1f, eased);
                    w = area.width * grow;
                    h = area.height * Mathf.Lerp(0.6f, 1f, eased);
                    alpha = Mathf.Lerp(0.25f, 0.65f, eased) * pulse;
                    break;
                case TellKind.DustColumn:
                    // Rises upward from the bottom edge as pressure builds.
                    float rise = Mathf.Lerp(0.25f, 1f, eased);
                    h = area.height * rise;
                    center.y = area.yMin + h * 0.5f;
                    w = area.width * Mathf.Lerp(0.75f, 1.05f, eased);
                    break;
                case TellKind.EdgeGlow:
                    // Surges inward from the wall or pipe edge.
                    w = area.width * Mathf.Lerp(0.45f, 1.1f, eased);
                    alpha = Mathf.Lerp(0.22f, 0.62f, eased) * pulse;
                    break;
                case TellKind.LitLane:
                    // Safe corridor: soft mint interior + crisp vertical edge rails.
                    alpha = Mathf.Lerp(0.12f, 0.28f, eased) * pulse;
                    break;
            }

            e.view.transform.position = center;
            e.view.transform.localScale = new Vector3(Mathf.Max(0.05f, w) * ppu, Mathf.Max(0.05f, h) * ppu, 1f);
            var c = Colour(e.kind);
            c.a = alpha;
            e.view.color = c;

            if (e.kind == TellKind.LitLane && e.edgeA != null && e.edgeB != null)
            {
                float borderFrac = 2f / Mathf.Max(1f, w * ppu);
                float edgeOffset = (0.5f - borderFrac * 0.5f) / ppu;
                e.edgeA.transform.localPosition = new Vector3(-edgeOffset, 0f, 0f);
                e.edgeA.transform.localScale = new Vector3(borderFrac, 1f, 1f);
                e.edgeB.transform.localPosition = new Vector3(edgeOffset, 0f, 0f);
                e.edgeB.transform.localScale = new Vector3(borderFrac, 1f, 1f);
                var ec = (Color)Palette.Cream;
                ec.a = Mathf.Lerp(0.35f, 0.85f, eased) * pulse;
                e.edgeA.color = e.edgeB.color = ec;
            }
            else if (e.edgeA != null)
            {
                e.edgeA.transform.localPosition = Vector3.zero;
                e.edgeA.transform.localScale = new Vector3(0.45f, 0.65f, 1f);
                var ec = (Color)Palette.Cream;
                ec.a = Mathf.Lerp(0.15f, 0.45f, eased) * pulse;
                e.edgeA.color = ec;
            }
        }

        /// <summary>
        /// Widening burrow hole + subtle rising dirt/dust motes on the floor (or rising pit dust when the floor has caved in).
        /// </summary>
        static void PulseBurrow(Entry e, float progress)
        {
            float eased = Ease.OutQuad(progress);
            float px = 1f / Tuning.I.pixelsPerUnit;
            float cx = e.area.center.x;

            // Subtle rumble as the breach nears (tamed under ReduceFlash).
            float rumbleAmp = FeelSettings.ReduceFlash ? 0.35f : 1.0f;
            float rumble = progress > 0.45f
                ? Mathf.Round(Mathf.Sin(progress * 44f) * rumbleAmp * (progress - 0.45f) * 2f) * px
                : 0f;

            float sx = e.inPit ? 1f : Mathf.Lerp(0.28f, 1.04f, eased);
            float sy = e.inPit ? 1f : Mathf.Lerp(0.22f, 1.00f, eased);

            e.view.transform.position = new Vector3(cx + rumble, 0f, 0f);
            e.view.transform.localScale = new Vector3(sx, sy, 1f);
            e.view.enabled = !e.inPit;
            if (!e.inPit)
            {
                var c = Color.white;
                c.a = Mathf.Lerp(0.55f, 1f, eased);
                e.view.color = c;
            }

            if (e.motes == null) return;
            Vector3 invScale = new Vector3(1f / Mathf.Max(0.05f, sx), 1f / Mathf.Max(0.05f, sy), 1f);
            float maxRise = e.inPit ? 2.5f : 1.65f;
            float spread = e.inPit ? 1.05f : 0.85f;
            for (int i = 0; i < e.motes.Length; i++)
            {
                var m = e.motes[i];
                if (m == null) continue;
                float cycle = (progress * 1.85f + i * 0.21f) % 1f;
                float lane = ((i % 2 == 0 ? 1f : -1f) * (0.22f + 0.18f * i)) * spread;
                float mx = cx + lane * Mathf.Lerp(0.65f, 1.15f, cycle) + Mathf.Sin(cycle * 9f + i * 1.7f) * 0.12f;
                float my = (e.inPit ? 0.15f : 0.22f) + Ease.OutQuad(cycle) * maxRise * Mathf.Lerp(0.55f, 1f, eased);
                mx = Mathf.Round(mx / px) * px;
                my = Mathf.Round(my / px) * px;
                m.transform.position = new Vector3(mx, my, 0f);
                m.transform.localScale = invScale;
                float fade = Mathf.Sin(cycle * Mathf.PI) * Mathf.Lerp(0.35f, 0.85f, eased);
                var mc = Color.white;
                mc.a = fade;
                m.color = mc;
            }
        }
    }
}
