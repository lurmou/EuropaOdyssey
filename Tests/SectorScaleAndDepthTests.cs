using System.Reflection;
using Barotrauma;
using EuropaOdyssey.LevelGen;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Xunit;

namespace EuropaOdyssey.Tests
{
    public class SectorScaleAndDepthTests
    {
        [Fact]
        public void ComputeScaledSize_PassesThroughAtOneX()
        {
            var orig = new Point(80000, 40000);
            Assert.Equal(orig, SectorScaleMath.ComputeScaledSize(orig, 1.0f));
        }

        [Fact]
        public void ComputeScaledSize_ScalesAndRoundsTo2000GridWithCaps()
        {
            var orig = new Point(100000, 60000);

            var scaled2x = SectorScaleMath.ComputeScaledSize(orig, 2.0f);
            Assert.Equal(new Point(200000, 90000), scaled2x);
            Assert.Equal(0, scaled2x.X % SectorScaleMath.GridSize);
            Assert.Equal(0, scaled2x.Y % SectorScaleMath.GridSize);

            var scaled3x = SectorScaleMath.ComputeScaledSize(new Point(120000, 100000), 3.0f);
            Assert.Equal(SectorScaleMath.MaxSectorWidth, scaled3x.X);
            Assert.Equal(SectorScaleMath.MaxSectorHeight, scaled3x.Y);
        }

        [Fact]
        public void MapWorldYForDepth_MapsScaledTopAndBottomToVanillaRange()
        {
            int paramsHeight = 60000;
            int actualHeight = 90000;

            Assert.Equal(0f, SectorScaleMath.MapWorldYForDepth(0f, actualHeight, paramsHeight), 2);
            Assert.Equal(paramsHeight, SectorScaleMath.MapWorldYForDepth(actualHeight, actualHeight, paramsHeight), 2);
            Assert.Equal(30000f, SectorScaleMath.MapWorldYForDepth(45000f, actualHeight, paramsHeight), 2);
        }

        [Fact]
        public void LevelDataSizeField_IsAccessibleByReflection()
        {
            FieldInfo? field = AccessTools.Field(typeof(LevelData), nameof(LevelData.Size));
            Assert.NotNull(field);
            Assert.Equal(typeof(Point), field!.FieldType);
        }
    }
}
