using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

/// <summary>Хранение пользовательских настроек приложения.</summary>
public interface ISettingsService
{
    AppSettings Load();
    void Save(AppSettings settings);
}
