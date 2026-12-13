using LibertyCore.Shared.Persistence;
using Npgsql;
using NpgsqlTypes;

namespace LibertyCore.Infrastructure.Postgres;

/// <summary>
/// Pooled <see cref="NpgsqlDataSource"/> directory store for <c>accounts</c>.
/// </summary>
public sealed class PostgresAccountDirectory(NpgsqlDataSource dataSource)
{
    private const string Columns =
        "account_id, account_guid, username, steam_id, auth_provider, session_token, session_expires_at, created_at, last_login_at";

    public async Task<AccountEntity> UpsertAccountAsync(
        string accountId,
        Guid accountGuid,
        string username,
        string? steamId,
        string authProvider,
        string? sessionToken,
        DateTimeOffset? sessionExpiresAt,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await using NpgsqlCommand cmd = dataSource.CreateCommand($"""
            INSERT INTO accounts ({Columns})
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $8)
            ON CONFLICT (account_id) DO UPDATE SET
                username = EXCLUDED.username,
                steam_id = COALESCE(NULLIF(EXCLUDED.steam_id, ''), accounts.steam_id),
                auth_provider = EXCLUDED.auth_provider,
                session_token = COALESCE(EXCLUDED.session_token, accounts.session_token),
                session_expires_at = CASE WHEN EXCLUDED.session_token IS NOT NULL THEN EXCLUDED.session_expires_at ELSE accounts.session_expires_at END,
                last_login_at = EXCLUDED.last_login_at
            RETURNING {Columns}
            """);

        cmd.Parameters.AddWithValue(accountId);
        cmd.Parameters.AddWithValue(accountGuid);
        cmd.Parameters.AddWithValue(username);
        cmd.Parameters.Add(NullableText(steamId));
        cmd.Parameters.AddWithValue(authProvider);
        cmd.Parameters.Add(NullableText(sessionToken));
        cmd.Parameters.Add(NullableTimestamp(sessionExpiresAt));
        cmd.Parameters.AddWithValue(NpgsqlDbType.TimestampTz, now);

        await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        return Read(reader);
    }

    public async Task<AccountEntity?> FindByAccountIdAsync(string accountId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlCommand cmd = dataSource.CreateCommand($"SELECT {Columns} FROM accounts WHERE account_id = $1");
        cmd.Parameters.AddWithValue(accountId);
        await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Read(reader) : null;
    }

    internal static async Task EnsureAccountExistsAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction tx,
        string accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var cmd = new NpgsqlCommand("""
            INSERT INTO accounts (account_id, account_guid, username, auth_provider, created_at, last_login_at)
            VALUES ($1, $2, $3, 'local', $4, $4)
            ON CONFLICT (account_id) DO NOTHING
            """, conn, tx);
        cmd.Parameters.AddWithValue(accountId);
        cmd.Parameters.AddWithValue(Guid.TryParse(accountId, out Guid parsed) ? parsed : Guid.NewGuid());
        cmd.Parameters.AddWithValue(accountId);
        cmd.Parameters.AddWithValue(NpgsqlDbType.TimestampTz, now);
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static AccountEntity Read(NpgsqlDataReader r) => new()
    {
        AccountId = r.GetString(0),
        AccountGuid = r.GetGuid(1),
        Username = r.GetString(2),
        SteamId = r.IsDBNull(3) ? null : r.GetString(3),
        AuthProvider = r.GetString(4),
        SessionToken = r.IsDBNull(5) ? null : r.GetString(5),
        SessionExpiresAt = r.IsDBNull(6) ? null : new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(6), DateTimeKind.Utc)),
        CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(7), DateTimeKind.Utc)),
        LastLoginAt = new DateTimeOffset(DateTime.SpecifyKind(r.GetDateTime(8), DateTimeKind.Utc))
    };

    private static NpgsqlParameter NullableText(string? value) =>
        new() { Value = (object?)value ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text };

    private static NpgsqlParameter NullableTimestamp(DateTimeOffset? value) =>
        new() { Value = (object?)value ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.TimestampTz };
}
