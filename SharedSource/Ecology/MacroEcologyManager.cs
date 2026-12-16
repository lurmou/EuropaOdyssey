using System;
using System.Collections.Generic;
using Barotrauma;
using Barotrauma.Plugins;
using EuropaOdyssey.Config;
using EuropaOdyssey.LevelGen;
using EuropaOdyssey.Protocol;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.Ecology
{
    public static class MacroEcologyTelemetry
    {
        public static int TrackedCount { get; set; }
        public static int DormantCount { get; set; }
        public static int LeviathanCount { get; set; }
        public static int WakeupSyncCount { get; set; }
        public static int ClientSyncedCount { get; set; }
    }

    /// <summary>
    /// Tracks large outside-hull monsters across the open sea when they drop below DisableDistance,
    /// steps their lightweight A-Life patrol trajectories, teleports them cleanly right before wake-up,
    /// and supplies compact snapshots for MP clients and long-range active sonar echoes.
    /// Zero Client-only UI/Graphics references.
    /// </summary>
    public static class MacroEcologyManager
    {
        private const float StepIntervalSeconds = 0.50f;
        private const float WakeupMinFactor = 0.92f;
        private const float WakeupMaxFactor = 1.05f;
        private const float WakeupMinDeltaPx = 300f;
        private const double ClientSnapshotExpirySeconds = 5.0;

        private static readonly object SyncLock = new();
        private static readonly Dictionary<ushort, MacroAgentState> ServerAgents = new();
        private static readonly HashSet<ushort> SeenAliveIdsBuffer = new();
        private static readonly List<ushort> RemoveIdsBuffer = new();
        private static readonly List<MacroAgentState> ClientRemoteAgents = new();
        private static readonly List<MacroAgentState> SnapshotSortBuffer = new();

        private static ISimpleHookService? _hookService;
        private static PluginRoundStartedDelegate? _roundStartedHook;
        private static PluginRoundEndedDelegate? _roundEndedHook;
        private static PluginOnPostUpdateDelegate? _postUpdateHook;

        private static bool _initialized;
        private static bool _roundActive;
        private static float _stepAccumulator;
        private static double _clientLastPacketTime;

        public static bool IsRoundActive => _roundActive;

        public static bool IsAuthoritativeHost =>
            GameMain.NetworkMember == null || GameMain.NetworkMember.IsServer;

        public static void Initialize(ISimpleHookService? hooks)
        {
            if (_initialized || hooks == null)
            {
                return;
            }

            _initialized = true;
            _hookService = hooks;

            _roundStartedHook = OnRoundStarted;
            _roundEndedHook = OnRoundEnded;
            _postUpdateHook = OnPostUpdate;

            hooks.RegisterHook(_roundStartedHook);
            hooks.RegisterHook(_roundEndedHook);
            hooks.RegisterHook(_postUpdateHook);
        }

        public static void Dispose()
        {
            if (_hookService != null)
            {
                if (_roundStartedHook != null) { _hookService.DeregisterHook(_roundStartedHook); }
                if (_roundEndedHook != null) { _hookService.DeregisterHook(_roundEndedHook); }
                if (_postUpdateHook != null) { _hookService.DeregisterHook(_postUpdateHook); }
            }

            _hookService = null;
            _roundStartedHook = null;
            _roundEndedHook = null;
            _postUpdateHook = null;
            _initialized = false;
            ClearAllState();
        }

        private static void OnRoundStarted(GameSession session)
        {
            ClearAllState();
            _roundActive = true;
        }

        private static void OnRoundEnded(GameSession session)
        {
            _roundActive = false;
            ClearAllState();
            AbyssBasinContext.Reset();
        }

        private static void ClearAllState()
        {
            lock (SyncLock)
            {
                ServerAgents.Clear();
                SeenAliveIdsBuffer.Clear();
                RemoveIdsBuffer.Clear();
                ClientRemoteAgents.Clear();
                _stepAccumulator = 0f;
                _clientLastPacketTime = 0;
            }

            MacroEcologyTelemetry.TrackedCount = 0;
            MacroEcologyTelemetry.DormantCount = 0;
            MacroEcologyTelemetry.LeviathanCount = 0;
            MacroEcologyTelemetry.WakeupSyncCount = 0;
            MacroEcologyTelemetry.ClientSyncedCount = 0;
        }

        private static void OnPostUpdate(float deltaTime)
        {
            if (!_roundActive || Level.Loaded == null || !EoSettings.EnableMacroEcology)
            {
                return;
            }

            if (!IsAuthoritativeHost)
            {
                PruneStaleClientAgents();
                return;
            }

            _stepAccumulator += deltaTime;
            if (_stepAccumulator < StepIntervalSeconds)
            {
                return;
            }

            float dt = _stepAccumulator;
            _stepAccumulator = 0f;
            StepAuthoritativeEcology(dt);
        }

        private static void StepAuthoritativeEcology(float dt)
        {
            Level? level = Level.Loaded;
            if (level == null) { return; }

            Rectangle navBounds = ComputeNavigableBounds(level);
            Rectangle? basinBounds = AbyssBasinContext.Current.IsActive ? AbyssBasinContext.Current.Bounds : null;
            Vector2? playerSubPos = Submarine.MainSub?.WorldPosition;
            double now = Timing.TotalTime;

            lock (SyncLock)
            {
                SeenAliveIdsBuffer.Clear();
                RemoveIdsBuffer.Clear();

                var chars = Character.CharacterList;
                for (int i = 0; i < chars.Count; i++)
                {
                    Character c = chars[i];
                    if (c == null || c.Removed || c.IsDead || c.IsHuman || c.CurrentHull != null)
                    {
                        continue;
                    }

                    bool stayInAbyss = c.Params?.AI?.StayInAbyss ?? false;
                    float mass = c.Mass;
                    MacroSignatureTier tier = MacroAgentMath.ClassifyMonsterTier(c.MaxVitality, mass, stayInAbyss, c.IsHuman);
                    if (tier == MacroSignatureTier.None)
                    {
                        continue;
                    }

                    SeenAliveIdsBuffer.Add(c.ID);

                    if (!ServerAgents.TryGetValue(c.ID, out MacroAgentState state))
                    {
                        state = new MacroAgentState
                        {
                            EntityId = c.ID,
                            Position = c.WorldPosition,
                            Velocity = Vector2.Zero,
                            DisableDistance = c.Params?.DisableDistance ?? 10000f,
                            Tier = tier,
                            IsDormant = !c.Enabled,
                            IsAbyss = stayInAbyss,
                            LastUpdatedTime = now
                        };
                    }

                    state.Tier = tier;
                    state.IsAbyss = stayInAbyss;
                    state.DisableDistance = Math.Max(2000f, c.Params?.DisableDistance ?? 10000f);

                    if (c.Enabled)
                    {
                        double elapsed = Math.Max(0.05, now - state.LastUpdatedTime);
                        Vector2 delta = c.WorldPosition - state.Position;
                        if (delta.LengthSquared() > 0.01f && elapsed < 3.0)
                        {
                            Vector2 vel = delta / (float)elapsed;
                            float maxSpeed = 400f;
                            if (vel.LengthSquared() > maxSpeed * maxSpeed)
                            {
                                vel = Vector2.Normalize(vel) * maxSpeed;
                            }
                            state.Velocity = vel;
                        }
                        state.Position = c.WorldPosition;
                        state.IsDormant = false;
                        state.LastUpdatedTime = now;
                    }
                    else
                    {
                        state.IsDormant = true;
                        MacroAgentMath.StepDormantAgent(
                            ref state,
                            dt,
                            navBounds,
                            basinBounds,
                            pos => IsBlockedForMacroAgent(level, pos));
                        state.LastUpdatedTime = now;

                        if (playerSubPos is { } subPos)
                        {
                            float distToSub = Vector2.Distance(state.Position, subPos);
                            float minWake = state.DisableDistance * WakeupMinFactor;
                            float maxWake = state.DisableDistance * WakeupMaxFactor;

                            if (distToSub >= minWake &&
                                distToSub <= maxWake &&
                                Vector2.DistanceSquared(c.WorldPosition, state.Position) > WakeupMinDeltaPx * WakeupMinDeltaPx &&
                                IsSafeWakeupPosition(level, state.Position))
                            {
                                try
                                {
                                    c.TeleportTo(state.Position);
                                    MacroEcologyTelemetry.WakeupSyncCount++;
                                }
                                catch
                                {
                                    // Keep current entity position if TeleportTo throws during level transitions
                                }
                            }
                        }
                    }

                    ServerAgents[c.ID] = state;
                }

                foreach (ushort id in ServerAgents.Keys)
                {
                    if (!SeenAliveIdsBuffer.Contains(id))
                    {
                        RemoveIdsBuffer.Add(id);
                    }
                }
                for (int i = 0; i < RemoveIdsBuffer.Count; i++)
                {
                    ServerAgents.Remove(RemoveIdsBuffer[i]);
                }

                int dormant = 0;
                int leviathans = 0;
                foreach (var kv in ServerAgents)
                {
                    if (kv.Value.IsDormant) { dormant++; }
                    if (kv.Value.Tier == MacroSignatureTier.Leviathan) { leviathans++; }
                }
                MacroEcologyTelemetry.TrackedCount = ServerAgents.Count;
                MacroEcologyTelemetry.DormantCount = dormant;
                MacroEcologyTelemetry.LeviathanCount = leviathans;
            }
        }

        private static Rectangle ComputeNavigableBounds(Level level)
        {
            int left = 0;
            int width = Math.Max(4000, level.Size.X);
            int bottom = level.BottomPos + 800;
            int top = Math.Max(bottom + 2000, level.Size.Y - 1200);
            return new Rectangle(left, bottom, width, top - bottom);
        }

        private static bool IsBlockedForMacroAgent(Level level, Vector2 pos)
        {
            if (level.IsPositionInsideWall(pos))
            {
                return true;
            }
            return IsInsideAnySubmarineBuffer(pos, 500f);
        }

        private static bool IsSafeWakeupPosition(Level level, Vector2 pos)
        {
            if (level.IsPositionInsideWall(pos))
            {
                return false;
            }
            return !IsInsideAnySubmarineBuffer(pos, 600f);
        }

        private static bool IsInsideAnySubmarineBuffer(Vector2 pos, float padding)
        {
            var subs = Submarine.Loaded;
            if (subs == null) { return false; }

            for (int i = 0; i < subs.Count; i++)
            {
                Submarine sub = subs[i];
                if (sub == null || sub.Removed) { continue; }
                float radius = Math.Max(sub.Borders.Width, sub.Borders.Height) * 0.65f + padding;
                if (Vector2.DistanceSquared(pos, sub.WorldPosition) < radius * radius)
                {
                    return true;
                }
            }
            return false;
        }

        public static EoMacroEchoSnapshot BuildSnapshot(int maxAgents = 32)
        {
            Vector2 refPos = Submarine.MainSub?.WorldPosition ?? Vector2.Zero;

            lock (SyncLock)
            {
                if (ServerAgents.Count == 0)
                {
                    return EoMacroEchoSnapshot.Empty;
                }

                SnapshotSortBuffer.Clear();
                foreach (var kv in ServerAgents)
                {
                    if (kv.Value.IsDormant && kv.Value.Tier != MacroSignatureTier.None)
                    {
                        SnapshotSortBuffer.Add(kv.Value);
                    }
                }

                if (SnapshotSortBuffer.Count == 0)
                {
                    return EoMacroEchoSnapshot.Empty;
                }

                SnapshotSortBuffer.Sort((a, b) =>
                {
                    int tierCmp = b.Tier.CompareTo(a.Tier);
                    if (tierCmp != 0) { return tierCmp; }
                    float dA = Vector2.DistanceSquared(a.Position, refPos);
                    float dB = Vector2.DistanceSquared(b.Position, refPos);
                    return dA.CompareTo(dB);
                });

                int count = Math.Min(maxAgents, SnapshotSortBuffer.Count);
                ushort[] ids = new ushort[count];
                float[] posX = new float[count];
                float[] posY = new float[count];
                byte[] tiers = new byte[count];

                for (int i = 0; i < count; i++)
                {
                    MacroAgentState s = SnapshotSortBuffer[i];
                    ids[i] = s.EntityId;
                    posX[i] = s.Position.X;
                    posY[i] = s.Position.Y;
                    tiers[i] = (byte)s.Tier;
                }

                return new EoMacroEchoSnapshot
                {
                    EntityIds = ids,
                    PosX = posX,
                    PosY = posY,
                    Tiers = tiers
                };
            }
        }

        public static void ReceiveClientSnapshot(in EoMacroEchoSnapshot snapshot)
        {
            if (IsAuthoritativeHost)
            {
                return;
            }

            ushort[] ids = snapshot.EntityIds ?? Array.Empty<ushort>();
            float[] xs = snapshot.PosX ?? Array.Empty<float>();
            float[] ys = snapshot.PosY ?? Array.Empty<float>();
            byte[] tiers = snapshot.Tiers ?? Array.Empty<byte>();
            int count = Math.Min(Math.Min(ids.Length, xs.Length), Math.Min(ys.Length, tiers.Length));
            double now = Timing.TotalTime;

            lock (SyncLock)
            {
                ClientRemoteAgents.Clear();
                for (int i = 0; i < count; i++)
                {
                    MacroSignatureTier tier = tiers[i] <= (byte)MacroSignatureTier.Leviathan
                        ? (MacroSignatureTier)tiers[i]
                        : MacroSignatureTier.None;
                    if (tier == MacroSignatureTier.None) { continue; }
                    if (!float.IsFinite(xs[i]) || !float.IsFinite(ys[i])) { continue; }

                    ClientRemoteAgents.Add(new MacroAgentState
                    {
                        EntityId = ids[i],
                        Position = new Vector2(xs[i], ys[i]),
                        Tier = tier,
                        IsDormant = true,
                        IsAbyss = tier == MacroSignatureTier.Leviathan,
                        LastUpdatedTime = now
                    });
                }

                _clientLastPacketTime = now;
                MacroEcologyTelemetry.ClientSyncedCount = ClientRemoteAgents.Count;
            }
        }

        private static void PruneStaleClientAgents()
        {
            double now = Timing.TotalTime;
            lock (SyncLock)
            {
                if (ClientRemoteAgents.Count > 0 && now - _clientLastPacketTime > ClientSnapshotExpirySeconds)
                {
                    ClientRemoteAgents.Clear();
                    MacroEcologyTelemetry.ClientSyncedCount = 0;
                }
            }
        }

        public static void GetDormantMacroAgentsSnapshot(List<MacroAgentState> dest)
        {
            dest.Clear();
            lock (SyncLock)
            {
                if (IsAuthoritativeHost)
                {
                    foreach (var kv in ServerAgents)
                    {
                        if (kv.Value.IsDormant && kv.Value.Tier != MacroSignatureTier.None)
                        {
                            dest.Add(kv.Value);
                        }
                    }
                }
                else
                {
                    double now = Timing.TotalTime;
                    if (now - _clientLastPacketTime <= ClientSnapshotExpirySeconds)
                    {
                        dest.AddRange(ClientRemoteAgents);
                    }
                }
            }
        }
    }
}
