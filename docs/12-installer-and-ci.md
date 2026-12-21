# Этап 8: установщик Inno Setup и GitHub CI

## Назначение

Этап добавляет автономный установщик и инфраструктуру проверки/сборки в GitHub.
Локальные изменения не отправляются в GitHub и релизы не публикуются без отдельного разрешения владельца.

## Установщик (`installer/`)

### Требования

- .NET 10 SDK;
- Inno Setup 6 (локально проверено на 6.7.3, `JRSoftware.InnoSetup`).

### Сборка

Из корня репозитория:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File installer/build.ps1
```

Скрипт:

1. читает `Version` из `Directory.Build.props`;
2. публикует self-contained приложение в `artifacts/publish/`;
3. запускает `ISCC.exe /DAppVersion=<version> installer/MeiPcAssistant.iss`;
4. снимает с готового установщика Low mandatory integrity level (`icacls <exe> /setintegritylevel Medium`) — в DSH-workspace файлы наследуют Low IL, из-за чего установщик не может писать в `%TEMP%` (Error 5).

Результат:

```text
artifacts/installer/MEI-PC-Assistant-Setup-<version>.exe
```

Каталог `artifacts/` исключён из git.

### Что делает установщик

- Inno Setup 6, `PrivilegesRequired=lowest`;
- установка в `{localappdata}\Programs\MEI PC Assistant`;
- архитектура x64;
- копирует self-contained публикацию без `.pdb`, а также `LICENSE` и `THIRD-PARTY-NOTICES.md`;
- создаёт ярлыки в меню Пуск и на рабочем столе (ярлык рабочего стола отмечен по умолчанию, его можно отключить в мастере);
- записывает выбранный язык в `HKCU\Software\MeiPcAssistant\InstallerLanguage`;
- после установки запускает приложение с `--lang <ru|en>` (кроме тихой установки);
- при установке поверх завершает процессы `MeiPcAssistant.App.exe` и `MeiPcAssistant.Elevated.exe`;
- удаление завершает процессы, удаляет задачу планировщика `MeiPcAssistant-BackgroundCheck`, значения автозагрузки `HKCU\...\Run\MeiPcAssistant` и `MeiPcAssistant-BackgroundCheck` и пустой ключ `HKCU\Software\MeiPcAssistant` (`uninsdeletekeyifempty`); если запись удалить не удалось (например, нет прав), показывает понятное локализованное сообщение;
- пользовательские данные приложения (`settings.json`, `mei.db`, история, отчёты) не удаляются автоматически.

### Локализация установщика

- `ShowLanguageDialog=yes` — выбор языка на первом экране;
- `UsePreviousLanguage=yes` — при обновлении предлагается ранее выбранный язык установщика;
- встроенные языки: `russian` и `english`;
- `[Code] GetAppLanguage` переводит язык Inno Setup в код приложения: `english` → `en`, иначе `ru`;
- выбранный язык передаётся приложению двумя способами:
  1. параметр `--lang <код>` при запуске после установки;
  2. значение `HKCU\Software\MeiPcAssistant\InstallerLanguage` — приложение использует его, если ещё нет пользовательской настройки.
- при смене языка в настройках приложения `SyncInstallerLanguage` обновляет `HKCU\Software\MeiPcAssistant\InstallerLanguage` и `Inno Setup: Language` в ключе удаления установщика, чтобы следующий запуск установщика показывал выбранный пользователем язык.

Приоритет языка в приложении:
`--lang` → `settings.json` → язык установщика → язык Windows (`ru` → `ru`, иначе `en`).
Для чистой установки без сохранённых настроек выбор в диалоге установщика передаётся через `--lang` и `InstallerLanguage`.
При обновлении ранее сохранённый выбор пользователя в `settings.json` сохраняется; `UsePreviousLanguage` согласован с ним через синхронизацию языка.

### Что проверено локально

- `installer/build.ps1`: publish self-contained прошёл успешно, каталоги `artifacts/publish` и `artifacts/installer` очищаются перед сборкой, версия проверяется на формат `major.minor.patch`, установщику выставляется Medium integrity label;
- Inno Setup успешно скомпилировал установщик с новой логикой установки/удаления;
- актуальный результат после этапа 11 и доработки драйверов: `artifacts/installer/MEI-PC-Assistant-Setup-0.1.0.exe`
  - размер: **54 411 047 байт**;
  - SHA-256: **`8C6C69318E357D64E25AD187D035D3A1E02D4DE730FDCC4EB4CA375B1D173790`**;
  - исходный установщик этапа 8 сохранён в `artifacts/installer-original/`: SHA-256 `CA3B02DB7E43FFA5CB076EA5B898CFB2217E6697D786F639C1FDA22755EAC15D`;
- сборка решения после изменений: **0 ошибок, 0 предупреждений** (устранены 23 `xUnit1031` и `SYSLIB0057`);
- тесты через `tools/TestRunner` (Release, после доработки драйверов): **PASSED 118, FAILED 0, SKIPPED 0**. Раннер теперь выполняет и `[Theory]`/`[InlineData]`; ранее они молча не запускались. Шесть HKCU-тестов ранее пропускались песочницей; после запуска вне неё их тестовый код был исправлен, добавлены тесты автозагрузки, мониторинга, сопоставления драйверов и теорий. Раннер отдельно показывает PASSED/FAILED/SKIPPED и не считает пропуск успехом.
- UI Automation после этапа 11: 11 разделов, переключение RU/EN и dark/light с сохранением; язык, тема и фоновый мониторинг находятся в «Настройках»; в «Сообществе» одна кнопка; в «Автозагрузке» реальные состояния записей и кнопки управления; дашборд и «Мониторинг» проверены после реального скана. После доработки драйверов/иконок проверены сайдбар (чёткий логотип, компактная версия) и раздел «Драйверы» (`qa-v7-main.png`, `qa-v7-drivers.png`);
- тихая установка EN и удаление проверены на сборке этапа 11 (SHA-256 `69FA557C…`) в среде DSH после снятия Low IL с установщика: 298 файлов, без `.pdb`, создаются ярлыки меню Пуск и рабочего стола, tray-процесс запускается; при удалении удаляются install-dir, uninstall-ключ и ярлыки, а пользовательские данные (`settings.json`, `mei.db`) сохраняются. Сценарии RU, задачи `MeiPcAssistant-BackgroundCheck`, Run-значений и переустановки поверх существующей проверялись ранее на сборке после Low-integrity fix; после добавления драйверов и иконок установщик пересобран, но runtime-установка не повторялась;
- интерактивный мастер после исправления Low IL открывает окно выбора языка без Error 5; интерактивная перепроверка после финальной пересборки с иконками не выполнялась.

### Что остаётся непроверенным

- интерактивное прохождение всех страниц мастера мышью (кроме окна выбора языка);
- установка на Windows 10 (физически не тестировалась);
- поведение обычного пользователя вне DSH-песочницы при установке из папки с Low integrity label (сборка через `installer/build.ps1` уже выставляет Medium);

Подробные результаты и ограничения этапа 10 — в `docs/14-qa-report.md`.

## GitHub Actions

Файлы добавлены локально, в GitHub ещё не отправлялись, Actions не запускались.

### `.github/workflows/build.yml`

Триггеры: `push` в `main`, `pull_request` в `main`, ручной `workflow_dispatch`.

Steps:

- checkout;
- setup .NET 10;
- restore;
- build Release;
- `dotnet test`;
- установка Inno Setup при необходимости (`choco install innosetup`);
- сборка установщика через `installer/build.ps1`;
- проверка точного имени установщика по версии из `Directory.Build.props` и генерация `SHA256SUMS.txt`;
- загрузка установщика и `SHA256SUMS.txt` как artifact.

### `.github/workflows/release.yml`

Только ручной запуск через `workflow_dispatch`.

Входные параметры:

- `version` — версия без префикса `v`, по умолчанию `0.1.0`;
- `tag` — тег, по умолчанию `v0.1.0`;
- `create_release` — по умолчанию `false`; создание GitHub Release только при явном `true`.

Workflow выполняет build/test, собирает установщик, формирует `SHA256SUMS.txt`, загружает artifact и создаёт GitHub Release только при `create_release=true`.

Исправлено на этапе 9:
- входные параметры `version` и `tag` передаются в shell через переменные окружения и проверяются на формат (тег обязан быть `v<version>`); исключена подстановка пользовательских значений в команды;
- используется точный путь `artifacts/installer/MEI-PC-Assistant-Setup-<version>.exe` вместо первого найденного EXE;
- права разделены: top-level и job `build` — `contents: read`, job `release` — `contents: write` и только после успешного build;
- релиз создаётся только явным ручным параметром `create_release=true`, содержимое строится из проверенного artifact.

## Безопасность и ограничения

- Секреты и токены в репозиторий не добавляются.
- Workflow использует встроенный `GITHUB_TOKEN` только в release job (по строке `GH_TOKEN`), отдельные секреты в репозиторий не добавляются.
- Публикация релиза требует ручного подтверждения параметром `create_release`.
- SHA-256 не является подписью издателя; подпись кода не настроена.
- Выполнение Actions в GitHub не подтверждено; это будет сделано после разрешения на отправку изменений.
