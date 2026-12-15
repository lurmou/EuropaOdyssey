using EuropaOdyssey.LevelGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace EuropaOdyssey.Tests
{
    public class WallChunkMathTests
    {
        [Fact]
        public void GetChunkCoords_HandlesPositiveAndNegativeCoordinates()
        {
            Assert.Equal((0, 0), WallChunkMath.GetChunkCoords(0f, 0f));
            Assert.Equal((0, 0), WallChunkMath.GetChunkCoords(15999f, 15999f));
            Assert.Equal((1, 0), WallChunkMath.GetChunkCoords(16000f, 500f));
            Assert.Equal((-1, -1), WallChunkMath.GetChunkCoords(-1f, -1f));
        }

        [Fact]
        public void IntersectsCameraWorldView_UsesYUpConventionCorrectly()
        {
            // Camera.WorldView: X=left, Y=TOP, Height extends DOWNWARDS (minY = Y - Height)
            var worldView = new Rectangle(10000, 30000, 4000, 2000); // visible X:[10000,14000], Y:[28000,30000]

            var inside = new WallChunkMath.WallChunkBounds();
            inside.Expand(11000f, 28500f);
            inside.Expand(12000f, 29500f);
            Assert.True(inside.IntersectsCameraWorldView(worldView, padding: 0f));

            // Directly below worldView (above Y - Height = 28000 is false): must be culled
            var below = new WallChunkMath.WallChunkBounds();
            below.Expand(11000f, 26000f);
            below.Expand(12000f, 27400f);
            Assert.False(below.IntersectsCameraWorldView(worldView, padding: 0f));

            // Directly above worldView.Y = 30000: must be culled (unlike broken Rectangle.Bottom!)
            var above = new WallChunkMath.WallChunkBounds();
            above.Expand(11000f, 30600f);
            above.Expand(12000f, 31500f);
            Assert.False(above.IntersectsCameraWorldView(worldView, padding: 0f));
        }

        [Fact]
        public void ExpandTriangle_PreservesStraddlingBoundsAcrossChunkBoundary()
        {
            // Triangle centroid falls in chunk (0, 0), while one vertex crosses into chunk (1, 0)
            var v0 = new Vector2(15000f, 1000f);
            var v1 = new Vector2(15500f, 2000f);
            var v2 = new Vector2(17000f, 1500f);

            Assert.Equal((0, 0), WallChunkMath.GetTriangleChunk(v0, v1, v2));

            var bounds = new WallChunkMath.WallChunkBounds();
            bounds.ExpandTriangle(v0, v1, v2);

            // Camera only looking at X:[16800, 17500] still sees this triangle because chunk bounds expanded to 17000
            var rightCam = new Rectangle(16800, 2500, 1000, 2000);
            Assert.True(bounds.IntersectsCameraWorldView(rightCam, padding: 0f));
        }
    }
}
