# Этап 10: автономная финальная QA и стабилизация

Дата: 2026-12-21
Ветка: `stage9/stabilization`
Базовый коммит: `7938b0c`
Публикаций, push, тегов и GitHub Releases на этом этапе не было.

> Исторические числа ниже (90 тестов, установщик 54 046 058 / `97958B3B…`) относятся
> к этапу 10. После исправления `TestRunner` (он не запускал `[Theory]`), этапа 11 и
> доработки установки драйверов актуальные результаты были — **118 тестов** и установщик
> `8C6C6931…` (54 411 047 байт); см. раздел «Дополнение Stage 11» в конце документа.
> Для версии 0.1.1 актуальны `docs/16-driver-center.md` и
> `docs/17-release-0.1.1-final-report.md` (135 тестов, драйверный центр,
> финальный установщик).

## Что проверено

- чистая Release-сборка и Debug-сборка решения;
- все доступные unit-тесты через `tools/TestRunner`;
- self-test оборудования и каталога программ;
- проверка разделов GUI через UI Automation (WPF): 12 на этапе 10, 11 после переноса фоновых настроек в «Настройки»;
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
- `tools/TestRunner` (Release, финальная проверка): **PASSED: 90, FAILED: 0, SKIPPED: 0** (всего 90 тестов).
- Шесть тестов `RegistryTweakServiceTests` ранее пропускались в песочнице DSH. После запуска на обычном Windows-аккаунте они выявили дефекты тестового кода (`Registry.GetValue("HKCU\\...")` и порядок подготовки corrupted-backup теста); тесты исправлены, теперь все 90 тестов выполняются и проходят (84 теста этапа 10 + 5 `StartupApprovalTests` + 2 `AutostartServiceTests` с одним HKCU-тестом; в раннере он выполняется на изолированном ключе). Раннер по-прежнему раздельно выводит PASSED/FAILED/SKIPPED и не считает пропуск успехом.

### Функциональные проверки

- `--self-test --lang en`: успешно, `findings=0`, отчёт содержит секции Hardware/Devices/Windows/Findings/Startup.
- `--self-test-catalog --lang en`: встроенный каталог из 18 программ; `winget` из дочернего процесса недоступен (`exit code -1978335231`) — это ограничение среды, а не ошибка каталога.
- UI Automation: приложение запущено через WMI, окно `MEI PC Assistant`, на этапе 10 найдено 12 разделов навигации, все 12 страниц открылись и ответили; после доработки UI — 11 разделов (фоновые настройки перенесены в «Настройки»), новых crash-логов нет.
- `--background-check --lang en` при `autoMonitoringEnabled=false`: процесс завершился с кодом 0, настройки не изменились.
- `--tray --lang en`: процесс остаётся запущенным с скрытым главным окном; после проверки остановлен.
- Фоновые/системные проверки: после тестов процессов `MeiPcAssistant*`, задачи `MeiPcAssistant-BackgroundCheck`, значений `HKCU\...\Run\MeiPcAssistant*` и `%LOCALAPPDATA%\MeiPcAssistant` не осталось.

### Установщик

- Inno Setup 6.7.3; сборка `installer/build.ps1 -Configuration Release` успешна.
- Артефакт: `artifacts/installer/MEI-PC-Assistant-Setup-0.1.0.exe`
  - размер: **54 046 058 байт**
  - SHA-256: **97958B3BA1C092E37DAD44F583A4AE8D7231B4835CDFC34325A01AD1AFA4D98A**
- Оригинальный установщик сохранён в `artifacts/installer-original/` и не перезаписывался; его SHA-256 остаётся `CA3B02DB7E43FFA5CB076EA5B898CFB2217E6697D786F639C1FDA22755EAC15D`.
- **Найденная и исправленная проблема Low integrity:** при запуске установщика из workspace DSH возникала ошибка `Невозможно создать папку "...\Temp\is-*.tmp". Ошибка 5: Отказано в доступе.`. Причина: файлы workspace наследуют Low mandatory integrity level (4096), и Windows запускает их с Low IL; такой процесс не может создавать каталоги в Medium `%TEMP%` (8192). Минимальный тестовый Inno Setup installer в workspace воспроизводил ту же ошибку, а его копия в `%TEMP%` устанавливалась успешно. Исправление: `installer/build.ps1` после сборки выполняет `icacls <installer> /setintegritylevel Medium`. Проверено, что WMI-запуск установщика из workspace после этого открывает интерактивный мастер (окно «Выберите язык установки») без Error 5.
- **Runtime-проверка финальной сборки (EN и RU):**
  - тихая установка EN: 298 файлов, `.pdb` отсутствуют, `DisplayName=MEI PC Assistant`, `Version=0.1.0`, `Inno Setup: Language=english`, `InstallerLanguage=en`; созданы ярлыки меню Пуск и рабочего стола;
  - тихая установка RU: 298 файлов, `.pdb` отсутствуют, `Inno Setup: Language=russian`, `InstallerLanguage=ru`; созданы ярлыки меню Пуск и рабочего стола;
  - `.lnk` рабочего стола указывает на `MeiPcAssistant.App.exe` и использует встроенную иконку приложения (проверено через `IconLocation` и извлечение иконки из установленного exe);
  - удаление EN и RU: install-dir, uninstall-ключ, ярлык рабочего стола и папка Пуск удалены; пользовательские `settings.json`, `mei.db` и marker в EN-проверке не изменились. Пустой `HKCU\Software\MeiPcAssistant` остался только из-за пустого подключа `Tests`, созданного тестами, а не установщиком;
  - сценарии с задачей `MeiPcAssistant-BackgroundCheck`, Run-значениями и переустановкой поверх существующей проверялись ранее на сборке после Low-integrity fix (280 файлов, без ярлыка рабочего стола по умолчанию); логика очистки установщика при этом не менялась;
  - интерактивный мастер открывал окно выбора языка без Error 5 после Low-integrity fix; на финальной пересборке интерактивный мастер не перепроверялся, тихие сценарии проверены.

### Дополнение после замечаний пользователя: читаемость UI и иконки

- Причина невидимого текста в выпадающих списках: в `Themes/Styles.xaml` не было стилей `ComboBox`/`ComboBoxItem`/`TextBox`, поэтому WPF использовал системный светлый фон с унаследованным светлым `Foreground` из тёмной темы. Добавлены тёмные шаблоны; у `Secondary` восстановлена иерархия через `BasedOn` implicit `TextBlock`, поэтому длинные подписи переносятся.
- Добавлены `src/MeiPcAssistant.App/Assets/app.ico` и `tray.ico` (из фирменного логотипа): `ApplicationIcon` и WPF `Resource` в `MeiPcAssistant.App.csproj`, `Icon` окна, загрузка tray-иконки из pack URI с fallback, `SetupIconFile`/`UninstallDisplayIcon` и иконки ярлыков в `installer/MeiPcAssistant.iss`. Ярлык рабочего стола теперь отмечен по умолчанию.
- UI Automation (RU): разделы Settings и Automatic scanning, ComboBox языка и расписания открываются, все пункты читаемы; скриншоты `artifacts/qa-ui-settings-open.png`, `qa-ui-background-open.png`, `qa-ui-settings-english.png` (артефакты вне git). Переключение языка через UI доводит навигацию до EN;
- Проверка после доработки: Release **0 ошибок / 0 предупреждений**, `tools/TestRunner` — **PASSED 90, FAILED 0, SKIPPED 0** (исправлены 6 тестов `RegistryTweakServiceTests`, которые раньше не запускались в песочнице; добавлены 7 тестов автозагрузки), установщик пересобран: **54 046 058 байт, SHA-256 `97958B3BA1C092E37DAD44F583A4AE8D7231B4835CDFC34325A01AD1AFA4D98A`**;
- Проверено: EN/RU тихая установка и удаление, ярлыки Пуск/рабочий стол, встроенная иконка exe, сохранение пользовательских данных; tray-процесс запускается и остаётся жив, обе иконки подтверждены в `.g.resources` (прямой поиск иконки в скрытой области трея через UIA не дал результата — не считается доказательством).

### Дополнение после доработки: темы, автозагрузка и перенос фоновых настроек

- **Сообщество:** оставлена одна кнопка «Открыть сообщество»; шаблоны и копирование в буфер удалены из UI и ViewModel; устаревший текст приватности про шаблоны заменён в обоих RESX.
- **Автоматическое сканирование:** отдельная вкладка удалена; настройки фонового мониторинга и трея перенесены в «Настройки» (карточка «Фоновый мониторинг и трей»). Навигация сократилась с 12 до 11 разделов.
- **Автозагрузка:** добавлено включение/выключение записей через `StartupApproved` (`Run`, `Run32`, `StartupFolder`), чтение фактического состояния (`02/06` — включено, `03` — выключено) и кнопки «Включить/Выключить». Записи `Run`/`StartupFolder` не удаляются; HKCU-записи переключаются без прав администратора, HKLM/общие — через привилегированный модуль (добавлен `Binary`-режим elevated-помощника). Добавлены `StartupApproval` и тесты `StartupApprovalTests` (5), `AutostartServiceTests` (2, HKCU-тест работает в изолированном ключе).
- **Оформление:** добавлены светлая и тёмная темы (`ThemeManager`, `AppSettings.Theme`), переключатель «Настройки → Оформление»; тема применяется на лету и сохраняется. Добавлены стили `CheckBox`/переключателей, карточек и кнопок, обновлён сайдбар с фирменной иконкой, добавлены градиентные акценты; brush-ссылки переведены на `DynamicResource`, страницы приведены к единому виду.
- **Проверки:** Release clean build — **0 ошибок / 0 предупреждений**; `tools/TestRunner` — **PASSED 90, FAILED 0, SKIPPED 0**. UI Automation: 11 разделов; Settings содержит язык, тему и фоновый мониторинг; Community — одна кнопка; Autostart показывает фактические состояния записей (SecurityHealth/Libre Panel включены, OneDrive/Edge/Steam/Discord выключены); переключение темы через UI сохраняет `"theme": "light"`, перезапуск применяет сохранённую тему. Скриншоты: `artifacts/qa-v2-community.png`, `qa-v2-autostart.png`, `qa-v2-settings-light.png`, `qa-v3-main-dark.png`, `qa-v3-main-light.png`, `qa-v3-settings-light.png` (вне git).
- **Новый установщик:** `artifacts/installer/MEI-PC-Assistant-Setup-0.1.0.exe` — **54 046 058 байт**, SHA-256 **`97958B3BA1C092E37DAD44F583A4AE8D7231B4835CDFC34325A01AD1AFA4D98A`**. Runtime-проверка установки/удаления для этой пересборки не повторялась; проверена предыдущая сборка, изменения касаются UI/ядра, установщик пересобран.
- **Ограничения:** переключение HKLM-записей автозагрузки через UAC и интерактивное нажатие кнопок в Autostart не проверялись автоматически; HKCU-логика покрыта тестами в изолированном ключе.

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
- 6 тестов записи HKCU ранее пропускались в песочнице; после исправления тестового кода все 84 теста этапа 10 выполнены и прошли на обычном Windows 11 вне DSH; после доработки UI/автозагрузки итог — 90 из 90;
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
- `src/MeiPcAssistant.App/Assets/app.ico`, `src/MeiPcAssistant.App/Assets/tray.ico` (новые)
- `src/MeiPcAssistant.App/Themes/Styles.xaml`, `src/MeiPcAssistant.App/MainWindow.xaml`, `src/MeiPcAssistant.App/TrayIconService.cs`, `src/MeiPcAssistant.App/MeiPcAssistant.App.csproj`
- `tests/MeiPcAssistant.Core.Tests/RegistryTweakServiceTests.cs`
- `tests/MeiPcAssistant.Core.Tests/SqliteAppDatabaseTests.cs` (новый)
- `README.md`, `README.en.md`, `docs/14-qa-report.md`
- `installer/MeiPcAssistant.iss`, `installer/build.ps1`
- `docs/12-installer-and-ci.md`, `docs/13-stage9-stabilization.md`, `CHANGELOG.md`
- `src/MeiPcAssistant.App/Themes/ThemeManager.cs` (новый), `src/MeiPcAssistant.App/Views/SettingsPage.xaml`, `CommunityPage.xaml`, `BackgroundPage.xaml`, `AutostartPage.xaml`, `src/MeiPcAssistant.App/Localization/Converters.cs`
- `src/MeiPcAssistant.Core/Autostart/StartupApproval.cs` (новый), `src/MeiPcAssistant.Core/Contracts/IAutostartService.cs`, `src/MeiPcAssistant.Core/Models/AppSettings.cs`, `AutostartEntry.cs`, `src/MeiPcAssistant.Infrastructure/Autostart/AutostartService.cs`, `src/MeiPcAssistant.Elevated/Program.cs`
- `tests/MeiPcAssistant.Core.Tests/StartupApprovalTests.cs`, `AutostartServiceTests.cs` (новые)

## Дополнение Stage 11: дизайн-система, мониторинг и дашборд

Дата: 2026-12-21. Ветка: `stage11/premium-ui`, базовый коммит `66de375`.
Push, теги и GitHub Releases не выполнялись.

### Что изменено

- Создана дизайн-система в `src/MeiPcAssistant.App/Resources/`: `Colors.xaml` (примитивные
  цвета), `Theme.Dark.xaml`/`Theme.Light.xaml` (28 семантических кистей), `Typography.xaml`,
  `Spacing.xaml`, `Cards.xaml`, `Buttons.xaml`, `Inputs.xaml`, `Navigation.xaml`,
  `Tables.xaml`, `Charts.xaml`, `Dialogs.xaml`, `Monitoring.xaml`.
  `ThemeManager` переключает словари темы на лету; выбор хранится в `AppSettings.Theme`.
  Все brush-ссылки в XAML переведены на `DynamicResource`; добавлены светлая тема,
  стили `CheckBox`, `ComboBox`, карточек, кнопок и таблиц.
- Создан `Controls/PageHeader.xaml`; все 11 страниц используют единый заголовок с иконкой.
  `MainWindow` переработан: шапка приложения, верхняя панель с названием раздела,
  индикатором «Локальный режим» и кнопкой темы, боковая панель с фирменной иконкой.
  Системная строка заголовка окрашивается через `DwmSetWindowAttribute`.
- Дашборд «Главная» (`HomeViewModel`/`HomePage`) показывает приветствие, время последнего
  сканирования, статус и профиль питания, четыре карточки состояния ПК, последние действия
  из SQLite, рекомендации из фактических находок и быстрые переходы. Дашборд обновляется
  после сканирования.
- `MonitoringViewModel` переработан: 7 категорий (Обзор, Процессор, Видеокарта, Память,
  Накопители, Сеть, Доп. датчики), 60-секундные графики (`Controls/LineChart`), реальные
  показания сенсоров LHM, отсутствующие значения не подменяются. Чистая логика вынесена
  в `Core/Monitoring/MonitoringRules.cs` и покрыта тестами.
- `HistoryPage` получила карточки и пустые состояния; список сканов обновляется после
  сканирования и при переходе на вкладку.
- `tools/TestRunner`: добавлена поддержка `[Theory]`/`[InlineData]` с приведением
  аргументов к типам параметров. Раньше Theory-тесты молча не выполнялись.
- Имена CPU/GPU из WMI обрезаются от хвостовых пробелов; на дашборде используются
  компактные подписи. RESX RU/EN синхронизированы (692 ключа).
- Установка драйверов через Windows Update с подтверждением «Да/Нет» и UAC; устройства
  без драйвера показывают «Драйвер не установлен», ищется совместимое обновление по
  Hardware ID/вендору, результат передаётся через ProgramData + nonce. На текущем ПК
  отсутствующих драйверов нет, поэтому реальный UAC-цикл установки не проверялся.
- В сайдбаре используется чёткий `brand-logo.png`, плашка версии компактная.

### Проверки

- `dotnet clean -c Release` + `dotnet build MeiPcAssistant.slnx -c Release --no-restore --no-incremental`:
  **0 ошибок, 0 предупреждений**.
- `tools/TestRunner` Release: **PASSED: 118, FAILED: 0, SKIPPED: 0** (включая
  `MonitoringRulesTests`, `DriverMatcherTests`, `StartupApprovalTests`, HKCU-тесты и все прежние тесты).
- UI Automation (Windows 11, обычный пользователь): 11 разделов навигации; переключение
  языка RU/EN и темы dark/light с сохранением после перезапуска; все 11 страниц открываются;
  реальный скан ПК; после скана дашборд показывает Ryzen 5 8400F, RTX 4060, 32 ГБ и
  накопители, «История» показывает запись скана; мониторинг запускается и строит графики;
  переключение внутренних категорий мониторинга работает. Скриншоты — в `docs/15`.
- Финальный установщик: `artifacts/installer/MEI-PC-Assistant-Setup-0.1.0.exe`
  - размер: **54 411 047 байт**;
  - SHA-256: **`8C6C69318E357D64E25AD187D035D3A1E02D4DE730FDCC4EB4CA375B1D173790`**;
  - исходный установщик этапа 8 не перезаписывался: `CA3B02DB7E43FFA5CB076EA5B898CFB2217E6697D786F639C1FDA22755EAC15D`.
- Runtime-проверка установщика этапа 11 (EN, silent): 298 файлов, 0 `.pdb`, ярлыки Пуск
  и рабочего стола созданы, tray-процесс запускается; после `unins000.exe` удалены
  install-dir, uninstall-ключ, ярлыки и папка Пуск, пользовательские данные не изменились.
  RU-сценарий, задача `MeiPcAssistant-BackgroundCheck`, Run-значения и переустановка
  проверялись на сборке после Low-integrity fix. После добавления драйверов и иконок
  установщик пересобран; его runtime-установка не повторялась (Debug-приложение и
  раздел «Драйверы» проверены через UI Automation).

### Ограничения

- отдельных сюжетных анимаций нет: используются нативные переходы состояний WPF;
- Windows 10 физически не тестировалась;
- HKLM-переключение автозагрузки через UAC и прямое нажатие кнопок в скрытой области трея
  автоматически не проверялись; HKCU-логика покрыта тестами;
- `winget` и Windows Update COM в песочнице недоступны; восстановление точки Windows
  не реализовано (используются собственные бэкапы);
- установка драйвера через UAC/WUA требует реального административного входа и
  отсутствующего драйвера; на текущем ПК таких драйверов нет, сценарий покрыт только
  unit-тестами сопоставления и проверкой сборки/запуска приложения;
- GitHub Actions и подпись установщика не запускались; действия остаются на major-тегах.
