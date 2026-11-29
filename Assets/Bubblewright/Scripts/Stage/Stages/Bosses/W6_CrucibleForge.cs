using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 6 boss arena: the Crucible Forge's five storeys of basalt, one phase per storey, a ladder and hatch up out
    /// of each, and a spike strip's worth of ground to lose.
    /// </summary>
    /// <remarks>
    /// Brief (boss arena):
    /// Storeys: 5. Phase 1 (Hammers) opens the hatch out of storey 1 (ladder, column 10), phase 2 (Pour) out of storey 2
    ///   (column 29), phase 3 (Bellows) out of storey 3 (column 3), phase 4 (Quench) out of storey 4 (column 29). Phase 5
    ///   (Heart) is the last: no hatch.
    /// Lava: rises from under the ground at forgeLavaSpeed and stops at the bottom of storey 5 (y 56), so each storey is
    ///   Wick's for about a minute at the pace of the fight; the pace of a phase is the pace of the lava.
    /// Pipes: top middle in storey 2 (phase 2 drops a Gloop each pass), top left and top right in storey 4 (phase 4).
    /// What the boss breaks or adds: phase 1 breaks the three tiles of a platform under each slam (the platform rows in
    ///   storey 1 never include its cap row) and raises a spike strip on the surface below, or on the floor. The ground
    ///   and the floor rows are never broken there, so Wick can always stand; a slam on the ladder column at the ground
    ///   leaves the ladder (a ladder in a broken tile stays). Phase 4's end burns away the storey 5 floor row except
    ///   columns 26 to 31 (the ladder's island), so the last platforms are the only ground, with the lava under them.
    /// Phase 1 (storey 1): left and right platforms (surface 4) with a middle one (surface 7); elbows at x = +-13.6, y 8.4,
    ///   shot from the floor beside each wall (the column up to each elbow is clear). Hitless route: stand where the
    ///   shadow shows only after its tell ends, lure the slam to a platform edge, run under the glowing elbow.
    /// Phase 2 (storey 2): two low platforms, valves at x = -14.5, -9.5 and 14.5 (y 21.8), the crucible core at (0, 22.5)
    ///   with the column under it clear, the cooling vat at x 7.5 to 12.5 on the floor. Valves sit outside every pour lane.
    /// Phase 3 (storey 3): vents at x = -9, 0, 9 under the three bellows (y 35.2); two platforms between them.
    /// Phase 4 (storey 4): left, middle and right platforms; the core lands on their edges, hanging over open floor, so
    ///   it can be shot from the floor below each overhang.
    /// Phase 5 (storey 5): arrival island (floor columns 26 to 31), a platform 3 up, and the middle platform 3 more under
    ///   the core; each step is a double jump.
    /// </remarks>
    [Preserve]
    public sealed class W6_CrucibleForge : StageSpec
    {
        public override string Id => CrucibleForge.ArenaName;
        public override string Name => "The Crucible Forge";
        public override int World => 6;
        public override int Difficulty => 4;
        public override int Storeys => 5;
        public override bool IsBossArena => true;
        public override bool CanMirror => false;
        public override string Concept => "Five storeys of basalt over rising lava, one boss phase to a storey, for the furnace that heats the run.";

        public override string[] Rows
        {
            get
            {
                var grid = StageSketch.Open(5);
                // A floor across the top of each storey but the last (the last is burned away in phase 4's end).
                for (int s = 1; s <= 4; s++) StageSketch.Box(grid, 0, 31, s * 14, s * 14, '#');

                // Storey 1: two low platforms and a high one in the middle.
                StageSketch.Box(grid, 3, 7, 3, 3, '#');
                StageSketch.Box(grid, 24, 28, 3, 3, '#');
                StageSketch.Box(grid, 12, 19, 6, 6, '#');

                // Storey 2: two low platforms.
                StageSketch.Box(grid, 4, 6, 18, 18, '#');
                StageSketch.Box(grid, 25, 27, 18, 18, '#');

                // Storey 3: two platforms between the vents.
                StageSketch.Box(grid, 10, 12, 32, 32, '#');
                StageSketch.Box(grid, 19, 21, 32, 32, '#');

                // Storey 4: the platforms the core lands on the edges of.
                StageSketch.Box(grid, 5, 9, 47, 47, '#');
                StageSketch.Box(grid, 22, 26, 47, 47, '#');
                StageSketch.Box(grid, 12, 19, 51, 51, '#');

                // Storey 5: a step up from the arrival island, and the platform under the core.
                StageSketch.Box(grid, 20, 23, 59, 59, '#');
                StageSketch.Box(grid, 4, 8, 59, 59, '#');
                StageSketch.Box(grid, 13, 18, 62, 62, '#');

                // One ladder up out of each storey: ladder cells (H) with a ladder tile (T) on the next storey's floor row.
                for (int y = 0; y <= 14; y++) grid[y][10] = y == 14 ? 'T' : 'H';
                for (int y = 15; y <= 28; y++) grid[y][29] = y == 28 ? 'T' : 'H';
                for (int y = 29; y <= 42; y++) grid[y][3] = y == 42 ? 'T' : 'H';
                for (int y = 43; y <= 56; y++) grid[y][29] = y == 56 ? 'T' : 'H';
                return StageSketch.Lines(grid);
            }
        }

        public override string Ground => SolidGround;

        protected override void Populate(StageBuilder b)
        {
            b.Wick(-7f);
        }
    }
}
