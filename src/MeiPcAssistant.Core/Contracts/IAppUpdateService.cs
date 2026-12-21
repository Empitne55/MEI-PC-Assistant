using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

/// <summary>Проверка обновлений приложения через GitHub Releases без автоматической установки.</summary>
public interface IAppUpdateService
{
    Task<AppUpdateCheckResult> CheckAsync(string currentVersion, CancellationToken ct = default);

    Task<AppUpdateDownloadResult> DownloadAndVerifyAsync(
        AppUpdateCheckResult update,
        IProgress<double>? progress = null,
        CancellationToken ct = default);

    bool LaunchInstaller(string installerPath, out string error);
}
