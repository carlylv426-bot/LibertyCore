using LibertyCore.Shared.Persistence;
using Npgsql;

namespace LibertyCore.Infrastructure.Postgres;

/// <summary>
/// Pooled <see cref="NpgsqlDataSource"/> registry store for <c>world_servers</c>.
/// </summary>
public sealed class PostgresWorldRegistry(NpgsqlDataSource dataSource)
{
    private const string Columns =
        "world_id, world_code, region_code, name, gateway_host, gateway_port, world_port, status, population";

    public async Task<IReadOnlyList<WorldServerEntity>> ListWorldServersAsync(CancellationToken cancellationToken = default)
    {
        await using NpgsqlCommand cmd = dataSource.CreateCommand($"SELECT {Columns} FROM world_servers ORDER BY world_id");
        await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var worlds = new List<WorldServerEntity>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            worlds.Add(Read(reader));
        }

        return worlds;
    }

    internal static async Task EnsureWorldExistsAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction tx,
        int worldId,
        int worldCode,
        CancellationToken cancellationToken)
    {
        await using var cmd = new NpgsqlCommand("""
            INSERT INTO world_servers (world_id, world_code, region_code, name, gateway_host, gateway_port, world_port, status, population)
            VALUES ($1, $2, 'AS', 'LibertyCore Local', '127.0.0.1', 10000, 11000, 'Good', 0)
            ON CONFLICT (world_id) DO NOTHING
            """, conn, tx);
        cmd.Parameters.AddWithValue(worldId);
        cmd.Parameters.AddWithValue(worldCode);
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static WorldServerEntity Read(NpgsqlDataReader r) => new()
    {
        WorldId = r.GetInt32(0),
        WorldCode = r.GetInt32(1),
        RegionCode = r.GetString(2),
        Name = r.GetString(3),
        GatewayHost = r.GetString(4),
        GatewayPort = r.GetInt32(5),
        WorldPort = r.GetInt32(6),
        Status = r.GetString(7),
        Population = r.GetInt32(8)
    };
}
