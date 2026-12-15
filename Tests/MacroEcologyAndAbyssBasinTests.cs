using System;
using System.Collections.Generic;
using EuropaOdyssey.Ecology;
using EuropaOdyssey.LevelGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace EuropaOdyssey.Tests
{
    public class MacroEcologyAndAbyssBasinTests
    {
        [Theory]
        [InlineData(100f, 40f, false, true, MacroSignatureTier.None)]
        [InlineData(800f, 100f, false, true, MacroSignatureTier.None)]
        [InlineData(120f, 35f, false, false, MacroSignatureTier.None)]
        [InlineData(300f, 90f, false, false, MacroSignatureTier.Large)]
        [InlineData(1800f, 220f, false, false, MacroSignatureTier.Leviathan)]
        [InlineData(600f, 120f, true, false, MacroSignatureTier.Leviathan)]
        public void ClassifyMonsterTier_SeparatesSmallLargeAndLeviathans(
            float vitality, float mass, bool stayInAbyss, bool isHuman, MacroSignatureTier expected)
        {
            Assert.Equal(expected, MacroAgentMath.ClassifyMonsterTier(vitality, mass, stayInAbyss, isHuman));
        }

        [Fact]
        public void StepDormantAgent_PatrolsAndReflectsOffWalls()
        {
            var agent = new MacroAgentState
            {
                EntityId = 42,
                Position = new Vector2(50000f, 20000f),
                Velocity = new Vector2(165f, 0f),
                DisableDistance = 10000f,
                Tier = MacroSignatureTier.Large,
                IsDormant = true,
                IsAbyss = false
            };

            var navBounds = new Rectangle(0, 0, 200000, 100000);
            Func<Vector2, bool> mockWall = pos => pos.X >= 50120f;

            Vector2 startPos = agent.Position;
            MacroAgentMath.StepDormantAgent(ref agent, 1.0f, navBounds, null, mockWall);

            Assert.True(agent.Velocity.X < 0f);
            Assert.True(agent.Position.X <= startPos.X);
        }

        [Fact]
        public void IsMacroEchoDetectable_RespectsWavefrontAndDirectionalCone()
        {
            var agent = new MacroAgentState
            {
                EntityId = 7,
                Position = new Vector2(25000f, 0f),
                Tier = MacroSignatureTier.Leviathan,
                IsDormant = true
            };

            var pingOrigin = Vector2.Zero;

            // Outside current ping ring
            Assert.False(MacroAgentMath.IsMacroEchoDetectable(
                in agent, pingOrigin, 10000f, 15000f, 35000f, useDirectional: false, Vector2.UnitX));

            // Inside wavefront band + omnidirectional
            Assert.True(MacroAgentMath.IsMacroEchoDetectable(
                in agent, pingOrigin, 23000f, 25500f, 35000f, useDirectional: false, Vector2.UnitX));

            // Directional facing opposite way rejects echo
            Assert.False(MacroAgentMath.IsMacroEchoDetectable(
                in agent, pingOrigin, 23000f, 25500f, 35000f, useDirectional: true, -Vector2.UnitX));

            // Directional facing toward target accepts echo
            Assert.True(MacroAgentMath.IsMacroEchoDetectable(
                in agent, pingOrigin, 23000f, 25500f, 35000f, useDirectional: true, Vector2.UnitX));
        }

        [Fact]
        public void AbyssBasin_IsDeterministicAndLeavesSmallAbyssesUntouched()
        {
            var smallAbyss = new Rectangle(0, 0, 16000, 8000);
            Assert.False(AbyssBasinMath.ComputeBasinBounds("SeedAlpha", smallAbyss).IsActive);

            var largeAbyss = new Rectangle(0, 2000, 120000, 28000);
            AbyssBasinInfo a = AbyssBasinMath.ComputeBasinBounds("EuropaDeep42", largeAbyss);
            AbyssBasinInfo b = AbyssBasinMath.ComputeBasinBounds("EuropaDeep42", largeAbyss);

            Assert.True(a.IsActive);
            Assert.Equal(a.Bounds, b.Bounds);
            Assert.Equal(a.Center, b.Center);
            Assert.True(largeAbyss.Contains(a.Bounds));
            Assert.InRange(a.Bounds.Width, AbyssBasinMath.MinBasinWidth, AbyssBasinMath.MaxBasinWidth);
        }

        [Fact]
        public void CarveSeaFloorBasin_DepressesCenterPeaksWithoutAlteringEdges()
        {
            var points = new List<Point>
            {
                new(20000, 9000),
                new(50000, 11000),
                new(60000, 12000),
                new(70000, 11000),
                new(100000, 9500)
            };

            int top = AbyssBasinMath.CarveSeaFloorBasin(points, centerX: 60000, halfWidth: 12000, bottomPos: 1000);

            Assert.Equal(9000, points[0].Y);
            Assert.Equal(9500, points[4].Y);
            Assert.Equal(2500, points[2].Y); // bottomPos (1000) + 1500
            Assert.True(top >= 9500);
        }
    }
}
