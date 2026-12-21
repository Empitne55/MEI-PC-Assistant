# Этап 10: автономная финальная QA и стабилизация

Дата: 2026-12-21
Ветка: `stage9/stabilization`
Базовый коммит: `7938b0c`
Публикаций, push, тегов и GitHub Releases на этом этапе не было.

## Что проверено

- чистая Release-сборка и Debug-сборка решения;
- все доступные unit-тесты через `tools/TestRunner`;
- self-test оборудования и каталога программ;
- проверка 12 разделов GUI через UI Automation (WPF);
- фоновый режим (`--background-check`) при выключенном мониторинге и трей-режим (`--tray`);
- статический аудит локализации, ключей ресурсов, обработки исключений и безопасности;
- компиляция self-contained установщика Inno Setup;
- реальная тихая установка RU/EN, повторная установка поверх существующей, удаление и проверка очистки (задача, автозагрузка, ключ удаления, ярлыки) после исправления Low integrity (см. ниже);
- повторный аудит Git history, CI-workflow, рабочего дерева и файлов на секреты.

## Исправленные дефекты

| Область | Найденная проблема | Исправление | Проверка |
|---|---|---|---|
| Оптимизация, групповое применение | `ApplyGroupAsync` и `RevertGroupAsync` игнорировали частичные ошибки и возвращали «успешно»/`verified=true` даже при сбоях | Подсчёт `failed`/`unverified`, возврат `OperationResult.Fail` при любых ошибках; добавлены локализованные сообщения | Новые тесты частичного применения и отката |
| Оптимизация, откат | Не проверялся результат `MarkRevertedAsync`; ошибка истории отката терялась | Результат проверяется, при ошибке возвращается `Fail` | Тест `Revert_reports_history_failure_after_restore` |
| Оптимизация, чтение исходного значения | Ошибка чтения реестра превращалась в `null`, из-за чего откат мог удалить значение вместо восстановления | `TryReadValue` с явной ошибкой; чтение и запись выполняются до записи; статус показывает ошибку | Тест неизвестного корня и логический аудит кода |
| Оптимизация, повреждённый бэкап | Повреждённое сериализованное значение могло привести к необработанному исключению | Значение валидируется до записи; при ошибке — отказ без изменения реестра | Тест `Revert_rejects_corrupted_backup_before_writing` |
| Настройки, язык/обновления | `SettingsViewModel` хранил устаревший снимок `AppSettings` и мог перезаписать фоновые настройки | Перед изменением и сохранением settings загружаются заново | Сборка + ревью; UI-проверка разделов |
| Фоновый мониторинг | `BackgroundViewModel` сохранял устаревший снимок settings, теряя изменения языка/обновлений | Свежая загрузка перед изменением и передача в scheduler/startup | Сборка + ревью |
| Команды UI | `AsyncRelayCommand` и `AsyncRelayCommand<T>` глотали исключения | Ошибка логируется через `Serilog.Log.Error` | Ревью + сборка |
| Оптимизация UI | Прямые операции `ApplyAllSafeAsync`/`RevertAllAsync` не перехватывали исключения | Добавлен `try/catch` с логированием и локализованным сообщением `Opt_OperationError` | Сборка + ревью |
| Обновление приложения | Общий таймаут 20 с мог обрывать скачивание установщика; при ошибке удалялся жёстко заданный временный путь | `Timeout.InfiniteTimeSpan` + отдельные linked-токены; фактический temp-файл удаляется во всех ветках | Сборка + ревью |
| Authenticode | Использовался устаревший API `X509Certificate.CreateFromSignedFile`, дававший `SYSLIB0057` | Проверка подписи оставлена на `WinVerifyTrust`; удалён устаревший вызов и ручное выделение памяти | Release build: 0 предупреждений |
| SQLite | Даты парсились через culture-sensitive `DateTime.Parse`; `MarkAppliedChangeRevertedAsync` молча игнорировал отсутствие записи | `InvariantCulture` + `RoundtripKind`; явные SELECT-колонки; при отсутствии записи выбрасывается `Backup_ChangeNotFound` | Новые тесты `SqliteAppDatabaseTests` |
| Локализация | Добавлены новые строки ошибок | Оба RESX-файла обновлены; `EN_KEYS=544`, `RU_KEYS=544`, расхождений нет | Статическая сверка ключей + `LocalizationTests` |

## Результаты проверок

### Сборка и тесты

- `dotnet clean` + `dotnet build -c Release --no-incremental`: **0 ошибок, 0 предупреждений**.
- Debug-сборка после правок: **0 ошибок, 0 предупреждений**.
- `tools/TestRunner` (Release): **PASSED: 78, FAILED: 0, SKIPPED: 6** (всего 84 теста).
- Пропущены только 6 тестов `RegistryTweakServiceTests`, которые пишут в изолированный HKCU-ключ:
  `Apply_records_backup_and_writes_value`, `Apply_backup_failure_prevents_write`,
  `Revert_restores_original_value`, `Revert_deletes_value_when_it_did_not_exist`,
  `Revert_reports_history_failure_after_restore`, `Revert_rejects_corrupted_backup_before_writing`.
  Причина: `UnauthorizedAccessException` при доступе к `HKEY_CURRENT_USER\Software\MeiPcAssistant\Tests\<guid>` из dotnet-процесса в песочнице DSH. Пропуски не считаются успешными; раннер печатает их отдельным счётчиком и именами.

### Функциональные проверки

- `--self-test --lang en`: успешно, `findings=0`, отчёт содержит секции Hardware/Devices/Windows/Findings/Startup.
- `--self-test-catalog --lang en`: встроенный каталог из 18 программ; `winget` из дочернего процесса недоступен (`exit code -1978335231`) — это ограничение среды, а не ошибка каталога.
- UI Automation: приложение запущено через WMI, окно `MEI PC Assistant`, найдено 12 разделов навигации; все 12 страниц открылись и ответили, суммарно извлечены локализованные тексты (от 32 до 1648 текстовых элементов на страницу), новых crash-логов нет.
- `--background-check --lang en` при `autoMonitoringEnabled=false`: процесс завершился с кодом 0, настройки не изменились.
- `--tray --lang en`: процесс остаётся запущенным с скрытым главным окном; после проверки остановлен.
- Фоновые/системные проверки: после тестов процессов `MeiPcAssistant*`, задачи `MeiPcAssistant-BackgroundCheck`, значений `HKCU\...\Run\MeiPcAssistant*` и `%LOCALAPPDATA%\MeiPcAssistant` не осталось.

### Установщик

- Inno Setup 6.7.3; сборка `installer/build.ps1 -Configuration Release` успешна.
- Артефакт: `artifacts/installer/MEI-PC-Assistant-Setup-0.1.0.exe`
  - размер: **53 715 384 байта**
  - SHA-256: **2BD5200FD8E01B85C160D0655B0ED2089363DB6BAD83C68770AF2A14E1265A50**
- Оригинальный установщик сохранён в `artifacts/installer-original/` и не перезаписывался; его SHA-256 остаётся `CA3B02DB7E43FFA5CB076EA5B898CFB2217E6697D786F639C1FDA22755EAC15D`.
- **Найденная и исправленная проблема Low integrity:** при запуске установщика из workspace DSH возникала ошибка `Невозможно создать папку "...\Temp\is-*.tmp". Ошибка 5: Отказано в доступе.`. Причина: файлы workspace наследуют Low mandatory integrity level (4096), и Windows запускает их с Low IL; такой процесс не может создавать каталоги в Medium `%TEMP%` (8192). Минимальный тестовый Inno Setup installer в workspace воспроизводил ту же ошибку, а его копия в `%TEMP%` устанавливалась успешно. Исправление: `installer/build.ps1` после сборки выполняет `icacls <installer> /setintegritylevel Medium`. Проверено, что WMI-запуск установщика из workspace после этого открывает интерактивный мастер (окно «Выберите язык установки») без Error 5.
- **Runtime-проверка после исправления:**
  - тихая установка EN `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LANG=english`: 280 файлов, нет `.pdb` и `is-*.tmp`, созданы ярлыки Пуск и uninstall-ключ, `InstallerLanguage=en`, `Inno Setup: Language=english`;
  - повторная установка поверх существующей — успешно (280 файлов);
  - тихая установка RU `/LANG=russian`: 280 файлов, `InstallerLanguage=ru`, `Inno Setup: Language=russian`, uninstall-ключ и ярлыки созданы;
  - удаление после создания временных `HKCU\...\Run\MeiPcAssistant`, `HKCU\...\Run\MeiPcAssistant-BackgroundCheck`, задачи `MeiPcAssistant-BackgroundCheck` и запуска приложения `--tray`: install-dir удалён, процессы приложения остановлены, Run-значения и задача удалены, uninstall-ключ и папка Пуск удалены, пустой `HKCU\Software\MeiPcAssistant` удалён (исправлено флагом `uninsdeletekeyifempty`), пользовательские `settings.json`, `mei.db` и тестовый marker сохранены;
  - интерактивный мастер после исправления открывает окно выбора языка (проверено, затем закрыт без установки).
- Не проверялось интерактивное прохождение всех страниц мастера мышью (проверены окно выбора языка и тихие сценарии установки/удаления).

## Безопасность и Git

- рабочее дерево: `git diff --check` без ошибок; в tracked-файлах и истории из 11 коммитов не найдено секретов/токенов/приватных ключей;
- в истории отсутствуют `.exe`, `.dll`, `.pdb`, `.log`, `.db`, архивы и дампы;
- `artifacts/` и пользовательские данные приложения не коммитятся;
- `.git-credentials` находится вне репозитория и не использовался/не печатался; перед публикацией рекомендуется отозвать старый PAT и выпустить новый fine-grained token с минимальными правами только на этот репозиторий;
- системы безопасности Windows, сеть, VPN и пользовательские настройки в ходе QA не изменялись; для проверки uninstaller временно создавались задача планировщика, значения HKCU Run, тестовые каталоги и ключи, все они удалены после проверки;
- GitHub Actions проверены чтением конфигурации, но не запускались. Остаточное замечание: actions используют major-теги (`actions/checkout@v4`, `actions/setup-dotnet@v4`), а не SHA-пины; это допустимо для текущего этапа, но для повышения защиты supply chain стоит закрепить SHA.

## Осознанные ограничения (не выдаются за проверенные)

- интерактивное прохождение всех страниц мастера установки мышью — не выполнялось; тихая установка RU/EN, переустановка, удаление и окно выбора языка проверены в DSH на Windows 11;
- Windows 10 физически не тестировалась; поддержка заявлена на уровне совместимых API;
- системный Windows toast не подключён (используется собственное уведомление + трей-баллон);
- приложение не создаёт системную точку восстановления Windows: используется собственная система бэкапов и отката (описано в `docs/09-windows-optimization.md`);
- 6 тестов записи HKCU пропускаются в песочнице; их выполнение нужно перепроверить на обычном Windows 11 вне DSH;
- GitHub Actions и подпись установщика Authenticode не запускались/не настроены;
- `winget` и Windows Update COM из дочерних процессов в песочнице недоступны, поэтому реальная проверка обновлений драйверов/установки программ ограничена.

## Изменённые файлы этапа 10

- `src/MeiPcAssistant.Infrastructure/Optimization/RegistryTweakService.cs`
- `src/MeiPcAssistant.Infrastructure/Data/SqliteAppDatabase.cs`
- `src/MeiPcAssistant.Infrastructure/Updates/GitHubAppUpdateService.cs`
- `src/MeiPcAssistant.Infrastructure/Windows/AuthenticodeVerifier.cs`
- `src/MeiPcAssistant.App/ViewModels/BackgroundViewModel.cs`
- `src/MeiPcAssistant.App/ViewModels/SettingsViewModel.cs`
- `src/MeiPcAssistant.App/ViewModels/OptimizationViewModel.cs`
- `src/MeiPcAssistant.App/ViewModels/ViewModelBase.cs`
- `src/MeiPcAssistant.App/ViewModels/Commands.cs`
- `src/MeiPcAssistant.Core/Resources/Strings.resx`
- `src/MeiPcAssistant.Core/Resources/Strings.ru.resx`
- `tests/MeiPcAssistant.Core.Tests/RegistryTweakServiceTests.cs`
- `tests/MeiPcAssistant.Core.Tests/SqliteAppDatabaseTests.cs` (новый)
- `README.md`, `README.en.md`, `docs/14-qa-report.md`
- `installer/MeiPcAssistant.iss`, `installer/build.ps1`
- `docs/12-installer-and-ci.md`, `docs/13-stage9-stabilization.md`, `CHANGELOG.md`
