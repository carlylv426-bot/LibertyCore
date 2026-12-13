using LibertyCore.Shared.Persistence;
using Npgsql;
using NpgsqlTypes;

namespace LibertyCore.Infrastructure.Postgres;

/// <summary>
/// Pooled <see cref="NpgsqlDataSource"/> gameplay state store for <c>character_equipment</c>,
/// <c>character_inventory</c>, and <c>character_skills</c>.
/// </summary>
public sealed class PostgresGameplayStore(NpgsqlDataSource dataSource)
{
    public async Task<List<CharacterEquipmentEntity>> LoadEquipmentAsync(
        long characterId,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection conn = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await LoadEquipmentAsync(conn, characterId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<List<CharacterInventoryEntity>> LoadInventoryAsync(
        long characterId,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection conn = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await LoadInventoryAsync(conn, characterId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<List<CharacterSkillEntity>> LoadSkillsAsync(
        long characterId,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection conn = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        return await LoadSkillsAsync(conn, characterId, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task HydrateCharacterLoadoutAsync(
        NpgsqlConnection conn,
        CharacterEntity character,
        CancellationToken cancellationToken)
    {
        character.EquipmentItems = await LoadEquipmentAsync(conn, character.CharacterId, cancellationToken).ConfigureAwait(false);
        character.InventoryItems = await LoadInventoryAsync(conn, character.CharacterId, cancellationToken).ConfigureAwait(false);
        character.Skills = await LoadSkillsAsync(conn, character.CharacterId, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task SeedStarterLoadoutAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction tx,
        long characterId,
        DateTimeOffset now,
        IGameDataRepository? gameDataRepository,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<StarterLoadoutSeed.EquipmentSeed> starterEquipment = gameDataRepository is not null
            ? await gameDataRepository.GetStarterEquipmentAsync(cancellationToken).ConfigureAwait(false)
            : StarterLoadoutSeed.StarterEquipment;
        IReadOnlyList<StarterLoadoutSeed.SkillSeed> starterSkills = gameDataRepository is not null
            ? await gameDataRepository.GetStarterSkillsAsync(cancellationToken).ConfigureAwait(false)
            : StarterLoadoutSeed.StarterSkills;

        long guidSeed = 2_892_951_727_577_600_000L + Math.Abs(characterId % 1_000_000L);
        foreach (StarterLoadoutSeed.EquipmentSeed eq in starterEquipment)
        {
            await using var equipCmd = new NpgsqlCommand("""
                INSERT INTO character_equipment (character_id, equip_slot, item_template_id, item_guid, enhancement_level)
                VALUES ($1, $2, $3, $4, 0)
                ON CONFLICT (character_id, equip_slot) DO NOTHING
                """, conn, tx);
            equipCmd.Parameters.AddWithValue(characterId);
            equipCmd.Parameters.AddWithValue(eq.EquipSlot);
            equipCmd.Parameters.AddWithValue(eq.ItemTemplateId);
            equipCmd.Parameters.AddWithValue(guidSeed + eq.EquipSlot);
            await equipCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var invCmd = new NpgsqlCommand("""
            INSERT INTO character_inventory (character_id, bag_slot, item_template_id, quantity, item_guid, acquired_at)
            VALUES ($1, $2, $3, $4, $5, $6)
            ON CONFLICT (character_id, bag_slot) DO NOTHING
            """, conn, tx);
        invCmd.Parameters.AddWithValue(characterId);
        invCmd.Parameters.AddWithValue(StarterLoadoutSeed.StarterPotionBagSlot);
        invCmd.Parameters.AddWithValue(StarterLoadoutSeed.StarterPotionTemplateId);
        invCmd.Parameters.AddWithValue(StarterLoadoutSeed.StarterPotionQuantity);
        invCmd.Parameters.AddWithValue(guidSeed + 100L);
        invCmd.Parameters.AddWithValue(NpgsqlDbType.TimestampTz, now);
        await invCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        foreach (StarterLoadoutSeed.SkillSeed sk in starterSkills)
        {
            await using var skillCmd = new NpgsqlCommand("""
                INSERT INTO character_skills (character_id, skill_id, skill_level, equipped_variant_id, slot_index, flags)
                VALUES ($1, $2, $3, $4, $5, $6)
                ON CONFLICT (character_id, skill_id) DO NOTHING
                """, conn, tx);
            skillCmd.Parameters.AddWithValue(characterId);
            skillCmd.Parameters.AddWithValue(sk.SkillId);
            skillCmd.Parameters.AddWithValue(sk.SkillLevel);
            skillCmd.Parameters.AddWithValue(sk.EquippedVariantId);
            skillCmd.Parameters.AddWithValue(sk.SlotIndex);
            skillCmd.Parameters.AddWithValue(sk.Flags);
            await skillCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<List<CharacterEquipmentEntity>> LoadEquipmentAsync(
        NpgsqlConnection conn,
        long characterId,
        CancellationToken cancellationToken)
    {
        await using var cmd = new NpgsqlCommand("""
            SELECT id, character_id, equip_slot, item_template_id, item_guid, enhancement_level
            FROM character_equipment
            WHERE character_id = $1
            ORDER BY equip_slot
            """, conn);
        cmd.Parameters.AddWithValue(characterId);
        await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var list = new List<CharacterEquipmentEntity>();
        while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(new CharacterEquipmentEntity
            {
                Id = r.GetInt64(0),
                CharacterId = r.GetInt64(1),
                EquipSlot = r.GetInt32(2),
                ItemTemplateId = r.GetInt32(3),
                ItemGuid = r.GetInt64(4),
                EnhancementLevel = r.GetInt32(5)
            });
        }

        return list;
    }

    private static async Task<List<CharacterInventoryEntity>> LoadInventoryAsync(
        NpgsqlConnection conn,
        long characterId,
        CancellationToken cancellationToken)
    {
        await using var cmd = new NpgsqlCommand("""
            SELECT id, character_id, bag_slot, item_template_id, quantity, item_guid, acquired_at
            FROM character_inventory
            WHERE character_id = $1
            ORDER BY bag_slot
            """, conn);
        cmd.Parameters.AddWithValue(characterId);
        await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var list = new List<CharacterInventoryEntity>();
        while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(new CharacterInventoryEntity
            {
                Id = r.GetInt64(0),
                CharacterId = r.GetInt64(1),
                BagSlot = r.GetInt32(2),
                ItemTemplateId = r.GetInt32(3),
                Quantity = r.GetInt32(4),
                ItemGuid = r.GetInt64(5),
                AcquiredAt = new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(6), DateTimeKind.Utc))
            });
        }

        return list;
    }

    private static async Task<List<CharacterSkillEntity>> LoadSkillsAsync(
        NpgsqlConnection conn,
        long characterId,
        CancellationToken cancellationToken)
    {
        await using var cmd = new NpgsqlCommand("""
            SELECT id, character_id, skill_id, skill_level, equipped_variant_id, slot_index, flags
            FROM character_skills
            WHERE character_id = $1
            ORDER BY slot_index, skill_id
            """, conn);
        cmd.Parameters.AddWithValue(characterId);
        await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var list = new List<CharacterSkillEntity>();
        while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(new CharacterSkillEntity
            {
                Id = r.GetInt64(0),
                CharacterId = r.GetInt64(1),
                SkillId = r.GetInt32(2),
                SkillLevel = r.GetInt32(3),
                EquippedVariantId = r.GetInt32(4),
                SlotIndex = r.GetInt32(5),
                Flags = r.GetInt32(6)
            });
        }

        return list;
    }
}
