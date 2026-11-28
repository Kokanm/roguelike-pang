using UnityEngine;

namespace Bubblewright
{
    /// <summary>Paints the stage tile grid into one transparent, pixel-perfect arena sprite.</summary>
    public class StageView : MonoBehaviour
    {
        const int TilePixels = 15;
        const int Width = StageMap.Cols * TilePixels;
        const int Height = StageMap.StoreyRows * TilePixels; // one storey; a taller map rebuilds the buffer

        Color32[] pixels = new Color32[Width * Height];
        const int CapRows = 3;
        /// <summary>The ground sprite reaches this far below the floor line: deep enough for a gap's dark opening.</summary>
        const int GroundRows = 12;
        const int GroundCapY = GroundRows - CapRows;

        readonly Color32[] groundPixels = new Color32[Width * GroundRows];
        PixelCanvas pixelCanvas;
        SpriteRenderer spriteRenderer;
        Texture2D texture, groundTexture;
        Sprite sprite, groundSprite;
        StageMap paintedMap;
        int paintedVersion = -1;
        int paintedBlink = -1;
        const float BlinkRate = 8f; // blink steps per second for a crumbling tile
        Theme paintedTheme, theme;

        public static StageView Create(Transform parent)
        {
            var go = new GameObject("Stage Map");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-StageMap.Cols * 0.5f, 0f, 0f);

            var view = go.AddComponent<StageView>();
            view.pixelCanvas = new PixelCanvas(Width, Height, view.pixels);
            view.texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                name = "Stage Map",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            view.sprite = Sprite.Create(view.texture, new Rect(0f, 0f, Width, Height), Vector2.zero,
                TilePixels, 0, SpriteMeshType.FullRect);
            view.sprite.name = "Stage Map";
            view.spriteRenderer = go.AddComponent<SpriteRenderer>();
            view.spriteRenderer.sprite = view.sprite;
            Sorting.Apply(view.spriteRenderer, Layer.Stage);
            Game.ApplySpriteMaterial(view.spriteRenderer);

            // The floor at y = 0 is not a tile: a 3 px strip just below the floor line shows ice or sand there,
            // and a gap in the ground shows as a 12 px dark opening.
            var groundGo = new GameObject("Ground Surface");
            groundGo.transform.SetParent(go.transform, false);
            groundGo.transform.localPosition = new Vector3(0f, -GroundRows * Tuning.I.Pixel, 0f);
            view.groundTexture = new Texture2D(Width, GroundRows, TextureFormat.RGBA32, false)
            {
                name = "Ground Surface",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            view.groundSprite = Sprite.Create(view.groundTexture, new Rect(0f, 0f, Width, GroundRows), Vector2.zero,
                TilePixels, 0, SpriteMeshType.FullRect);
            view.groundSprite.name = "Ground Surface";
            var groundRenderer = groundGo.AddComponent<SpriteRenderer>();
            groundRenderer.sprite = view.groundSprite;
            Sorting.Apply(groundRenderer, Layer.Stage);
            Game.ApplySpriteMaterial(groundRenderer);
            return view;
        }

        public void Tick()
        {
            StageMap map = Game.Map;
            if (map == null) return;
            theme = Game.CurrentTheme;
            // A tile in its last blinking seconds (a crumbling chimney top, a melting block) is drawn on odd steps only.
            var events = Game.Arena;
            int blink = events != null && events.CrumblingCount > 0 ? (Mathf.FloorToInt(Time.unscaledTime * BlinkRate) & 1) : -1;
            if (map == paintedMap && map.Version == paintedVersion && theme == paintedTheme && blink == paintedBlink) return;
            paintedBlink = blink;

            EnsureArena(map.Rows);
            System.Array.Clear(pixels, 0, pixels.Length);
            System.Array.Clear(groundPixels, 0, groundPixels.Length);
            for (int r = 0; r < map.Rows; r++)
            {
                for (int c = 0; c < StageMap.Cols; c++)
                {
                    Cell cell = map.Get(c, r);
                    bool hiddenByBlink = blink == 1 && events.IsCrumbling(c, r);
                    if (cell.kind != TileKind.Empty && !hiddenByBlink) PaintTile(map, c, r, cell);
                    if (map.ShutHatch(c, r)) PaintHatch(c, r);
                    else if (cell.ladder) PaintLadder(c, r);
                }
            }

            for (int c = 0; c < StageMap.Cols; c++)
                if (!map.IsGap(c) && map.GetGround(c) != Surface.Normal) PaintGroundCap(c, map.GetGround(c));
            PaintGaps(map);

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            groundTexture.SetPixels32(groundPixels);
            groundTexture.Apply(false, false);
            paintedMap = map;
            paintedVersion = map.Version;
            paintedTheme = theme;
        }

        void PaintTile(StageMap map, int c, int r, Cell cell)
        {
            int x0 = c * TilePixels, y0 = r * TilePixels;
            bool breakable = cell.kind == TileKind.Breakable;
            Rect(x0, y0, TilePixels, TilePixels, breakable ? theme.breakFill : theme.tileFill);

            if (cell.kind == TileKind.Breakable)
            {
                for (int y = 5; y < 11; y += 5) Rect(x0, y0 + y, TilePixels, 1, theme.tileShade);
                for (int course = 0; course < 3; course++)
                {
                    int y = y0 + course * 5;
                    int joint = course % 2 == 0 ? 5 : 10;
                    for (int x = joint; x < TilePixels; x += 10)
                        Rect(x0 + x, y, 1, Mathf.Min(5, TilePixels - course * 5), theme.tileShade);
                }
            }

            Rect(x0, y0 + 12, TilePixels, 3,
                breakable ? Palette.Mix(theme.breakFill, theme.tileCap, 0.5f) : theme.tileCap);
            Rect(x0, y0 + 11, TilePixels, 1, theme.tileShade);

            Surface surface = cell.surface;
            if (surface != Surface.Normal) PaintCap(pixels, Width, x0, y0 + 12, surface);

            if (!map.IsSolid(c - 1, r)) Rect(x0, y0, 1, TilePixels, theme.tileLine);
            if (!map.IsSolid(c + 1, r)) Rect(x0 + 14, y0, 1, TilePixels, theme.tileLine);
            if (!map.IsSolid(c, r - 1)) Rect(x0, y0, TilePixels, 1, theme.tileLine);
            if (!map.IsSolid(c, r + 1))
            {
                Rect(x0, y0 + 14, TilePixels, 1, theme.tileLine);
                // Sand has a wavy top: every other column sits 1 px lower.
                if (surface == Surface.Sand)
                {
                    for (int x = 1; x < TilePixels - 1; x += 2)
                    {
                        pixels[(y0 + 14) * Width + x0 + x] = Palette.Clear;
                        pixels[(y0 + 13) * Width + x0 + x] = theme.tileLine;
                    }
                }
            }

            // Side edges: a 1 px lit rim in tileCap just inside the dark outline on every open side (left, right, underside),
            // so a platform reads as a slab against any background (the tile fill alone is close to the sky in several worlds).
            // Skipped on the cap rows so the top surface keeps its own look.
            if (!breakable)
            {
                if (!map.IsSolid(c - 1, r)) Rect(x0 + 1, y0 + 1, 1, 11, theme.tileCap);
                if (!map.IsSolid(c + 1, r)) Rect(x0 + 13, y0 + 1, 1, 11, theme.tileCap);
                if (!map.IsSolid(c, r + 1)) Rect(x0 + 1, y0 + 1, TilePixels - 2, 1, theme.tileCap);
            }

            theme.paintTileDetail?.Invoke(pixelCanvas, x0, y0, cell, !map.IsSolid(c, r - 1));

            if (cell.kind == TileKind.Breakable && cell.hp == 1)
            {
                int[] crackX = { 7, 7, 6, 6, 7, 7, 8, 7, 7, 6, 6, 7, 8, 8, 7 };
                for (int y = 0; y < TilePixels; y++)
                    Rect(x0 + crackX[y], y0 + y, 1, 1, Palette.Ink);
            }
        }

        /// <summary>The 3 px cap of a ground column, drawn just below the floor line (same art as a tile cap).</summary>
        void PaintGroundCap(int c, Surface surface)
        {
            PaintCap(groundPixels, Width, c * TilePixels, GroundCapY, surface, false);
            if (surface != Surface.Sand) return;
            for (int x = 1; x < TilePixels; x += 2)
                groundPixels[(GroundCapY + 2) * Width + c * TilePixels + x] = Palette.Clear;
        }

        /// <summary>
        /// A gap: a dark opening (the theme's skyTop) from the floor line down 12 px, a 1 px rim in the theme's near colour
        /// on both sides, and at the floor line a broken 1 px line of the accent at 50% (bubbles still bounce there).
        /// </summary>
        void PaintGaps(StageMap map)
        {
            Color32 dark = theme.skyTop;
            Color32 rim = theme.near;
            Color32 line = Palette.Mix(theme.accent, theme.skyTop, 0.5f);
            int top = GroundRows - 1;
            int c = 0;
            while (c < StageMap.Cols)
            {
                if (!map.IsGap(c)) { c++; continue; }
                int start = c;
                while (c < StageMap.Cols && map.IsGap(c)) c++;
                int x0 = start * TilePixels, x1 = c * TilePixels - 1;
                for (int y = 0; y < GroundRows; y++)
                    for (int x = x0; x <= x1; x++)
                        groundPixels[y * Width + x] = dark;
                for (int y = 0; y < GroundRows; y++)
                {
                    groundPixels[y * Width + x0] = rim;
                    groundPixels[y * Width + x1] = rim;
                }
                for (int x = x0 + 2; x <= x1 - 2; x++)
                    if ((x - x0 - 2) % 4 < 2) groundPixels[top * Width + x] = line;
            }
        }

        /// <summary>
        /// Paints a 15 x 3 cap into a pixel buffer, with its bottom row at capY. Ice: pale cap, 2 px glints at x = 3 and 10,
        /// and a darker row under it on a tile. Sand: tan cap with four darker grains.
        /// </summary>
        static void PaintCap(Color32[] buffer, int bufferWidth, int x0, int capY, Surface surface, bool shadeBelow = true)
        {
            Color32 cap = surface == Surface.Ice ? Palette.Ice : Palette.Sand;
            for (int y = 0; y < CapRows; y++)
                for (int x = 0; x < TilePixels; x++)
                    buffer[(capY + y) * bufferWidth + x0 + x] = cap;

            if (surface == Surface.Ice)
            {
                // The row under the cap is only part of a tile; the ground strip has no row below it.
                if (shadeBelow && capY > 0)
                    for (int x = 0; x < TilePixels; x++)
                        buffer[(capY - 1) * bufferWidth + x0 + x] = Palette.IceShade;
                for (int g = 0; g < 2; g++)
                {
                    int gx = g == 0 ? 3 : 10;
                    buffer[(capY + 1) * bufferWidth + x0 + gx] = Palette.IceGlint;
                    buffer[(capY + 1) * bufferWidth + x0 + gx + 1] = Palette.IceGlint;
                }
            }
            else
            {
                buffer[(capY + 0) * bufferWidth + x0 + 2] = Palette.SandGrain;
                buffer[(capY + 1) * bufferWidth + x0 + 6] = Palette.SandGrain;
                buffer[(capY + 0) * bufferWidth + x0 + 9] = Palette.SandGrain;
                buffer[(capY + 1) * bufferWidth + x0 + 12] = Palette.SandGrain;
            }
        }

        void PaintLadder(int c, int r)
        {
            int x0 = c * TilePixels, y0 = r * TilePixels;
            Rect(x0 + 3, y0, 1, TilePixels, Palette.Steel);
            Rect(x0 + 11, y0, 1, TilePixels, Palette.Steel);
            for (int y = 0; y < TilePixels; y += 4)
                Rect(x0 + 3, y0 + y, 9, 1, Palette.SteelLight);
        }

        /// <summary>A shut hatch: a steel plate over the ladder, in the same tile size as the rest of the stage.</summary>
        void PaintHatch(int c, int r)
        {
            int x0 = c * TilePixels, y0 = r * TilePixels;
            Rect(x0, y0, TilePixels, TilePixels, Palette.SteelDark);
            Rect(x0 + 1, y0 + 1, TilePixels - 2, TilePixels - 2, Palette.Steel);
            Rect(x0, y0 + 12, TilePixels, 3, Palette.SteelLight);
            Rect(x0, y0 + 11, TilePixels, 1, Palette.SteelDark);
            Rect(x0 + 2, y0 + 2, 2, 2, Palette.SteelDark);
            Rect(x0 + 11, y0 + 2, 2, 2, Palette.SteelDark);
            Rect(x0 + 2, y0 + 9, 2, 2, Palette.SteelDark);
            Rect(x0 + 11, y0 + 9, 2, 2, Palette.SteelDark);
            Rect(x0, y0, TilePixels, 1, Palette.Ink);
            Rect(x0, y0 + 14, TilePixels, 1, Palette.Ink);
            Rect(x0, y0, 1, TilePixels, Palette.Ink);
            Rect(x0 + 14, y0, 1, TilePixels, Palette.Ink);
        }

        /// <summary>A second storey needs 420 rows of pixels. Switching back to one storey builds the 210-row texture again.</summary>
        void EnsureArena(int rows)
        {
            int height = rows * TilePixels;
            if (pixels != null && pixels.Length == Width * height && texture != null && texture.height == height)
                return;
            pixels = new Color32[Width * height];
            pixelCanvas = new PixelCanvas(Width, height, pixels);
            spriteRenderer.sprite = null;
            if (sprite != null) DestroyAsset(sprite);
            if (texture != null) DestroyAsset(texture);
            texture = new Texture2D(Width, height, TextureFormat.RGBA32, false)
            {
                name = "Stage Map",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            sprite = Sprite.Create(texture, new Rect(0f, 0f, Width, height), Vector2.zero, TilePixels, 0, SpriteMeshType.FullRect);
            sprite.name = "Stage Map";
            spriteRenderer.sprite = sprite;
            paintedVersion = -1;
        }

        static void DestroyAsset(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        void Rect(int x, int y, int width, int height, Color32 color)
        {
            for (int py = y; py < y + height; py++)
                for (int px = x; px < x + width; px++)
                    pixels[py * Width + px] = color;
        }

        void OnDestroy()
        {
            if (sprite != null) DestroyAsset(sprite);
            if (texture != null) DestroyAsset(texture);
            if (groundSprite != null) DestroyAsset(groundSprite);
            if (groundTexture != null) DestroyAsset(groundTexture);
        }
    }
}
