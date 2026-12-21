namespace MeiPcAssistant.Core.Models;

/// <summary>Пользовательские настройки приложения (хранятся в settings.json).</summary>
public sealed class AppSettings
{
    /// <summary>Код языка интерфейса: "ru" или "en". Пустая строка — язык ещё не выбирался.</summary>
    public string Language { get; set; } = "";
}
