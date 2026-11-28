using UnityEngine;

namespace Bubblewright
{
    /// <summary>
    /// What the Deep Bell draws besides its body, strictly visual: the lift column under it in phase 1, the lamps and the
    /// dark over the storey in phase 2 (the bell fades to nothing outside lamp light), and the chains in phase 3.
    /// </summary>
    public sealed class DeepBellRig : IBossVisual
    {
        const int TexW = 64, TexH = 28;
        readonly GameObject root;
        readonly SpriteRenderer column, chainA, chainB, dark;
        readonly Texture2D darkTex;
        readonly Color32[] pixels = new Color32[TexW * TexH];
        readonly SpriteRenderer bodySr;
        bool darkDirty = true;
        float lastSum = -1f;

        public DeepBellRig(Boss boss)
        {
            root = new GameObject("DeepBell rig");
            root.transform.SetParent(boss.transform.parent, false);
            column = Make("lift", 45, new Color(0.30f, 0.32f, 0.38f));
            chainA = Make("chain a", 45, new Color(0.45f, 0.45f, 0.5f));
            chainB = Make("chain b", 45, new Color(0.45f, 0.45f, 0.5f));
            dark = Make("dark", 8, Color.white);
            darkTex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            dark.sprite = Sprite.Create(darkTex, new Rect(0, 0, TexW, TexH), new Vector2(0.5f, 0.5f), 2f);
            dark.enabled = false;
            bodySr = boss.GetComponent<SpriteRenderer>();
        }

        SpriteRenderer Make(string name, int order, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = DeepBellArt.Solid();
            sr.color = colour;
            Sorting.Apply(sr, Layer.Bubbles, order);
            Game.ApplySpriteMaterial(sr);
            sr.enabled = false;
            return sr;
        }

        public void Tick(Boss boss, float dt) { }

        public void Sync(Boss boss, bool starkFlash, Color tint)
        {
            bool visible = !boss.Hidden && boss.Hp > 0;
            var phase1 = boss.Phase as DeepBell.Rising;
            var phase2 = boss.Phase as DeepBell.LightsOut;
            var phase3 = boss.Phase as DeepBell.Belfry;

            // The lift: a column from the floor up to the dome.
            float dome = boss.Centre.y - DeepBell.HalfH;
            column.enabled = visible && phase1 != null && dome > 0.2f;
            if (column.enabled)
            {
                column.transform.position = new Vector3(boss.Centre.x, dome * 0.5f, 0f);
                column.transform.localScale = new Vector3(1.6f, dome, 1f);
            }

            // The chains: two lines from the pivot to the bell's shoulders.
            bool chains = visible && phase3 != null;
            chainA.enabled = chainB.enabled = chains;
            if (chains)
            {
                var pivot = DeepBell.Belfry.Pivot;
                float a = boss.Tilt * Mathf.Deg2Rad;
                var up = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));        // along the bell's axis, toward its crown
                var side = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var crown = boss.Centre + up * DeepBell.HalfH;
                Line(chainA, pivot + Vector2.left * 0.6f, crown - side * 1.6f);
                Line(chainB, pivot + Vector2.right * 0.6f, crown + side * 1.6f);
            }

            // Phase 2: the lamps and the dark, and the bell only as bright as its light.
            bool darkOn = phase2 != null && !boss.Staggering;
            dark.enabled = darkOn;
            if (phase2 != null)
            {
                for (int i = 0; i < DeepBell.LampPos.Length; i++)
                    boss.SetMarker("lamp" + i, DeepBellArt.Lamp(boss.Theme, phase2.Lit(i)), DeepBell.LampPos[i], !boss.Staggering);
                float sum = 0f;
                for (int i = 0; i < DeepBell.LampPos.Length; i++) sum += phase2.Glow(i) * (i + 1);
                if (!Mathf.Approximately(sum, lastSum) || darkDirty) { lastSum = sum; Repaint(phase2); darkDirty = false; }
                dark.transform.position = new Vector3(0f, 21f, 0f);
                if (bodySr != null)
                {
                    float light = phase2.LightAt(boss.Centre + Vector2.up * 0.7f);
                    var c = bodySr.color;
                    c.a = starkFlash ? 1f : Mathf.Clamp01(light * 1.4f);
                    bodySr.color = c;
                }
            }
            else
            {
                for (int i = 0; i < DeepBell.LampPos.Length; i++) boss.ShowMarker("lamp" + i, false);
                darkDirty = true;
            }
        }

        static void Line(SpriteRenderer sr, Vector2 a, Vector2 b)
        {
            var d = b - a;
            sr.transform.position = new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            sr.transform.localScale = new Vector3(0.18f, d.magnitude, 1f);
        }

        /// <summary>The dark over storey 1: nearly black everywhere except the glow round each lit lamp.</summary>
        void Repaint(DeepBell.LightsOut phase)
        {
            var ink = new Color32(0x12, 0x0F, 0x1A, 255);
            for (int y = 0; y < TexH; y++)
                for (int x = 0; x < TexW; x++)
                {
                    var p = new Vector2((x + 0.5f) * 0.5f - 16f, 14f + (y + 0.5f) * 0.5f + 0f);
                    float light = phase.LightAt(p);
                    var c = ink;
                    c.a = (byte)Mathf.RoundToInt(215f * (1f - Mathf.Clamp01(light)));
                    pixels[y * TexW + x] = c;
                }
            darkTex.SetPixels32(pixels);
            darkTex.Apply(false, false);
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        public void Dispose()
        {
            Kill(root);
            Kill(darkTex);
        }
    }
}
