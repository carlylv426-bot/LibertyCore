using Google.Protobuf;
using LibertyCore.Shared.Protocol;

namespace LibertyCore.Shared.Persistence;

/// <summary>
/// Wire-protocol projection helpers for <see cref="CharacterEntity"/>.
/// </summary>
public static class CharacterWireExtensions
{
    /// <summary>
    /// Converts this persistent character entity into the wire <see cref="GateCharacterSummary"/> message.
    /// </summary>
    public static GateCharacterSummary ToProto(this CharacterEntity entity)
    {
        long createdSeconds = entity.CreatedAt.ToUnixTimeSeconds();
        int createdNanos = (int)((entity.CreatedAt.Ticks % TimeSpan.TicksPerSecond) * 100);
        long playedSeconds = entity.LastPlayedAt.ToUnixTimeSeconds();
        int playedNanos = (int)((entity.LastPlayedAt.Ticks % TimeSpan.TicksPerSecond) * 100);

        return new GateCharacterSummary
        {
            WorldId = entity.WorldId,
            UnknownField2 = entity.WorldCode,
            CharacterId = (ulong)entity.CharacterId,
            CharacterName = entity.Name,
            UnknownField5 = 1,
            UnknownField7 = entity.BodyType,
            CharacterGuid = (ulong)entity.CharacterGuid,
            CreatedAt = new GateTimestamp
            {
                Seconds = createdSeconds,
                Nanos = createdNanos
            },
            UpdatedAt = new GateTimestamp
            {
                Seconds = playedSeconds,
                Nanos = playedNanos
            },
            GuildName = entity.GuildName,
            UnknownField14 = ByteString.Empty,
            UnknownField17 = entity.BodyType,
            AppearanceBlob = ByteString.CopyFrom(entity.AppearanceBlob),
            UnknownField19 = entity.BodyType,
            UnknownField22 = ByteString.Empty,
            ZonePosition = new GateZonePosition
            {
                ZoneId = (uint)entity.ZoneId,
                X = entity.PosX,
                Y = entity.PosY,
                Z = entity.PosZ
            },
            UnknownField27 = ByteString.Empty
        };
    }
}
