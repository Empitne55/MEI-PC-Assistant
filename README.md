# MEI GAMING OPTIMIZER

Настольное приложение для диагностики и безопасной оптимизации игровых ПК на Windows 10/11 x64.

- **Стек:** C# / .NET 10 / WPF / MVVM / SQLite / WMI / LibreHardwareMonitor.
- **Принцип:** максимальная производительность без нарушения стабильности Windows, сети, безопасности и внешнего вида системы. Откат любого изменения. Без фиктивных результатов.

## Статус

| Модуль | Статус |
|---|---|
| Диагностика ПК (железо + Windows) | реализовано (MVP) |
| Мониторинг CPU/GPU/RAM | реализовано (MVP) |
| Автозагрузка | реализовано (MVP) |
| Оптимизация Windows (безопасные твики) | реализовано (MVP) |
| Резервирование и откат | реализовано (MVP) |
| Отчёт о состоянии ПК | реализовано (MVP) |
| GPU Tuning / undervolting / NVIDIA-профили | запланировано (Release 2) |
| Сеть и интернет (расширенно) | запланировано |
| Gaming Optimization (автодетект игр, FPS) | запланировано |

## Сборка

Требуется .NET 10 SDK. Приложение собирается в self-contained (автономный exe — не требует установленного .NET на целевой машине).

```powershell
dotnet build MeiGamingOptimizer.slnx -c Release
```

Запуск:

```powershell
dotnet run --project src/MeiGamingOptimizer.App/MeiGamingOptimizer.App.csproj
# или готовый exe: src/MeiGamingOptimizer.App/bin/Release/net10.0-windows/win-x64/MeiGamingOptimizer.App.exe
```

Тесты:

```powershell
dotnet run --project tools/TestRunner/TestRunner.csproj -- tests/MeiGamingOptimizer.Core.Tests/bin/Debug/net10.0-windows/win-x64/MeiGamingOptimizer.Core.Tests.dll
```

## Структура

- `src/MeiGamingOptimizer.Core` — доменные модели, контракты, перечисления.
- `src/MeiGamingOptimizer.Infrastructure` — сервисы (WMI, реестр, LHM, SQLite, твики, бэкап, отчёт).
- `src/MeiGamingOptimizer.App` — WPF-интерфейс (MVVM).
- `src/MeiGamingOptimizer.Elevated` — привилегированный модуль (UAC).
- `tests/MeiGamingOptimizer.Core.Tests` — unit-тесты.

## Документация

- [Архитектура и план интеграции](docs/01-architecture.md)
- [Аудит безопасности](docs/02-security-audit.md)
- [Валидация мониторинга](docs/03-monitoring-validation.md)
- [План GPU Tuning](docs/04-gpu-tuning-plan.md)
- [Сторонние компоненты и лицензии](THIRD-PARTY-NOTICES.md)
