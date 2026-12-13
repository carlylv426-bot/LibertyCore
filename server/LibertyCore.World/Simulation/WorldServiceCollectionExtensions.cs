using LibertyCore.Shared.Persistence;
using LibertyCore.World.Configuration;
using LibertyCore.World.Handlers;
using LibertyCore.World.Networking;
using LibertyCore.World.Simulation;
using LibertyCore.World.Spatial;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LibertyCore.Shared.World;

/// <summary>
/// Registers shared World simulation, AoI grid, and multi-port TCP services.
/// </summary>
public static class WorldServiceCollectionExtensions
{
    public static IServiceCollection AddLibertyCoreWorldCore(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<WorldOptions>(options =>
        {
            IConfigurationSection section = configuration.GetSection(WorldOptions.SectionName);
            if (!section.Exists())
                return;

            if (int.TryParse(section[nameof(WorldOptions.TickRateHz)], out int tickRateHz))
                options.TickRateHz = tickRateHz;
            if (float.TryParse(section[nameof(WorldOptions.AoiCellSize)], out float aoiCellSize))
                options.AoiCellSize = aoiCellSize;
            if (!string.IsNullOrWhiteSpace(section[nameof(WorldOptions.BindAddress)]))
                options.BindAddress = section[nameof(WorldOptions.BindAddress)]!;
            if (int.TryParse(section[nameof(WorldOptions.TutorialListenPort)], out int tutorialPort))
                options.TutorialListenPort = tutorialPort;
            if (int.TryParse(section[nameof(WorldOptions.OpenWorldListenPort)], out int openWorldPort))
                options.OpenWorldListenPort = openWorldPort;
            if (int.TryParse(section[nameof(WorldOptions.MaxPacketPayloadBytes)], out int maxPacket))
                options.MaxPacketPayloadBytes = maxPacket;
            if (int.TryParse(section[nameof(WorldOptions.ReadBufferSize)], out int readBuf))
                options.ReadBufferSize = readBuf;

            IConfigurationSection directSection = section.GetSection(nameof(WorldOptions.DirectClientPorts));
            if (directSection.Exists())
            {
                List<int> directPorts = [];
                foreach (IConfigurationSection child in directSection.GetChildren())
                {
                    if (int.TryParse(child.Value, out int p))
                        directPorts.Add(p);
                }

                options.DirectClientPorts = [.. directPorts];
            }
        });

        services.AddSingleton<IGameDataRepository>(sp =>
        {
            string? devOverrideDir = configuration["World:DevDataOverrideDir"];
            string? envName = configuration["DOTNET_ENVIRONMENT"]
                ?? configuration["ASPNETCORE_ENVIRONMENT"]
                ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            bool isDevelopment = string.Equals(envName, "Development", StringComparison.OrdinalIgnoreCase);
#if DEBUG
            if (string.IsNullOrWhiteSpace(envName))
            {
                isDevelopment = true;
            }
#endif

            ILogger<EmbeddedJsonCatalogLoader> logger =
                sp.GetRequiredService<ILogger<EmbeddedJsonCatalogLoader>>();

            return new EmbeddedJsonCatalogLoader(
                devDataOverrideDir: devOverrideDir,
                isDevelopment: isDevelopment,
                infoLogger: msg => logger.LogInformation("{Message}", msg),
                warnLogger: msg => logger.LogWarning("{Message}", msg));
        });

        services.AddSingleton<AoiGrid>();
        services.AddSingleton<WorldSessionRegistry>();
        services.AddSingleton<EquipmentAndWeaponHandler>();
        services.AddSingleton<TutorialDirector>();
        services.AddSingleton<CombatAndSkillEngine>();
        services.AddSingleton<NpcAiAndPhysicsEngine>();
        services.AddSingleton<WorldPacketRouter>();
        services.AddSingleton<WorldTcpServerEngine>();
        services.AddSingleton<WorldSimulationEngine>();
        return services;
    }
}
