using NUnit.Framework;

namespace Bubblewright.Tests
{
    public class DebugTimeScaleTests
    {
        [Test]
        public void StartsAtNormalSpeedAndNeverSpeedsUp()
        {
            Assert.AreEqual(1f, DebugTimeScale.Scale(0));
            foreach (float s in DebugTimeScale.Steps) Assert.LessOrEqual(s, 1f);
        }

        [Test]
        public void NextCyclesThroughEveryStepAndWrapsToNormal()
        {
            int step = 0;
            for (int i = 1; i < DebugTimeScale.Steps.Length; i++)
            {
                step = DebugTimeScale.Next(step);
                Assert.AreEqual(i, step);
                Assert.Less(DebugTimeScale.Scale(step), DebugTimeScale.Scale(step - 1));
            }
            Assert.AreEqual(0, DebugTimeScale.Next(step));
        }

        [Test]
        public void OutOfRangeStepsAreClamped()
        {
            Assert.AreEqual(1f, DebugTimeScale.Scale(-3));
            Assert.AreEqual(0.1f, DebugTimeScale.Scale(99));
        }

        [Test]
        public void LabelsReadAsMultipliers()
        {
            Assert.AreEqual("1X", DebugTimeScale.Label(0));
            Assert.AreEqual("0.5X", DebugTimeScale.Label(1));
            Assert.AreEqual("0.25X", DebugTimeScale.Label(2));
            Assert.AreEqual("0.1X", DebugTimeScale.Label(3));
        }
    }
}
