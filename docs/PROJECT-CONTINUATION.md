# MEI PC Assistant: заметки для продолжения работы

Дата: 2026-12-22
Версия: **0.1.2**

## Текущее состояние

- Репозиторий: `Empitne55/MEI-PC-Assistant` (публичный, MIT).
- Текущий публичный релиз: `v0.1.2` (исправление загрузки AMD, дубля текста ASUS
  и нумерации 1.0.1 → 0.1.1 → 0.1.2):
  `https://github.com/Empitne55/MEI-PC-Assistant/releases/tag/v0.1.2`.
- Предыдущие публичные релизы: `v0.1.1` и `v0.1.0`.
- Ветка подготовки исправления: `release/0.1.2` (влита в `main`).
- Локальная резервная копия вне репозитория:
  `C:\Users\lebus\OneDrive\Documents\deepseek-harness\backups\mei-pc-assistant-0.1.2-20261222-002509`.
  Старые копии `mei-pc-assistant-1.0.1-20261221-204347` и
  `mei-pc-assistant-1.0.1-20261221-204740` сохранены без изменений.
- Реализованы: диагностика ПК, мониторинг LibreHardwareMonitor, 17 обратимых
  настроек Windows, автозагрузка, фоновый планировщик, каталог программ,
  обновление приложения через GitHub Releases, темы, RU/EN, установщик Inno Setup.
- В 0.1.1 (ранее ошибочно 1.0.1) добавлен драйверный центр: Windows Update, NVIDIA, AMD, ASUS,
  проверка SHA-256/Authenticode/CAT/HWID, очередь, прогресс, отмена, SQLite-
  история, Markdown-отчёт, UAC-помощник.
- В 0.1.2 исправлены загрузка драйверов AMD (Referer официальной страницы AMD,
  запрет HTML-ответа) и дубль текста в карточке ASUS.

## Архитектура

Решение: `MeiPcAssistant.slnx`.

- `src/MeiPcAssistant.Core` — модели, интерфейсы, локализация, правила.
- `src/MeiPcAssistant.Infrastructure` — WMI, реестр, LHM, SQLite, WUA, источники
  драйверов, проверки подписи, фоновые сервисы.
- `src/MeiPcAssistant.App` — WPF/MVVM, 11 разделов навигации, дизайн-система.
- `src/MeiPcAssistant.Elevated` — привилегированный помощник (UAC): твики,
  автозагрузка, установка обновлений WUA и скачанных драйверов.
- `tests/MeiPcAssistant.Core.Tests` — unit-тесты (xUnit).
- `tools/TestRunner` — локальный раннер для песочницы, где `dotnet test` падает
  из-за `Win32Exception (5)` в testhost.
- `installer/MeiPcAssistant.iss`, `installer/build.ps1` — установщик Inno Setup.
- `.github/workflows/build.yml`, `.github/workflows/release.yml` — CI и ручной
  релиз.

## Ключевые инварианты безопасности

- Интерфейс работает без постоянных прав администратора; операции повышения
  выполняет отдельный помощник после UAC.
- Пользователь видит, какие настройки и драйверы будут изменены; установка
  драйверов всегда подтверждается отдельно.
- Скачивание только с официальных HTTPS-хостов, ограничение размера/редиректов,
  проверка SHA-256, подписи и издателя, INF/HWID и CAT для ZIP.
- Вспомогательные файлы результата UAC содержат nonce и проверяются вызывающей
  стороной.
- Никаких скрытых установок, отключения Defender/Firewall/Update, сбора личных
  данных без согласия и загрузки случайных скриптов.
- Секреты и PAT никогда не коммитятся и не выводятся в отчёты. Учётные данные
  GitHub находятся вне репозитория (`.git-credentials`).

## Сборка и тесты

```powershell
dotnet build MeiPcAssistant.slnx -c Release
dotnet run --project tools/TestRunner/TestRunner.csproj -- tests/MeiPcAssistant.Core.Tests/bin/Debug/net10.0-windows/win-x64/MeiPcAssistant.Core.Tests.dll
powershell -NoProfile -ExecutionPolicy Bypass -File installer/build.ps1 -Configuration Release
```

В песочнице `dotnet test` не подходит (ограничение testhost); на GitHub Actions
используется стандартный `dotnet test`. Локально перед коммитом запускать
`TestRunner` в Debug и Release.

Актуальный результат 0.1.2: Debug/Release — 0 ошибок и 0 предупреждений;
`TestRunner` — **131 passed, 7 skipped, 0 failed** (138 тестов).

## Где смотреть детали

- `docs/16-driver-center.md` — драйверный центр и протоколы проверки.
- `docs/17-release-0.1.2-final-report.md` — итоги QA и релиза 0.1.2.
- `docs/17-release-0.1.1-final-report.md` — итоги QA и релиза 0.1.1.
- `docs/14-qa-report.md`, `docs/15-design-system.md` — предыдущие этапы.
- `docs/12-installer-and-ci.md` — установщик и CI.
- `docs/10-background-monitoring.md`, `docs/11-app-update-and-integrations.md` —
  планировщик и обновления.

## Идеи следующего этапа (не входит в 0.1.2)

- Продолжить GPU Tuning: NVIDIA voltage/frequency curve, undervolting с
  проверкой стабильности, профили Stock/Eco/Balanced/Performance (только после
  отдельного исследования API и лицензий; Green Curve и NVAPI не подключены).
- Расширить проверку установки драйверов на реальной интерактивной машине:
  NVIDIA/AMD EXE, ASUS ZIP с `pnputil`, откат при сбое, журнал WUA.
- Автоматизировать проверку GitHub Actions и подпись установщика (Authenticode
  сертификат), если появится сертификат.
- Добавить smoke-тест интерфейса на реальной Windows 10 и на AMD GPU.
