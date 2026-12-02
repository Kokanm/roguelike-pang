using UnityEngine;

namespace Bubblewright
{
    /// <summary>The Deep Bell's numbers, in their own partial file so parallel boss branches never edit the same lines.</summary>
    public partial class Tuning
    {
        [Header("Boss: The Deep Bell")]
        [Tooltip("Height of the bell's rim above the floor when phase 1 starts, its lowest (dome on the floor) and the highest (it hits the ceiling).")]
        public float bellStartLevel = 8.5f;
        public float bellMinLevel = 6.4f;
        public float bellCeilingLevel = 13.6f;
        [Tooltip("Seconds between tolls in phase 1 (before the hard road's rate scale), and the glow before each toll.")]
        public float bellTollEvery = 4.5f;
        public float bellTollTell = 0.6f;
        [Tooltip("Tiles a toll lifts the bell, and on the hard road.")]
        public float bellTollLift = 1f;
        public float bellTollLiftHard = 2f;
        [Tooltip("Tiles one core hit sinks the bell.")]
        public float bellCoreSink = 0.5f;
        [Tooltip("Units per second the bell's rim moves to its target level.")]
        public float bellRiseSpeed = 3f;
        [Tooltip("Tiles it drops back after it hits the ceiling, and seconds its crush zone hurts.")]
        public float bellSlamDrop = 5f;
        public float bellSlamTime = 0.7f;
        [Tooltip("Bullets in a toll's ring, the slots left empty as the gap, and degrees the gap turns each toll.")]
        public int bellRingBullets = 24;
        public int bellRingGap = 3;
        public float bellRingTurn = 40f;
        public float bellRingSpeed = 4.5f;
        [Tooltip("Phase 2: seconds a shot lamp stays lit (hard road shorter), the radius of its light, and the fade at the end.")]
        public float bellLampTime = 8f;
        public float bellLampTimeHard = 5f;
        public float bellLampRadius = 7f;
        [Tooltip("Phase 2: units per second the bell hunts Wick along the floor, how far from the middle it goes, and seconds between its tolls.")]
        public float bellHuntSpeed = 2.6f;
        public float bellHuntLimit = 11f;
        public float bellDarkTollEvery = 3.4f;
        [Tooltip("Phase 3: seconds of a full swing, the angle at each end, and the chain's length.")]
        public float bellSwingPeriod = 4.4f;
        public float bellSwingAngle = 56f;
        public float bellChainLength = 7.4f;
    }
}
