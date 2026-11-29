using System.Collections.Generic;
using UnityEngine;

namespace Bubblewright
{
    public enum TileKind { Empty, Solid, Breakable }

    public enum Surface { Normal, Ice, Sand }

    public struct Cell
    {
        public TileKind kind;
        public Surface surface;
        public bool ladder;
        public byte hp;
    }

    public struct Contact
    {
        public bool landed;
        public bool bumped;
        public int side;
    }

    /// <summary>
    /// The 32 x (14 * Storeys) arena tile grid (columns cover x from -16 to +16, rows cover y from 0 to Height)
    /// and plain-maths queries against it.
    /// </summary>
    public class StageMap
    {
        public const int Cols = 32;

        /// <summary>Most storeys a map can stack. Only boss arenas use more than <see cref="StageSpec.MaxOrdinaryStoreys"/>.</summary>
        public const int MaxStoreys = 5;

        /// <summary>Rows in one storey: one screen of arena.</summary>
        public const int StoreyRows = 14;
        const float HalfWidth = Cols * 0.5f;

        /// <summary>How many storeys this map stacks (1 to 5; ordinary stages stay at 1 to 3).</summary>
        public int Storeys { get; }

        /// <summary>Rows in this map: StoreyRows for each storey.</summary>
        public int Rows => StoreyRows * Storeys;

        /// <summary>Height of this map in units (y of its top edge).</summary>
        public float Height => Rows;


        /// <summary>A retracting spike strip. row is the tile it sits on, or -1 for the ground.</summary>
        public class SpikeStrip
        {
            public int col;
            public int row;
            public int width;
            public float phase;
            /// <summary>
            /// True for a strip a boss raised mid-fight: the Spikes view lines its cycle up so the tips poke up (the warning)
            /// right away, and clears this.
            /// </summary>
            public bool startWarn;
        }

        readonly Cell[,] cells;
        readonly Surface[] ground = new Surface[Cols];
        readonly List<(int c, int r, float distSq)> hits = new List<(int, int, float)>(16);

        /// <summary>Retracting spike strips. Empty outside Lava, and on Lava boss stages.</summary>
        public readonly List<SpikeStrip> spikes = new List<SpikeStrip>();

        public int Version { get; private set; }

        /// <summary>Open hatches. Only empty ladder cells on a storey cap are ever set.</summary>
        readonly bool[,] hatchOpen;

        public StageMap(int storeys = 1)
        {
            Storeys = Mathf.Clamp(storeys, 1, MaxStoreys);
            cells = new Cell[Cols, Rows];
            hatchOpen = new bool[Cols, Rows];
        }

        public static StageMap Flat(int storeys = 1) => new StageMap(storeys);

        /// <summary>The storey a height sits in, clamped to this map's storeys.</summary>
        public int StoreyOf(float y) => Mathf.Clamp(Mathf.FloorToInt(y / StoreyRows), 0, Storeys - 1);

        /// <summary>Y of the ceiling of the storey that contains fromY. The next storey starts here.</summary>
        public float StoreyCeiling(float fromY) => (StoreyOf(fromY) + 1) * (float)StoreyRows;

        /// <summary>Y of the floor of the storey that contains fromY.</summary>
        public float StoreyBase(float fromY) => StoreyOf(fromY) * (float)StoreyRows;

        /// <summary>True when y is inside the storey that contains fromY, the ceiling line itself belonging to the storey above.</summary>
        public bool InStorey(float y, float fromY)
        {
            float lo = StoreyBase(fromY);
            return y >= lo && y < lo + StoreyRows;
        }

        /// <summary>True when the tile row sits in the storey that contains fromY.</summary>
        public bool RowInStorey(int row, float fromY)
        {
            int lo = StoreyOf(fromY) * StoreyRows;
            return row >= lo && row < lo + StoreyRows;
        }

        public Cell Get(int c, int r)
        {
            if (c < 0 || c >= Cols || r < 0 || r >= Rows)
                return new Cell { kind = TileKind.Solid };
            return cells[c, r];
        }

        public void Set(int c, int r, Cell cell)
        {
            if (c < 0 || c >= Cols || r < 0 || r >= Rows) return;
            cells[c, r] = cell;
            Version++;
        }

        public Surface GetGround(int c) => c >= 0 && c < Cols ? ground[c] : Surface.Normal;

        public void SetGround(int c, Surface s)
        {
            if (c < 0 || c >= Cols) return;
            ground[c] = s;
            Version++;
        }

        /// <summary>
        /// Ground columns that are a gap (no floor). Bubbles and bullets still bounce at y = 0 above a gap;
        /// only Wick (and resting pickups) fall in. Change it through SetGap so the view repaints.
        /// </summary>
        public readonly bool[] gap = new bool[Cols];

        public bool IsGap(int c) => c >= 0 && c < Cols && gap[c];

        public void SetGap(int c, bool isGap)
        {
            if (c < 0 || c >= Cols) return;
            gap[c] = isGap;
            Version++;
        }

        public bool HasGaps
        {
            get
            {
                for (int c = 0; c < Cols; c++) if (gap[c]) return true;
                return false;
            }
        }

        /// <summary>The centre of the ground column nearest to x that is not a gap (x itself when it is not over one).</summary>
        public float NearestSolidGroundX(float x)
        {
            int col = Mathf.Clamp(Col(x), 0, Cols - 1);
            if (!gap[col]) return x;
            for (int d = 1; d < Cols; d++)
            {
                int a = col - d, b = col + d;
                bool aOk = a >= 0 && !gap[a], bOk = b < Cols && !gap[b];
                if (aOk && bOk) return Mathf.Abs(x - CenterX(a)) <= Mathf.Abs(x - CenterX(b)) ? CenterX(a) : CenterX(b);
                if (aOk) return CenterX(a);
                if (bOk) return CenterX(b);
            }
            return x;
        }

        public static int Col(float x) => Mathf.FloorToInt(x + HalfWidth);
        public static int Row(float y) => Mathf.FloorToInt(y);
        public static Rect CellRect(int c, int r) => new Rect(-HalfWidth + c, r, 1f, 1f);
        public static float CenterX(int c) => -HalfWidth + c + 0.5f;

        /// <summary>
        /// When true, a shut storey cap blocks Wick. Shots and bubbles leave this false: a hatch is not a tile to them.
        /// </summary>
        public bool IncludeHatches { get; set; }

        /// <summary>Storey caps block Wick except an open hatch. Off on a one-storey map, so a single screen plays as before.</summary>
        public bool HatchRules { get; set; }

        /// <summary>The top row of a storey that still has another storey above it.</summary>
        public bool IsStoreyCap(int r) => r >= 0 && r + 1 < Rows && (r + 1) % StoreyRows == 0;

        /// <summary>
        /// The whole cap row is solid for Wick, except an open hatch. An open hatch is an empty ladder cell on that row.
        /// A plain empty cell on the cap is an invisible ceiling, so he cannot jump the shaft beside the ladder.
        /// </summary>
        public bool CapBlocks(int c, int r)
        {
            if (!HatchRules || c < 0 || c >= Cols || !IsStoreyCap(r)) return false;
            return !hatchOpen[c, r];
        }

        public bool IsHatchOpen(int c, int r) =>
            c >= 0 && c < Cols && r >= 0 && r < Rows && hatchOpen[c, r];

        /// <summary>Opens or shuts one hatch. Only an empty ladder cell on a cap can open. Bumps Version when it changes.</summary>
        public void SetHatchOpen(int c, int r, bool open)
        {
            if (c < 0 || c >= Cols || !IsStoreyCap(r)) return;
            var cell = cells[c, r];
            if (cell.kind != TileKind.Empty || !cell.ladder) return;
            if (hatchOpen[c, r] == open) return;
            hatchOpen[c, r] = open;
            Version++;
        }

        /// <summary>An empty ladder cell on a cap that is currently shut. The view draws a plate here.</summary>
        public bool ShutHatch(int c, int r)
        {
            if (!HatchRules || c < 0 || c >= Cols || r < 0 || r >= Rows || !IsStoreyCap(r)) return false;
            var cell = cells[c, r];
            return cell.kind == TileKind.Empty && cell.ladder && !hatchOpen[c, r];
        }

        public bool IsSolid(int c, int r)
        {
            var k = Get(c, r).kind;
            if (k == TileKind.Solid || k == TileKind.Breakable) return true;
            return IncludeHatches && CapBlocks(c, r);
        }

        /// <summary>Damages a breakable cell once and returns true only when that hit destroys it.</summary>
        public bool Damage(int c, int r)
        {
            Cell cell = Get(c, r);
            if (cell.kind != TileKind.Breakable) return false;

            if (cell.hp > 1)
            {
                cell.hp--;
                Set(c, r, cell);
                return false;
            }

            Set(c, r, new Cell { kind = TileKind.Empty, ladder = false });
            return true;
        }

        public float FloorBelow(float x, float y)
        {
            int c = Col(x);
            if (c < 0 || c >= Cols) return 0f;
            for (int r = Mathf.Min(Rows - 1, Row(y)); r >= 0; r--)
                if (r + 1f <= y && IsSolid(c, r)) return r + 1f;
            // A gap has no floor: report a surface well below where Wick loses a heart, so he falls in.
            return gap[c] ? -Tuning.I.gapFallDepth - 1f : 0f;
        }

        public float CeilingAbove(float x, float y, out int hitRow)
        {
            int c = Col(x);
            if (c >= 0 && c < Cols)
            {
                for (int r = Mathf.Max(0, Row(y)); r < Rows; r++)
                {
                    if (r >= y && IsSolid(c, r))
                    {
                        hitRow = r;
                        return r;
                    }
                }
            }
            hitRow = Rows;
            return Rows;
        }

        /// <summary>
        /// The first solid tile at or above fromY, searched only in that storey, or the storey ceiling when the shaft is
        /// open. hitRow is that tile, or Rows when the stop is the storey edge, so a check of hitRow &lt; Rows leaves the
        /// edge alone. A breakable on the top row of the storey (13, 27, 41) still counts.
        /// </summary>
        public float ShotCeiling(float x, float fromY, out int hitRow)
        {
            int top = (StoreyOf(fromY) + 1) * StoreyRows;
            int c = Col(x);
            if (c >= 0 && c < Cols)
            {
                int last = Mathf.Min(top, Rows);
                for (int r = Mathf.Max(0, Row(fromY)); r < last; r++)
                {
                    if (r >= fromY && IsSolid(c, r))
                    {
                        hitRow = r;
                        return r;
                    }
                }
            }
            hitRow = Rows;
            return top;
        }

        /// <summary>
        /// The surface at or below fromY inside its storey: the top of a solid tile, the storey base, or (on the ground
        /// storey) the gap depth FloorBelow reports when the column has no floor.
        /// </summary>
        public float ShotFloor(float x, float fromY)
        {
            int storey = StoreyOf(fromY);
            int bottom = storey * StoreyRows;
            int c = Col(x);
            if (c < 0 || c >= Cols) return bottom;
            int start = Mathf.Min(Rows - 1, Mathf.Min(bottom + StoreyRows - 1, Mathf.Max(bottom, Row(fromY))));
            for (int r = start; r >= bottom; r--)
                if (r + 1f <= fromY && IsSolid(c, r)) return r + 1f;
            if (storey == 0) return gap[c] ? -Tuning.I.gapFallDepth - 1f : 0f;
            return bottom;
        }

        public bool OverlapsSolid(Rect r)
        {
            if (r.xMin < -HalfWidth || r.xMax > HalfWidth || r.yMin < 0f || r.yMax > Rows)
                return true;

            int cMin = Mathf.Max(0, Col(r.xMin));
            int cMax = Mathf.Min(Cols - 1, Col(r.xMax));
            int rMin = Mathf.Max(0, Row(r.yMin));
            int rMax = Mathf.Min(Rows - 1, Row(r.yMax));
            for (int c = cMin; c <= cMax; c++)
                for (int row = rMin; row <= rMax; row++)
                    if (IsSolid(c, row) && r.Overlaps(CellRect(c, row)))
                        return true;
            return false;
        }

        public Surface SurfaceUnder(float x, float y)
        {
            int c = Col(x);
            if (Mathf.Abs(y) <= 0.01f) return GetGround(c);
            return Get(c, Row(y - 0.01f)).surface;
        }

        /// <summary>Walls, ceiling and the floor at y = 0. Tiles are left alone.</summary>
        public Contact ResolveBounds(ref Vector2 position, float radius)
        {
            var contact = default(Contact);
            ClampToArena(ref position, radius, ref contact);
            return contact;
        }

        public Contact ResolveCircle(ref Vector2 position, float radius)
        {
            var contact = ResolveBounds(ref position, radius);

            float rSq = radius * radius;
            for (int pass = 0; pass < 3; pass++)
            {
                ResolveNarrowHorizontalGap(ref position, radius, ref contact);
                hits.Clear();
                int cMin = Mathf.Max(0, Col(position.x - radius));
                int cMax = Mathf.Min(Cols - 1, Col(position.x + radius));
                int rMin = Mathf.Max(0, Row(position.y - radius));
                int rMax = Mathf.Min(Rows - 1, Row(position.y + radius));

                for (int c = cMin; c <= cMax; c++)
                {
                    for (int r = rMin; r <= rMax; r++)
                    {
                        if (!IsSolid(c, r)) continue;
                        Rect rect = CellRect(c, r);
                        float cx = Mathf.Clamp(position.x, rect.xMin, rect.xMax);
                        float cy = Mathf.Clamp(position.y, rect.yMin, rect.yMax);
                        float dx = position.x - cx, dy = position.y - cy;
                        float dSq = dx * dx + dy * dy;
                        if (dSq < rSq) hits.Add((c, r, dSq));
                    }
                }

                if (hits.Count == 0) break;
                hits.Sort((a, b) => a.distSq.CompareTo(b.distSq));

                bool moved = false;
                for (int i = 0; i < hits.Count; i++)
                {
                    var (c, r, _) = hits[i];
                    Rect rect = CellRect(c, r);
                    if (position.x >= rect.xMin && position.x <= rect.xMax &&
                        position.y >= rect.yMin && position.y <= rect.yMax)
                    {
                        PushCentreOutOfTile(c, r, rect, radius, ref position, ref contact);
                        moved = true;
                    }
                    else
                    {
                        float cx = Mathf.Clamp(position.x, rect.xMin, rect.xMax);
                        float cy = Mathf.Clamp(position.y, rect.yMin, rect.yMax);
                        float dx = position.x - cx, dy = position.y - cy;
                        float dSq = dx * dx + dy * dy;
                        if (dSq < rSq)
                        {
                            float dist = Mathf.Sqrt(dSq);
                            var dir = new Vector2(dx / dist, dy / dist);
                            position = new Vector2(cx + dir.x * radius, cy + dir.y * radius);
                            RecordPush(ref contact, dir);
                            moved = true;
                        }
                    }
                }

                ClampToArena(ref position, radius, ref contact);
                if (!moved) break;
            }

            return contact;
        }

        /// <summary>
        /// A circle cannot pass through an opening narrower than its diameter. Treat a bounded run of empty
        /// platform cells as continuous footing (or ceiling) for that circle instead of letting corner pushes
        /// alternate from side to side and wedge it in the opening.
        /// </summary>
        void ResolveNarrowHorizontalGap(ref Vector2 position, float radius, ref Contact contact)
        {
            int centreCol = Col(position.x);
            if (centreCol < 0 || centreCol >= Cols) return;

            int rMin = Mathf.Max(0, Row(position.y - radius));
            int rMax = Mathf.Min(Rows - 1, Row(position.y + radius));
            for (int r = rMin; r <= rMax; r++)
            {
                if (IsSolid(centreCol, r)) continue;

                int left = centreCol - 1;
                while (left >= 0 && !IsSolid(left, r)) left--;
                int right = centreCol + 1;
                while (right < Cols && !IsSolid(right, r)) right++;
                if (left < 0 || right >= Cols) continue;

                float gapLeft = CellRect(left, r).xMax;
                float gapRight = CellRect(right, r).xMin;
                if (gapRight - gapLeft + 0.0001f >= radius * 2f ||
                    position.x < gapLeft || position.x > gapRight)
                    continue;

                float bottom = r;
                float top = r + 1f;
                if (position.y >= r + 0.5f && position.y - radius < top)
                {
                    position.y = top + radius;
                    contact.landed = true;
                }
                else if (position.y < r + 0.5f && position.y + radius > bottom)
                {
                    position.y = bottom - radius;
                    contact.bumped = true;
                }
            }
        }

        void PushCentreOutOfTile(int c, int r, Rect rect, float radius, ref Vector2 position, ref Contact contact)
        {
            float rawLeft = position.x - rect.xMin;
            float rawRight = rect.xMax - position.x;
            float rawBottom = position.y - rect.yMin;
            float rawTop = rect.yMax - position.y;

            float dLeft = IsSolid(c - 1, r) ? float.PositiveInfinity : rawLeft;
            float dRight = IsSolid(c + 1, r) ? float.PositiveInfinity : rawRight;
            float dBottom = IsSolid(c, r - 1) ? float.PositiveInfinity : rawBottom;
            float dTop = IsSolid(c, r + 1) ? float.PositiveInfinity : rawTop;

            if (float.IsPositiveInfinity(dLeft) && float.IsPositiveInfinity(dRight) &&
                float.IsPositiveInfinity(dBottom) && float.IsPositiveInfinity(dTop))
            {
                dLeft = rawLeft;
                dRight = rawRight;
                dBottom = rawBottom;
                dTop = rawTop;
            }

            float minX = Mathf.Min(dLeft, dRight);
            float minY = Mathf.Min(dBottom, dTop);
            if (minY <= minX)
            {
                if (dTop <= dBottom)
                {
                    position.y = rect.yMax + radius;
                    RecordPush(ref contact, Vector2.up);
                }
                else
                {
                    position.y = rect.yMin - radius;
                    RecordPush(ref contact, Vector2.down);
                }
            }
            else
            {
                if (dRight <= dLeft)
                {
                    position.x = rect.xMax + radius;
                    RecordPush(ref contact, Vector2.right);
                }
                else
                {
                    position.x = rect.xMin - radius;
                    RecordPush(ref contact, Vector2.left);
                }
            }
        }

        void ClampToArena(ref Vector2 position, float radius, ref Contact contact)
        {
            if (position.x < -HalfWidth + radius)
            {
                position.x = -HalfWidth + radius;
                contact.side = 1;
            }
            else if (position.x > HalfWidth - radius)
            {
                position.x = HalfWidth - radius;
                contact.side = -1;
            }

            if (position.y < radius)
            {
                position.y = radius;
                contact.landed = true;
            }
            else if (position.y > Rows - radius)
            {
                position.y = Rows - radius;
                contact.bumped = true;
            }
        }

        static void RecordPush(ref Contact contact, Vector2 dir)
        {
            if (Mathf.Abs(dir.y) >= Mathf.Abs(dir.x))
            {
                if (dir.y > 0f) contact.landed = true;
                else if (dir.y < 0f) contact.bumped = true;
            }
            else
            {
                contact.side = dir.x > 0f ? 1 : -1;
            }
        }
    }
}
