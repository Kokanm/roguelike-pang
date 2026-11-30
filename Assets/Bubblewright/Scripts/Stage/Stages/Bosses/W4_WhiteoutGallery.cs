using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 4 boss arena: the siege yard of the Whiteout. One storey, an ice floor, a crushable mound of low ledges at each
    /// wall, and a high gallery along row 8 with four two-column windows in it that the tank's reactor passes under. Wick
    /// starts up on the gallery, out of the tank's way.
    /// </summary>
    /// <remarks>
    /// Brief (boss arena):
    /// Storeys: 1. No hatch, so no phase opens one.
    /// Pipes: none (the Whiteout releases no balloons).
    /// What the boss breaks or adds: phase 1 crushes every tile in rows 0 to 6 under its hull (the two mounds and their
    ///   stairs); the gallery on row 8 and its ladder tile are never touched, so Wick can always climb the ladder at column
    ///   14 and stand on the gallery. Frost shells and the phase 2 freeze beam add ice blocks that melt after 10 s; phase 3's
    ///   treads keep the floor icy.
    /// Windows: columns 2-3, 12-13, 18-19 and 28-29. The reactor sits 5.2 units behind the tank's middle and 5.5 up. Its rest
    ///   positions line up with the middle two windows: each phase 1 crossing halts with the reactor at x -3 or 3; phase 2
    ///   backs into the right wall (reactor at 2.9, beside the ladder top); phase 3 vents at both ends (reactor at -2.9 and
    ///   2.9). The tank, anchored, ends at x 0.2, so the ladder at column 14 (x -2 to -1) is always clear.
    /// Hitless route: start on the gallery; phase 1, dodge the frost shells (they come up to the gallery) and drop into a
    ///   window when it halts under one; phase 2, lure the beam onto each coolant pod from the floor behind it, then climb
    ///   the ladder and drop into the window right of its top; phase 3, drop into the window beside the exhaust column, never
    ///   over the exhaust.
    /// </remarks>
    [Preserve]
    public sealed class W4_WhiteoutGallery : StageSpec
    {
        public override string Id => Whiteout.ArenaName;
        public override string Name => "Whiteout Gallery";
        public override int World => 4;
        public override int Difficulty => 4;
        public override bool IsBossArena => true;
        public override bool CanMirror => false;
        public override string Concept => "An ice yard with crushable mounds at the walls and a high gallery with shoot-down windows, for the frost siege tank.";

        public override string[] Rows
        {
            get
            {
                var grid = StageSketch.Open();
                // The gallery: one long deck on row 8 with four two-column windows (columns 2-3, 12-13, 18-19, 28-29).
                StageSketch.Box(grid, 0, 1, 8, 8, '#');
                StageSketch.Box(grid, 4, 11, 8, 8, '#');
                StageSketch.Box(grid, 14, 17, 8, 8, '#');
                StageSketch.Box(grid, 20, 27, 8, 8, '#');
                StageSketch.Box(grid, 30, 31, 8, 8, '#');
                // The one ladder, up to the middle of the gallery, left of where the anchored tank stops.
                for (int y = 0; y <= 8; y++) grid[y][14] = y == 8 ? 'T' : 'H';
                // The low ledges: a stair and a mound at each wall, three tall at most, for the tank to crush.
                StageSketch.Box(grid, 0, 5, 0, 2, '#');
                StageSketch.Box(grid, 6, 6, 0, 1, '#');
                StageSketch.Box(grid, 7, 7, 0, 0, '#');
                StageSketch.Box(grid, 26, 31, 0, 2, '#');
                StageSketch.Box(grid, 25, 25, 0, 1, '#');
                StageSketch.Box(grid, 24, 24, 0, 0, '#');
                return StageSketch.Lines(grid);
            }
        }

        // Ice from wall to wall.
        public override string Ground => new string('I', StageMap.Cols);

        protected override void Populate(StageBuilder b)
        {
            b.Wick(-7.5f, 9f); // up on the gallery: the tank rolls in under him
        }
    }
}
