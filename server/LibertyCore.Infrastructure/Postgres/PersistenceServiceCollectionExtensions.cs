using LibertyCore.Infrastructure.Postgres;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LibertyCore.Shared.Persistence;

/// <summary>
/// Dependency injection registration helpers for LibertyCore PostgreSQL-only mutable runtime persistence
/// (<c>accounts</c>, <c>world_servers</c>, <c>characters</c>, <c>character_equipment</c>,
/// <c>character_inventory</c>, and <c>character_skills</c>) backed by a shared pooled <see cref="NpgsqlDataSource"/>.
/// </summary>
public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddLibertyCorePersistence(
        this IServiceCollection services,
        IConfiguration configuration,
        string? explicitPostgresConnectionString = null)
    {
        string? conn = ResolveConnectionString(configuration, explicitPostgresConnectionString);
        if (string.IsNullOrWhiteSpace(conn))
        {
            throw new InvalidOperationException(
                "PostgreSQL connection string is required (ConnectionStrings:DefaultConnection). " +
                "LibertyCore persists mutable runtime state strictly in PostgreSQL with no JSON file fallback.");
        }

        services.AddSingleton(_ => NpgsqlDataSource.Create(conn));
        services.AddSingleton<PostgresSchemaInitializer>();
        services.AddSingleton<PostgresAccountDirectory>();
        services.AddSingleton<PostgresWorldRegistry>();
        services.AddSingleton<PostgresGameplayStore>();
        services.AddSingleton<PostgresCharacterRepository>();
        services.AddSingleton<ICharacterRepository>(sp => sp.GetRequiredService<PostgresCharacterRepository>());

        return services;
    }

    public static string? ResolveConnectionString(IConfiguration configuration, string? explicitPostgresConnectionString = null) =>
        !string.IsNullOrWhiteSpace(explicitPostgresConnectionString)
            ? explicitPostgresConnectionString
            : FirstNonEmpty(
                configuration.GetConnectionString("DefaultConnection"),
                configuration.GetConnectionString("Postgres"),
                configuration.GetConnectionString("PostgreSQL"));

    private static string? FirstNonEmpty(params string?[] candidates)
    {
        foreach (string? candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
