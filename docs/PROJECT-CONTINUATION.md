# MEI PC Assistant: заметки для продолжения работы

Дата: 2026-12-22
Версия: **0.1.3**

## Текущее состояние

- Репозиторий: `Empitne55/MEI-PC-Assistant` (публичный, MIT).
- Текущий публичный релиз: `v0.1.3` (Stage 12: офлайн-центр драйверов,
  пакетные обновления, VPN-каталог, запуск с правами администратора):
  `https://github.com/Empitne55/MEI-PC-Assistant/releases/tag/v0.1.3`.
  PR #5 объединён в `main` (merge-коммит
  `a6b3054d27c0f5fc24227b44eb183532c7168304`); CI main успешно.
- Предыдущие публичные релизы: `v0.1.2`, `v0.1.1` и `v0.1.0`.
- Ветка подготовки 0.1.3: `feature/stage-12-driver-center` (коммит
  `2f0b88a6d5e8df40824394ef0b00daa24626ce04`) объединена в `main`; для
  следующей работы создавать новую ветку от актуального `main`.
- Локальная резервная копия вне репозитория:
  `C:\Users\lebus\OneDrive\Documents\deepseek-harness\backups\mei-pc-assistant-0.1.3-20261222-183826`.
  Старые копии `mei-pc-assistant-0.1.2-20261222-002509`,
  `mei-pc-assistant-1.0.1-20261221-204347` и
  `mei-pc-assistant-1.0.1-20261221-204740` сохранены без изменений.
- Реализованы: диагностика ПК, мониторинг LibreHardwareMonitor, 17 обратимых
  настроек Windows, автозагрузка, фоновый планировщик, каталог программ,
  обновление приложения через GitHub Releases, темы, RU/EN, установщик Inno Setup.
- В 0.1.1 (ранее ошибочно 1.0.1) добавлен драйверный центр: Windows Update, NVIDIA, AMD, ASUS,
  проверка SHA-256/Authenticode/CAT/HWID, очередь, прогресс, отмена, SQLite-
  история, Markdown-отчёт, UAC-помощник.
- В 0.1.2 исправлены загрузка драйверов AMD (Referer официальной страницы AMD,
  запрет HTML-ответа) и дубль текста в карточке ASUS.
- В 0.1.3 (Stage 12) добавлены вкладка Offline drivers с VirtIO-win 1.9.45,
  пакетные онлайн-обновления, 4 VPN-приложения в каталоге, запуск с правами
  администратора через понятное подтверждение и безопасный fallback для
  ASUS ZIP с вложенным установщиком. Драйверы Intel/AMD/Realtek и др. не
  включены в офлайн-пакет из-за лицензий. В Windows 10 VM пройдены
  UAC-сценарий, UI-проверка и `--self-test-offline-install`; итоговый
  установщик 0.1.3 после микро-исправления — 81 849 736 байт, SHA-256
  `3CA65CCD2A4D0C81DF689716D18DA29C5B231175CCE0F0084986B36BF60C5D60`.
- Микро-исправление 0.1.3 (без изменения версии): скрытие уже установленных/
  актуальных драйверов, маски HWID `*`/`?`, локализованный вывод pnputil 259,
  учёт установленной AMD Chipset Software для ASUS/AMD chipset.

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

- При обычном запуске приложение показывает объяснение и запрашивает права
  администратора через UAC; для фоновых/автоматизированных сценариев есть
  `--skip-elevation-prompt`, а привилегированные операции по-прежнему проходят
  через отдельный помощник.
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

Актуальный результат 0.1.3 после микро-исправления: Debug/Release — 0 ошибок и
0 предупреждений; `TestRunner` — **145 passed, 7 skipped (HKCU-тесты без доступа
к реестру), 0 failed** в Debug и Release (всего 152 теста). Windows 10
VM-проверка выполнена, итоги — в `docs/19-release-0.1.3-final-report.md`.
Микро-исправление опубликовано через PR #7 (merge-коммит
`2f046aa3e6699b36eb1ef274f30d5d18236232cc`); ассеты Release `v0.1.3` заменены
на установщик 81 849 736 байт с SHA-256
`3CA65CCD2A4D0C81DF689716D18DA29C5B231175CCE0F0084986B36BF60C5D60`.

## Где смотреть детали

- `docs/16-driver-center.md` — драйверный центр и протоколы проверки.
- `docs/17-release-0.1.2-final-report.md` — итоги QA и релиза 0.1.2.
- `docs/18-stage-12-driver-center.md` — автономный/онлайн-центр 0.1.3.
- `docs/19-release-0.1.3-final-report.md` — итоги QA и релиза 0.1.3.
- `docs/17-release-0.1.1-final-report.md` — итоги QA и релиза 0.1.1.
- `docs/14-qa-report.md`, `docs/15-design-system.md` — предыдущие этапы.
- `docs/12-installer-and-ci.md` — установщик и CI.
- `docs/10-background-monitoring.md`, `docs/11-app-update-and-integrations.md` —
  планировщик и обновления.

## Идеи следующего этапа (не входит в 0.1.3)

- Продолжить GPU Tuning: NVIDIA voltage/frequency curve, undervolting с
  проверкой стабильности, профили Stock/Eco/Balanced/Performance (только после
  отдельного исследования API и лицензий; Green Curve и NVAPI не подключены).
- Расширить проверку установки драйверов на реальной интерактивной машине:
  NVIDIA/AMD EXE, ASUS ZIP с `pnputil`, откат при сбое, журнал WUA.
- Автоматизировать проверку GitHub Actions и подпись установщика (Authenticode
  сертификат), если появится сертификат.
- Добавить smoke-тест интерфейса на AMD GPU; базовая Windows 10 VM-проверка
  выполнена в рамках 0.1.3.
