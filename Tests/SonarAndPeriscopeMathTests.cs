using System;
using EuropaOdyssey.Sensors;
using Microsoft.Xna.Framework;
using Xunit;

namespace EuropaOdyssey.Tests
{
    public class SonarAndPeriscopeMathTests
    {
        [Theory]
        [InlineData(10000f, SonarRangeTier.TacticalShort, 2.00f, 10000f)]
        [InlineData(10000f, SonarRangeTier.CruiseMedium, 2.00f, 20000f)]
        [InlineData(10000f, SonarRangeTier.DeepLong, 2.00f, 35000f)]
        [InlineData(10000f, SonarRangeTier.TacticalShort, 1.00f, 10000f)]
        [InlineData(10000f, SonarRangeTier.CruiseMedium, 1.00f, 10000f)]
        [InlineData(10000f, SonarRangeTier.DeepLong, 1.00f, 10000f)]
        [InlineData(10000f, SonarRangeTier.DeepLong, 3.50f, 45000f)]
        public void ComputeTierRange_MatchesSpecAndRespectsHardCap(
            float vanillaBase, SonarRangeTier tier, float mult, float expected)
        {
            float actual = SonarTierMath.ComputeTierRange(vanillaBase, tier, mult);
            Assert.Equal(expected, actual, precision: 1);
        }

        [Fact]
        public void NextTier_CyclesShortMediumLong()
        {
            Assert.Equal(SonarRangeTier.CruiseMedium, SonarTierMath.NextTier(SonarRangeTier.TacticalShort));
            Assert.Equal(SonarRangeTier.DeepLong, SonarTierMath.NextTier(SonarRangeTier.CruiseMedium));
            Assert.Equal(SonarRangeTier.TacticalShort, SonarTierMath.NextTier(SonarRangeTier.DeepLong));
        }

        [Theory]
        [InlineData(10000f, 7)]
        [InlineData(20000f, 12)]
        [InlineData(35000f, 20)]
        [InlineData(45000f, 25)]
        [InlineData(80000f, 26)]
        public void ComputeGridDepth_ScalesWithRangeAndClamps(float range, int expectedDepth)
        {
            Assert.Equal(expectedDepth, SonarTierMath.ComputeGridDepth(range));
        }

        [Fact]
        public void AdaptiveLineStepAndBlipScale_PreserveVanillaAtShortAndScaleAtLong()
        {
            Assert.Equal(350f, SonarTierMath.ComputeAdaptiveLineStep(350f, 10000f, 10000f), precision: 2);
            float longStep = SonarTierMath.ComputeAdaptiveLineStep(350f, 35000f, 10000f);
            Assert.InRange(longStep, 900f, 1120f);

            Assert.Equal(1.0f, SonarTierMath.ComputeBlipScaleFactor(10000f, 10000f), precision: 3);
            float longBlipScale = SonarTierMath.ComputeBlipScaleFactor(35000f, 10000f);
            Assert.InRange(longBlipScale, 0.50f, 0.70f);
        }

        [Fact]
        public void AcousticNoiseMultiplier_FollowsExpectedGentleCurve()
        {
            Assert.Equal(1.00f, SonarTierMath.ComputeAcousticNoiseMultiplier(SonarRangeTier.TacticalShort), 2);
            Assert.Equal(1.15f, SonarTierMath.ComputeAcousticNoiseMultiplier(SonarRangeTier.CruiseMedium), 2);
            Assert.Equal(1.35f, SonarTierMath.ComputeAcousticNoiseMultiplier(SonarRangeTier.DeepLong), 2);
        }

        [Fact]
        public void PeriscopeZoom_ScrollAndClampAndScoutOffsetBehaveSmoothly()
        {
            float z = PeriscopeZoomMath.DefaultOpticalZoom;
            for (int i = 0; i < 30; i++)
            {
                z = PeriscopeZoomMath.ApplyScrollDelta(z, -120);
            }
            Assert.Equal(PeriscopeZoomMath.MinOpticalZoom, z, precision: 3);
            Assert.Equal(PeriscopeZoomMath.MaxScoutOffsetMultiplier, PeriscopeZoomMath.ComputeScoutOffsetMultiplier(z), precision: 3);

            for (int i = 0; i < 40; i++)
            {
                z = PeriscopeZoomMath.ApplyScrollDelta(z, 120);
            }
            Assert.Equal(PeriscopeZoomMath.MaxOpticalZoom, z, precision: 3);
            Assert.Equal(1.0f, PeriscopeZoomMath.ComputeScoutOffsetMultiplier(z), precision: 3);
        }

        [Fact]
        public void PeriscopeRangeAndBearing_MapsCardinalDirectionsInYUpWorld()
        {
            var origin = new Vector2(1000f, 2000f);

            var (mNorth, bNorth) = PeriscopeZoomMath.ComputeRangeAndBearing(origin, new Vector2(1000f, 5000f));
            Assert.Equal(30f, mNorth, precision: 2);
            Assert.Equal(0f, bNorth, precision: 1);

            var (mEast, bEast) = PeriscopeZoomMath.ComputeRangeAndBearing(origin, new Vector2(6000f, 2000f));
            Assert.Equal(50f, mEast, precision: 2);
            Assert.Equal(90f, bEast, precision: 1);

            var (mSouth, bSouth) = PeriscopeZoomMath.ComputeRangeAndBearing(origin, new Vector2(1000f, -2000f));
            Assert.Equal(40f, mSouth, precision: 2);
            Assert.Equal(180f, bSouth, precision: 1);

            var (mWest, bWest) = PeriscopeZoomMath.ComputeRangeAndBearing(origin, new Vector2(-1000f, 2000f));
            Assert.Equal(20f, mWest, precision: 2);
            Assert.Equal(270f, bWest, precision: 1);
        }
    }
}
