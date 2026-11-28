using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 4 boss arena: the siege yard of the Whiteout. One storey, an ice floor with one grip patch, a crushable mound
    /// of low ledges at each wall, and a high gallery along row 8 with three two-column windows in it that the tank's reactor
    /// passes under.
    /// </summary>
    /// <remarks>
    /// Brief (boss arena):
    /// Storeys: 1. No hatch, so no phase opens one.
    /// Pipes: none (the Whiteout releases no balloons).
    /// What the boss breaks or adds: phase 1 crushes every tile in rows 0 to 6 under its hull (the two mounds and their
    ///   stairs); the gallery on row 8 and its ladder tile are never touched, so Wick can always climb the ladder at column
    ///   15 and stand on the gallery. Phase 2's freeze beam and its frost shells add ice blocks that melt after 10 s; phase 3's
    ///   treads turn the floor to ice (the grip patch goes too).
    /// Windows: the reactor sits 5.33 units behind the tank's middle and 5.6 up. Its rest positions line up with the windows:
    ///   phase 2 anchored at x = 7 (reactor at 12.33, window columns 27 and 28, x 11 to 13); phase 3 at the left end of its
    ///   run (reactor at -2.77, window columns 12 and 13, x -4 to -2) and at the right end (reactor at 2.77, window columns
    ///   18 and 19, x 2 to 4). Wick drops off the gallery edge into a window, or jumps across it, and fires down.
    /// Hitless route: phase 1, stand on the gallery (the hull passes 0.8 under it) and drop into a window as the reactor
    ///   crosses it; phase 2, lure the beam behind each coolant pod from the floor, then cross the gallery to the right-hand
    ///   window; phase 3, drop into the window beside the exhaust column, never over the exhaust.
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
                // The gallery: one long deck on row 8 with three two-column windows (columns 12-13, 18-19, 27-28).
                StageSketch.Box(grid, 0, 11, 8, 8, '#');
                StageSketch.Box(grid, 14, 17, 8, 8, '#');
                StageSketch.Box(grid, 20, 26, 8, 8, '#');
                StageSketch.Box(grid, 29, 31, 8, 8, '#');
                // The one ladder, up to the middle of the gallery.
                for (int y = 0; y <= 8; y++) grid[y][15] = y == 8 ? 'T' : 'H';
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

        // Ice from wall to wall, except a grip patch under Wick's start (columns 9 to 13).
        public override string Ground => "IIIIIIIII" + "NNNNN" + "IIIIIIIIIIIIIIIIII";

        protected override void Populate(StageBuilder b)
        {
            b.Wick(-4.5f);
        }
    }
}
