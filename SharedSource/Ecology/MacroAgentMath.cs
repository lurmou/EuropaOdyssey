using System;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.Ecology
{
    public enum MacroSignatureTier : byte
    {
        None = 0,
        Large = 1,
        Leviathan = 2
    }

    public struct MacroAgentState
    {
        public ushort EntityId;
        public Vector2 Position;
        public Vector2 Velocity;
        public float DisableDistance;
        public MacroSignatureTier Tier;
        public bool IsDormant;
        public bool IsAbyss;
        public double LastUpdatedTime;
    }

    /// <summary>
    /// Shared A-Life macro ecology math: monster acoustic tier classification,
    /// lightweight dormant patrol stepping with wall reflection, and long-range sonar echo gating.
    /// Zero Client-only references.
    /// </summary>
    public static class MacroAgentMath
    {
        public const float LargeVitalityThreshold = 250f;
        public const float LargeMassThreshold = 80f;
        public const float LeviathanVitalityThreshold = 1500f;
        public const float LeviathanMassThreshold = 300f;

        public const float LargePatrolSpeedPx = 165f;
        public const float LeviathanPatrolSpeedPx = 110f;
        public const float EchoWavefrontTolerancePx = 450f;

        public static MacroSignatureTier ClassifyMonsterTier(float maxVitality, float mass, bool stayInAbyss, bool isHuman)
        {
            if (isHuman)
            {
                return MacroSignatureTier.None;
            }

            if (stayInAbyss || maxVitality >= LeviathanVitalityThreshold || mass >= LeviathanMassThreshold)
            {
                return MacroSignatureTier.Leviathan;
            }

            if (maxVitality >= LargeVitalityThreshold || mass >= LargeMassThreshold)
            {
                return MacroSignatureTier.Large;
            }

            return MacroSignatureTier.None;
        }

        public static void StepDormantAgent(
            ref MacroAgentState agent,
            float dt,
            Rectangle navigableBounds,
            Rectangle? abyssBasinBounds,
            Func<Vector2, bool>? isSolidWall)
        {
            if (dt <= 0f || agent.Tier == MacroSignatureTier.None)
            {
                return;
            }

            float targetSpeed = agent.Tier == MacroSignatureTier.Leviathan
                ? LeviathanPatrolSpeedPx
                : LargePatrolSpeedPx;

            if (agent.Velocity.LengthSquared() < 1f)
            {
                float angle = ((agent.EntityId * 2654435761u) % 360u) * (MathF.PI / 180f);
                agent.Velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * targetSpeed;
            }
            else
            {
                agent.Velocity = Vector2.Normalize(agent.Velocity) * targetSpeed;
            }

            // Gentle deterministic orbital bias toward the open abyss boss basin for abyss predators.
            if (agent.IsAbyss && abyssBasinBounds is { IsEmpty: false } basin)
            {
                Vector2 basinCenter = new Vector2(basin.Center.X, basin.Center.Y);
                Vector2 toBasin = basinCenter - agent.Position;
                float dist = toBasin.Length();
                if (dist > basin.Width * 0.45f && dist > 1f)
                {
                    Vector2 pullDir = toBasin / dist;
                    agent.Velocity = Vector2.Normalize(Vector2.Lerp(Vector2.Normalize(agent.Velocity), pullDir, Math.Clamp(dt * 0.55f, 0f, 0.5f))) * targetSpeed;
                }
            }

            Vector2 nextPos = agent.Position + agent.Velocity * dt;

            if (navigableBounds.Width > 0 && navigableBounds.Height > 0)
            {
                float minX = navigableBounds.Left + 800f;
                float maxX = Math.Max(minX + 100f, navigableBounds.Right - 800f);
                float minY = navigableBounds.Top + 800f;
                float maxY = Math.Max(minY + 100f, navigableBounds.Bottom - 800f);

                if (nextPos.X < minX)
                {
                    nextPos.X = minX;
                    agent.Velocity.X = Math.Abs(agent.Velocity.X);
                }
                else if (nextPos.X > maxX)
                {
                    nextPos.X = maxX;
                    agent.Velocity.X = -Math.Abs(agent.Velocity.X);
                }

                if (nextPos.Y < minY)
                {
                    nextPos.Y = minY;
                    agent.Velocity.Y = Math.Abs(agent.Velocity.Y);
                }
                else if (nextPos.Y > maxY)
                {
                    nextPos.Y = maxY;
                    agent.Velocity.Y = -Math.Abs(agent.Velocity.Y);
                }
            }

            if (isSolidWall != null && isSolidWall(nextPos))
            {
                agent.Velocity = -agent.Velocity;
                Vector2 fallbackPos = agent.Position + agent.Velocity * dt;
                if (!isSolidWall(fallbackPos))
                {
                    agent.Position = fallbackPos;
                }
            }
            else
            {
                agent.Position = nextPos;
            }
        }

        public static bool IsMacroEchoDetectable(
            in MacroAgentState agent,
            Vector2 pingSource,
            float prevPingRadius,
            float pingRadius,
            float maxRange,
            bool useDirectional,
            Vector2 pingDirection,
            float directionalDotThreshold = 0.85f)
        {
            if (!agent.IsDormant || agent.Tier == MacroSignatureTier.None)
            {
                return false;
            }

            Vector2 offset = agent.Position - pingSource;
            float distSq = offset.LengthSquared();
            if (distSq < 1f)
            {
                return false;
            }

            float dist = MathF.Sqrt(distSq);
            if (dist > maxRange)
            {
                return false;
            }

            float bandMin = Math.Max(0f, prevPingRadius - EchoWavefrontTolerancePx);
            float bandMax = pingRadius + EchoWavefrontTolerancePx;
            if (dist < bandMin || dist > bandMax)
            {
                return false;
            }

            if (useDirectional && pingDirection.LengthSquared() > 0.001f)
            {
                Vector2 dirNorm = Vector2.Normalize(pingDirection);
                Vector2 agentDir = offset / dist;
                if (Vector2.Dot(dirNorm, agentDir) < directionalDotThreshold)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
