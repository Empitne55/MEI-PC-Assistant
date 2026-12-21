using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

/// <summary>Автозагрузка приложения и фоновой проверки в HKCU\...\Run.</summary>
public interface IStartupRegistrationService
{
    StartupApplyResult Apply(AppSettings settings);
}
