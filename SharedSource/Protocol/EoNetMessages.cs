using System;
using Barotrauma;

namespace EuropaOdyssey.Protocol
{
    public enum EoNetHeader
    {
        MacroEchoSnapshot = 1
    }

    [NetworkSerialize]
    public struct EoMacroEchoSnapshot : INetSerializableStruct
    {
        [NetworkSerialize]
        public ushort[] EntityIds;

        [NetworkSerialize]
        public float[] PosX;

        [NetworkSerialize]
        public float[] PosY;

        [NetworkSerialize]
        public byte[] Tiers;

        public static EoMacroEchoSnapshot Empty => new()
        {
            EntityIds = Array.Empty<ushort>(),
            PosX = Array.Empty<float>(),
            PosY = Array.Empty<float>(),
            Tiers = Array.Empty<byte>()
        };
    }
}
