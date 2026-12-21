# MEI PC Assistant — локализация RU/EN (этап 1)

Дата: 2026-12-21. Статус: реализовано и проверено локально.

## Что сделано

- Продукт и решение переименованы в MEI PC Assistant / MeiPcAssistant.
- Реализована полная локализация интерфейса на русский и английский языки.
- Реализовано переключение языка в разделе «Настройки» без перезапуска приложения.
- Выбранный язык сохраняется в `settings.json` и восстанавливается при следующем запуске.
- При первом запуске язык определяется по языку Windows (`ru` → русский, остальные → английский).
- Добавлен параметр командной строки `--lang <ru|en>` для передачи языка из установщика.
- Даты, числа, размеры файлов и системные подписи форматируются с учётом выбранной культуры.

## Архитектура локализации

- `src/MeiPcAssistant.Core/Resources/Strings.resx` — английские строки (нейтральный ресурс).
- `src/MeiPcAssistant.Core/Resources/Strings.ru.resx` — русские строки (satellite-ресурс).
- `src/MeiPcAssistant.Core/Localization/LocalizationManager.cs` — синглтон:
  - индексатор `this[string key]`, методы `Get`, `Format`, `TryGet`;
  - `SetLanguage`, `Initialize`, `DetectSystemLanguage`, `NormalizeLanguageCode`;
  - событие `LanguageChanged` и уведомления `PropertyChanged` для обновления привязок WPF;
  - установка `CurrentCulture`, `CurrentUICulture`, `DefaultThreadCurrentCulture`.
- `src/MeiPcAssistant.App/Localization/LocExtension.cs` — XAML-разметка для привязки к строкам.
- `src/MeiPcAssistant.App/Localization/Converters.cs` — локализованные подписи перечислений и форматов.
- `src/MeiPcAssistant.Core/Models/AppSettings.cs` — сохранённый язык.
- `src/MeiPcAssistant.Infrastructure/Settings/JsonSettingsService.cs` — чтение/запись `settings.json`.
- Инфраструктурные сообщения (твики, отчёты, рекомендации, бэкап, сканирование) также используют ресурсы.

## Порядок выбора языка

1. `--lang ru` или `--lang en` из командной строки.
2. Сохранённый язык в `settings.json`.
3. Язык Windows: `ru` → `ru`, иначе `en`.

Нормализация сводит коды вида `ru-RU` к `ru`, `en-US` к `en`.

## Проверка

- Сборка решения: успешно, 0 ошибок. Остаются 10 предупреждений xUnit1031 в старых тестах (блокирующие вызовы задач).
- Unit-тесты: 34 пройдено, 0 провалено; 4 теста записи в HKCU пропущены, так как в текущей песочнице процессу dotnet запрещена запись в HKCU.
- Тесты локализации проверяют совпадение 242 ключей в `en`/`ru`, отсутствие кириллицы в английских строках (кроме `Language_Russian`), загрузку русского satellite-ресурса, `NormalizeLanguageCode`, `TryGet`.
- Headless self-test с `--lang en`: завершился с кодом 0, отчёт сформирован на английском.
- GUI smoke-тест с `--lang ru`: окно открылось, заголовок `MEI PC Assistant`, `settings.json` сохранил `"language": "ru"`, новых crash-логов нет.

## Ограничения

- Установщик Inno Setup и его первый экран выбора языка ещё не реализованы; CLI-параметр `--lang` для передачи языка уже готов.
- Windows 10 поддерживается на уровне совместимых API, физическая проверка на Windows 10 ещё не проводилась.
- Локализация системных данных, приходящих из WMI (например, поле `Caption` ОС), зависит от языка самой Windows и не является строкой приложения.
