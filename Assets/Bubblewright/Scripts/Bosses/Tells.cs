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
            public SpriteRenderer view;
            public SpriteRenderer edgeA, edgeB; // framing lines / inner core accents
        }

        readonly List<Entry> entries = new List<Entry>();
        readonly Transform parent;

        public Tells(Transform parent) { this.parent = parent; }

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
                if (e.view) UnityEngine.Object.Destroy(e.view.gameObject);
                e.fire?.Invoke();
            }
        }

        /// <summary>Drops every tell and pending attack (phase break, boss defeat, new stage).</summary>
        public void Clear()
        {
            foreach (var e in entries) if (e.view) UnityEngine.Object.Destroy(e.view.gameObject);
            entries.Clear();
        }

        void BuildView(Entry e)
        {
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
    }
}
