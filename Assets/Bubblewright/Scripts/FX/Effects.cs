using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// Pooled sprite particles: pop flash, ring and droplets, dust puffs, muzzle flash and confetti.
    /// Everything runs on game time, so hit-stop and slow-mo freeze and slow them too.
    /// </summary>
    public class Effects : MonoBehaviour
    {
        class Particle
        {
            public SpriteRenderer sr;
            public Vector2 velocity, size;
            public float age, life, startScale, endScale, gravity, drag, spin;
            public int frames; // > 0: lives this many ticks instead of a time (one-frame flashes)
            public bool easeOut; // rings and shocks snap open fast and settle smoothly
        }

        readonly List<Particle> live = new List<Particle>();
        readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();

        static readonly Color[] ConfettiColors = { Palette.Coral, Palette.Azure, Palette.Plum, Palette.Lemon, Palette.Mint };

        public static Effects Create(Transform parent)
        {
            var go = new GameObject("Effects");
            go.transform.SetParent(parent, false);
            return go.AddComponent<Effects>();
        }

        SpriteRenderer Take(Sprite sprite, int order = 0)
        {
            SpriteRenderer sr;
            if (pool.Count > 0) sr = pool.Pop();
            else
            {
                var go = new GameObject("FX");
                go.transform.SetParent(transform, false);
                sr = go.AddComponent<SpriteRenderer>();
                Game.ApplySpriteMaterial(sr);
            }
            Sorting.Apply(sr, Layer.FX, order);
            sr.sprite = sprite;
            sr.enabled = true;
            sr.color = Color.white;
            sr.transform.localRotation = Quaternion.identity;
            return sr;
        }

        Particle Add(SpriteRenderer sr, Vector2 at, float life)
        {
            sr.transform.position = at;
            var p = new Particle { sr = sr, life = life, startScale = 1f, endScale = 1f, size = Vector2.one };
            live.Add(p);
            return p;
        }

        /// <summary>One cream flash frame the size of the swollen bubble, a dashed ring and 6 droplets.</summary>
        public void Pop(Vector2 at, int tier, Color color, float swell)
        {
            var art = PlaceholderArt.I;
            if (!FeelSettings.ReduceFlash)
            {
                var flash = Add(Take(art.BubbleFlash[tier], 2), at, 1f);
                flash.frames = 1;
                flash.startScale = flash.endScale = swell;
            }

            var ring = Add(Take(art.PopRings[tier]), at, 0.22f);
            ring.startScale = 0.8f;
            ring.endScale = 1.28f;
            ring.easeOut = true;

            float speed = 3f + (3 - tier) * 0.8f;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f + 0.3f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var d = Take(art.Droplet, 1);
                d.color = i % 2 == 0 ? Color.white : color;
                var p = Add(d, at + dir * 0.3f, 0.3f);
                p.velocity = dir * speed;
                p.gravity = 12f;
            }
        }

        /// <summary>A small dust puff at the boots, drifting away from dirX (-1, 0 or +1).</summary>
        public void Dust(Vector2 at, float dirX)
        {
            var p = Add(Take(PlaceholderArt.I.Dust), at, 0.28f);
            p.velocity = new Vector2(dirX * 2.2f + Random.Range(-0.3f, 0.3f), Random.Range(0.4f, 0.9f));
            p.drag = 6f;
            p.startScale = 0.6f;
            p.endScale = 1.3f;
        }

        /// <summary>Mint star at the launcher tip for exactly one frame.</summary>
        public void MuzzleFlash(Vector2 at)
        {
            var p = Add(Take(PlaceholderArt.I.MuzzleFlash, 3), at, 1f);
            p.frames = 1;
        }

        /// <summary>Confetti in bubble colours, thrown up from a point.</summary>
        public void Confetti(Vector2 at, int count)
        {
            var art = PlaceholderArt.I;
            for (int i = 0; i < count; i++)
            {
                var sr = Take(art.Pixel, 1);
                sr.color = ConfettiColors[i % ConfettiColors.Length];
                var p = Add(sr, at + new Vector2(Random.Range(-0.4f, 0.4f), 0f), Random.Range(0.9f, 1.4f));
                float a = Random.Range(25f, 155f) * Mathf.Deg2Rad;
                p.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(7f, 12f);
                p.gravity = 14f;
                p.drag = 1.5f;
                p.size = Random.value < 0.5f ? new Vector2(2f, 1f) : new Vector2(1f, 2f);
                p.spin = Random.Range(-720f, 720f);
            }
        }

        /// <summary>
        /// A firework burst (Skyrocket): one cream flash frame, then 16 rays of red, yellow and cream specks that fly out
        /// to about radius units in 0.2 s and then fall for another 0.3 s.
        /// </summary>
        public void Firework(Vector2 at, float radius)
        {
            var art = PlaceholderArt.I;
            if (!FeelSettings.ReduceFlash)
            {
                var flash = Add(Take(art.BubbleFlash[art.BubbleFlash.Length - 1], 3), at, 1f);
                flash.frames = 1;
            }
            Color[] colors = { Palette.Spark, Palette.SparkCore, Palette.Cream };
            // With drag 8 a speck covers about a tenth of its start speed in 0.2 s.
            float speed = Mathf.Max(0.5f, radius) * 10f;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                for (int k = 0; k < 3; k++)
                {
                    var sr = Take(art.Pixel, 2);
                    sr.color = colors[(i + k) % colors.Length];
                    var p = Add(sr, at, 0.5f);
                    p.velocity = dir * speed * (0.6f + 0.2f * k);
                    p.drag = 8f;
                    p.gravity = 6f;
                    if (k == 2) p.size = new Vector2(2f, 2f);
                }
            }
        }

        /// <summary>Small masonry chips that arc away and fall under normal stage gravity.</summary>
        public void Debris(Vector2 at, Color a, Color b, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var sr = Take(PlaceholderArt.I.Pixel, 1);
                sr.color = i % 2 == 0 ? a : b;
                var p = Add(sr, at + new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(-0.25f, 0.25f)),
                    Random.Range(0.45f, 0.8f));
                p.velocity = new Vector2(Random.Range(-3.5f, 3.5f), Random.Range(2f, 6f));
                p.gravity = Tuning.I.fallGravity;
                p.size = Random.value < 0.35f ? new Vector2(2f, 1f) : Vector2.one;
                p.spin = Random.Range(-540f, 540f);
            }
        }

        public void Sparkle(Vector2 at, Color color)
        {
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f;
                var sr = Take(PlaceholderArt.I.Pixel, 2);
                sr.color = color;
                var p = Add(sr, at, 0.25f);
                p.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 2.5f;
                p.drag = 5f;
            }
        }

        /// <summary>Expanding eased ring for boss hits, stomps, emergence and phase breaks.</summary>
        public void Shockwave(Vector2 at, Color color, int ringTier = 1, float startScale = 0.45f, float endScale = 1.45f, float life = 0.26f)
        {
            var art = PlaceholderArt.I;
            int idx = Mathf.Clamp(ringTier, 0, art.PopRings.Length - 1);
            var sr = Take(art.PopRings[idx], 2);
            sr.color = color;
            var p = Add(sr, at, life);
            p.startScale = startScale;
            p.endScale = endScale;
            p.easeOut = true;
        }

        /// <summary>Directional hot sparks or steel ricochets with drag and gravity.</summary>
        public void Sparks(Vector2 at, Color a, Color b, int count, Vector2 dirBias, float speed = 6f, float spreadDeg = 70f)
        {
            var art = PlaceholderArt.I;
            float baseAngle = dirBias.sqrMagnitude > 1e-4f ? Mathf.Atan2(dirBias.y, dirBias.x) * Mathf.Rad2Deg : 90f;
            float half = spreadDeg * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float angle = (baseAngle + Random.Range(-half, half)) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var sr = Take(art.Pixel, 2);
                sr.color = i % 2 == 0 ? a : b;
                var p = Add(sr, at, Random.Range(0.20f, 0.36f));
                p.velocity = dir * (speed * Random.Range(0.6f, 1.25f));
                p.gravity = 13f;
                p.drag = 4.5f;
                p.size = i % 3 == 0 ? new Vector2(2f, 1f) : Vector2.one;
                p.spin = Random.Range(-480f, 480f);
            }
        }

        /// <summary>Rising puffs of steam or chimney soot that drift upward, swell and fade.</summary>
        public void Steam(Vector2 at, Color color, int count, float riseSpeed = 2.6f, float spreadX = 0.4f)
        {
            var art = PlaceholderArt.I;
            for (int i = 0; i < count; i++)
            {
                var sr = Take(art.Dust, 1);
                sr.color = color;
                var pos = at + new Vector2(Random.Range(-spreadX, spreadX), Random.Range(0f, 0.25f));
                var p = Add(sr, pos, Random.Range(0.32f, 0.52f));
                p.velocity = new Vector2(Random.Range(-0.9f, 0.9f), riseSpeed * Random.Range(0.7f, 1.3f));
                p.drag = 3f;
                p.startScale = 0.55f;
                p.endScale = 1.45f;
                p.easeOut = true;
            }
        }

        /// <summary>Punchy impact burst: small ring, hot radial sparks, and an optional 1-frame glint.</summary>
        public void HitBurst(Vector2 at, Color primary, Color accent, int sparkCount = 10)
        {
            var art = PlaceholderArt.I;
            if (!FeelSettings.ReduceFlash)
            {
                var flash = Add(Take(art.MuzzleFlash, 3), at, 1f);
                flash.frames = 1;
                flash.startScale = flash.endScale = 1.35f;
            }
            Shockwave(at, primary, 3, 0.5f, 1.55f, 0.20f);
            Sparks(at, primary, accent, sparkCount, Vector2.down, 6.2f, 160f);
        }

        /// <summary>Twin outward-billowing dust clouds along the floor from a heavy landing or stomp.</summary>
        public void StompDust(Vector2 at, float halfWidth, int perSide = 3)
        {
            var art = PlaceholderArt.I;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < perSide; i++)
                {
                    var sr = Take(art.Dust, 1);
                    var pos = at + new Vector2(side * (halfWidth * Random.Range(0.55f, 1.05f)), Random.Range(0.05f, 0.25f));
                    var p = Add(sr, pos, Random.Range(0.28f, 0.45f));
                    p.velocity = new Vector2(side * Random.Range(2.4f, 5.2f), Random.Range(0.6f, 1.9f));
                    p.drag = 5.5f;
                    p.startScale = 0.7f;
                    p.endScale = 1.5f;
                    p.easeOut = true;
                }
            }
        }

        /// <summary>Small crisp puff when a phase break or boss defeat clears a bullet from the screen.</summary>
        public void BulletPop(Vector2 at, Color color)
        {
            var sr = Take(PlaceholderArt.I.Dust, 2);
            sr.color = color;
            var p = Add(sr, at, 0.22f);
            p.startScale = 0.55f;
            p.endScale = 1.15f;
            p.easeOut = true;
            p.velocity = new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(0.4f, 1.4f));
            p.drag = 4f;
        }

        public void Tick(float dt)
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                bool done;
                float k;
                if (p.frames > 0)
                {
                    // Shown this frame; gone on the next tick.
                    done = p.age > 0f;
                    p.age += 1f;
                    k = 0f;
                }
                else
                {
                    p.age += dt;
                    k = p.age / p.life;
                    done = k >= 1f;
                }
                if (done)
                {
                    Release(p.sr);
                    live.RemoveAt(i);
                    continue;
                }

                if (p.velocity != Vector2.zero || p.gravity != 0f)
                {
                    p.velocity.y -= p.gravity * dt;
                    if (p.drag > 0f) p.velocity *= Mathf.Max(0f, 1f - p.drag * dt);
                    p.sr.transform.position += (Vector3)(p.velocity * dt);
                }
                if (p.spin != 0f) p.sr.transform.localRotation = Quaternion.Euler(0f, 0f, p.spin * p.age);

                float scaleT = p.easeOut ? Ease.OutQuad(k) : k;
                float s = Mathf.Lerp(p.startScale, p.endScale, scaleT);
                p.sr.transform.localScale = new Vector3(s * p.size.x, s * p.size.y, 1f);
                if (p.frames == 0)
                {
                    var c = p.sr.color;
                    c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                    p.sr.color = c;
                }
            }
        }

        void Release(SpriteRenderer sr)
        {
            sr.enabled = false;
            pool.Push(sr);
        }

        public void Clear()
        {
            foreach (var p in live) Release(p.sr);
            live.Clear();
        }
    }
}
