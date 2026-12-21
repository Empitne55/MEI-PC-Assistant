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
3. запускает `ISCC.exe /DAppVersion=<version> installer/MeiPcAssistant.iss`.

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
- создаёт ярлыки в меню Пуск (и необязательный ярлык на рабочем столе);
- записывает выбранный язык в `HKCU\Software\MeiPcAssistant\InstallerLanguage`;
- после установки запускает приложение с `--lang <ru|en>` (кроме тихой установки);
- удаление выполняет стандартный uninstaller Inno Setup; пользовательские данные приложения не удаляются.

### Локализация установщика

- `ShowLanguageDialog=yes` — выбор языка на первом экране;
- `UsePreviousLanguage=no` — выбор показывается при каждом запуске;
- встроенные языки: `russian` и `english`;
- `[Code] GetAppLanguage` переводит язык Inno Setup в код приложения: `english` → `en`, иначе `ru`;
- выбранный язык передаётся приложению двумя способами:
  1. параметр `--lang <код>` при запуске после установки;
  2. значение `HKCU\Software\MeiPcAssistant\InstallerLanguage` — приложение использует его, если ещё нет пользовательской настройки.

Приоритет языка в приложении:
`--lang` → `settings.json` → язык установщика → язык Windows (`ru` → `ru`, иначе `en`).
Выбор пользователя в настройках приложения сохраняется в `settings.json` и имеет приоритет над языком установщика.

### Что проверено локально

- `installer/build.ps1`: publish self-contained прошёл успешно;
- Inno Setup успешно скомпилировал установщик;
- результат: `artifacts/installer/MEI-PC-Assistant-Setup-0.1.0.exe`.
- сборка решения после изменений: **0 ошибок**, 24 предупреждения `xUnit1031` в тестовом проекте;
- тесты через `tools/TestRunner`: **77 passed, 0 failed** (4 теста записи в HKCU пропущены из-за ограничений sandbox).

### Что НЕ проверено end-to-end

- тихая установка и удаление установщика;
- фактическая запись и чтение `InstallerLanguage` из HKCU в реальной установке;
- передача языка из установщика в приложение после реальной установки;
- запуск установленного приложения после установки.

Эти пункты требуют отдельной проверки на обычной Windows-машине без ограничений sandbox.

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
- загрузка установщика как artifact.

### `.github/workflows/release.yml`

Только ручной запуск через `workflow_dispatch`.

Входные параметры:

- `version` — версия без префикса `v`, по умолчанию `0.1.0`;
- `tag` — тег, по умолчанию `v0.1.0`;
- `create_release` — по умолчанию `false`; создание GitHub Release только при явном `true`.

Workflow выполняет build/test, собирает установщик, формирует `SHA256SUMS.txt`, загружает artifact и создаёт GitHub Release только при `create_release=true`.

## Безопасность и ограничения

- Секреты и токены в репозиторий не добавляются.
- Workflow использует встроенный `GITHUB_TOKEN` только в release job.
- Публикация релиза требует ручного подтверждения параметром `create_release`.
- SHA-256 не является подписью издателя; подпись кода не настроена.
- Выполнение Actions в GitHub не подтверждено; это будет сделано после разрешения на отправку изменений.
