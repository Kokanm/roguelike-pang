using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Bubblewright.Tests
{
    /// <summary>
    /// What a boss that fights on a storey above the ground needs from the kit: a boss bullet is only out when it leaves
    /// its own storey, and a boss can raise a spike strip on a surface of its arena.
    /// </summary>
    public class BossKitMultiStoreyTests
    {
        StageMap previousMap;

        [SetUp]
        public void SetUp()
        {
            previousMap = Game.Map;
        }

        [TearDown]
        public void TearDown()
        {
            SetMap(previousMap);
        }

        static void SetMap(StageMap map) =>
            typeof(Game).GetProperty("Map", BindingFlags.Public | BindingFlags.Static).SetValue(null, map);

        static Bullet.Flight Fired(float y) =>
            Bullet.Flight.FromLaunch(new Launch { kind = BulletKind.Aimed, position = new Vector2(0f, y), velocity = Vector2.down });

        static Bullet.Flight At(Bullet.Flight f, float y)
        {
            f.position = new Vector2(0f, y);
            return f;
        }

        [Test]
        public void ABulletOnTheGroundStoreyIsOutBelowTheFloorAndAboveTheCeilingAsBefore()
        {
            SetMap(new StageMap(5));
            var f = Fired(7f);
            Assert.IsFalse(At(f, 7f).Out);
            Assert.IsTrue(At(f, f.radius).Out, "at the floor");
            Assert.IsTrue(At(f, Tuning.I.arenaHeight + f.radius + 0.1f).Out, "over the ceiling");
        }

        [Test]
        public void ABulletOnAnUpperStoreyIsOnlyOutWhenItLeavesThatStorey()
        {
            SetMap(new StageMap(5));
            float floor = 2 * StageMap.StoreyRows + 1f;
            float top = 3 * StageMap.StoreyRows;
            var f = Fired(floor + 6f);
            Assert.IsFalse(At(f, floor + 6f).Out, "mid storey 2 is in play");
            Assert.IsFalse(At(f, top - 0.5f).Out, "under the ceiling");
            Assert.IsTrue(At(f, floor + f.radius - 0.2f).Out, "down on the floor of storey 2");
            Assert.IsTrue(At(f, top + f.radius + 0.1f).Out, "through the ceiling");
        }

        [Test]
        public void ABulletWithNoMapKeepsTheGroundStoreyBounds()
        {
            SetMap(null);
            var f = Fired(20f);
            Assert.IsTrue(At(f, 20f).Out, "above the ceiling of the only storey");
        }

        [Test]
        public void ASpikeStripRaisesOnTheGroundAndOnATileAndRefusesAnEmptyCellAGapAnOverlapAndTheEdge()
        {
            var map = new StageMap(2);
            map.Set(10, 5, new Cell { kind = TileKind.Solid });
            map.Set(11, 5, new Cell { kind = TileKind.Solid });
            map.SetGap(20, true);
            var arena = new ArenaEvents(map);
            int calls = 0;
            arena.OnSpikeStrip = (c, r, w) => calls++;

            Assert.IsTrue(arena.AddSpikeStrip(3, -1, 3), "on the ground");
            Assert.IsTrue(arena.AddSpikeStrip(10, 5, 2), "on a platform");
            Assert.AreEqual(2, map.spikes.Count);
            Assert.AreEqual(2, calls);
            Assert.IsTrue(map.spikes[0].startWarn, "a raised strip starts at its warning");

            Assert.IsFalse(arena.AddSpikeStrip(10, 5, 2), "it overlaps the strip already there");
            Assert.IsFalse(arena.AddSpikeStrip(10, 6, 1), "there is no tile to stand on");
            Assert.IsFalse(arena.AddSpikeStrip(19, -1, 3), "one column is a gap");
            Assert.IsFalse(arena.AddSpikeStrip(30, -1, 3), "it would leave the map");
            Assert.AreEqual(2, map.spikes.Count);
        }
    }
}
