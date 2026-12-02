using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 5 boss arena: the Deep Bell's crypt. Three storeys of bone brick, one phase each: a pit-side ledge on each side
    /// of the bell's lift, a dark hall with two ledges and four wall lamps, and a belfry with a platform at each end of the
    /// swing.
    /// </summary>
    /// <remarks>
    /// Brief (boss arena):
    /// Storeys: 3. Phase 1 opens the hatch up out of storey 0 (ladder at column 3, left); phase 2 opens the one out of
    ///   storey 1 (ladder at column 28, right). Phase 3 is the last.
    /// Pipes: none (the Deep Bell releases no balloons).
    /// What the boss breaks or adds: phase 3 smashes every platform tile the swinging bell touches (rows above the floor
    ///   only), at both ends of its arc: the inner tiles go, the outer stub and the ladder beside it never do. The floor of
    ///   every storey and every ladder stay, so Wick can always stand and climb.
    /// Storey 0: ledges (top 10) on each side with their inner edge 5 from the middle, ladders at columns 3 (hatch ladder,
    ///   through the left ledge) and 20 (up to the right ledge). The bell is in the middle between them.
    /// Storey 1: two ledges (top 24) over the floor, the wall columns clear so the four wall lamps (18.5 and 23.5 high on
    ///   each wall) can be shot straight up from the floor beside them. Ladders at 12 and 19 up to the ledges.
    /// Storey 2: floor, a platform (top 36) at each end of the swing with a ladder beside it. The middle is open floor so
    ///   Wick can stand under the bottom of the swing.
    /// Hitless route: phase 1, hop from a ledge edge over the mouth and fire down on the way, stay out of the ring's gap's
    ///   way; phase 2, shoot a lamp, stand by it and drop on the bell as it comes into the light; phase 3, stand on the
    ///   floor under the bottom of the swing, shoot up as it passes, and keep off the platforms' inner tiles.
    /// </remarks>
    [Preserve]
    public sealed class W5_DeepBellCrypt : StageSpec
    {
        public override string Id => DeepBell.ArenaName;
        public override string Name => "The Deep Bell's Crypt";
        public override int World => 5;
        public override int Difficulty => 4;
        public override int Storeys => 3;
        public override bool IsBossArena => true;
        public override bool CanMirror => false;
        public override string Concept => "Three crypt storeys for the bell on a lift: ledges around its pit, a dark hall of wall lamps, and a belfry.";

        public override string[] Rows
        {
            get
            {
                var g = StageSketch.Open(3);
                // Storeys 1 and 2 stand on a floor row 14 and 28.
                StageSketch.Box(g, 0, 31, 14, 14, '#');
                StageSketch.Box(g, 0, 31, 28, 28, '#');
                // Hatch ladders: through each storey, solid at the top (the next floor).
                for (int y = 0; y < 14; y++) g[y][3] = 'H';
                g[14][3] = 'T';
                for (int y = 15; y < 28; y++) g[y][28] = 'H';
                g[28][28] = 'T';

                // Storey 0: a ledge each side, top 10 (row 9). The hatch ladder at column 3 passes through the left one;
                // a ladder at column 20 climbs to the right one.
                StageSketch.Box(g, 0, 10, 9, 9, '#');
                StageSketch.Box(g, 21, 31, 9, 9, '#');
                g[9][3] = 'H';
                for (int y = 0; y < 9; y++) g[y][20] = 'H';
                g[9][20] = 'T';

                // Storey 1: ledges (row 23), ladders at 12 and 19.
                StageSketch.Box(g, 3, 11, 23, 23, '#');
                StageSketch.Box(g, 20, 27, 23, 23, '#');
                for (int y = 15; y <= 22; y++) { g[y][12] = 'H'; g[y][19] = 'H'; }
                g[23][12] = 'T';
                g[23][19] = 'T';

                // Storey 2: a platform (row 35) at each end of the swing with a ladder beside it.
                StageSketch.Box(g, 3, 8, 35, 35, '#');
                StageSketch.Box(g, 23, 28, 35, 35, '#');
                for (int y = 29; y <= 34; y++) { g[y][2] = 'H'; g[y][29] = 'H'; }
                g[35][2] = 'T';
                g[35][29] = 'T';
                return StageSketch.Lines(g);
            }
        }

        public override string Ground => SolidGround;

        protected override void Populate(StageBuilder b)
        {
            b.Wick(-9.5f);
        }
    }
}
