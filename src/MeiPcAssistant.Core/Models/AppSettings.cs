namespace MeiPcAssistant.Core.Models;

/// <summary>Пользовательские настройки приложения (хранятся в settings.json).</summary>
public sealed class AppSettings
{
    /// <summary>Код языка интерфейса: "ru" или "en". Пустая строка — язык ещё не выбирался.</summary>
    public string Language { get; set; } = "";

    /// <summary>Оформление интерфейса: "dark" или "light".</summary>
    public string Theme { get; set; } = "dark";

    /// <summary>Автоматическая фоновая проверка обновлений драйверов включена.</summary>
    public bool AutoMonitoringEnabled { get; set; }

    /// <summary>Мониторинг временно приостановлен пользователем.</summary>
    public bool PauseMonitoring { get; set; }

    /// <summary>Режим расписания: off, daily, 1h, 3h, 6h, 12h, custom.</summary>
    public string ScheduleMode { get; set; } = "off";

    /// <summary>Время начала проверки (HH:mm).</summary>
    public string ScheduleStartTime { get; set; } = "12:00";

    /// <summary>Время окончания окна проверки (HH:mm). Равно началу — одна проверка.</summary>
    public string ScheduleEndTime { get; set; } = "12:00";

    /// <summary>Дни недели для режима custom: Mon..Sun.</summary>
    public List<string> ScheduleDays { get; set; } = new() { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

    /// <summary>Запускать фоновую проверку при входе в Windows.</summary>
    public bool RunCheckOnLogon { get; set; }

    /// <summary>Запускать приложение в трей при входе в Windows.</summary>
    public bool AutoStartWithWindows { get; set; }

    /// <summary>Кнопка закрытия окна сворачивает приложение в трей.</summary>
    public bool CloseToTray { get; set; } = true;

    /// <summary>Unix-время последней фоновой проверки.</summary>
    public long LastCheckUnix { get; set; }

    /// <summary>Количество найденных обновлений при последней проверке.</summary>
    public int LastCheckUpdateCount { get; set; }

    /// <summary>Результат последней проверки: ok / failed / пусто.</summary>
    public string LastCheckResult { get; set; } = "";

    /// <summary>Текст ошибки последней проверки.</summary>
    public string LastCheckError { get; set; } = "";

    /// <summary>Идентификаторы обновлений, о которых уже уведомляли.</summary>
    public List<string> NotifiedUpdateIds { get; set; } = new();

    /// <summary>Идентификаторы обновлений, которые пользователь игнорирует.</summary>
    public List<string> IgnoredUpdateIds { get; set; } = new();

    /// <summary>Unix-время, до которого уведомления отложены (snooze).</summary>
    public long SnoozeUntilUnix { get; set; }

    /// <summary>Версия, установка которой была запущена (для проверки после перезапуска).</summary>
    public string PendingUpdateVersion { get; set; } = "";

    /// <summary>Путь к загруженному установщику обновления.</summary>
    public string PendingUpdateInstallerPath { get; set; } = "";

    /// <summary>Unix-время запуска установщика обновления.</summary>
    public long PendingUpdateStartedUnix { get; set; }

    /// <summary>Результат последней попытки обновления: installed / failed / пусто.</summary>
    public string LastUpdateResult { get; set; } = "";

    /// <summary>Версия, к которой относился LastUpdateResult.</summary>
    public string LastUpdateVersion { get; set; } = "";
}
