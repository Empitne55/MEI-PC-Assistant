# MEI PC ASSISTANT

**Your PC. Your Control.**

Настольное приложение для диагностики и безопасной оптимизации ПК на Windows 10/11 x64.

- **Стек:** C# / .NET 10 / WPF / MVVM / SQLite / WMI / LibreHardwareMonitor.
- **Лицензия:** MIT (см. `LICENSE`).
- **Принцип:** максимум пользы без нарушения стабильности Windows, сети, безопасности и внешнего вида системы. Каждое изменение обратимо и подтверждается пользователем. Никаких фиктивных результатов и пустых кнопок.

## Статус

| Модуль | Статус |
|---|---|
| Локализация RU/EN, переключение языка без перезапуска | реализовано (этап 1) |
| Оформление: тёмная и светлая темы, переключение в настройках | реализовано (доработка UI) |
| Диагностика ПК (железо + Windows) | реализовано (MVP) |
| Мониторинг оборудования (7 категорий, 60-секундные графики, только реальные датчики) | реализовано (этап 11) |
| Дизайн-система, дашборд «Главная», единые компоненты и адаптивная верхняя панель | реализовано (этап 11) |
| Автозагрузка (анализ и включение/выключение записей) | реализовано (доработка UI; переключение через StartupApproved) |
| Оптимизация Windows (17 настроек, группы, применимость Win11, подтверждения) | реализовано (этап 5) |
| Резервирование и откат | реализовано (MVP) |
| Отчёт о состоянии ПК | реализовано (MVP) |
| Инвентаризация устройств и драйверов | реализовано (этап 2) |
| Драйверный центр 0.1.3 | онлайн-поиск (Windows Update, NVIDIA, AMD, ASUS), пакетные обновления и вкладка Offline drivers с автономным каталогом проверенных пакетов; установка только после подтверждения и UAC с понятным объяснением; подробности — `docs/18-stage-12-driver-center.md` |
| Установщик Inno Setup с выбором языка RU/EN | реализовано (этапы 8–10 и доработка UI; тихая установка RU/EN и удаление проверены; исправлены очистка при удалении, синхронизация языка и Low integrity метка; добавлены иконки и ярлык рабочего стола по умолчанию) |
| Фоновое сканирование, планировщик, уведомления, трей | реализовано (этап 6; настройки перенесены в «Настройки»; системный Windows toast пока не подключён, ограничения проверки — в документации) |
| Каталог программ (этап 4: 22 программы, WinGet и официальные ссылки; добавлены Hiddify, Karing, Throne и v2rayN) | реализовано |
| Обновление приложения через GitHub Releases (проверка, SHA-256, Authenticode, подтверждение установки) | реализовано (этап 7) |
| Сообщество (одна кнопка «Открыть сообщество») и поддержка разработчика (DonateX) | реализовано (этап 7 и доработка UI) |
| GitHub CI | workflow сборки и ручного релиза; сборка, тесты и установщик |
| Финальная QA, дизайн-система и доработка UI | выполнена (этапы 10–11: исправлены частичные ошибки применения/отката, устаревшие настройки, обработка исключений, SQLite, обновления и Low integrity установщика; добавлены темы, управление автозагрузкой, перенос фоновых настроек в «Настройки», дашборд, расширенный мониторинг, единая дизайн-система, установка драйверов через Windows Update и обновлённый логотип) |
| QA версии 0.1.3 | Debug/Release — 0 ошибок и 0 предупреждений; `TestRunner` — 152 теста: **145 passed / 7 skipped (HKCU) / 0 failed**; UI-проверка вкладок, пакетных кнопок и офлайн-каталога; Windows 10 VM — см. `docs/19-release-0.1.3-final-report.md` |

GPU-разгон/undervolting не входит в текущую версию. Windows 10 22H2 x64 проверена в чистой виртуальной машине; ограничения и результаты — в `docs/19-release-0.1.3-final-report.md`.

## Сборка

Требуется .NET 10 SDK. Приложение собирается в self-contained (автономный exe, не требует установленного .NET на целевой машине).

```powershell
dotnet build MeiPcAssistant.slnx -c Release
```

Запуск:

```powershell
dotnet run --project src/MeiPcAssistant.App/MeiPcAssistant.App.csproj
# или готовый exe: src/MeiPcAssistant.App/bin/Release/net10.0-windows/win-x64/MeiPcAssistant.App.exe
```

Язык можно задать явно:

```powershell
MeiPcAssistant.App.exe --lang ru
MeiPcAssistant.App.exe --lang en
```

Тесты:

```powershell
dotnet run --project tools/TestRunner/TestRunner.csproj -- tests/MeiPcAssistant.Core.Tests/bin/Debug/net10.0-windows/win-x64/MeiPcAssistant.Core.Tests.dll
```

Установщик (нужен Inno Setup 6):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File installer/build.ps1
```

## Структура

- `src/MeiPcAssistant.Core` — доменные модели, контракты, перечисления, локализация.
- `src/MeiPcAssistant.Infrastructure` — сервисы (WMI, реестр, LHM, SQLite, твики, бэкап, отчёт, настройки).
- `src/MeiPcAssistant.App` — WPF-интерфейс (MVVM).
- `src/MeiPcAssistant.Elevated` — привилегированный модуль (UAC).
- `tests/MeiPcAssistant.Core.Tests` — unit-тесты.
- `tools/TestRunner` — резервный раннер тестов для окружений, где `dotnet test` заблокирован.
- `installer/` — скрипт Inno Setup и сборка установщика.

## Официальные ссылки

- GitHub: https://github.com/Empitne55/MEI-PC-Assistant
- Telegram-сообщество: https://t.me/meipcassis
- Поддержать разработчика: https://donatex.gg/donate/emp1

## Документация

- [Архитектура и план интеграции](docs/01-architecture.md)
- [Аудит безопасности](docs/02-security-audit.md)
- [Валидация мониторинга](docs/03-monitoring-validation.md)
- [Локализация RU/EN](docs/05-localization.md)
- [Инвентаризация устройств (этап 2)](docs/06-hardware-inventory.md)
- [Драйверы и проверка обновлений (этап 3)](docs/07-drivers.md)
- [Каталог программ (этап 4)](docs/08-software-catalog.md)
- [Оптимизация Windows и откат (этап 5)](docs/09-windows-optimization.md)
- [Фоновый мониторинг, планировщик, уведомления и трей (этап 6)](docs/10-background-monitoring.md)
- [Обновление приложения и интеграции (этап 7)](docs/11-app-update-and-integrations.md)
- [Установщик и GitHub CI (этап 8)](docs/12-installer-and-ci.md)
- [Стабилизация перед v1 (этап 9)](docs/13-stage9-stabilization.md)
- [Финальная QA-стабилизация (этап 10)](docs/14-qa-report.md)
- [Дизайн-система и мониторинг (этап 11)](docs/15-design-system.md)
- [Драйверный центр 0.1.2](docs/16-driver-center.md)
- [Финальный отчёт 0.1.2](docs/17-release-0.1.2-final-report.md)
- [Stage 12: автономный и онлайн-центр драйверов](docs/18-stage-12-driver-center.md)
- [Финальный отчёт 0.1.3](docs/19-release-0.1.3-final-report.md)
- [Продолжение проекта](docs/PROJECT-CONTINUATION.md)
- [Официальные ссылки](docs/links.md)
- [Сторонние компоненты и лицензии](THIRD-PARTY-NOTICES.md)

English version: [README.en.md](README.en.md)
