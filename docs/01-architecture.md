# MEI PC ASSISTANT — Архитектура и план интеграции

> Версия: 1.0 (этап 1). Дата: 2026-12-14. Статус: утверждена к реализации MVP.
>
> **Актуальное примечание (2026-12-21):** документ фиксирует исходную архитектуру MVP и результаты исследования репозиториев на 2026-12-14. По обновлённому ТЗ продукт переименован в MEI PC Assistant, а GPU Tuning / undervolting / разгон исключены из v1. Актуальный статус реализации и объём следующих этапов см. в `README.md` и `docs/05-localization.md`.

## 1. Цель и принципы

Настольное приложение Windows 10/11 x64 для диагностики и безопасной оптимизации игровых ПК.
Ключевые принципы: **максимальная производительность без нарушения стабильности Windows, сети, безопасности и внешнего вида системы**; честность (нет фиктивных результатов); откат любого изменения; минимальные права (UI без администратора, привилегированные операции — через отдельный модуль с UAC).

## 2. Технологический стек (решения)

| Аспект | Выбор | Обоснование |
|---|---|---|
| Язык / рантайм | C# / .NET 10 (LTS, патч 10.0.15, SDK 10.0.405) | Требование ТЗ; LTS-ветка |
| UI | WPF, MVVM (hand-rolled `ObservableObject`/`RelayCommand`/`AsyncRelayCommand`) | Нативный, лёгкий, без Electron |
| DI | Microsoft.Extensions.DependencyInjection (MIT) | Стандарт |
| Железо / Windows / автозагрузка | WMI (`System.Management`, MIT) | Документированный способ чтения |
| Реестр | `Microsoft.Win32.Registry` + `advapi32` Reg* через P/Invoke при необходимости | Чтение/запись настроек |
| Мониторинг | **LibreHardwareMonitorLib** 0.9.6 (MPL-2.0, NuGet) | Библиотека датчиков |
| SQLite | Microsoft.Data.Sqlite + SQLitePCLRaw.bundle_e_sqlite3 (MIT) | Локальная история/профили/бэкапы |
| Логирование | Serilog + Serilog.Sinks.File (Apache-2.0) | Структурные логи |
| Тесты | xUnit | Unit-тесты ядра и отката |
| Привилегированный модуль | Отдельный процесс `MeiPcAssistant.Elevated` (net10.0-windows, WPF/консоль) с манифестом `requireAdministrator` + UAC | Least privilege |

Проверено в этом окружении: `dotnet new wpf` + `dotnet build` (Release, `net10.0-windows`) — **0 ошибок / 0 предупреждений**, EXE формируется. ОС машины — `10.0.26300` (совпадает с эталонной конфигурацией ТЗ).

## 3. Результаты исследования внешних проектов

### 3.1 Таблица возможностей и рисков

| Проект | Лицензия | Актуальность (дек 2026) | Роль в MEI | Способ интеграции | Риски |
|---|---|---|---|---|---|
| **Green Curve** (aufkrawall/green-curve) | MIT (© 2026) | Активен, релиз 0.34.0 (11.12.2026) | Референс V/F-кривой NVIDIA | **Источник идей / референс для порта** (нативный C++, без NuGet) | Недокументированные NVAPI-вызовы; без подписи; нужен LocalSystem; риск порчи железа |
| **NV-UV** (christianp403-spec/NV-UV) | Закрытая (NOASSERTION, personal/non-commercial) | Open Alpha, v0.99.6.6 | Только исследовательский ориентир | **Не использовать код/бинарники** — только подход | Запрет реверса/распространения/встраивания; зависимость от MSI Afterburner |
| **NVIDIA Profile Inspector** (Orbmu2k) | MIT | Активен, v3.0.2.1 | Управление профилями NVIDIA | **Внешний инструмент** (CLI import/export `.nip`) + **источник идей** | EXE, не библиотека |
| **RTSS / MSI Afterburner** (Unwinder) | Proprietary freeware (репозитория нет) | v7.3.x | Мониторинг FPS/frametime | **Внешний инструмент** — чтение shared memory `RTSSSharedMemoryV2` (только если установлен); НЕ перераспространять | EULA запрещает реверс и бандлинг бинарников |
| **LibreHardwareMonitor** | MPL-2.0 | Активен, v0.9.6 | Мониторинг датчиков | **Библиотека** — NuGet `LibreHardwareMonitorLib` | Драйвер PawnIO для части датчиков; не thread-safe |
| **winutil** (ChrisTitusTech) | MIT (© 2022) | Активен, 67.7k★ | Источник твиков | **Источник идей** (JSON `tweaks.json` с `OriginalValue`/undo) | Переносить только курируемое подмножество |
| **GameOptimizerPro** (FloDePin) | MIT (© 2026) | Активен, v1.3.5 | Источник твиков | **Источник идей** (монолит, undo-функции) | Сетевые/storage-твики — в основном отбрасывать |
| **Sophia Script** (farag2) | MIT (© 2023) | Активен, v8.1.0 (10k★) | Источник твиков | **Источник идей** (модуль, 150+ функций с откатом) | Не переносить целиком; требует админ |

### 3.2 Классификация

- **Библиотеки (встраиваем напрямую):** LibreHardwareMonitorLib (NuGet), NvAPIWrapper (MIT, для GPU-профилей/DRS в следующем релизе), PresentMon (MIT, для FPS/frametime в следующем релизе).
- **Внешние инструменты (запуск/чтение, не бандлим):** NVIDIA Profile Inspector (CLI), RTSS (чтение shared memory при наличии).
- **Источники идей (только проверенные твики):** Green Curve, winutil, GameOptimizerPro, Sophia Script.
- **Запрещено использовать:** NV-UV (закрытый код, только исследовательский ориентир).

### 3.3 Механизм V/F-кривой NVIDIA (для будущего GPU-модуля)

Недокументированные NVAPI-функции через `nvapi_QueryInterface` (P/Invoke `nvapi64.dll`):

| Функция | ID | Назначение |
|---|---|---|
| NvAPI_GPU_GetVFPCurve | `0x21537AD4` | Чтение live-кривой (записи 0x1C: freq+volt) |
| NvAPI_GPU_GetVFPCurveInfo | `0x507B4B59` | Маска записываемых точек |
| NvAPI_GPU_GetVFPCurveControl | `0x23F1B133` | Чтение per-point дельт (записи 0x24) |
| NvAPI_GPU_SetVFPCurveControl | `0x0733E009` | Запись дельт (правка кривой) |

Плюс `0x0150E828` (Initialize), `0x6FF81213` (GetPstates20), EnumPhysicalGPUs/GetFullName/GetBusId. Undervolting — **необязателен**, профили индивидуальны, read-after-write + автооткат при нестабильности. Не входит в MVP.

## 4. Структура решения

```
mei-pc-assistant/
├── MeiPcAssistant.sln
├── Directory.Build.props            # единые TFM/langversion/nullable
├── global.json                      # SDK 10.0.x, rollForward latestFeature
├── THIRD-PARTY-NOTICES.md
├── docs/01-architecture.md
├── src/
│   ├── MeiPcAssistant.Core/               # домен: модели, enum, контракты, утилиты
│   ├── MeiPcAssistant.Infrastructure/     # сервисы: WMI, реестр, LHM, SQLite, твики, бэкап
│   ├── MeiPcAssistant.App/                # WPF: Views/ViewModels/Resources/Styles (точка входа)
│   └── MeiPcAssistant.Elevated/           # привилегированный модуль (UAC) — заготовка MVP
└── tests/
    └── MeiPcAssistant.Core.Tests/         # xUnit
```

## 5. Слои и сервисы

### Core (без внешних зависимостей)
- Модели: `HardwareInfo`, `CpuInfo`, `GpuInfo`, `MemoryInfo`, `MotherboardInfo`, `StorageDeviceInfo`, `NetworkAdapterInfo`, `DisplayInfo`, `WindowsInfo`, `AutostartEntry`, `SensorSnapshot`, `ScanResult`, `Finding`, `TweakDefinition`, `AppliedChange`.
- Перечисления: `Severity` (Critical/Important/Check/Ok/NotSupported), `TweakCategory` (Safe/Individual/Dangerous), `TweakStatus`.
- Контракты: `IHardwareInfoService`, `IWindowsInfoService`, `IAutostartService`, `IMonitoringService`, `IScanService`, `ITweakService`, `IRecommendationService`, `IBackupService`, `IReportService`, `IAppDatabase`.

### Infrastructure (реализации)
- `WmiHardwareInfoService`, `WmiWindowsInfoService`, `AutostartService` (реестр Run + startup folder + scheduled tasks).
- `LibreHardwareMonitorService` (обёртка `Computer` + `PeriodicTimer`/`UpdateVisitor`).
- `RegistryTweakService` (каталог безопасных твиков + чтение/запись/откат).
- `SqliteAppDatabase` (история, профили, `applied_changes`).
- `BackupService` (сохранение исходных значений, откат одиночный/групповой/полный).
- `RecommendationService` (правила → `Finding`).
- `ReportService` (Markdown/HTML экспорт).

### App (WPF)
- `App.xaml` — стили AMOLED (чёрный фон, фиолетовые акценты, полупрозрачные карточки), ресурсы.
- `MainWindow` + навигация по 10 разделам (в MVP активны: Главная, Диагностика, Мониторинг, Автозагрузка, Оптимизация, История, Настройки; GPU/Сеть/Gaming — честно помечены «Запланировано»).
- `MainViewModel` (диспетчер разделов), `ScanViewModel`, `MonitorViewModel`, `AutostartViewModel`, `OptimizationViewModel`, `HistoryViewModel`, `SettingsViewModel`.
- Простой `ViewModelLocator` + DI-контейнер.

## 6. Безопасность и права

- UI-процесс `App` запускается без администратора.
- Записи в системный реестр, требующие прав, выполняет `MeiPcAssistant.Elevated` (манифест `requestedExecutionLevel=requireAdministrator`, UAC, запуск по запросу). В MVP — заготовка с протоколом команд (stdin/файл команд) и минимальным набором операций.
- Никогда не отключаются: Defender, Firewall, Windows Update, DNS/DHCP Client, RPC, Plug and Play, службы хранения, SysMain/Поиск без согласия, Prefetch, файл подкачки, TRIM, VBS/HVCI, службы AMD/NVIDIA. Сетевые параметры (DNS/MTU/TCP/LSO/Nagle) не меняются автоматически.
- Каждое изменение: резерв исходного значения + время + описание + проверка восстановимости. Нельзя показывать «успешно» без подтверждения.

## 7. MVP-объём (этот этап)

1. Тёмный WPF-интерфейс с навигацией. 2. Сканирование железа (WMI). 3. Информация о Windows (WMI + реестр). 4. Мониторинг CPU/GPU/RAM (LHM). 5. Анализ автозагрузки. 6. Анализ системных настроек (Game Mode, HAGS, VBS, Defender, план питания, визуальные эффекты, реклама/телеметрия). 7. Карточки рекомендаций с классификацией. 8. Резервирование + откат (SQLite). 9. Базовые безопасные твики (реклама/рекомендации, уведомления, потребительские предложения). 10. Отчёт о состоянии ПК (Markdown/HTML).

**Вне MVP (честно помечено «Запланировано»):** GPU Tuning (Power Limit/Fan Curve/undervolting), NVIDIA-профили, тест стабильности, игровые профили, расширенная сетевая диагностика, автодетект игр.

## 8. Roadmap

- **MVP** (сейчас): каркас + сканирование + мониторинг + рекомендации + бэкап/откат + безопасные твики + отчёт.
- **Release 2**: GPU Tuning (NVAPI/NvAPIWrapper), профили NVIDIA, undervolting, тест стабильности, игровые профили, FPS/frametime (PresentMon/RTSS).
- **Release 3**: автоматизация, AMD/Intel GPU, расширенная диагностика, обновляемая база рекомендаций.
