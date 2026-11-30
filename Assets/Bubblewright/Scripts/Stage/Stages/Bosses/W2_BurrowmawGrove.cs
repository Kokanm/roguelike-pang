using UnityEngine.Scripting;

namespace Bubblewright
{
    /// <summary>
    /// World 2 boss arena: Burrowmaw's grove. One storey of soft earth between two big trunks, branches at two heights and
    /// four ladders, under an open canopy.
    /// </summary>
    /// <remarks>
    /// Brief (boss arena):
    /// Storeys: 1. No hatch, so no phase opens one.
    /// Pipes: none (Burrowmaw releases no balloons).
    /// What the boss breaks or adds: phase 2 crawls the high branches (row 7) and breaks every one it crosses; the trunks, the
    ///   low branches (row 3) and the ladders are never touched. Phase 3 opens the whole floor into one gap (ground
    ///   columns 0 to 31, after a red shadow along the floor), so Wick fights from the low branches, the ladders and the
    ///   trunk faces. Falling costs a heart and puts Wick back on his last safe footing.
    /// Trunks: columns 0-2 and 29-31, 12 rows tall, so the faces at columns 3 and 28 are wall-jump walls. The boss climbs them.
    /// Low branches: row 3, columns 5-11 and 20-26, each with its ladder (and top, a solid ladder tile) on its outer end.
    /// High branches: row 7, columns 8-14 and 17-23, each with a ladder up from the floor on its inner end, two columns
    ///   apart in the middle. Nuts hang from the canopy at x = -8, 0 and 8, over the high row.
    /// Walk: the boss starts on the floor at the middle (x 0, 7 wide, 2.4 tall) and leaps along the floor; a leap never
    ///   lands inside a trunk (landing x is clamped to +/-11).
    /// Hitless route: phase 1, stand off the dust column, jump or step clear of the pebble fan and shoot the sac while it
    ///   sticks out of the hole (stand 1 to 1.5 u to the side of the stalk, the stalk is harmless then); phase 2, drop
    ///   off the high branches when the red shadow runs along them, shoot a nut loose when the boss is not under it and
    ///   shoot the head when the nut has opened it; phase 3, stand on a low branch, off the dust column, and shoot
    ///   whichever end of the grub is lowest as it flies through.
    /// </remarks>
    [Preserve]
    public sealed class W2_BurrowmawGrove : StageSpec
    {
        public override string Id => Burrowmaw.ArenaName;
        public override string Name => "Burrowmaw's Grove";
        public override int World => 2;
        public override int Difficulty => 4;
        public override bool IsBossArena => true;
        public override bool CanMirror => false;
        public override string Concept => "Soft earth between two big trunks, branches at two heights and ladders, for the root grub boss.";

        public override string[] Rows
        {
            get
            {
                var grid = StageSketch.Open();
                // The trunks.
                StageSketch.Box(grid, 0, 2, 0, 11, '#');
                StageSketch.Box(grid, 29, 31, 0, 11, '#');
                // Low branches with a ladder up to the outer end of each.
                StageSketch.Box(grid, 5, 11, 3, 3, '#');
                StageSketch.Box(grid, 5, 5, 0, 2, 'H');
                grid[3][5] = 'T';
                StageSketch.Box(grid, 20, 26, 3, 3, '#');
                StageSketch.Box(grid, 26, 26, 0, 2, 'H');
                grid[3][26] = 'T';
                // High branches with a ladder up from the floor to the inner end of each.
                StageSketch.Box(grid, 8, 14, 7, 7, '#');
                StageSketch.Box(grid, 14, 14, 0, 6, 'H');
                grid[7][14] = 'T';
                StageSketch.Box(grid, 17, 23, 7, 7, '#');
                StageSketch.Box(grid, 17, 17, 0, 6, 'H');
                grid[7][17] = 'T';
                return StageSketch.Lines(grid);
            }
        }

        public override string Ground => SolidGround;

        protected override void Populate(StageBuilder b)
        {
            b.Wick(-9f);
        }
    }
}
