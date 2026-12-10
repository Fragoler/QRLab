using CommunityToolkit.Mvvm.ComponentModel;
using Velopack;

namespace QRLab.View.ViewModels.Update;

/// <summary>
/// Velopack update feed: checked on startup, applied from the title bar banner on demand.
/// </summary>
public sealed partial class UpdateViewModel : ObservableObject
{
    private const string ReleaseUrl = "https://github.com/Fragoler/QRLab/releases/latest/download/";
    private const string SourceUrlVariable = "QRLAB_UPDATE_URL";
    private UpdateManager? manager;
    private UpdateInfo? update;

    [ObservableProperty] private bool _isUpdateAvailable;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _banner = "";

    public UpdateViewModel() => _ = CheckForUpdatesAsync();

    public async Task CheckForUpdatesAsync()
    {
        try
        {
            var url = Environment.GetEnvironmentVariable(SourceUrlVariable);
            manager = new UpdateManager(url is { Length: > 0 } ? url : ReleaseUrl);
            update = await manager.CheckForUpdatesAsync();
            if (update is null) return;
            IsUpdateAvailable = true;
            Banner = $"Доступна версия {update.TargetFullRelease} — нажмите, чтобы обновить";
        }
        catch
        {
            // Runs outside a Velopack layout (IDE, raw publish, headless tests) have no feed metadata; the banner stays hidden.
        }
    }

    public async Task ApplyAsync()
    {
        if (manager is null || update is null || IsBusy) return;
        try
        {
            IsBusy = true;
            Banner = $"Скачивание версии {update.TargetFullRelease}…";
            await manager.DownloadUpdatesAsync(update);
            Banner = "Установка обновления…";
            manager.ApplyUpdatesAndRestart(update);
        }
        catch (Exception error)
        {
            IsBusy = false;
            IsUpdateAvailable = true;
            Banner = $"Не удалось обновиться: {error.Message}";
        }
    }
}
