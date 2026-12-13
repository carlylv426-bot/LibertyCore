using LibertyCore.Shared.Persistence;
using LibertyCore.Shared.World;

namespace LibertyCore.World;

/// <summary>
/// Watches <c>tools/data/*.json</c> (when <see cref="EmbeddedJsonCatalogLoader.DevOverrideDir"/> is active)
/// and hot-reloads the <see cref="WorldTemplateCatalog"/> in memory without disconnecting active players.
/// </summary>
public sealed class CatalogHotReloadService(
    ILogger<CatalogHotReloadService> logger,
    IGameDataRepository gameDataRepository,
    WorldSessionRegistry sessionRegistry) : BackgroundService
{
    private static readonly TimeSpan DebounceDelay = TimeSpan.FromMilliseconds(500);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (gameDataRepository is not EmbeddedJsonCatalogLoader loader ||
            string.IsNullOrWhiteSpace(loader.DevOverrideDir) ||
            !Directory.Exists(loader.DevOverrideDir))
        {
            logger.LogDebug("CatalogHotReloadService inactive (using embedded assembly catalog).");
            return;
        }

        string watchDir = loader.DevOverrideDir;
        using var watcher = new FileSystemWatcher(watchDir, "*.json")
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            IncludeSubdirectories = false,
            EnableRaisingEvents = true
        };

        using var triggerSignal = new SemaphoreSlim(0, 1);
        string? lastChangedFile = null;

        void OnChanged(object sender, FileSystemEventArgs e)
        {
            Volatile.Write(ref lastChangedFile, e.Name);
            if (triggerSignal.CurrentCount == 0)
            {
                try
                {
                    triggerSignal.Release();
                }
                catch (SemaphoreFullException)
                {
                }
            }
        }

        watcher.Changed += OnChanged;
        watcher.Created += OnChanged;
        watcher.Renamed += OnChanged;

        logger.LogInformation("CatalogHotReloadService watching {Dir}\\*.json for live catalog updates.", watchDir);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await triggerSignal.WaitAsync(stoppingToken).ConfigureAwait(false);
                // Debounce bursts (e.g., python tools/build_all.py writing multiple JSON files).
                await Task.Delay(DebounceDelay, stoppingToken).ConfigureAwait(false);
                while (triggerSignal.Wait(0))
                {
                }

                string fileName = Volatile.Read(ref lastChangedFile) ?? "*.json";
                try
                {
                    WorldTemplateCatalog catalog = await gameDataRepository
                        .ReloadWorldCatalogAsync(stoppingToken)
                        .ConfigureAwait(false);
                    RefreshActiveSessions(catalog);
                    logger.LogInformation(
                        "CatalogHotReloadService applied live update triggered by {File} (Skills={Skills}, Npcs={Npcs}, ActiveSessions={Sessions}).",
                        fileName,
                        catalog.Skills.Count,
                        catalog.Npcs.Count,
                        sessionRegistry.GetActiveSessions().Count);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "CatalogHotReloadService failed to reload after {File} changed.", fileName);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            watcher.EnableRaisingEvents = false;
            watcher.Changed -= OnChanged;
            watcher.Created -= OnChanged;
            watcher.Renamed -= OnChanged;
        }
    }

    internal void RefreshActiveSessions(WorldTemplateCatalog catalog)
    {
        foreach (WorldSessionRegistry.ActiveWorldSession active in sessionRegistry.GetActiveSessions())
        {
            lock (active.Session.SyncRoot)
            {
                active.Session.SkillTemplates = catalog.Skills;
            }
        }
    }
}
