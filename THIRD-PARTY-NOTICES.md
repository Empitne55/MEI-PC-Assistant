# THIRD-PARTY NOTICES

MEI PC Assistant использует следующие сторонние компоненты. Все лицензии — разрешительные (permissive); сведения о лицензиях приведены ниже и в метаданных пакетов NuGet, полные тексты лицензий доступны в репозиториях соответствующих проектов.

## Прямые зависимости (NuGet)

| Пакет | Лицензия | Назначение |
|---|---|---|
| LibreHardwareMonitorLib 0.9.6 | MPL-2.0 | Мониторинг датчиков CPU/GPU/RAM/накопителей |
| System.Management | MIT | WMI-запросы (железо, Windows, автозагрузка) |
| Microsoft.Data.Sqlite | MIT | Локальная БД истории/профилей/бэкапов |
| SQLitePCLRaw.bundle_e_sqlite3 | Apache-2.0 | Нативный SQLite (транзитивно) |
| Serilog | Apache-2.0 | Структурное логирование |
| Serilog.Sinks.File | Apache-2.0 | Логирование в файл |
| Microsoft.Extensions.DependencyInjection | MIT | Внедрение зависимостей |

## Инструменты сборки (не распространяются с приложением)

| Инструмент | Лицензия | Роль |
|---|---|---|
| Inno Setup 6 (JRSoftware) | Inno Setup License (freeware, open source) | Компиляция установщика; в дистрибутив приложения не включается |

## Компоненты, распространяемые вместе с приложением

| Компонент | Лицензия | Расположение |
|---|---|---|
| VirtIO-win 1.9.45 (Red Hat) | BSD-3-Clause | `OfflineDrivers/packages/virtio-win/` — драйверы для виртуальных устройств; полный текст лицензии `LICENSE-virtio-win.txt` |

Пакеты драйверов Intel, AMD, NVIDIA, Realtek, MediaTek, Qualcomm и Broadcom
не включаются в установщик: их лицензионные соглашения запрещают
перераспространение вне продукта производителя. Официальные ссылки на
скачивание и причины исключения перечислены в
`OfflineDrivers/excluded-source.json`.

## Исследованные внешние проекты (источники идей / референсы)

| Проект | Лицензия | Роль |
|---|---|---|
| green-curve — https://github.com/aufkrawall/green-curve | MIT (© 2026 aufkrawall) | Референс механизма V/F-кривой NVIDIA |
| nvidiaProfileInspector — https://github.com/Orbmu2k/nvidiaProfileInspector | MIT | Внешний инструмент (CLI) / источник идей профилей |
| LibreHardwareMonitor — https://github.com/LibreHardwareMonitor/LibreHardwareMonitor | MPL-2.0 | Библиотека мониторинга (используется как NuGet) |
| winutil — https://github.com/ChrisTitusTech/winutil | MIT (© 2022 CT Tech Group LLC) | Источник идей твиков |
| GameOptimizerPro — https://github.com/FloDePin/GameOptimizerPro | MIT (© 2026 FloDePin) | Источник идей твиков |
| Sophia-Script-for-Windows — https://github.com/farag2/Sophia-Script-for-Windows | MIT (© 2023 farag2) | Источник идей твиков |
| PresentMon — https://github.com/GameTechDev/PresentMon | MIT | Планируется (FPS/frametime) |
| NvAPIWrapper — https://github.com/falahati/NvAPIWrapper | MIT | Планируется (NVAPI GPU-профили) |

## НЕ используются (только исследовательский ориентир)

| Проект | Причина |
|---|---|
| NV-UV — https://github.com/christianp403-spec/NV-UV | Закрытая лицензия (personal/non-commercial, запрет реверса/распространения/встраивания). Код и бинарники НЕ используются, НЕ копируются, НЕ распространяются. |
| RTSS / MSI Afterburner — https://github.com/Unwinder/RTSS (нет официального OSS-репозитория) | Proprietary freeware; EULA запрещает реверс-инжиниринг и перераспространение бинарников. Интеграция только как внешний уже установленный инструмент (чтение shared memory) — не бандлится. |

## Примечание о лицензионной чистоте

- Код, производный от проектов под MPL-2.0 (LibreHardwareMonitor), используется как **библиотека через NuGet** без изменения исходников — файловый copyleft MPL не распространяется на код приложения.
- MIT-проекты используются как **источник идей и отдельных проверенных значений реестра/политик**; при переносе существенных фрагментов кода сохраняется текст авторских прав и permission notice соответствующей лицензии.
- Ни один бинарник сторонних проектов не включается в дистрибутив без проверки лицензии и условий распространения.
