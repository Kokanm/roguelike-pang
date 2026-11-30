using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 3 boss arena: the Sandglass's hall. One storey of sand floor under one open screen, with a high platform
    /// against each wall and a ladder up to it, for the brass hourglass that hangs over the middle.
    /// </summary>
    /// <remarks>
    /// Brief (boss arena):
    /// Storeys: 1. No hatch, so no phase opens one.
    /// Pipes: none; the Sandglass releases no balloons.
    /// What the boss breaks or adds: phase 1 grows a sand dune in the middle of the floor (columns 13 to 18, up to two
    ///   rows of temporary tiles) that pours back in whenever the glass flips; phase 2 drops 2-wide sand blocks that
    ///   crumble after 5 s; phase 3's scarab cracks every platform it runs over (both wall platforms) and they are gone.
    ///   The floor is never touched and a ladder stays beside each platform, so Wick can always stand on the sand floor.
    /// Chains: they run at height 12.4 from the glass's top corners (x -2.6 and 2.6) to the pulleys at x -14.2 and 14.2,
    ///   so Wick cuts them from the floor between the glass and a platform, or from a platform, shooting straight up.
    /// Valve (listed core): at the glass's start spot (0, 8.6); the spout under it is open air, so Wick shoots it from the
    ///   floor at x 0 (the dune stops 2.6 under the glass).
    /// Hitless route: phase 1, walk the sand between spiral arms and cut one chain from the floor and the other from the
    ///   far platform (the Vee Harpoon does both at once); phase 2, shoot up the valve while it lies flat and hop the sand
    ///   blocks away from the jets; phase 3, jump the scarab on the floor, stand under it on the ceiling run and shoot up.
    /// </remarks>
    [Preserve]
    public sealed class W3_SandglassHall : StageSpec
    {
        public override string Id => Sandglass.ArenaName;
        public override string Name => "Sandglass Hall";
        public override int World => 3;
        public override int Difficulty => 4;
        public override bool IsBossArena => true;
        public override bool CanMirror => false;
        public override string Concept => "An open sand floor with a platform against each wall, for the hourglass engine that hangs over the middle.";

        public override string[] Rows
        {
            get
            {
                // A platform against each wall, 7 wide with its top 6 up, and a ladder up the inner side of each. The
                // glass hangs between them with a gap of open air: the scarab of phase 3 runs over these platforms.
                var grid = StageSketch.Open();
                StageSketch.Box(grid, 0, 6, 5, 5, '#');
                StageSketch.Box(grid, 7, 7, 0, 4, 'H');
                grid[5][7] = 'T';
                StageSketch.Box(grid, 25, 31, 5, 5, '#');
                StageSketch.Box(grid, 24, 24, 0, 4, 'H');
                grid[5][24] = 'T';
                return StageSketch.Lines(grid);
            }
        }

        public override string Ground => SolidGround;

        protected override void Populate(StageBuilder b)
        {
            b.Wick(-6f);
        }
    }
}
